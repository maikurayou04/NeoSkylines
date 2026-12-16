using Godot;
using System.Collections.Generic;

namespace NeoSkylines.Network;

public enum ParkingFacilityType
{
    StreetSlot,
    SurfaceLot,
    MultiStoryGarage,
    UndergroundGarage
}

public sealed class ParkingSpot
{
    public int Id { get; init; }
    public Vector3 WorldPos { get; init; }
    public ParkingFacilityType Type { get; init; }
    public int Fee { get; set; }
    public bool IsOccupied { get; set; }
}

public partial class ParkingSystem : Node3D
{
    private readonly List<ParkingSpot> _spots = new();
    private readonly MultiMeshInstance3D _lotMarkers = new();
    private int _nextId = 1;

    public override void _Ready()
    {
        _lotMarkers.Name = "ParkingLotMarkers";
        _lotMarkers.Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(4.5f, 0.25f, 6.0f) }
        };
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.48f, 0.85f) };
        _lotMarkers.MaterialOverride = mat;
        AddChild(_lotMarkers);
    }

    public int RegisterParkingFacility(Vector3 worldPos, ParkingFacilityType type, int capacity, int fee = 10)
    {
        for (int i = 0; i < capacity; i++)
        {
            float ox = (i % 4 - 1.5f) * 3.0f;
            float oz = (i / 4) * 5.5f;
            float yOffset = type == ParkingFacilityType.UndergroundGarage ? -2.0f : 0.15f;

            _spots.Add(new ParkingSpot
            {
                Id = _nextId++,
                WorldPos = worldPos + new Vector3(ox, yOffset, oz),
                Type = type,
                Fee = fee,
                IsOccupied = false
            });
        }
        RefreshMarkers();
        return capacity;
    }

    public bool TryReserveSpot(Vector3 nearPos, out ParkingSpot? spot)
    {
        spot = null;
        float bestDistSq = float.MaxValue;
        foreach (var s in _spots)
        {
            if (s.IsOccupied) continue;
            float dSq = s.WorldPos.DistanceSquaredTo(nearPos);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                spot = s;
            }
        }
        if (spot != null)
        {
            spot.IsOccupied = true;
            return true;
        }
        return false;
    }

    public void ReleaseSpot(int spotId)
    {
        foreach (var s in _spots)
        {
            if (s.Id == spotId)
            {
                s.IsOccupied = false;
                break;
            }
        }
    }

    private void RefreshMarkers()
    {
        int count = _spots.Count;
        _lotMarkers.Multimesh.InstanceCount = count;
        for (int i = 0; i < count; i++)
        {
            _lotMarkers.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, _spots[i].WorldPos));
        }
    }
}