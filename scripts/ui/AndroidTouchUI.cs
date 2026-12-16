using Godot;
using NeoSkylines.Core;
using NeoSkylines.World;

namespace NeoSkylines.UI;

public partial class AndroidTouchUI : CanvasLayer
{
    [Export] public TouchCameraController CameraController { get; set; } = null!;
    [Export] public TerraformTool Terraform { get; set; } = null!;
    [Export] public TerrainSystem Terrain { get; set; } = null!;

    private Button _btnUndo = null!;
    private Button _btnRedo = null!;
    private Label _clockLabel = null!;

    public override void _Ready()
    {
        Layer = 50;
        BuildThumbZoneHud();
        SelectMode(TerraformMode.None);

        if (CommandHistory.Instance != null)
        {
            CommandHistory.Instance.OnHistoryChanged += RefreshUndoRedo;
        }
        RefreshUndoRedo();
    }

    public override void _ExitTree()
    {
        if (CommandHistory.Instance != null)
        {
            CommandHistory.Instance.OnHistoryChanged -= RefreshUndoRedo;
        }
    }

    public override void _Process(double delta)
    {
        if (GameManager.Instance != null && _clockLabel != null)
        {
            double hrs = GameManager.Instance.TotalGameHours % 24.0;
            int h = (int)hrs;
            int m = (int)((hrs - h) * 60.0);
            _clockLabel.Text = $"{h:00}:{m:00}  [{GameManager.Instance.CurrentSpeed}]";
        }
    }

    private void BuildThumbZoneHud()
    {
        // セーフエリア＆親指サムゾーン（下部左右＋上部中央）
        var safeArea = DisplayServer.GetDisplaySafeArea();
        var winSize = GetViewport().GetVisibleRect().Size;
        float padLeft = Mathf.Max(16f, safeArea.Position.X + 12f);
        float padRight = Mathf.Max(16f, (winSize.X - (safeArea.Position.X + safeArea.Size.X)) + 12f);
        float padBottom = Mathf.Max(16f, (winSize.Y - (safeArea.Position.Y + safeArea.Size.Y)) + 14f);

        // 上部中央：時計・速度・Undo/Redo
        var topBar = new HBoxContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -240,
            OffsetRight = 240,
            OffsetTop = 14,
            OffsetBottom = 56
        };
        topBar.AddThemeConstantOverride("separation", 8);
        AddChild(topBar);

        _clockLabel = new Label { Text = "08:00 [Normal]" };
        _clockLabel.AddThemeFontSizeOverride("font_size", 16);
        topBar.AddChild(_clockLabel);

        AddSpeedButton(topBar, "||", SimSpeed.Paused);
        AddSpeedButton(topBar, "1x", SimSpeed.Normal);
        AddSpeedButton(topBar, "2x", SimSpeed.Fast);
        AddSpeedButton(topBar, "3x", SimSpeed.Ultra);

        _btnUndo = new Button { Text = "Undo", CustomMinimumSize = new Vector2(68, 40) };
        _btnUndo.Pressed += () => { CommandHistory.Instance?.Undo(); TouchCameraController.PulseHaptic(8); };
        topBar.AddChild(_btnUndo);

        _btnRedo = new Button { Text = "Redo", CustomMinimumSize = new Vector2(68, 40) };
        _btnRedo.Pressed += () => { CommandHistory.Instance?.Redo(); TouchCameraController.PulseHaptic(8); };
        topBar.AddChild(_btnRedo);

        // 左下サムゾーン：マッププリセット切替
        var leftDock = new VBoxContainer
        {
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = padLeft,
            OffsetRight = padLeft + 150,
            OffsetTop = -padBottom - 165,
            OffsetBottom = -padBottom
        };
        leftDock.AddThemeConstantOverride("separation", 6);
        AddChild(leftDock);

        AddMapBtn(leftDock, "River Valley", MapPreset.RiverValley);
        AddMapBtn(leftDock, "Archipelago", MapPreset.Archipelago);
        AddMapBtn(leftDock, "Highland", MapPreset.HighlandBasin);

        // 右下サムゾーン：カメラ / テラフォームブラシ / ペイント
        var rightDock = new HBoxContainer
        {
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = -padRight - 590,
            OffsetRight = -padRight,
            OffsetTop = -padBottom - 56,
            OffsetBottom = -padBottom
        };
        rightDock.AddThemeConstantOverride("separation", 6);
        AddChild(rightDock);

        AddToolBtn(rightDock, "Move", TerraformMode.None);
        AddToolBtn(rightDock, "Raise", TerraformMode.Raise);
        AddToolBtn(rightDock, "Lower", TerraformMode.Lower);
        AddToolBtn(rightDock, "Flatten", TerraformMode.Flatten);
        AddToolBtn(rightDock, "Dirt", TerraformMode.PaintDirt);
        AddToolBtn(rightDock, "Sand", TerraformMode.PaintSand);
        AddToolBtn(rightDock, "Clear", TerraformMode.ErasePaint);
    }

    private void AddSpeedButton(HBoxContainer parent, string label, SimSpeed speed)
    {
        var btn = new Button { Text = label, CustomMinimumSize = new Vector2(44, 40) };
        btn.Pressed += () =>
        {
            GameManager.Instance?.SetSpeed(speed);
            TouchCameraController.PulseHaptic(8);
        };
        parent.AddChild(btn);
    }

    private void AddMapBtn(VBoxContainer parent, string label, MapPreset preset)
    {
        var btn = new Button { Text = label, CustomMinimumSize = new Vector2(146, 48) };
        btn.Pressed += () =>
        {
            Terrain?.GeneratePreset(preset);
            TouchCameraController.PulseHaptic(14);
        };
        parent.AddChild(btn);
    }

    private void AddToolBtn(HBoxContainer parent, string label, TerraformMode mode)
    {
        var btn = new Button { Text = label, CustomMinimumSize = new Vector2(78, 54) };
        btn.Pressed += () =>
        {
            SelectMode(mode);
            TouchCameraController.PulseHaptic(10);
        };
        parent.AddChild(btn);
    }

    private void SelectMode(TerraformMode mode)
    {
        if (Terraform != null) Terraform.Mode = mode;
        if (CameraController != null) CameraController.AllowSingleFingerPan = (mode == TerraformMode.None);
    }

    private void RefreshUndoRedo()
    {
        if (_btnUndo != null && CommandHistory.Instance != null)
            _btnUndo.Disabled = !CommandHistory.Instance.CanUndo;
        if (_btnRedo != null && CommandHistory.Instance != null)
            _btnRedo.Disabled = !CommandHistory.Instance.CanRedo;
    }
}