using Godot;
using NeoSkylines.Core;
using NeoSkylines.Network;
using NeoSkylines.World;

namespace NeoSkylines.UI;

public partial class RoadToolUI : CanvasLayer
{
    [Export] public Camera3D Camera { get; set; } = null!;
    [Export] public TerrainSystem Terrain { get; set; } = null!;
    [Export] public TouchCameraController CameraController { get; set; } = null!;

    public RoadGraph RoadGraph { get; private set; } = null!;
    public ParkingSystem Parking { get; private set; } = null!;

    private RoadKind _selectedKind = RoadKind.Street2Lane;
    private RoadElevationMode _selectedElevation = RoadElevationMode.Ground;
    private bool _roadBuildActive = false;

    // 2段階確定ステート
    private bool _hasStart = false;
    private bool _pendingConfirm = false;
    private Vector3 _startPoint;
    private Vector3 _endPoint;
    private float _curveOffset = 0.0f;
    private float _elevOffset = 0.0f;

    private PanelContainer _confirmBar = null!;
    private Label _infoLabel = null!;

    public override void _Ready()
    {
        Layer = 55;

        RoadGraph = new RoadGraph { Name = "RoadGraph" };
        Terrain.AddChild(RoadGraph);
        RoadGraph.Initialize(Terrain);

        Parking = new ParkingSystem { Name = "ParkingSystem" };
        Terrain.AddChild(Parking);

        BuildRoadControls();
        SetRoadToolEnabled(false);
    }

    public void SetRoadToolEnabled(bool enabled)
    {
        _roadBuildActive = enabled;
        _hasStart = false;
        _pendingConfirm = false;
        _confirmBar.Visible = false;
        RoadGraph.MeshGen.HideGhostPreview();
        if (CameraController != null && enabled)
        {
            CameraController.AllowSingleFingerPan = false;
        }
    }

