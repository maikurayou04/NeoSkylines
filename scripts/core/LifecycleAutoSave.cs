using Godot;
using System;

namespace NeoSkylines.Core;

public partial class LifecycleAutoSave : Node
{
    public static LifecycleAutoSave Instance { get; private set; } = null!;

    public event Action? OnAutoSaveRequested;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut ||
            what == NotificationApplicationPaused ||
            what == NotificationWMCloseRequest)
        {
            TriggerAutoSave();
        }
    }

    public void TriggerAutoSave()
    {
        GD.Print("[LifecycleAutoSave] Background/Exit detected - requesting auto-save.");
        OnAutoSaveRequested?.Invoke();
    }
}