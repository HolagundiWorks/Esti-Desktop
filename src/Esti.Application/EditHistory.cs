namespace Esti.Application;

/// <summary>
/// Undo and redo for saved states. Each save pushes the state it replaced; undoing returns that state and keeps the
/// one it left so it can be redone. A new save clears redo. History is bounded, and it is bound to a storage
/// version: when the stored version is not the one this history last saw, another writer changed it and the
/// history is discarded rather than replayed over their work.
/// </summary>
public sealed class EditHistory<T>
{
    private readonly int limit;
    private readonly LinkedList<T> undo = new();
    private readonly Stack<T> redo = new();

    public EditHistory(int limit = 50)
    {
        if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit));
        this.limit = limit;
    }

    public long Version { get; private set; } = -1;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    /// <summary>Drops the history when the stored version is not the one last recorded. Returns whether it was dropped.</summary>
    public bool Sync(long storedVersion)
    {
        if (Version == storedVersion) return false;
        var hadHistory = CanUndo || CanRedo;
        Clear();
        Version = storedVersion;
        return hadHistory;
    }

    /// <summary>Records a save: <paramref name="before"/> is what it replaced, <paramref name="savedVersion"/> the new stored version.</summary>
    public void Record(T before, long savedVersion)
    {
        undo.AddLast(before);
        while (undo.Count > limit) undo.RemoveFirst();
        redo.Clear();
        Version = savedVersion;
    }

    /// <summary>The state to restore on undo, with <paramref name="current"/> kept for redo. Call <see cref="Commit"/> once it is saved.</summary>
    public T PeekUndo() => undo.Count > 0 ? undo.Last!.Value : throw new InvalidOperationException("Nothing to undo.");
    public T PeekRedo() => redo.Count > 0 ? redo.Peek() : throw new InvalidOperationException("Nothing to redo.");

    /// <summary>Completes an undo after the previous state was saved as <paramref name="savedVersion"/>.</summary>
    public void CommitUndo(T current, long savedVersion)
    {
        if (undo.Count == 0) throw new InvalidOperationException("Nothing to undo.");
        undo.RemoveLast();
        redo.Push(current);
        Version = savedVersion;
    }

    /// <summary>Completes a redo after the next state was saved as <paramref name="savedVersion"/>.</summary>
    public void CommitRedo(T current, long savedVersion)
    {
        if (redo.Count == 0) throw new InvalidOperationException("Nothing to redo.");
        redo.Pop();
        undo.AddLast(current);
        Version = savedVersion;
    }

    /// <summary>Records that a save changed the stored version without changing the state, so the history stays valid.</summary>
    public void Rebase(long savedVersion) => Version = savedVersion;

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }
}
