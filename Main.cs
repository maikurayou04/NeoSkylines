using Godot;

public enum BuildTool
{
    Camera,
    Road,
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

    private bool _isDraggingTool = false;
    private Vector2I _dragStartCell;

    private Label _moneyLabel;
    private Label _statusLabel;
    private Button _btnCamera;
    private Button _btnRoad;
    private Button _btnBulldoze;

    public override void _Ready()
    {
        _grid = GetNode<GridManager>("GridManager");
        _cameraRig = GetNode<CameraRig>("CameraRig");
        _camera = GetNode<Camera3D>("CameraRig/Camera3D");

        BuildHud();
        SelectTool(BuildTool.Road);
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
        topHBox.AddThemeConstantOverride("separation", 24);
        topPanel.AddChild(topHBox);

        _moneyLabel = new Label();
        _moneyLabel.AddThemeFontSizeOverride("font_size", 24);
        topHBox.AddChild(_moneyLabel);

        _statusLabel = new Label { Text = "ドラッグで道路を敷設 (右ドラッグ/WASDで視点移動)" };
        _statusLabel.AddThemeFontSizeOverride("font_size", 18);
        topHBox.AddChild(_statusLabel);

        // 下部ツールバー
        var bottomBox = new HBoxContainer
        {
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -270,
            OffsetRight = 270,
            OffsetTop = -84,
            OffsetBottom = -16
        };
        bottomBox.AddThemeConstantOverride("separation", 12);
        canvas.AddChild(bottomBox);

        _btnCamera = CreateToolButton("視点移動", () => SelectTool(BuildTool.Camera));
        _btnRoad = CreateToolButton($"道路 ($ {RoadCost})", () => SelectTool(BuildTool.Road));
        _btnBulldoze = CreateToolButton("撤去 (+$25)", () => SelectTool(BuildTool.Bulldoze));

        bottomBox.AddChild(_btnCamera);
        bottomBox.AddChild(_btnRoad);
        bottomBox.AddChild(_btnBulldoze);

        RefreshMoneyUi();
    }

    private Button CreateToolButton(string text, System.Action onPressed)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(170, 64),
            ToggleMode = true
        };
        btn.AddThemeFontSizeOverride("font_size", 20);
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
        _btnBulldoze.ButtonPressed = (tool == BuildTool.Bulldoze);

        _statusLabel.Text = tool switch
        {
            BuildTool.Camera => "ドラッグで地図移動 / ホイール・ピンチでズーム",
            BuildTool.Road => $"ドラッグで道路敷設 (1マス ${RoadCost})",
            BuildTool.Bulldoze => "クリック/ドラッグで道路を撤去 (+$25)",
            _ => ""
        };
    }

    private void RefreshMoneyUi()
    {
        _moneyLabel.Text = $"  資金: ${_money:N0}";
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

        if (_currentTool == BuildTool.Road)
            _grid.ShowRoadPreview(_grid.GetManhattanPath(_dragStartCell, cell));
        else if (_currentTool == BuildTool.Bulldoze)
            TryBulldozeAt(cell);
    }

    private void HandleToolDrag(Vector2I cell)
    {
        if (_currentTool == BuildTool.Road)
            _grid.ShowRoadPreview(_grid.GetManhattanPath(_dragStartCell, cell));
        else if (_currentTool == BuildTool.Bulldoze)
            TryBulldozeAt(cell);
    }

    private void HandleToolUp(Vector2I cell)
    {
        if (_currentTool == BuildTool.Road)
        {
            var path = _grid.GetManhattanPath(_dragStartCell, cell);
            _grid.BuildRoads(path, RoadCost, ref _money);
            RefreshMoneyUi();
        }
        _isDraggingTool = false;
        _grid.ClearPreview();
    }

    private void TryBulldozeAt(Vector2I cell)
    {
        if (_grid.Bulldoze(cell))
        {
            _money += RoadCost / 2;
            RefreshMoneyUi();
        }
    }
}