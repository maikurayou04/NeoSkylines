using Godot;
using System;

namespace NeoSkylines.Network;

public enum InterchangeTemplate
{
    DiamondOverpass,
    CrossFlyover
}

public sealed class InterchangeBuilder
{
    public static int PlaceTemplate(RoadGraph graph, Vector3 center, InterchangeTemplate template, float yawRad = 0f)
    {
        float span = 28.0f;
        float elevH = 6.5f;
        int count = 0;

        Vector3 Rotate(Vector3 local)
        {
            float c = MathF.Cos(yawRad);
            float s = MathF.Sin(yawRad);
            return new Vector3(local.X * c - local.Z * s, local.Y, local.X * s + local.Z * c);
        }

        float GroundAt(Vector3 p) => graph.Terrain != null ? graph.Terrain.SampleHeight(p.X, p.Z) : 0f;

        // 地上本線（南北方向）
        Vector3 nStart = center + Rotate(new Vector3(0f, 0f, -span));
        Vector3 nEnd = center + Rotate(new Vector3(0f, 0f, span));
        nStart.Y = GroundAt(nStart);
        nEnd.Y = GroundAt(nEnd);
        Vector3 nMid = (nStart + nEnd) * 0.5f;

        if (graph.TryCreateSegmentCommand(nStart, nMid, nEnd, RoadKind.Highway4Lane, RoadElevationMode.Ground)) count++;

        // 高架交差線（東西方向）
        Vector3 eStart = center + Rotate(new Vector3(-span, 0f, 0f));
        Vector3 eEnd = center + Rotate(new Vector3(span, 0f, 0f));
        eStart.Y = GroundAt(eStart);
        eEnd.Y = GroundAt(eEnd);

        Vector3 eTopStart = new Vector3(eStart.X, GroundAt(eStart) + elevH, eStart.Z);
        Vector3 eTopEnd = new Vector3(eEnd.X, GroundAt(eEnd) + elevH, eEnd.Z);
        Vector3 eTopMid = (eTopStart + eTopEnd) * 0.5f;

        if (graph.TryCreateSegmentCommand(eTopStart, eTopMid, eTopEnd, RoadKind.Highway4Lane, RoadElevationMode.Elevated)) count++;

        if (template == InterchangeTemplate.DiamondOverpass)
        {
            // ランプ接続
            Vector3 rampA = center + Rotate(new Vector3(-12f, 0f, -14f));
            rampA.Y = GroundAt(rampA);
            Vector3 rampB = center + Rotate(new Vector3(-12f, elevH * 0.5f, 0f));
            if (graph.TryCreateSegmentCommand(rampA, (rampA + rampB) * 0.5f, rampB, RoadKind.OneWay2Lane, RoadElevationMode.Ground)) count++;
        }

        return count;
    }
}