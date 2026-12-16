using Godot;
using System;

namespace NeoSkylines.World;

public enum MapPreset
{
    RiverValley,
    Archipelago,
    HighlandBasin
}

public partial class TerrainSystem : Node3D
{
    public const int ChunkCountX = 6;
    public const int ChunkCountZ = 6;
    public const float ChunkWorldSize = 64.0f;
    public const int QuadsPerChunk = 32;
    public const float WorldWidth = ChunkCountX * ChunkWorldSize;
    public const float WorldDepth = ChunkCountZ * ChunkWorldSize;

    private const int SampleResX = ChunkCountX * QuadsPerChunk + 1;
    private const int SampleResZ = ChunkCountZ * QuadsPerChunk + 1;

    private float[,] _heights = new float[SampleResX, SampleResZ];
    private Color[,] _paint = new Color[SampleResX, SampleResZ];
    private readonly TerrainChunk[,] _chunks = new TerrainChunk[ChunkCountX, ChunkCountZ];

    private ShaderMaterial _terrainMat = null!;
    private MeshInstance3D _waterPlane = null!;
    private bool _dirty = false;
    private double _rebuildCooldown = 0.0;

    public float WaterLevel { get; private set; } = 0.0f;
    public MapPreset CurrentPreset { get; private set; } = MapPreset.RiverValley;

    public override void _Ready()
    {
        var shader = GD.Load<Shader>("res://shaders/terrain_triplanar.gdshader");
        _terrainMat = new ShaderMaterial { Shader = shader };

        GeneratePreset(MapPreset.RiverValley);
        CreateWaterSurface();
        BuildChunks();

        var tf = GetParent()?.GetNodeOrNull<TerraformTool>("TerraformTool");
        tf?.Initialize(this);
    }

    public override void _Process(double delta)
    {
        if (_dirty)
        {
            _rebuildCooldown -= delta;
            if (_rebuildCooldown <= 0.0)
            {
                _dirty = false;
                FlushDirtyChunks();
            }
        }

        var cam = GetViewport().GetCamera3D();
        if (cam != null)
        {
            Vector3 camPos = cam.GlobalPosition;
            for (int z = 0; z < ChunkCountZ; z++)
            {
                for (int x = 0; x < ChunkCountX; x++)
                {
                    _chunks[x, z]?.UpdateLod(camPos);
                }
            }
        }
    }

    private void CreateWaterSurface()
    {
        var waterShader = GD.Load<Shader>("res://shaders/water_physical.gdshader");
        var waterMat = new ShaderMaterial { Shader = waterShader };

        var plane = new PlaneMesh
        {
            Size = new Vector2(WorldWidth * 1.4f, WorldDepth * 1.4f),
            SubdivideWidth = 128,
            SubdivideDepth = 128
        };

        _waterPlane = new MeshInstance3D
        {
            Name = "WaterSurface",
            Mesh = plane,
            MaterialOverride = waterMat,
            Position = new Vector3(WorldWidth * 0.5f, WaterLevel, WorldDepth * 0.5f)
        };
        AddChild(_waterPlane);
    }

    private void BuildChunks()
    {
        for (int z = 0; z < ChunkCountZ; z++)
        {
            for (int x = 0; x < ChunkCountX; x++)
            {
                var chunk = new TerrainChunk();
                AddChild(chunk);
                chunk.Initialize(this, x, z, ChunkWorldSize, QuadsPerChunk, _terrainMat);
                _chunks[x, z] = chunk;
            }
        }
    }

    public void GeneratePreset(MapPreset preset)
    {
        CurrentPreset = preset;
        var noise = new FastNoiseLite
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
            Frequency = 0.008f,
            FractalOctaves = 4
        };
        noise.Seed = preset switch
        {
            MapPreset.RiverValley => 1042,
            MapPreset.Archipelago => 2088,
            MapPreset.HighlandBasin => 3099,
            _ => 1042
        };

