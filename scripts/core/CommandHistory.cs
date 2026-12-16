using Godot;
using System;
using System.Collections.Generic;

namespace NeoSkylines.Core;

public interface ICityCommand
{
    string Description { get; }
    void Execute();
    void Undo();
}

public partial class CommandHistory : Node
{
    public static CommandHistory Instance { get; private set; } = null!;

    private const int MaxHistory = 50;
    private readonly LinkedList<ICityCommand> _undoStack = new();
    private readonly Stack<ICityCommand> _redoStack = new();

    public event Action? OnHistoryChanged;

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public void ExecuteCommand(ICityCommand command)
    {
        command.Execute();
        _undoStack.AddLast(command);
        if (_undoStack.Count > MaxHistory)
        {
            _undoStack.RemoveFirst();
        }
        _redoStack.Clear();
        OnHistoryChanged?.Invoke();
    }

    public void Undo()
    {
        if (_undoStack.Count == 0) return;
        var cmd = _undoStack.Last!.Value;
        _undoStack.RemoveLast();
        cmd.Undo();
        _redoStack.Push(cmd);
        OnHistoryChanged?.Invoke();
    }

    public void Redo()
    {
        if (_redoStack.Count == 0) return;
        var cmd = _redoStack.Pop();
        cmd.Execute();
        _undoStack.AddLast(cmd);
        OnHistoryChanged?.Invoke();
    }
}