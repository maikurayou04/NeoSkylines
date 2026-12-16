using Godot;
using NeoSkylines.World;
using System;
using System.Collections.Generic;

namespace NeoSkylines.UI;

public partial class TouchCameraController : Node3D
{
    [Export] public Camera3D Camera { get; set; } = null!;
    [Export] public TerraformTool? Terraform { get; set; }
    [Export] public TerrainSystem? Terrain { get; set; }

    public bool AllowSingleFingerPan { get; set; } = true;

    private float _distance = 115.0f;
    private float _yaw = 0.65f;
    private float _pitch = 0.72f;
    private bool _rightMouseDrag = false;
    private bool _leftMouseDrag = false;

    private readonly Dictionary<int, Vector2> _activeTouches = new();
    private float _prevPinchDist = 0f;
    private float _prevPinchAngle = 0f;

    public override void _Ready()
    {
        Position = new Vector3(TerrainSystem.WorldWidth * 0.5f, 2f, TerrainSystem.WorldDepth * 0.5f);
        UpdateTransform();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Vector2 move2d = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move2d.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move2d.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move2d.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move2d.X += 1f;

        if (move2d != Vector2.Zero)
        {
            PanScreenDelta(move2d.Normalized() * 540f * dt);
        }

        if (Input.IsKeyPressed(Key.Q)) _yaw += 1.2f * dt;
        if (Input.IsKeyPressed(Key.E)) _yaw -= 1.2f * dt;

        UpdateTransform();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Camera == null) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right)
            {
                _rightMouseDrag = mb.Pressed;
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                if (AllowSingleFingerPan)
                {
                    _leftMouseDrag = mb.Pressed;
                }
                else
                {
                    if (mb.Pressed)
                    {
                        Terraform?.BeginStroke(Camera, mb.Position);
                        PulseHaptic(12);
                    }
                    else
                    {
                        Terraform?.EndStroke();
                    }
                }
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                _distance = Mathf.Clamp(_distance - 9.0f, 20.0f, 260.0f);
                UpdateTransform();
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                _distance = Mathf.Clamp(_distance + 9.0f, 20.0f, 260.0f);
                UpdateTransform();
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_rightMouseDrag || (_leftMouseDrag && AllowSingleFingerPan))
            {
                PanScreenDelta(-mm.Relative);
            }
            else if (!AllowSingleFingerPan)
            {
                Terraform?.UpdateCursor(Camera, mm.Position);
                Terraform?.ContinueStroke(Camera, mm.Position, GetProcessDeltaTime());
            }
        }
        else if (@event is InputEventScreenTouch st)
        {
            if (st.Pressed)
            {
                _activeTouches[st.Index] = st.Position;
                _prevPinchDist = 0f;
                if (!AllowSingleFingerPan && _activeTouches.Count == 1)
                {
                    Terraform?.BeginStroke(Camera, st.Position);
                    PulseHaptic(12);
                }
            }
            else
            {
                _activeTouches.Remove(st.Index);
                _prevPinchDist = 0f;
                if (!AllowSingleFingerPan && _activeTouches.Count == 0)
                {
                    Terraform?.EndStroke();
                }
            }
        }
        else if (@event is InputEventScreenDrag sd)
        {
            _activeTouches[sd.Index] = sd.Position;
            if (_activeTouches.Count == 1)
            {
                if (AllowSingleFingerPan)
                {
                    PanScreenDelta(-sd.Relative);
                }
                else
                {
                    Terraform?.ContinueStroke(Camera, sd.Position, GetProcessDeltaTime());
                }
            }
            else if (_activeTouches.Count >= 2)
            {
                Terraform?.EndStroke();
                var pts = new List<Vector2>(_activeTouches.Values);
                float dist = pts[0].DistanceTo(pts[1]);
                float angle = (pts[1] - pts[0]).Angle();

                if (_prevPinchDist > 1.0f)
                {
                    float zoomDelta = (_prevPinchDist - dist) * 0.14f;
                    _distance = Mathf.Clamp(_distance + zoomDelta, 20.0f, 260.0f);

                    float angleDelta = Mathf.Wrap(angle - _prevPinchAngle, -MathF.PI, MathF.PI);
                    _yaw -= angleDelta * 0.85f;
                }

                _prevPinchDist = dist;
                _prevPinchAngle = angle;
                UpdateTransform();
            }
        }
    }

    private void PanScreenDelta(Vector2 deltaPixels)
    {
        float scale = _distance * 0.0022f;
        Vector3 right = new Vector3(MathF.Cos(_yaw), 0f, -MathF.Sin(_yaw));
        Vector3 forward = new Vector3(MathF.Sin(_yaw), 0f, MathF.Cos(_yaw));

        Vector3 nextPos = Position + right * (deltaPixels.X * scale) + forward * (deltaPixels.Y * scale);
        nextPos.X = Mathf.Clamp(nextPos.X, 0f, TerrainSystem.WorldWidth);
        nextPos.Z = Mathf.Clamp(nextPos.Z, 0f, TerrainSystem.WorldDepth);
        Position = nextPos;
        UpdateTransform();
    }

    private void UpdateTransform()
    {
        float groundY = Terrain?.SampleHeight(Position.X, Position.Z) ?? 0f;
        Position = new Vector3(Position.X, Mathf.Max(0f, groundY), Position.Z);

        float horizDist = MathF.Cos(_pitch) * _distance;
        float vertDist = MathF.Sin(_pitch) * _distance;

        Vector3 camOffset = new Vector3(
            MathF.Sin(_yaw) * horizDist,
            vertDist,
            MathF.Cos(_yaw) * horizDist
        );

        Camera.GlobalPosition = Position + camOffset;
        Camera.LookAt(Position + new Vector3(0f, 1.5f, 0f), Vector3.Up);
    }

    public static void PulseHaptic(int durationMs = 10)
    {
        if (OS.HasFeature("mobile") || OS.GetName() == "Android")
        {
            Input.VibrateHandheld(durationMs);
        }
    }
}