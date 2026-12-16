using Godot;

namespace NeoSkylines.World;

public partial class TerrainChunk : MeshInstance3D
{
    public int ChunkX { get; private set; }
    public int ChunkZ { get; private set; }
    public float ChunkWorldSize { get; private set; }
    public int QuadsPerSide { get; private set; }

    private TerrainSystem _system = null!;
    private int _currentLod = -1;

    public void Initialize(TerrainSystem system, int cx, int cz, float chunkWorldSize, int quadsPerSide, ShaderMaterial mat)
    {
        _system = system;
        ChunkX = cx;
        ChunkZ = cz;
        ChunkWorldSize = chunkWorldSize;
        QuadsPerSide = quadsPerSide;
        MaterialOverride = mat;
        Name = $"TerrainChunk_{cx}_{cz}";
        Position = new Vector3(cx * chunkWorldSize, 0f, cz * chunkWorldSize);
        RebuildMesh(0);
    }

    public void UpdateLod(Vector3 cameraWorldPos)
    {
        Vector3 center = GlobalPosition + new Vector3(ChunkWorldSize * 0.5f, 0f, ChunkWorldSize * 0.5f);
        float dist = center.DistanceTo(cameraWorldPos);
        int targetLod = dist < 110f ? 0 : (dist < 220f ? 1 : 2);
        if (targetLod != _currentLod)
        {
            RebuildMesh(targetLod);
        }
    }

    public void RebuildMesh(int lod = 0)
    {
        _currentLod = lod;
        int step = lod == 0 ? 1 : (lod == 1 ? 2 : 4);
        int cells = Mathf.Max(2, QuadsPerSide / step);
        float cellSize = ChunkWorldSize / cells;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int z = 0; z < cells; z++)
        {
            for (int x = 0; x < cells; x++)
            {
                float lx0 = x * cellSize;
                float lx1 = (x + 1) * cellSize;
                float lz0 = z * cellSize;
                float lz1 = (z + 1) * cellSize;

                float wx0 = GlobalPosition.X + lx0;
                float wx1 = GlobalPosition.X + lx1;
                float wz0 = GlobalPosition.Z + lz0;
                float wz1 = GlobalPosition.Z + lz1;

                float h00 = _system.SampleHeight(wx0, wz0);
                float h10 = _system.SampleHeight(wx1, wz0);
                float h01 = _system.SampleHeight(wx0, wz1);
                float h11 = _system.SampleHeight(wx1, wz1);

                Vector3 n00 = _system.SampleNormal(wx0, wz0);
                Vector3 n10 = _system.SampleNormal(wx1, wz0);
                Vector3 n01 = _system.SampleNormal(wx0, wz1);
                Vector3 n11 = _system.SampleNormal(wx1, wz1);

                Color c00 = _system.SamplePaint(wx0, wz0);
                Color c10 = _system.SamplePaint(wx1, wz0);
                Color c01 = _system.SamplePaint(wx0, wz1);
                Color c11 = _system.SamplePaint(wx1, wz1);

                Vector3 p00 = new(lx0, h00, lz0);
                Vector3 p10 = new(lx1, h10, lz0);
                Vector3 p01 = new(lx0, h01, lz1);
                Vector3 p11 = new(lx1, h11, lz1);

                AddVert(st, p00, n00, c00);
                AddVert(st, p10, n10, c10);
                AddVert(st, p11, n11, c11);

                AddVert(st, p00, n00, c00);
                AddVert(st, p11, n11, c11);
                AddVert(st, p01, n01, c01);
            }
        }

        Mesh = st.Commit();
    }

    private static void AddVert(SurfaceTool st, Vector3 pos, Vector3 normal, Color color)
    {
        st.SetNormal(normal);
        st.SetColor(color);
        st.AddVertex(pos);
    }
}