        for (int iz = 0; iz < SampleResZ; iz++)
        {
            float wz = (iz / (float)(SampleResZ - 1)) * WorldDepth;
            float nz = (wz / WorldDepth) * 2f - 1f;

            for (int ix = 0; ix < SampleResX; ix++)
            {
                float wx = (ix / (float)(SampleResX - 1)) * WorldWidth;
                float nx = (wx / WorldWidth) * 2f - 1f;

                float baseN = noise.GetNoise2D(wx, wz);
                float h = 0f;

                if (preset == MapPreset.RiverValley)
                {
                    float riverCenter = MathF.Sin(wz * 0.015f) * 42f;
                    float distRiver = MathF.Abs((wx - WorldWidth * 0.5f) - riverCenter);
                    float riverCarve = 1f - Mathf.Clamp(distRiver / 34f, 0f, 1f);
                    h = baseN * 14f + 4.5f - riverCarve * 9.5f;
                }
                else if (preset == MapPreset.Archipelago)
                {
                    float radial = MathF.Sqrt(nx * nx + nz * nz);
                    h = baseN * 12f + (1.15f - radial) * 9.0f;
                }
                else
                {
                    float rim = Mathf.Clamp((MathF.Max(MathF.Abs(nx), MathF.Abs(nz)) - 0.55f) * 2.2f, 0f, 1f);
                    h = baseN * 16f + 3.0f + rim * 18.0f;
                }

                _heights[ix, iz] = h;
                _paint[ix, iz] = Colors.Black;
            }
        }

