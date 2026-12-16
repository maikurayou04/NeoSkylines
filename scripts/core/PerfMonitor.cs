using Godot;

namespace NeoSkylines.Core;

public partial class PerfMonitor : CanvasLayer
{
    private Label _statsLabel = null!;
    private double _accumTime = 0.0;
    private int _frameCount = 0;

    public int QualityTier { get; private set; } = 2; // 2=High, 1=Medium, 0=Low

    public override void _Ready()
    {
        Layer = 90;

        var panel = new PanelContainer
        {
            OffsetLeft = 16,
            OffsetTop = 16
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.08f, 0.12f, 0.72f),
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
        panel.AddThemeStyleboxOverride("panel", style);
        AddChild(panel);

        _statsLabel = new Label
        {
            Text = "FPS: -- | 0.0 ms | RAM: -- MB | DC: --"
        };
        _statsLabel.AddThemeFontSizeOverride("font_size", 14);
        _statsLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.92f, 0.75f));
        panel.AddChild(_statsLabel);
    }

    public override void _Process(double delta)
    {
        _accumTime += delta;
        _frameCount++;

        if (_accumTime >= 0.5)
        {
            double fps = _frameCount / _accumTime;
            double frameMs = (_accumTime / _frameCount) * 1000.0;
            double ramMb = OS.GetStaticMemoryUsage() / (1024.0 * 1024.0);
            int drawCalls = (int)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);

            _statsLabel.Text = $"FPS: {fps:F0} | {frameMs:F1} ms | RAM: {ramMb:F0} MB | DC: {drawCalls} | Q:{QualityTier}";

            // 動的品質スケーリング（目標16.6ms / 60fps維持）
            if (fps < 28.0 && QualityTier > 0)
            {
                QualityTier--;
                GetViewport().Scaling3DScale = QualityTier == 1 ? 0.85f : 0.72f;
            }
            else if (fps > 56.0 && QualityTier < 2)
            {
                QualityTier++;
                GetViewport().Scaling3DScale = QualityTier == 2 ? 1.0f : 0.85f;
            }

            _accumTime = 0.0;
            _frameCount = 0;
        }
    }
}