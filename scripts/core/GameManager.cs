using Godot;
using System;

namespace NeoSkylines.Core;

public enum DifficultyMode
{
    Sandbox,
    Normal,
    Hard
}

public enum SimSpeed
{
    Paused = 0,
    Normal = 1,
    Fast = 2,
    Ultra = 3
}

public partial class GameManager : Node
{
    public static GameManager Instance { get; private set; } = null!;

    public DifficultyMode Difficulty { get; set; } = DifficultyMode.Normal;
    public SimSpeed CurrentSpeed { get; private set; } = SimSpeed.Normal;
    public long Funds { get; private set; } = 100_000;
    public double TotalGameHours { get; private set; } = 8.0; // 午前8:00開始

    public event Action<SimSpeed>? OnSpeedChanged;
    public event Action<long>? OnFundsChanged;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Process(double delta)
    {
        if (CurrentSpeed == SimSpeed.Paused) return;
        float mult = CurrentSpeed switch
        {
            SimSpeed.Normal => 1.0f,
            SimSpeed.Fast => 2.5f,
            SimSpeed.Ultra => 5.0f,
            _ => 1.0f
        };
        TotalGameHours += delta * 0.25 * mult;
    }

    public void SetSpeed(SimSpeed speed)
    {
        if (CurrentSpeed == speed) return;
        CurrentSpeed = speed;
        OnSpeedChanged?.Invoke(speed);
    }

    public bool TrySpendFunds(long amount)
    {
        if (Difficulty == DifficultyMode.Sandbox) return true;
        if (Funds < amount) return false;
        Funds -= amount;
        OnFundsChanged?.Invoke(Funds);
        return true;
    }

    public void AddFunds(long amount)
    {
        Funds += amount;
        OnFundsChanged?.Invoke(Funds);
    }
}