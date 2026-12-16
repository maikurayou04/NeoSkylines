using Godot;

public enum BuildTool
{
    Camera,
    Road,
    ZoneRes,
    ZoneCom,
    ZoneInd,
    Bulldoze
}

public partial class Main : Node3D
{
    private GridManager _grid;
    private CameraRig _cameraRig;
    private Camera3D _camera;

    private BuildTool _currentTool = BuildTool.Road;
    private int _money = 5000;
    private const int RoadCost = 50;
    private const int ZoneCost = 20;

    private bool _isDraggingTool = false;
    private Vector2I _dragStartCell;

    private double _simTimer = 0.0;
    private int _simTickCount = 0;

    private Label _moneyLabel;
    private Label _popLabel;
    private Label _statusLabel;

    private Button _btnCamera;
    private Button _btnRoad;
    private Button _btnRes;
    private Button _btnCom;
    private Button _btnInd;
    private Button _btnBulldoze;

    public override void _Ready()
    {
        _grid = GetNode<GridManager>("GridManager");
        _cameraRig = GetNode<CameraRig>("CameraRig");
        _camera = GetNode<Camera3D>("CameraRig/Camera3D");

        BuildHud();
        SelectTool(BuildTool.Road);
    }

    public override void _Process(double delta)
    {
        _simTimer += delta;
        if (_simTimer >= 1.5)
        {
            _simTimer = 0.0;
            _simTickCount++;

            if (_grid.SimulateGrowthStep())
            {
                RefreshStatsUi();
            }

            // 4.5秒ごとに税収を加算
            if (_simTickCount % 3 == 0)
            {
                int tax = _grid.CalculateCycleTax();
                if (tax > 0)
                {
                    _money += tax;
                    RefreshStatsUi();
                }
            }
        }
    }

    private void BuildHud()
    {
        var canvas = new CanvasLayer();
        AddChild(canvas);

        // 上部ステータスバー
        var topPanel = new PanelContainer
        {
            AnchorRight = 1.0f,
            OffsetBottom = 56
        };
        canvas.AddChild(topPanel);

        var topHBox = new HBoxContainer();
        topHBox.AddThemeConstantOverride("separation", 28);
        topPanel.AddChild(topHBox);

        _moneyLabel = new Label();
        _moneyLabel.AddThemeFontSizeOverride("font_size", 22);
        topHBox.AddChild(_moneyLabel);

        _popLabel = new Label();
        _popLabel.AddThemeFontSizeOverride("font_size", 22);
        topHBox.AddChild(_popLabel);

        _statusLabel = new Label();
        _statusLabel.AddThemeFontSizeOverride("font_size", 17);
        topHBox.AddChild(_statusLabel);

        // 下部ツールバー（6ボタン）
        var bottomBox = new HBoxContainer
        {
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -480,
            OffsetRight = 480,
            OffsetTop = -82,
            OffsetBottom = -14
        };
        bottomBox.AddThemeConstantOverride("separation", 10);
        canvas.AddChild(bottomBox);

        _btnCamera = CreateToolButton("視点移動", () => SelectTool(BuildTool.Camera));
        _btnRoad = CreateToolButton($"道路 (${RoadCost})", () => SelectTool(BuildTool.Road));
        _btnRes = CreateToolButton($"住宅区 (${ZoneCost})", () => SelectTool(BuildTool.ZoneRes));
        _btnCom = CreateToolButton($"商業区 (${ZoneCost})", () => SelectTool(BuildTool.ZoneCom));
        _btnInd = CreateToolButton($"工業区 (${ZoneCost})", () => SelectTool(BuildTool.ZoneInd));
        _btnBulldoze = CreateToolButton("撤去 (+$15)", () => SelectTool(BuildTool.Bulldoze));

        bottomBox.AddChild(_btnCamera);
        bottomBox.AddChild(_btnRoad);
        bottomBox.AddChild(_btnRes);
        bottomBox.AddChild(_btnCom);
        bottomBox.AddChild(_btnInd);
        bottomBox.AddChild(_btnBulldoze);

        RefreshStatsUi();
    }

