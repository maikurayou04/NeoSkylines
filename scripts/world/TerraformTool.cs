using Godot;
using NeoSkylines.Core;

namespace NeoSkylines.World;

public enum TerraformMode
{
    None,
    Raise,
    Lower,
    Flatten,
    PaintDirt,
    PaintSand,
    ErasePaint
}

public partial class TerraformTool : Node3D
{
    public TerraformMode Mode { get; set; } = TerraformMode.Raise;
    public float BrushRadius { get; set; } = 16.0f;
    public float BrushStrength { get; set; } = 1.0f;

    private TerrainSystem _terrain = null!;
    private MeshInstance3D _brushRing = null!;
    private bool _isStroking = false;
    private float _flattenTargetY = 2.0f;
    private float[,]? _strokeHeightsBefore;
    private Color[,]? _strokePaintBefore;

    public void Initialize(TerrainSystem terrain)
    {
        _terrain = terrain;

        var ringMesh = new TorusMesh
        {
            InnerRadius = 0.94f,
            OuterRadius = 1.0f,
            Rings = 8,
            RingSegments = 36
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.85f, 1.0f, 0.85f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };

        _brushRing = new MeshInstance3D
        {
            Name = "TerraformBrushRing",
            Mesh = ringMesh,
            MaterialOverride = mat,
            Visible = false
        };
        AddChild(_brushRing);
    }

    public void UpdateCursor(Camera3D camera, Vector2 screenPos)
    {
        if (Mode == TerraformMode.None || _terrain == null)
        {
            _brushRing.Visible = false;
            return;
        }

        if (_terrain.TryRaycastTerrain(camera, screenPos, out Vector3 hit))
        {
            _brushRing.Visible = true;
            _brushRing.Position = hit + new Vector3(0f, 0.25f, 0f);
            _brushRing.Scale = new Vector3(BrushRadius, 1.0f, BrushRadius);
        }
        else
        {
            _brushRing.Visible = false;
        }
    }

    public void BeginStroke(Camera3D camera, Vector2 screenPos)
    {
        if (Mode == TerraformMode.None || _terrain == null) return;
        if (!_terrain.TryRaycastTerrain(camera, screenPos, out Vector3 hit)) return;

        _isStroking = true;
        _flattenTargetY = hit.Y;
        _strokeHeightsBefore = _terrain.CaptureHeightSnapshot();
        _strokePaintBefore = _terrain.CapturePaintSnapshot();
        ApplyAt(hit, 0.016f);
    }

    public void ContinueStroke(Camera3D camera, Vector2 screenPos, double delta)
    {
        if (!_isStroking || Mode == TerraformMode.None || _terrain == null) return;
        if (!_terrain.TryRaycastTerrain(camera, screenPos, out Vector3 hit)) return;

        _brushRing.Visible = true;
        _brushRing.Position = hit + new Vector3(0f, 0.25f, 0f);
        _brushRing.Scale = new Vector3(BrushRadius, 1.0f, BrushRadius);
        ApplyAt(hit, (float)delta);
    }

    public void EndStroke()
    {
        if (!_isStroking) return;
        _isStroking = false;

        if (_strokeHeightsBefore != null && _strokePaintBefore != null && CommandHistory.Instance != null)
        {
            float[,] beforeH = _strokeHeightsBefore;
            Color[,] beforeP = _strokePaintBefore;
            float[,] afterH = _terrain.CaptureHeightSnapshot();
            Color[,] afterP = _terrain.CapturePaintSnapshot();

            CommandHistory.Instance.ExecuteCommand(new TerrainSnapshotCommand(_terrain, beforeH, beforeP, afterH, afterP));
        }

        _strokeHeightsBefore = null;
        _strokePaintBefore = null;
    }

    private void ApplyAt(Vector3 hit, float dt)
    {
        float deltaH = BrushStrength * 14.0f * dt;
        switch (Mode)
        {
            case TerraformMode.Raise:
                _terrain.ApplyHeightBrush(hit, BrushRadius, deltaH, false, 0f);
                break;
            case TerraformMode.Lower:
                _terrain.ApplyHeightBrush(hit, BrushRadius, -deltaH, false, 0f);
                break;
            case TerraformMode.Flatten:
                _terrain.ApplyHeightBrush(hit, BrushRadius, 0f, true, _flattenTargetY);
                break;
            case TerraformMode.PaintDirt:
                _terrain.ApplyPaintBrush(hit, BrushRadius, new Color(1f, 0f, 0f, 1f), BrushStrength * 0.22f);
                break;
            case TerraformMode.PaintSand:
                _terrain.ApplyPaintBrush(hit, BrushRadius, new Color(0f, 0f, 1f, 1f), BrushStrength * 0.22f);
                break;
            case TerraformMode.ErasePaint:
                _terrain.ApplyPaintBrush(hit, BrushRadius, Colors.Black, BrushStrength * 0.3f);
                break;
        }
    }

    private sealed class TerrainSnapshotCommand : ICityCommand
    {
        private readonly TerrainSystem _system;
        private readonly float[,] _beforeH;
        private readonly Color[,] _beforeP;
        private readonly float[,] _afterH;
        private readonly Color[,] _afterP;

        public string Description => "Terraform Edit";

        public TerrainSnapshotCommand(TerrainSystem system, float[,] beforeH, Color[,] beforeP, float[,] afterH, Color[,] afterP)
        {
            _system = system;
            _beforeH = beforeH;
            _beforeP = beforeP;
            _afterH = afterH;
            _afterP = afterP;
        }

        public void Execute() => _system.RestoreSnapshot(_afterH, _afterP);
        public void Undo() => _system.RestoreSnapshot(_beforeH, _beforeP);
    }
}