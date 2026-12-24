using System.Diagnostics.CodeAnalysis;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Encapsulates the undo and redo edit stacks for a <see cref="TextBuffer"/>.
/// </summary>
internal sealed class UndoHistory
{
    private readonly Stack<TextEdit> _undoStack;
    private readonly Stack<TextEdit> _redoStack;

    /// <summary>Initializes an empty undo/redo history.</summary>
    public UndoHistory()
    {
        _undoStack = new Stack<TextEdit>();
        _redoStack = new Stack<TextEdit>();
    }

    /// <summary>Whether at least one edit can be undone.</summary>
    public bool CanUndo => _undoStack.Count > 0;

    /// <summary>Whether at least one undone edit can be redone.</summary>
    public bool CanRedo => _redoStack.Count > 0;

    /// <summary>Records a new forward edit and clears the redo stack.</summary>
    /// <param name="edit">Reversible edit descriptor to push.</param>
    public void Record(TextEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        _undoStack.Push(edit);
        _redoStack.Clear();
    }

    /// <summary>Pops the most recent undo edit and pushes it onto the redo stack.</summary>
    /// <param name="edit">The edit to revert when this method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> if an edit was available to undo; otherwise <see langword="false"/>.</returns>
    public bool TryPopUndo([NotNullWhen(true)] out TextEdit? edit)
    {
        if (_undoStack.Count == 0)
        {
            edit = null;
            return false;
        }

        edit = _undoStack.Pop();
        _redoStack.Push(edit);
        return true;
    }

    /// <summary>Pops the most recently undone edit and pushes it back onto the undo stack.</summary>
    /// <param name="edit">The edit to reapply when this method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> if an edit was available to redo; otherwise <see langword="false"/>.</returns>
    public bool TryPopRedo([NotNullWhen(true)] out TextEdit? edit)
    {
        if (_redoStack.Count == 0)
        {
            edit = null;
            return false;
        }

        edit = _redoStack.Pop();
        _undoStack.Push(edit);
        return true;
    }

    /// <summary>Clears both undo and redo stacks.</summary>
    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}
