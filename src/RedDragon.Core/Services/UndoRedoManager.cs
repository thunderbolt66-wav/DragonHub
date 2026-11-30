using System;
using System.Collections.Generic;
using RedDragon.Core.Models;

namespace RedDragon.Core.Services
{
    public sealed class UndoRedoManager
    {
        private readonly Stack<Dictionary<string, RgbColor>> _undoStack = new();
        private readonly Stack<Dictionary<string, RgbColor>> _redoStack = new();
        private const int MaxDepth = 64;

        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;

        public event Action? StateChanged;

        public void PushSnapshot(IReadOnlyDictionary<string, RgbColor> currentMap)
        {
            if (_undoStack.Count >= MaxDepth)
            {
                var items = _undoStack.ToArray();
                _undoStack.Clear();
                for (int i = Math.Min(items.Length - 2, MaxDepth - 2); i >= 0; i--)
                    _undoStack.Push(items[i]);
            }
            _undoStack.Push(new Dictionary<string, RgbColor>(currentMap));
            _redoStack.Clear();
            StateChanged?.Invoke();
        }

        public Dictionary<string, RgbColor>? Undo(IReadOnlyDictionary<string, RgbColor> currentMap)
        {
            if (_undoStack.Count == 0) return null;
            _redoStack.Push(new Dictionary<string, RgbColor>(currentMap));
            var prev = _undoStack.Pop();
            StateChanged?.Invoke();
            return prev;
        }

        public Dictionary<string, RgbColor>? Redo(IReadOnlyDictionary<string, RgbColor> currentMap)
        {
            if (_redoStack.Count == 0) return null;
            _undoStack.Push(new Dictionary<string, RgbColor>(currentMap));
            var next = _redoStack.Pop();
            StateChanged?.Invoke();
            return next;
        }

        public void Clear()
        {
            _undoStack.Clear();
            _redoStack.Clear();
            StateChanged?.Invoke();
        }
    }
}