    private Button CreateToolButton(string text, System.Action onPressed)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(150, 64),
            ToggleMode = true
        };
        btn.AddThemeFontSizeOverride("font_size", 18);
        btn.Pressed += onPressed;
        return btn;
    }

    private void SelectTool(BuildTool tool)
    {
        _currentTool = tool;
        _isDraggingTool = false;
        _grid.ClearPreview();

        _cameraRig.PanEnabled = (tool == BuildTool.Camera);

        _btnCamera.ButtonPressed = (tool == BuildTool.Camera);
        _btnRoad.ButtonPressed = (tool == BuildTool.Road);
        _btnRes.ButtonPressed = (tool == BuildTool.ZoneRes);
        _btnCom.ButtonPressed = (tool == BuildTool.ZoneCom);
        _btnInd.ButtonPressed = (tool == BuildTool.ZoneInd);
        _btnBulldoze.ButtonPressed = (tool == BuildTool.Bulldoze);

        _statusLabel.Text = tool switch
        {
            BuildTool.Camera => "ドラッグで移動 / ホイールでズーム",
            BuildTool.Road => $"ドラッグで道路を敷設 (1マス ${RoadCost})",
            BuildTool.ZoneRes => "道路沿いをドラッグして住宅区(緑)を指定",
            BuildTool.ZoneCom => "道路沿いをドラッグして商業区(青)を指定",
            BuildTool.ZoneInd => "道路沿いをドラッグして工業区(黄)を指定",
            BuildTool.Bulldoze => "クリック/ドラッグで施設や道路を撤去",
            _ => ""
        };
    }

    private void RefreshStatsUi()
    {
        int tax = _grid.CalculateCycleTax();
        _moneyLabel.Text = $"  資金: ${_money:N0} (+${tax})";
        _popLabel.Text = $"人口: {_grid.Population:N0}人";
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm)
        {
            if (_grid.TryScreenToGrid(_camera, mm.Position, out var cell))
            {
                _grid.UpdateCursor(cell);
                if (_isDraggingTool) HandleToolDrag(cell);
            }
            else
            {
                _grid.UpdateCursor(null);
            }
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (_grid.TryScreenToGrid(_camera, mb.Position, out var cell))
            {
                if (mb.Pressed) HandleToolDown(cell);
                else if (_isDraggingTool) HandleToolUp(cell);
            }
            else if (!mb.Pressed && _isDraggingTool)
            {
                _isDraggingTool = false;
                _grid.ClearPreview();
            }
        }
        else if (@event is InputEventScreenTouch st && st.Index == 0 && _currentTool != BuildTool.Camera)
        {
            if (_grid.TryScreenToGrid(_camera, st.Position, out var cell))
            {
                if (st.Pressed) HandleToolDown(cell);
                else if (_isDraggingTool) HandleToolUp(cell);
            }
        }
        else if (@event is InputEventScreenDrag sd && sd.Index == 0 && _isDraggingTool)
        {
            if (_grid.TryScreenToGrid(_camera, sd.Position, out var cell))
                HandleToolDrag(cell);
        }
    }

    private void HandleToolDown(Vector2I cell)
    {
        if (_currentTool == BuildTool.Camera) return;
        _isDraggingTool = true;
        _dragStartCell = cell;
        UpdateToolPreview(cell);
    }

    private void HandleToolDrag(Vector2I cell)
    {
        UpdateToolPreview(cell);
    }

    private void UpdateToolPreview(Vector2I cell)
    {
        if (_currentTool == BuildTool.Road)
        {
            _grid.ShowRoadPreview(_grid.GetManhattanPath(_dragStartCell, cell));
        }
        else if (_currentTool == BuildTool.ZoneRes || _currentTool == BuildTool.ZoneCom || _currentTool == BuildTool.ZoneInd)
        {
            var zType = _currentTool switch
            {
                BuildTool.ZoneRes => CellType.ZoneRes,
                BuildTool.ZoneCom => CellType.ZoneCom,
                _ => CellType.ZoneInd
            };
            _grid.ShowZonePreview(_grid.GetRectCells(_dragStartCell, cell), zType);
        }
        else if (_currentTool == BuildTool.Bulldoze)
        {
            TryBulldozeAt(cell);
        }
    }

    private void HandleToolUp(Vector2I cell)
    {
        if (_currentTool == BuildTool.Road)
        {
            var path = _grid.GetManhattanPath(_dragStartCell, cell);
            _grid.BuildRoads(path, RoadCost, ref _money);
            RefreshStatsUi();
        }
        else if (_currentTool == BuildTool.ZoneRes || _currentTool == BuildTool.ZoneCom || _currentTool == BuildTool.ZoneInd)
        {
            var zType = _currentTool switch
            {
                BuildTool.ZoneRes => CellType.ZoneRes,
                BuildTool.ZoneCom => CellType.ZoneCom,
                _ => CellType.ZoneInd
            };
            var cells = _grid.GetRectCells(_dragStartCell, cell);
            _grid.ApplyZones(cells, zType, ZoneCost, ref _money);
            RefreshStatsUi();
        }

        _isDraggingTool = false;
        _grid.ClearPreview();
    }

    private void TryBulldozeAt(Vector2I cell)
    {
        if (_grid.Bulldoze(cell))
        {
            _money += 15;
            RefreshStatsUi();
        }
    }
}