using Godot;
using System;
using System.Text;

namespace NeoSkylines.Core;

public partial class RuntimeErrorOverlay : CanvasLayer
{
    private PanelContainer _panel = null!;
    private TextEdit _logBox = null!;
    private readonly StringBuilder _buffer = new();
    private bool _hasError = false;

    public override void _Ready()
    {
        Layer = 120;

        _panel = new PanelContainer
        {
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = 40,
            OffsetTop = 40,
            OffsetRight = -40,
            OffsetBottom = -40,
            Visible = false
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.18f, 0.04f, 0.05f, 0.94f),
            BorderColor = new Color(1.0f, 0.35f, 0.35f),
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            ContentMarginLeft = 16,
            ContentMarginRight = 16,
            ContentMarginTop = 16,
            ContentMarginBottom = 16
        };
        _panel.AddThemeStyleboxOverride("panel", style);
        AddChild(_panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        _panel.AddChild(vbox);

        var title = new Label
        {
            Text = "RUNTIME ERROR / EXCEPTION DETECTED"
        };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", new Color(1.0f, 0.5f, 0.5f));
        vbox.AddChild(title);

        _logBox = new TextEdit
        {
            Editable = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.Boundary
        };
        _logBox.AddThemeFontSizeOverride("font_size", 14);
        vbox.AddChild(_logBox);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(hbox);

        var copyBtn = new Button
        {
            Text = "Copy Error Log",
            CustomMinimumSize = new Vector2(180, 48)
        };
        copyBtn.Pressed += () => DisplayServer.ClipboardSet(_buffer.ToString());
        hbox.AddChild(copyBtn);

        var closeBtn = new Button
        {
            Text = "Dismiss",
            CustomMinimumSize = new Vector2(140, 48)
        };
        closeBtn.Pressed += () => _panel.Visible = false;
        hbox.AddChild(closeBtn);

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    public override void _ExitTree()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            CallDeferred(nameof(ReportError), $"{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    public void ReportError(string message)
    {
        _hasError = true;
        _buffer.AppendLine($"[{DateTime.Now:HH:mm:ss}] {message}");
        _buffer.AppendLine("----------------------------------------");
        _logBox.Text = _buffer.ToString();
        _panel.Visible = true;
    }
}