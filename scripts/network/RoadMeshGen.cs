using Godot;
using System;
using System.Collections.Generic;

namespace NeoSkylines.Network;

public partial class RoadMeshGen : Node3D
{
    private RoadGraph _graph = null!;
    private MeshInstance3D _roadSurfaceMesh = null!;
    private MeshInstance3D _markingMesh = null!;
    private MeshInstance3D _supportMesh = null!;
    private MeshInstance3D _previewMesh = null!;

    private StandardMaterial3D _asphaltMat = null!;
    private StandardMaterial3D _markingMat = null!;
    private StandardMaterial3D _pillarMat = null!;
    private StandardMaterial3D _ghostValidMat = null!;
    private StandardMaterial3D _ghostConflictMat = null!;

    public void Initialize(RoadGraph graph)
    {
        _graph = graph;

        _asphaltMat = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.17f, 0.20f), Roughness = 0.85f };
        _markingMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 0.92f, 0.78f),
            Roughness = 0.6f
        };
        _pillarMat = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.56f, 0.58f), Roughness = 0.75f };
        _ghostValidMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.15f, 0.85f, 1.0f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        _ghostConflictMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.25f, 0.25f, 0.6f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };

        _roadSurfaceMesh = new MeshInstance3D { Name = "RoadSurface", MaterialOverride = _asphaltMat };
        _markingMesh = new MeshInstance3D { Name = "RoadMarkings", MaterialOverride = _markingMat };
        _supportMesh = new MeshInstance3D { Name = "RoadSupports", MaterialOverride = _pillarMat };
        _previewMesh = new MeshInstance3D { Name = "RoadPreviewGhost", Visible = false };

        AddChild(_roadSurfaceMesh);
        AddChild(_markingMesh);
        AddChild(_supportMesh);
        AddChild(_previewMesh);
    }

    public void ShowGhostPreview(Vector3 start, Vector3 ctrl, Vector3 end, RoadKind kind, RoadElevationMode elev, bool isConflict)
    {
        var tempSeg = new RoadSegment
        {
            StartPos = start,
            ControlPos = ctrl,
            EndPos = end,
            Kind = kind,
            Elevation = elev
        };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AppendSegmentRibbon(st, tempSeg, 0.15f);
        _previewMesh.Mesh = st.Commit();
        _previewMesh.MaterialOverride = isConflict ? _ghostConflictMat : _ghostValidMat;
        _previewMesh.Visible = true;
    }

    public void HideGhostPreview()
    {
        _previewMesh.Visible = false;
    }

    public void RebuildAll()
    {
        var roadSt = new SurfaceTool();
        roadSt.Begin(Mesh.PrimitiveType.Triangles);

        var markSt = new SurfaceTool();
        markSt.Begin(Mesh.PrimitiveType.Triangles);

        var supSt = new SurfaceTool();
        supSt.Begin(Mesh.PrimitiveType.Triangles);

        foreach (var seg in _graph.Segments.Values)
        {
            AppendSegmentRibbon(roadSt, seg, 0.08f);
            AppendCenterLine(markSt, seg, 0.14f);

            if (seg.Elevation == RoadElevationMode.Elevated)
            {
                AppendBridgePillars(supSt, seg);
            }
        }

        // 交差点ノード・ラウンドアバウト円盤
        foreach (var node in _graph.Nodes.Values)
        {
            if (node.ConnectedSegmentIds.Count >= 2)
            {
                float radius = node.Rule == IntersectionRule.Roundabout ? 8.5f : 5.2f;
                AppendNodeDisc(roadSt, node.Position + new Vector3(0f, 0.09f, 0f), radius);
            }
        }

        _roadSurfaceMesh.Mesh = roadSt.Commit();
        _markingMesh.Mesh = markSt.Commit();
        _supportMesh.Mesh = supSt.Commit();
    }

    private static void AppendSegmentRibbon(SurfaceTool st, RoadSegment seg, float yOffset)
    {
        const int steps = 14;
        float halfW = seg.GetWidth() * 0.5f;

        for (int i = 0; i < steps; i++)
        {
            float t0 = i / (float)steps;
            float t1 = (i + 1) / (float)steps;

            Vector3 p0 = seg.Evaluate(t0) + new Vector3(0f, yOffset, 0f);
            Vector3 p1 = seg.Evaluate(t1) + new Vector3(0f, yOffset, 0f);

            Vector3 tan0 = seg.EvaluateTangent(t0);
            Vector3 tan1 = seg.EvaluateTangent(t1);

            Vector3 right0 = new Vector3(-tan0.Z, 0f, tan0.X).Normalized() * halfW;
            Vector3 right1 = new Vector3(-tan1.Z, 0f, tan1.X).Normalized() * halfW;

            Vector3 a = p0 - right0;
            Vector3 b = p0 + right0;
            Vector3 c = p1 + right1;
            Vector3 d = p1 - right1;

            AddQuad(st, a, b, c, d, Vector3.Up);
        }
    }

    private static void AppendCenterLine(SurfaceTool st, RoadSegment seg, float yOffset)
    {
        const int steps = 14;
        float halfLineW = 0.14f;

        for (int i = 0; i < steps; i += 2)
        {
            float t0 = i / (float)steps;
            float t1 = MathF.Min(1.0f, (i + 1) / (float)steps);

            Vector3 p0 = seg.Evaluate(t0) + new Vector3(0f, yOffset, 0f);
            Vector3 p1 = seg.Evaluate(t1) + new Vector3(0f, yOffset, 0f);

            Vector3 tan0 = seg.EvaluateTangent(t0);
            Vector3 tan1 = seg.EvaluateTangent(t1);

            Vector3 r0 = new Vector3(-tan0.Z, 0f, tan0.X).Normalized() * halfLineW;
            Vector3 r1 = new Vector3(-tan1.Z, 0f, tan1.X).Normalized() * halfLineW;

            AddQuad(st, p0 - r0, p0 + r0, p1 + r1, p1 - r1, Vector3.Up);
        }
    }

    private void AppendBridgePillars(SurfaceTool st, RoadSegment seg)
    {
        float[] ts = { 0.25f, 0.75f };
        foreach (float t in ts)
        {
            Vector3 top = seg.Evaluate(t);
            float groundY = _graph.Terrain != null ? _graph.Terrain.SampleHeight(top.X, top.Z) - 1.0f : 0f;
            float h = MathF.Max(1.0f, top.Y - groundY);
            Vector3 center = new Vector3(top.X, groundY + h * 0.5f, top.Z);

            var box = new BoxMesh { Size = new Vector3(1.4f, h, 1.4f) };
            var arrays = box.GetMeshArrays();
            var verts = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
            var norms = (Vector3[])arrays[(int)Mesh.ArrayType.Normal];
            var indices = (int[])arrays[(int)Mesh.ArrayType.Index];

            for (int i = 0; i < indices.Length; i++)
            {
                int idx = indices[i];
                st.SetNormal(norms[idx]);
                st.AddVertex(center + verts[idx]);
            }
        }
    }

    private static void AppendNodeDisc(SurfaceTool st, Vector3 center, float radius)
    {
        const int segs = 16;
        for (int i = 0; i < segs; i++)
        {
            float a0 = (i / (float)segs) * MathF.Tau;
            float a1 = ((i + 1) / (float)segs) * MathF.Tau;
            Vector3 v0 = center + new Vector3(MathF.Cos(a0) * radius, 0f, MathF.Sin(a0) * radius);
            Vector3 v1 = center + new Vector3(MathF.Cos(a1) * radius, 0f, MathF.Sin(a1) * radius);

            st.SetNormal(Vector3.Up);
            st.AddVertex(center);
            st.SetNormal(Vector3.Up);
            st.AddVertex(v0);
            st.SetNormal(Vector3.Up);
            st.AddVertex(v1);
        }
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        st.SetNormal(normal); st.AddVertex(a);
        st.SetNormal(normal); st.AddVertex(b);
        st.SetNormal(normal); st.AddVertex(c);

        st.SetNormal(normal); st.AddVertex(a);
        st.SetNormal(normal); st.AddVertex(c);
        st.SetNormal(normal); st.AddVertex(d);
    }
}