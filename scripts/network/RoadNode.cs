using Godot;
using System.Collections.Generic;

namespace NeoSkylines.Network;

public enum IntersectionRule
{
    Signal,
    StopSign,
    Yield,
    Roundabout
}

public sealed class RoadNode
{
    public int Id { get; init; }
    public Vector3 Position { get; set; }
    public IntersectionRule Rule { get; set; } = IntersectionRule.Signal;
    public bool AllowRightTurn { get; set; } = true;
    public bool AllowLeftTurn { get; set; } = true;
    public bool HasCrosswalk { get; set; } = true;
    public List<int> ConnectedSegmentIds { get; } = new();
}