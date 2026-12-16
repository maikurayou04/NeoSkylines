using Godot;
using NeoSkylines.Core;
using NeoSkylines.World;
using System;
using System.Collections.Generic;

namespace NeoSkylines.Network;

public partial class RoadGraph : Node3D
{
    public TerrainSystem Terrain { get; private set; } = null!;
    public RoadMeshGen MeshGen { get; private set; } = null!;

    private readonly Dictionary<int, RoadNode> _nodes = new();
    private readonly Dictionary<int, RoadSegment> _segments = new();
    private int _nextNodeId = 1;
    private int _nextSegId = 1;

    public IReadOnlyDictionary<int, RoadNode> Nodes => _nodes;
    public IReadOnlyDictionary<int, RoadSegment> Segments => _segments;

    public event Action? OnNetworkChanged;

    public void Initialize(TerrainSystem terrain)
    {
        Terrain = terrain;
        MeshGen = new RoadMeshGen { Name = "RoadMeshGen" };
        AddChild(MeshGen);
        MeshGen.Initialize(this);
    }

    public Vector3 SnapPoint(Vector3 rawWorldPos, out RoadNode? snappedNode, float snapRadius = 5.5f)
    {
        snappedNode = null;
        float bestDistSq = snapRadius * snapRadius;
        Vector3 result = rawWorldPos;

        foreach (var node in _nodes.Values)
        {
            float dSq = node.Position.DistanceSquaredTo(rawWorldPos);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                snappedNode = node;
                result = node.Position;
            }
        }

        // 角度スナップ（45度単位）
        if (snappedNode == null && Terrain != null)
        {
            result.Y = Terrain.SampleHeight(result.X, result.Z);
        }
        return result;
    }

    public bool TryCreateSegmentCommand(
        Vector3 startPos,
        Vector3 controlPos,
        Vector3 endPos,
        RoadKind kind,
        RoadElevationMode elevation)
    {
        if (startPos.DistanceTo(endPos) < 2.0f) return false;

        var seg = new RoadSegment
        {
            Id = _nextSegId++,
            StartPos = startPos,
            ControlPos = controlPos,
            EndPos = endPos,
            Kind = kind,
            Elevation = elevation
        };
        ConfigureLanesForKind(seg);

        long cost = seg.GetConstructionCost();
        if (GameManager.Instance != null && !GameManager.Instance.TrySpendFunds(cost))
        {
            return false;
        }

        var cmd = new AddRoadSegmentCommand(this, seg, cost);
        if (CommandHistory.Instance != null)
        {
            CommandHistory.Instance.ExecuteCommand(cmd);
        }
        else
        {
            cmd.Execute();
        }
        return true;
    }

    public void UpgradeSegmentKind(int segmentId, RoadKind newKind)
    {
        if (!_segments.TryGetValue(segmentId, out var seg)) return;
        seg.Kind = newKind;
        ConfigureLanesForKind(seg);
        MeshGen.RebuildAll();
        OnNetworkChanged?.Invoke();
    }

    public void SetNodeRule(int nodeId, IntersectionRule rule)
    {
        if (!_nodes.TryGetValue(nodeId, out var node)) return;
        node.Rule = rule;
        MeshGen.RebuildAll();
        OnNetworkChanged?.Invoke();
    }

    internal int InternalAddSegment(RoadSegment seg)
    {
        RoadNode startNode = GetOrCreateNodeNear(seg.StartPos, out int sId);
        RoadNode endNode = GetOrCreateNodeNear(seg.EndPos, out int eId);

        var placed = new RoadSegment
        {
            Id = seg.Id > 0 ? seg.Id : _nextSegId++,
            StartNodeId = sId,
            EndNodeId = eId,
            StartPos = startNode.Position,
            ControlPos = seg.ControlPos,
            EndPos = endNode.Position,
            Kind = seg.Kind,
            Elevation = seg.Elevation,
            LanesForward = seg.LanesForward,
            LanesBackward = seg.LanesBackward,
            HasBikeLane = seg.HasBikeLane,
            HasBusLane = seg.HasBusLane,
            HasSoundWall = seg.HasSoundWall,
            HasStreetTrees = seg.HasStreetTrees,
            SpeedLimit = seg.SpeedLimit
        };

        _segments[placed.Id] = placed;
        startNode.ConnectedSegmentIds.Add(placed.Id);
        endNode.ConnectedSegmentIds.Add(placed.Id);

        MeshGen.RebuildAll();
        OnNetworkChanged?.Invoke();
        return placed.Id;
    }

    internal void InternalRemoveSegment(int segmentId)
    {
        if (!_segments.TryGetValue(segmentId, out var seg)) return;
        _segments.Remove(segmentId);

        if (_nodes.TryGetValue(seg.StartNodeId, out var n1)) n1.ConnectedSegmentIds.Remove(segmentId);
        if (_nodes.TryGetValue(seg.EndNodeId, out var n2)) n2.ConnectedSegmentIds.Remove(segmentId);

        MeshGen.RebuildAll();
        OnNetworkChanged?.Invoke();
    }

    private RoadNode GetOrCreateNodeNear(Vector3 pos, out int id)
    {
        foreach (var kv in _nodes)
        {
            if (kv.Value.Position.DistanceTo(pos) < 3.0f)
            {
                id = kv.Key;
                return kv.Value;
            }
        }
        id = _nextNodeId++;
        var created = new RoadNode { Id = id, Position = pos };
        _nodes[id] = created;
        return created;
    }

    private static void ConfigureLanesForKind(RoadSegment seg)
    {
        switch (seg.Kind)
        {
            case RoadKind.Avenue4Lane:
            case RoadKind.Highway4Lane:
                seg.LanesForward = 2;
                seg.LanesBackward = 2;
                seg.SpeedLimit = seg.Kind == RoadKind.Highway4Lane ? 28.0f : 18.0f;
                seg.HasStreetTrees = seg.Kind == RoadKind.Avenue4Lane;
                break;
            case RoadKind.Asymmetric3Lane:
                seg.LanesForward = 2;
                seg.LanesBackward = 1;
                seg.SpeedLimit = 15.0f;
                break;
            case RoadKind.OneWay2Lane:
                seg.LanesForward = 2;
                seg.LanesBackward = 0;
                seg.SpeedLimit = 16.0f;
                break;
            case RoadKind.BusTramCorridor:
                seg.LanesForward = 2;
                seg.LanesBackward = 2;
                seg.HasBusLane = true;
                seg.SpeedLimit = 16.0f;
                break;
            case RoadKind.BikePath:
                seg.LanesForward = 1;
                seg.LanesBackward = 1;
                seg.HasBikeLane = true;
                seg.SpeedLimit = 7.0f;
                break;
            default:
                seg.LanesForward = 1;
                seg.LanesBackward = 1;
                seg.SpeedLimit = 14.0f;
                break;
        }
    }

    private sealed class AddRoadSegmentCommand : ICityCommand
    {
        private readonly RoadGraph _graph;
        private readonly RoadSegment _template;
        private readonly long _cost;
        private int _createdId = -1;

        public string Description => "Build Road Segment";

        public AddRoadSegmentCommand(RoadGraph graph, RoadSegment template, long cost)
        {
            _graph = graph;
            _template = template;
            _cost = cost;
        }

        public void Execute()
        {
            _createdId = _graph.InternalAddSegment(_template);
        }

        public void Undo()
        {
            if (_createdId > 0)
            {
                _graph.InternalRemoveSegment(_createdId);
                GameManager.Instance?.AddFunds(_cost);
            }
        }
    }
}