        if (_chunks[0, 0] != null)
        {
            for (int z = 0; z < ChunkCountZ; z++)
                for (int x = 0; x < ChunkCountX; x++)
                    _chunks[x, z].RebuildMesh(0);
        }
    }

    public float SampleHeight(float worldX, float worldZ)
    {
        float u = Mathf.Clamp(worldX / WorldWidth, 0f, 0.9999f) * (SampleResX - 1);
        float v = Mathf.Clamp(worldZ / WorldDepth, 0f, 0.9999f) * (SampleResZ - 1);

        int x0 = (int)MathF.Floor(u);
        int z0 = (int)MathF.Floor(v);
        int x1 = Math.Min(x0 + 1, SampleResX - 1);
        int z1 = Math.Min(z0 + 1, SampleResZ - 1);

        float fx = u - x0;
        float fz = v - z0;

        float h00 = _heights[x0, z0];
        float h10 = _heights[x1, z0];
        float h01 = _heights[x0, z1];
        float h11 = _heights[x1, z1];

        float h0 = Mathf.Lerp(h00, h10, fx);
        float h1 = Mathf.Lerp(h01, h11, fx);
        return Mathf.Lerp(h0, h1, fz);
    }

    public Vector3 SampleNormal(float worldX, float worldZ)
    {
        const float eps = 1.5f;
        float hL = SampleHeight(worldX - eps, worldZ);
        float hR = SampleHeight(worldX + eps, worldZ);
        float hD = SampleHeight(worldX, worldZ - eps);
        float hU = SampleHeight(worldX, worldZ + eps);
        return new Vector3(hL - hR, 2.0f * eps, hD - hU).Normalized();
    }

    public Color SamplePaint(float worldX, float worldZ)
    {
        int ix = Mathf.Clamp((int)MathF.Round((worldX / WorldWidth) * (SampleResX - 1)), 0, SampleResX - 1);
        int iz = Mathf.Clamp((int)MathF.Round((worldZ / WorldDepth) * (SampleResZ - 1)), 0, SampleResZ - 1);
        return _paint[ix, iz];
    }

    public bool TryRaycastTerrain(Camera3D camera, Vector2 screenPos, out Vector3 hitPoint)
    {
        hitPoint = Vector3.Zero;
        if (camera == null) return false;

        Vector3 origin = camera.ProjectRayOrigin(screenPos);
        Vector3 dir = camera.ProjectRayNormal(screenPos).Normalized();

        float step = 1.5f;
        float maxDist = 450f;

        for (float d = 0.5f; d < maxDist; d += step)
        {
            Vector3 cur = origin + dir * d;
            if (cur.X < 0f || cur.X > WorldWidth || cur.Z < 0f || cur.Z > WorldDepth)
            {
                continue;
            }

            float th = SampleHeight(cur.X, cur.Z);
            if (cur.Y <= th)
            {
                float lo = d - step;
                float hi = d;
                for (int i = 0; i < 6; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    Vector3 mp = origin + dir * mid;
                    if (mp.Y <= SampleHeight(mp.X, mp.Z)) hi = mid;
                    else lo = mid;
                }
                hitPoint = origin + dir * hi;
                hitPoint.Y = SampleHeight(hitPoint.X, hitPoint.Z);
                return true;
            }
        }
        return false;
    }

    public float[,] CaptureHeightSnapshot() => (float[,])_heights.Clone();
    public Color[,] CapturePaintSnapshot() => (Color[,])_paint.Clone();

    public void RestoreSnapshot(float[,] heights, Color[,] paint)
    {
        _heights = (float[,])heights.Clone();
        _paint = (Color[,])paint.Clone();
        FlushDirtyChunks();
    }

    public void ApplyHeightBrush(Vector3 worldCenter, float radius, float deltaAmount, bool flatten, float targetHeight)
    {
        float rSq = radius * radius;
        for (int iz = 0; iz < SampleResZ; iz++)
        {
            float wz = (iz / (float)(SampleResZ - 1)) * WorldDepth;
            float dz = wz - worldCenter.Z;
            if (MathF.Abs(dz) > radius) continue;

            for (int ix = 0; ix < SampleResX; ix++)
            {
                float wx = (ix / (float)(SampleResX - 1)) * WorldWidth;
                float dx = wx - worldCenter.X;
                float distSq = dx * dx + dz * dz;
                if (distSq > rSq) continue;

                float falloff = 1.0f - (MathF.Sqrt(distSq) / radius);
                falloff = falloff * falloff * (3f - 2f * falloff);

                if (flatten)
                {
                    _heights[ix, iz] = Mathf.Lerp(_heights[ix, iz], targetHeight, falloff * 0.25f);
                }
                else
                {
                    _heights[ix, iz] = Mathf.Clamp(_heights[ix, iz] + deltaAmount * falloff, -15f, 45f);
                }
            }
        }
        MarkDirty();
    }

    public void ApplyPaintBrush(Vector3 worldCenter, float radius, Color paintChannel, float strength)
    {
        float rSq = radius * radius;
        for (int iz = 0; iz < SampleResZ; iz++)
        {
            float wz = (iz / (float)(SampleResZ - 1)) * WorldDepth;
            float dz = wz - worldCenter.Z;
            if (MathF.Abs(dz) > radius) continue;

            for (int ix = 0; ix < SampleResX; ix++)
            {
                float wx = (ix / (float)(SampleResX - 1)) * WorldWidth;
                float dx = wx - worldCenter.X;
                float distSq = dx * dx + dz * dz;
                if (distSq > rSq) continue;

                float falloff = 1.0f - (MathF.Sqrt(distSq) / radius);
                Color cur = _paint[ix, iz];
                _paint[ix, iz] = cur.Lerp(paintChannel, Mathf.Clamp(falloff * strength, 0f, 1f));
            }
        }
        MarkDirty();
    }

    private void MarkDirty()
    {
        _dirty = true;
        if (_rebuildCooldown <= 0.0)
        {
            _rebuildCooldown = 0.04;
        }
    }

    private void FlushDirtyChunks()
    {
        for (int z = 0; z < ChunkCountZ; z++)
        {
            for (int x = 0; x < ChunkCountX; x++)
            {
                _chunks[x, z]?.RebuildMesh(0);
            }
        }
    }
}