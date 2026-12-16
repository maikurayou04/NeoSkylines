using Godot;
using System.Collections.Generic;

public enum CellType
{
    Empty,
    Road,
    ZoneRes,
    ZoneCom,
    ZoneInd,
    BuildingRes,
    BuildingCom,
    BuildingInd
}

public partial class GridManager : Node3D
{
    public const int GridSize = 40;
    public const float CellSize = 2.0f;
    public const float HalfMap = (GridSize * CellSize) * 0.5f;

    private CellType[,] _grid = new CellType[GridSize, GridSize];
    private readonly List<Vector2I> _pendingZones = new();
    private readonly RandomNumberGenerator _rng = new();

    private MeshInstance3D _cursorMesh;
    private Node3D _roadsContainer;
    private Node3D _zonesContainer;
    private Node3D _buildingsContainer;
    private Node3D _previewContainer;

    private StandardMaterial3D _roadMat;
    private StandardMaterial3D _previewMat;
    private StandardMaterial3D _zoneResMat;
    private StandardMaterial3D _zoneComMat;
    private StandardMaterial3D _zoneIndMat;

    public int Population { get; private set; } = 0;
    public int CommercialCount { get; private set; } = 0;
    public int IndustrialCount { get; private set; } = 0;

    public override void _Ready()
    {
        _rng.Randomize();

        _roadsContainer = new Node3D { Name = "RoadsContainer" };
        AddChild(_roadsContainer);

        _zonesContainer = new Node3D { Name = "ZonesContainer" };
        AddChild(_zonesContainer);

        _buildingsContainer = new Node3D { Name = "BuildingsContainer" };
        AddChild(_buildingsContainer);

        _previewContainer = new Node3D { Name = "PreviewContainer" };
        AddChild(_previewContainer);

        _roadMat = new StandardMaterial3D { AlbedoColor = new Color(0.18f, 0.20f, 0.23f) };
        _previewMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.2f, 0.75f, 1.0f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        _zoneResMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.2f, 0.85f, 0.35f, 0.5f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        _zoneComMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.2f, 0.55f, 0.95f, 0.5f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        _zoneIndMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 0.78f, 0.15f, 0.5f),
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

    public List<Vector2I> GetRectCells(Vector2I start, Vector2I end)
    {
        var cells = new List<Vector2I>();
        int minX = Mathf.Min(start.X, end.X);
        int maxX = Mathf.Max(start.X, end.X);
        int minY = Mathf.Min(start.Y, end.Y);
        int maxY = Mathf.Max(start.Y, end.Y);

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                cells.Add(new Vector2I(x, y));

        return cells;
    }

