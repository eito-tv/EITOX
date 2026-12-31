namespace ModLoader.Services.OwnMods;

/// <summary>What an editor can undo: whole states, which are never changed.</summary>
public sealed class History<T>
{
    private const int Most = 80;

    private readonly LinkedList<T> _undo = new();
    private readonly Stack<T> _redo = new();
    private string _lastKind = string.Empty;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <param name="kind">Changes in a row of the same kind (every step of a slider) are undone at once; empty, each one by itself.</param>
    public void Remember(T before, string kind = "")
    {
        _redo.Clear();
        if (kind.Length > 0 && kind == _lastKind)
        {
            return;
        }

        _lastKind = kind;
        _undo.AddLast(before);
        if (_undo.Count > Most)
        {
            _undo.RemoveFirst();
        }
    }

    /// <summary>The next change is another one, even if it is of the same kind.</summary>
    public void Pause() => _lastKind = string.Empty;

    public bool TryUndo(T now, out T before)
    {
        Pause();
        if (_undo.Last is not { } last)
        {
            before = now;
            return false;
        }

        _undo.RemoveLast();
        _redo.Push(now);
        before = last.Value;
        return true;
    }

    public bool TryRedo(T now, out T next)
    {
        Pause();
        if (!_redo.TryPop(out var found))
        {
            next = now;
            return false;
        }

        _undo.AddLast(now);
        next = found;
        return true;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        Pause();
    }
}
