using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Line-indexed UTF-16 text buffer exposing read-only <see cref="IReadOnlyTextBuffer"/> alongside internal cursor, mutation, and undo/redo operations.
/// Dirty tracking is owned by <see cref="OpenDocument"/> via version comparison.
/// </summary>
internal sealed class TextBuffer : IReadOnlyTextBuffer
{
    private readonly TextBufferState _core;
    private readonly TextBufferCursor _cursor;
    private readonly TextBufferEditor _editor;

    /// <summary>Initializes a buffer from raw document text using default collaborators.</summary>
    public TextBuffer(string content)
        : this(content, new LineEndingNormalizer(), new WordBoundaryScanner())
    {
    }

    /// <summary>Initializes a buffer from raw document text with explicit collaborators.</summary>
    public TextBuffer(string content, LineEndingNormalizer lineEndingNormalizer, WordBoundaryScanner wordBoundaryScanner)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(lineEndingNormalizer);
        ArgumentNullException.ThrowIfNull(wordBoundaryScanner);

        _core = new TextBufferState();
        _cursor = new TextBufferCursor(_core, wordBoundaryScanner);
        _editor = new TextBufferEditor(_core, _cursor, lineEndingNormalizer, wordBoundaryScanner);
        _core.OffsetIndex.Observe(this);
        _core.LoadText(content, lineEndingNormalizer);
        _core.Cursor = TextPosition.Zero;
        _core.Version = 0;
    }

    public LineEnding LineEnding => _core.LineEnding;
    public IReadOnlyList<string> Lines => _core.Lines;
    public int LineCount => _core.Lines.Count;
    public int Version => _core.Version;
    public int LastEditStartLine => _core.LastEditStartLine;
    public int LastEditOldLineCount => _core.LastEditOldLineCount;
    public int LastEditNewLineCount => _core.LastEditNewLineCount;
    public bool LastEditMayAffectTables => _core.LastEditMayAffectTables;
    public TextPosition Cursor => _cursor.Cursor;
    public TextSelection? Selection { get => _cursor.Selection; set => _cursor.Selection = value; }
    public bool CanUndo => _core.History.CanUndo;
    public bool CanRedo => _core.History.CanRedo;

    public string GetText() => string.Join(_core.LineEnding == LineEnding.CarriageReturnLineFeed ? "\r\n" : "\n", _core.Lines);
    public int GetLineOffset(int lineIndex) => _core.OffsetIndex.GetLineStartOffset(lineIndex);
    public int GetCharacterOffset(TextPosition position) => _core.OffsetIndex.GetCharacterOffset(_core.ClampPosition(position));
    public TextPosition GetPositionFromOffset(int charOffset) => _core.OffsetIndex.GetPositionForOffset(charOffset);
    public TextPosition ClampPosition(TextPosition position) => _core.ClampPosition(position);

    public string GetSelectedText() => _cursor.GetSelectedText();
    public void MoveTo(TextPosition target, SelectionMode selectionMode = SelectionMode.None) => _cursor.MoveTo(target, selectionMode);
    public void MoveLeft(SelectionMode selectionMode = SelectionMode.None) => _cursor.MoveLeft(selectionMode);
    public void MoveRight(SelectionMode selectionMode = SelectionMode.None) => _cursor.MoveRight(selectionMode);
    public void MoveWordLeft(SelectionMode selectionMode = SelectionMode.None) => _cursor.MoveWordLeft(selectionMode);
    public void MoveWordRight(SelectionMode selectionMode = SelectionMode.None) => _cursor.MoveWordRight(selectionMode);
    public void MoveVertical(int deltaLines, SelectionMode selectionMode = SelectionMode.None) => _cursor.MoveVertical(deltaLines, selectionMode);
    public void SelectWordAt(TextPosition position) => _cursor.SelectWordAt(position);
    public void SelectLineAt(int lineIndex) => _cursor.SelectLineAt(lineIndex);
    public void SelectAll() => _cursor.SelectAll();

    public void LoadText(string content) => _editor.LoadText(content);
    public void Insert(string text) => _editor.Insert(text);
    public void Backspace() => _editor.Backspace();
    public void DeleteForward() => _editor.DeleteForward();
    public void DeleteWordBackward() => _editor.DeleteWordBackward();
    public void DeleteWordForward() => _editor.DeleteWordForward();
    public void UnindentSelection() => _editor.UnindentSelection();
    public void MoveCurrentLine(int delta) => _editor.MoveCurrentLine(delta);
    public void DeleteCurrentLine() => _editor.DeleteCurrentLine();
    public string CutSelectionOrLine() => _editor.CutSelectionOrLine();
    public bool ReplaceDocument(string replacement) => _editor.ReplaceDocument(replacement);
    public bool ReplaceLineRange(LineRange range, IReadOnlyList<string> replacementLines) => _editor.ReplaceLineRange(range, replacementLines);

    public bool Undo()
    {
        if (!_core.History.TryPopUndo(out TextEdit? edit))
        {
            return false;
        }

        _core.ApplyReplacement(edit.Start, TextBufferState.AdvancePosition(edit.Start, edit.InsertedText), edit.RemovedText);
        _core.Cursor = _core.ClampPosition(edit.CursorBefore);
        _core.Selection = null;
        _core.Version++;
        return true;
    }

    public bool Redo()
    {
        if (!_core.History.TryPopRedo(out TextEdit? edit))
        {
            return false;
        }

        _core.ApplyReplacement(edit.Start, TextBufferState.AdvancePosition(edit.Start, edit.RemovedText), edit.InsertedText);
        _core.Cursor = _core.ClampPosition(edit.CursorAfter);
        _core.Selection = null;
        _core.Version++;
        return true;
    }

    public void Clear() => _core.History.Clear();
}