    private void BuildRoadControls()
    {
        var safeArea = DisplayServer.GetDisplaySafeArea();
        var winSize = GetViewport().GetVisibleRect().Size;
        float padLeft = Mathf.Max(20f, safeArea.Position.X + 16f);
        float padBottom = Mathf.Max(20f, (winSize.Y - (safeArea.Position.Y + safeArea.Size.Y)) + 18f);

        // 道路種別・高度セレクタ（左中段、最小44dp）
        var kindBox = new VBoxContainer
        {
            AnchorTop = 0.5f,
            OffsetLeft = padLeft,
            OffsetRight = padLeft + 152,
            OffsetTop = -110,
            OffsetBottom = 110
        };
        kindBox.AddThemeConstantOverride("separation", 4);
        AddChild(kindBox);

        AddKindBtn(kindBox, "2-Lane St", RoadKind.Street2Lane);
        AddKindBtn(kindBox, "4-Lane Ave", RoadKind.Avenue4Lane);
        AddKindBtn(kindBox, "Highway", RoadKind.Highway4Lane);
        AddKindBtn(kindBox, "Bike/Bus", RoadKind.BusTramCorridor);
        AddKindBtn(kindBox, "Elev +6m", RoadKind.Street2Lane, RoadElevationMode.Elevated);

        // 2段階確定バー（ドラッグ仮配置後に表示・最小タップ領域44dp以上）
        _confirmBar = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = -260,
            OffsetRight = 260,
            OffsetTop = -padBottom - 116,
            OffsetBottom = -padBottom - 56,
            Visible = false
        };
        AddChild(_confirmBar);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 8);
        _confirmBar.AddChild(hbox);

        _infoLabel = new Label { Text = "Adjust Curve/Elev" };
        _infoLabel.AddThemeFontSizeOverride("font_size", 14);
        hbox.AddChild(_infoLabel);

        var btnCurveL = new Button { Text = "Curve -", CustomMinimumSize = new Vector2(74, 44) };
        btnCurveL.Pressed += () => { _curveOffset -= 4.0f; RefreshPreview(); };
        hbox.AddChild(btnCurveL);

        var btnCurveR = new Button { Text = "Curve +", CustomMinimumSize = new Vector2(74, 44) };
        btnCurveR.Pressed += () => { _curveOffset += 4.0f; RefreshPreview(); };
        hbox.AddChild(btnCurveR);

        var btnOk = new Button { Text = "Confirm", CustomMinimumSize = new Vector2(84, 44) };
        btnOk.Pressed += ConfirmPlacement;
        hbox.AddChild(btnOk);

        var btnCancel = new Button { Text = "Cancel", CustomMinimumSize = new Vector2(76, 44) };
        btnCancel.Pressed += CancelPlacement;
        hbox.AddChild(btnCancel);
    }

    private void AddKindBtn(VBoxContainer parent, string text, RoadKind kind, RoadElevationMode elev = RoadElevationMode.Ground)
    {
        var btn = new Button { Text = text, CustomMinimumSize = new Vector2(146, 44) };
        btn.Pressed += () =>
        {
            _selectedKind = kind;
            _selectedElevation = elev;
            _roadBuildActive = true;
            if (CameraController != null) CameraController.AllowSingleFingerPan = false;
            TouchCameraController.PulseHaptic(10);
        };
        parent.AddChild(btn);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_roadBuildActive || Camera == null || Terrain == null) return;
        if (_pendingConfirm) return;

        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (Terrain.TryRaycastTerrain(Camera, mb.Position, out Vector3 hit))
            {
                Vector3 snapped = RoadGraph.SnapPoint(hit, out _);
                if (_selectedElevation == RoadElevationMode.Elevated) snapped.Y += 6.5f;

                if (mb.Pressed)
                {
                    _hasStart = true;
                    _startPoint = snapped;
                    _endPoint = snapped;
                    _curveOffset = 0f;
                    _elevOffset = 0f;
                }
                else if (_hasStart)
                {
                    _endPoint = snapped;
                    EnterConfirmStage();
                }
            }
        }
        else if (@event is InputEventMouseMotion mm && _hasStart)
        {
            if (Terrain.TryRaycastTerrain(Camera, mm.Position, out Vector3 hit))
            {
                _endPoint = RoadGraph.SnapPoint(hit, out _);
                if (_selectedElevation == RoadElevationMode.Elevated) _endPoint.Y += 6.5f;
                RefreshPreview();
            }
        }
        else if (@event is InputEventScreenTouch st && st.Index == 0)
        {
            if (Terrain.TryRaycastTerrain(Camera, st.Position, out Vector3 hit))
            {
                Vector3 snapped = RoadGraph.SnapPoint(hit, out _);
                if (_selectedElevation == RoadElevationMode.Elevated) snapped.Y += 6.5f;

                if (st.Pressed)
                {
                    _hasStart = true;
                    _startPoint = snapped;
                    _endPoint = snapped;
                    _curveOffset = 0f;
                    _elevOffset = 0f;
                }
                else if (_hasStart)
                {
                    _endPoint = snapped;
                    EnterConfirmStage();
                }
            }
        }
        else if (@event is InputEventScreenDrag sd && sd.Index == 0 && _hasStart)
        {
            if (Terrain.TryRaycastTerrain(Camera, sd.Position, out Vector3 hit))
            {
                _endPoint = RoadGraph.SnapPoint(hit, out _);
                if (_selectedElevation == RoadElevationMode.Elevated) _endPoint.Y += 6.5f;
                RefreshPreview();
            }
        }
    }

    private Vector3 ComputeControlPoint()
    {
        Vector3 mid = (_startPoint + _endPoint) * 0.5f;
        Vector3 dir = (_endPoint - _startPoint);
        dir.Y = 0f;
        Vector3 perp = dir.LengthSquared() > 0.01f ? new Vector3(-dir.Z, 0f, dir.X).Normalized() : Vector3.Right;
        return mid + perp * _curveOffset + new Vector3(0f, _elevOffset, 0f);
    }

    private void RefreshPreview()
    {
        Vector3 ctrl = ComputeControlPoint();
        float len = _startPoint.DistanceTo(_endPoint);
        bool conflict = len < 2.0f;
        RoadGraph.MeshGen.ShowGhostPreview(_startPoint, ctrl, _endPoint, _selectedKind, _selectedElevation, conflict);
    }

    private void EnterConfirmStage()
    {
        _hasStart = false;
        if (_startPoint.DistanceTo(_endPoint) < 2.5f)
        {
            RoadGraph.MeshGen.HideGhostPreview();
            return;
        }
        _pendingConfirm = true;
        _confirmBar.Visible = true;
        RefreshPreview();
        TouchCameraController.PulseHaptic(12);
    }

    private void ConfirmPlacement()
    {
        Vector3 ctrl = ComputeControlPoint();
        RoadGraph.TryCreateSegmentCommand(_startPoint, ctrl, _endPoint, _selectedKind, _selectedElevation);
        CancelPlacement();
        TouchCameraController.PulseHaptic(18);
    }

    private void CancelPlacement()
    {
        _pendingConfirm = false;
        _hasStart = false;
        _confirmBar.Visible = false;
        RoadGraph.MeshGen.HideGhostPreview();
    }
}