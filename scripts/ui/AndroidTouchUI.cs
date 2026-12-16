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
            _clockLabel.Text = $"{h:00}:{m:00} [{GameManager.Instance.CurrentSpeed}]";
        }
    }

    private void BuildThumbZoneHud()
    {
        var safeArea = DisplayServer.GetDisplaySafeArea();
        var winSize = GetViewport().GetVisibleRect().Size;
        float padLeft = Mathf.Max(20f, safeArea.Position.X + 16f);
        float padRight = Mathf.Max(20f, (winSize.X - (safeArea.Position.X + safeArea.Size.X)) + 16f);
        float padBottom = Mathf.Max(20f, (winSize.Y - (safeArea.Position.Y + safeArea.Size.Y)) + 18f);

        // 上部中央：時計・速度・Undo/Redo（最小高さ44dp）
        var topBar = new HBoxContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -275,
            OffsetRight = 275,
            OffsetTop = 12,
            OffsetBottom = 56
        };
        topBar.AddThemeConstantOverride("separation", 6);
        AddChild(topBar);

        _clockLabel = new Label { Text = "08:00 [Normal]" };
        _clockLabel.AddThemeFontSizeOverride("font_size", 15);
        topBar.AddChild(_clockLabel);

        AddSpeedButton(topBar, "||", SimSpeed.Paused);
        AddSpeedButton(topBar, "1x", SimSpeed.Normal);
        AddSpeedButton(topBar, "2x", SimSpeed.Fast);
        AddSpeedButton(topBar, "3x", SimSpeed.Ultra);

        _btnUndo = new Button { Text = "Undo", CustomMinimumSize = new Vector2(66, 44) };
        _btnUndo.Pressed += () => { CommandHistory.Instance?.Undo(); TouchCameraController.PulseHaptic(8); };
        topBar.AddChild(_btnUndo);

        _btnRedo = new Button { Text = "Redo", CustomMinimumSize = new Vector2(66, 44) };
        _btnRedo.Pressed += () => { CommandHistory.Instance?.Redo(); TouchCameraController.PulseHaptic(8); };
        topBar.AddChild(_btnRedo);

        // 左下サムゾーン：マッププリセット切替（高さ144pxに収め左上PerfMonitorと完全分離）
        var leftDock = new VBoxContainer
        {
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = padLeft,
            OffsetRight = padLeft + 148,
            OffsetTop = -padBottom - 144,
            OffsetBottom = -padBottom
        };
        leftDock.AddThemeConstantOverride("separation", 4);
        AddChild(leftDock);

        AddMapBtn(leftDock, "River Valley", MapPreset.RiverValley);
        AddMapBtn(leftDock, "Archipelago", MapPreset.Archipelago);
        AddMapBtn(leftDock, "Highland", MapPreset.HighlandBasin);

        // 右下サムゾーン：テラフォームツール（最小タップ44x44dp以上・エッジ保護）
        var rightDock = new HBoxContainer
        {
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = -padRight - 510,
            OffsetRight = -padRight,
            OffsetTop = -padBottom - 48,
            OffsetBottom = -padBottom
        };
        rightDock.AddThemeConstantOverride("separation", 4);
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
        var btn = new Button { Text = label, CustomMinimumSize = new Vector2(44, 44) };
        btn.Pressed += () =>
        {
            GameManager.Instance?.SetSpeed(speed);
            TouchCameraController.PulseHaptic(8);
        };
        parent.AddChild(btn);
    }

    private void AddMapBtn(VBoxContainer parent, string label, MapPreset preset)
    {
        var btn = new Button { Text = label, CustomMinimumSize = new Vector2(142, 44) };
        btn.Pressed += () =>
        {
            Terrain?.GeneratePreset(preset);
            TouchCameraController.PulseHaptic(14);
        };
        parent.AddChild(btn);
    }

    private void AddToolBtn(HBoxContainer parent, string label, TerraformMode mode)
    {
        var btn = new Button { Text = label, CustomMinimumSize = new Vector2(68, 46) };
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