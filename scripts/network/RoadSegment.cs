using Godot;

namespace NeoSkylines.Network;

public enum RoadKind
{
    Street2Lane,
    Avenue4Lane,
    Asymmetric3Lane,
    OneWay2Lane,
    Highway4Lane,
    PedestrianMall,
    BusTramCorridor,
    BikePath
}

public enum RoadElevationMode
{
    Ground,
    Elevated,
    Tunnel,
    Quay
}

public sealed class RoadSegment
{
    public int Id { get; init; }
    public int StartNodeId { get; init; }
    public int EndNodeId { get; init; }
    public Vector3 StartPos { get; set; }
    public Vector3 ControlPos { get; set; }
    public Vector3 EndPos { get; set; }
    public RoadKind Kind { get; set; } = RoadKind.Street2Lane;
    public RoadElevationMode Elevation { get; set; } = RoadElevationMode.Ground;
    public int LanesForward { get; set; } = 1;
    public int LanesBackward { get; set; } = 1;
    public bool HasBikeLane { get; set; } = false;
    public bool HasBusLane { get; set; } = false;
    public bool HasSoundWall { get; set; } = false;
    public bool HasStreetTrees { get; set; } = false;
    public float SpeedLimit { get; set; } = 14.0f; // m/s

    // 将来フェーズ（Phase 4/5/7）連携用フィールド
    public float WearLevel { get; set; } = 0.0f;      // Phase 4: 路面劣化度 (0..1)
    public float SnowLevel { get; set; } = 0.0f;      // Phase 5: 積雪度 (0..1)
    public int BlockedLanesMask { get; set; } = 0;    // Phase 7: 事故・工事による車線封鎖ビット

    public Vector3 Evaluate(float t)
    {
        float inv = 1.0f - t;
        return inv * inv * StartPos + 2.0f * inv * t * ControlPos + t * t * EndPos;
    }

    public Vector3 EvaluateTangent(float t)
    {
        Vector3 d = 2.0f * (1.0f - t) * (ControlPos - StartPos) + 2.0f * t * (EndPos - ControlPos);
        return d.LengthSquared() > 0.0001f ? d.Normalized() : (EndPos - StartPos).Normalized();
    }

    public float GetWidth()
    {
        int totalLanes = System.Math.Max(1, LanesForward + LanesBackward);
        float laneW = Kind == RoadKind.Highway4Lane ? 3.8f : 3.2f;
        float sideW = Elevation == RoadElevationMode.Tunnel ? 0.6f : 2.0f;
        return totalLanes * laneW + sideW * 2.0f;
    }

    public long GetConstructionCost()
    {
        float len = StartPos.DistanceTo(EndPos);
        float kindMult = Kind switch
        {
            RoadKind.Highway4Lane => 2.4f,
            RoadKind.Avenue4Lane => 1.7f,
            RoadKind.BusTramCorridor => 1.9f,
            RoadKind.BikePath => 0.5f,
            _ => 1.0f
        };
        float elevMult = Elevation switch
        {
            RoadElevationMode.Elevated => 2.2f,
            RoadElevationMode.Tunnel => 3.0f,
            RoadElevationMode.Quay => 1.8f,
            _ => 1.0f
        };
        long rawCost = (long)(len * 18.0f * kindMult * elevMult);
        return System.Math.Max(150L, rawCost);
    }
}