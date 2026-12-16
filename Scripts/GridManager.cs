using Godot;
using System.Collections.Generic;

public enum CellType
{
    Empty,
    Road
}

public partial class GridManager : Node3D
{
    public const int GridSize = 40;
    public const float CellSize = 2.0f;
    public const float HalfMap = (GridSize * CellSize) * 0.5f;

    private CellType[,] _grid = new CellType[GridSize, GridSize];
    private MeshInstance3D _cursorMesh;
    private Node3D _roadsContainer;
    private Node3D _previewContainer;
    private StandardMaterial3D _roadMat;
    private StandardMaterial3D _previewMat;

    public override void _Ready()
    {
        _roadsContainer = new Node3D { Name = "RoadsContainer" };
        AddChild(_roadsContainer);

        _previewContainer = new Node3D { Name = "PreviewContainer" };
        AddChild(_previewContainer);

        _roadMat = new StandardMaterial3D { AlbedoColor = new Color(0.18f, 0.20f, 0.23f) };
        _previewMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.2f, 0.75f, 1.0f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };

        CreateCursor();
        CreateGridLines();
    }

    private void CreateCursor()
    {
        _cursorMesh = new MeshInstance3D();
        var plane = new PlaneMesh { Size = new Vector2(CellSize * 0.95f, CellSize * 0.95f) };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.9f, 0.2f, 0.45f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        _cursorMesh.Mesh = plane;
        _cursorMesh.MaterialOverride = mat;
        _cursorMesh.Position = new Vector3(0, 0.03f, 0);
        _cursorMesh.Visible = false;
        AddChild(_cursorMesh);
    }

    private void CreateGridLines()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Lines);
        for (int i = 0; i <= GridSize; i++)
        {
            float pos = -HalfMap + i * CellSize;
            st.AddVertex(new Vector3(pos, 0.01f, -HalfMap));
            st.AddVertex(new Vector3(pos, 0.01f, HalfMap));
            st.AddVertex(new Vector3(-HalfMap, 0.01f, pos));
            st.AddVertex(new Vector3(HalfMap, 0.01f, pos));
        }
        var lineMesh = new MeshInstance3D
        {
            Mesh = st.Commit(),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1, 1, 1, 0.14f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            }
        };
        AddChild(lineMesh);
    }

    public bool TryScreenToGrid(Camera3D camera, Vector2 screenPos, out Vector2I cell)
    {
        cell = Vector2I.Zero;
        Vector3 rayOrigin = camera.ProjectRayOrigin(screenPos);
        Vector3 rayDir = camera.ProjectRayNormal(screenPos);

        if (Mathf.Abs(rayDir.Y) < 0.0001f) return false;
        float t = -rayOrigin.Y / rayDir.Y;
        if (t < 0) return false;

        Vector3 hit = rayOrigin + rayDir * t;
        int gx = Mathf.FloorToInt((hit.X + HalfMap) / CellSize);
        int gz = Mathf.FloorToInt((hit.Z + HalfMap) / CellSize);

        if (gx < 0 || gx >= GridSize || gz < 0 || gz >= GridSize) return false;
        cell = new Vector2I(gx, gz);
        return true;
    }

    public Vector3 GridToWorld(Vector2I cell, float y = 0.02f)
    {
        float wx = -HalfMap + (cell.X + 0.5f) * CellSize;
        float wz = -HalfMap + (cell.Y + 0.5f) * CellSize;
        return new Vector3(wx, y, wz);
    }

    public void UpdateCursor(Vector2I? cell)
    {
        if (cell.HasValue)
        {
            _cursorMesh.Visible = true;
            _cursorMesh.Position = GridToWorld(cell.Value, 0.03f);
        }
        else
        {
            _cursorMesh.Visible = false;
        }
    }

    public List<Vector2I> GetManhattanPath(Vector2I start, Vector2I end)
    {
        var path = new List<Vector2I>();
        int stepX = end.X >= start.X ? 1 : -1;
        for (int x = start.X; x != end.X + stepX; x += stepX)
            path.Add(new Vector2I(x, start.Y));

        int stepY = end.Y >= start.Y ? 1 : -1;
        for (int y = start.Y + stepY; y != end.Y + stepY; y += stepY)
            path.Add(new Vector2I(end.X, y));

        return path;
    }

    public void ShowRoadPreview(List<Vector2I> cells)
    {
        ClearPreview();
        foreach (var c in cells)
        {
            if (_grid[c.X, c.Y] != CellType.Empty) continue;
            var mesh = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(CellSize * 0.92f, 0.08f, CellSize * 0.92f) },
                MaterialOverride = _previewMat,
                Position = GridToWorld(c, 0.05f)
            };
            _previewContainer.AddChild(mesh);
        }
    }

    public void ClearPreview()
    {
        foreach (Node child in _previewContainer.GetChildren())
            child.QueueFree();
    }

    public int BuildRoads(List<Vector2I> cells, int costPerTile, ref int budget)
    {
        int built = 0;
        foreach (var c in cells)
        {
            if (_grid[c.X, c.Y] != CellType.Empty) continue;
            if (budget < costPerTile) break;

            budget -= costPerTile;
            _grid[c.X, c.Y] = CellType.Road;
            built++;

            var roadNode = new MeshInstance3D
            {
                Name = $"Road_{c.X}_{c.Y}",
                Mesh = new BoxMesh { Size = new Vector3(CellSize * 0.96f, 0.06f, CellSize * 0.96f) },
                MaterialOverride = _roadMat,
                Position = GridToWorld(c, 0.03f)
            };
            _roadsContainer.AddChild(roadNode);
        }
        return built;
    }

    public bool Bulldoze(Vector2I c)
    {
        if (_grid[c.X, c.Y] == CellType.Empty) return false;
        _grid[c.X, c.Y] = CellType.Empty;
        var node = _roadsContainer.GetNodeOrNull($"Road_{c.X}_{c.Y}");
        node?.QueueFree();
        return true;
    }
}