    public bool HasAdjacentRoad(Vector2I c)
    {
        Vector2I[] dirs = { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };
        foreach (var d in dirs)
        {
            int nx = c.X + d.X;
            int ny = c.Y + d.Y;
            if (nx >= 0 && nx < GridSize && ny >= 0 && ny < GridSize)
            {
                if (_grid[nx, ny] == CellType.Road) return true;
            }
        }
        return false;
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

    public void ShowZonePreview(List<Vector2I> cells, CellType zoneType)
    {
        ClearPreview();
        var mat = zoneType switch
        {
            CellType.ZoneRes => _zoneResMat,
            CellType.ZoneCom => _zoneComMat,
            _ => _zoneIndMat
        };

        foreach (var c in cells)
        {
            if (_grid[c.X, c.Y] != CellType.Empty || !HasAdjacentRoad(c)) continue;
            var mesh = new MeshInstance3D
            {
                Mesh = new PlaneMesh { Size = new Vector2(CellSize * 0.9f, CellSize * 0.9f) },
                MaterialOverride = mat,
                Position = GridToWorld(c, 0.04f)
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

    public int ApplyZones(List<Vector2I> cells, CellType zoneType, int costPerTile, ref int budget)
    {
        int zoned = 0;
        var mat = zoneType switch
        {
            CellType.ZoneRes => _zoneResMat,
            CellType.ZoneCom => _zoneComMat,
            _ => _zoneIndMat
        };

        foreach (var c in cells)
        {
            if (_grid[c.X, c.Y] != CellType.Empty || !HasAdjacentRoad(c)) continue;
            if (budget < costPerTile) break;

            budget -= costPerTile;
            _grid[c.X, c.Y] = zoneType;
            _pendingZones.Add(c);
            zoned++;

            var zoneNode = new MeshInstance3D
            {
                Name = $"Zone_{c.X}_{c.Y}",
                Mesh = new PlaneMesh { Size = new Vector2(CellSize * 0.88f, CellSize * 0.88f) },
                MaterialOverride = mat,
                Position = GridToWorld(c, 0.02f)
            };
            _zonesContainer.AddChild(zoneNode);
        }
        return zoned;
    }

    public bool SimulateGrowthStep()
    {
        if (_pendingZones.Count == 0) return false;

        // ランダムに最大2区画まで建物を成長させる
        int attempts = Mathf.Min(2, _pendingZones.Count);
        bool grewAny = false;

        for (int i = 0; i < attempts; i++)
        {
            if (_pendingZones.Count == 0) break;
            int idx = _rng.RandiRange(0, _pendingZones.Count - 1);
            Vector2I c = _pendingZones[idx];
            _pendingZones.RemoveAt(idx);

            CellType current = _grid[c.X, c.Y];
            if (current != CellType.ZoneRes && current != CellType.ZoneCom && current != CellType.ZoneInd)
                continue;

            if (!HasAdjacentRoad(c)) continue;

            SpawnBuilding(c, current);
            grewAny = true;
        }
        return grewAny;
    }

    private void SpawnBuilding(Vector2I c, CellType zoneType)
    {
        float height;
        Color color;

        if (zoneType == CellType.ZoneRes)
        {
            _grid[c.X, c.Y] = CellType.BuildingRes;
            height = _rng.RandfRange(1.2f, 2.4f);
            color = new Color(0.35f, 0.78f, 0.45f);
            Population += 12;
        }
        else if (zoneType == CellType.ZoneCom)
        {
            _grid[c.X, c.Y] = CellType.BuildingCom;
            height = _rng.RandfRange(2.2f, 4.5f);
            color = new Color(0.30f, 0.62f, 0.92f);
            CommercialCount++;
        }
        else
        {
            _grid[c.X, c.Y] = CellType.BuildingInd;
            height = _rng.RandfRange(1.6f, 2.8f);
            color = new Color(0.88f, 0.72f, 0.25f);
            IndustrialCount++;
        }

        var bldg = new MeshInstance3D
        {
            Name = $"Bldg_{c.X}_{c.Y}",
            Mesh = new BoxMesh { Size = new Vector3(CellSize * 0.76f, height, CellSize * 0.76f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
            Position = GridToWorld(c, height * 0.5f + 0.02f)
        };
        _buildingsContainer.AddChild(bldg);
    }

    public int CalculateCycleTax()
    {
        return (Population * 2) + (CommercialCount * 15) + (IndustrialCount * 20);
    }

    public bool Bulldoze(Vector2I c)
    {
        CellType t = _grid[c.X, c.Y];
        if (t == CellType.Empty) return false;

        if (t == CellType.BuildingRes) Population = Mathf.Max(0, Population - 12);
        else if (t == CellType.BuildingCom) CommercialCount = Mathf.Max(0, CommercialCount - 1);
        else if (t == CellType.BuildingInd) IndustrialCount = Mathf.Max(0, IndustrialCount - 1);

        _grid[c.X, c.Y] = CellType.Empty;
        _pendingZones.Remove(c);

        _roadsContainer.GetNodeOrNull($"Road_{c.X}_{c.Y}")?.QueueFree();
        _zonesContainer.GetNodeOrNull($"Zone_{c.X}_{c.Y}")?.QueueFree();
        _buildingsContainer.GetNodeOrNull($"Bldg_{c.X}_{c.Y}")?.QueueFree();
        return true;
    }
}