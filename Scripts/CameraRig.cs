using Godot;
using System.Collections.Generic;

public partial class CameraRig : Node3D
{
    public bool PanEnabled { get; set; } = true;

    private Camera3D _camera;
    private float _zoom = 26.0f;
    private float _yaw = 0.0f;
    private bool _isRightDragging = false;

    private readonly Dictionary<int, Vector2> _touches = new();
    private float _prevPinchDist = 0.0f;

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>("Camera3D");
        UpdateCameraTransform();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Vector3 move = Vector3.Zero;

        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Z -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Z += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;

        if (move != Vector3.Zero)
        {
            move = move.Normalized().Rotated(Vector3.Up, _yaw);
            Position += move * (_zoom * 0.9f) * dt;
            ClampPosition();
        }

        if (Input.IsKeyPressed(Key.Q)) _yaw += 1.6f * dt;
        if (Input.IsKeyPressed(Key.E)) _yaw -= 1.6f * dt;

        UpdateCameraTransform();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right)
                _isRightDragging = mb.Pressed;
            else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
                _zoom = Mathf.Clamp(_zoom - 2.5f, 8.0f, 65.0f);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
                _zoom = Mathf.Clamp(_zoom + 2.5f, 8.0f, 65.0f);
        }
        else if (@event is InputEventMouseMotion mm && _isRightDragging)
        {
            PanByPixels(mm.Relative);
        }
        else if (@event is InputEventScreenTouch st)
        {
            if (st.Pressed) _touches[st.Index] = st.Position;
            else _touches.Remove(st.Index);
            _prevPinchDist = 0.0f;
        }
        else if (@event is InputEventScreenDrag sd)
        {
            _touches[sd.Index] = sd.Position;
            if (_touches.Count == 1 && PanEnabled)
            {
                PanByPixels(sd.Relative);
            }
            else if (_touches.Count >= 2)
            {
                var pts = new List<Vector2>(_touches.Values);
                float dist = pts[0].DistanceTo(pts[1]);
                if (_prevPinchDist > 1.0f)
                {
                    float diff = _prevPinchDist - dist;
                    _zoom = Mathf.Clamp(_zoom + diff * 0.06f, 8.0f, 65.0f);
                }
                _prevPinchDist = dist;
            }
        }
    }

    private void PanByPixels(Vector2 deltaPixels)
    {
        float speed = _zoom * 0.0018f;
        Vector3 right = Vector3.Right.Rotated(Vector3.Up, _yaw);
        Vector3 forward = Vector3.Back.Rotated(Vector3.Up, _yaw);
        Position -= right * deltaPixels.X * speed;
        Position -= forward * deltaPixels.Y * speed;
        ClampPosition();
    }

    private void ClampPosition()
    {
        float limit = GridManager.HalfMap;
        Position = new Vector3(
            Mathf.Clamp(Position.X, -limit, limit),
            0,
            Mathf.Clamp(Position.Z, -limit, limit)
        );
    }

    private void UpdateCameraTransform()
    {
        Rotation = new Vector3(0, _yaw, 0);
        _camera.Position = new Vector3(0, _zoom * 0.85f, _zoom * 0.75f);
        _camera.LookAt(GlobalPosition, Vector3.Up);
    }
}