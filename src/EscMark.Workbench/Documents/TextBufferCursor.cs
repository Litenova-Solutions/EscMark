using System.Text;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Owns cursor position, active selection state, and navigation logic for a <see cref="TextBuffer"/>.
/// </summary>
internal sealed class TextBufferCursor
{
    private readonly TextBufferState _core;
    private readonly WordBoundaryScanner _wordScanner;

    /// <summary>Initializes cursor navigation bound to <paramref name="core"/>.</summary>
    public TextBufferCursor(TextBufferState core, WordBoundaryScanner wordScanner)
    {
        ArgumentNullException.ThrowIfNull(core);
        ArgumentNullException.ThrowIfNull(wordScanner);
        _core = core;
        _wordScanner = wordScanner;
    }

    /// <inheritdoc/>
    public TextPosition Cursor => _core.Cursor;

    /// <inheritdoc/>
    public TextSelection? Selection
    {
        get => _core.Selection;
        set => _core.Selection = value;
    }

    /// <inheritdoc/>
    public string GetSelectedText()
    {
        if (_core.Selection is not { IsEmpty: false } sel)
        {
            return string.Empty;
        }

        return sel.IsBox
            ? ExtractBoxSelection(sel)
            : _core.ExtractRange(_core.ClampPosition(sel.Start), _core.ClampPosition(sel.End));
    }

    /// <inheritdoc/>
    public void MoveTo(TextPosition target, SelectionMode selectionMode = SelectionMode.None)
    {
        TextPosition clamped = _core.ClampPosition(target);
        if (selectionMode == SelectionMode.None)
        {
            _core.Selection = null;
        }
        else
        {
            TextPosition anchor = _core.Selection?.Anchor ?? _core.Cursor;
            bool isBox = selectionMode == SelectionMode.Box || (_core.Selection?.IsBox == true);
            _core.Selection = new TextSelection(anchor, clamped, isBox);
        }

        _core.Cursor = clamped;
    }

    /// <inheritdoc/>
    public void MoveLeft(SelectionMode selectionMode = SelectionMode.None)
    {
        if (selectionMode == SelectionMode.None && _core.Selection is { IsEmpty: false, IsBox: false } sel)
        {
            MoveTo(sel.Start);
            return;
        }

        if (_core.Cursor.Column > 0)
        {
            MoveTo(new TextPosition(_core.Cursor.Line, _core.Cursor.Column - 1), selectionMode);
        }
        else if (_core.Cursor.Line > 0)
        {
            MoveTo(new TextPosition(_core.Cursor.Line - 1, _core.Lines[_core.Cursor.Line - 1].Length), selectionMode);
        }
    }

    /// <inheritdoc/>
    public void MoveRight(SelectionMode selectionMode = SelectionMode.None)
    {
        if (selectionMode == SelectionMode.None && _core.Selection is { IsEmpty: false, IsBox: false } sel)
        {
            MoveTo(sel.End);
            return;
        }

        if (_core.Cursor.Column < _core.Lines[_core.Cursor.Line].Length)
        {
            MoveTo(new TextPosition(_core.Cursor.Line, _core.Cursor.Column + 1), selectionMode);
        }
        else if (_core.Cursor.Line + 1 < _core.Lines.Count)
        {
            MoveTo(new TextPosition(_core.Cursor.Line + 1, 0), selectionMode);
        }
    }

    /// <inheritdoc/>
    public void MoveWordLeft(SelectionMode selectionMode = SelectionMode.None)
    {
        if (_core.Cursor.Column > 0)
        {
            int col = _wordScanner.FindPreviousWordStart(_core.Lines[_core.Cursor.Line], _core.Cursor.Column);
            MoveTo(new TextPosition(_core.Cursor.Line, col), selectionMode);
        }
        else if (_core.Cursor.Line > 0)
        {
            MoveTo(new TextPosition(_core.Cursor.Line - 1, _core.Lines[_core.Cursor.Line - 1].Length), selectionMode);
        }
    }

    /// <inheritdoc/>
    public void MoveWordRight(SelectionMode selectionMode = SelectionMode.None)
    {
        string line = _core.Lines[_core.Cursor.Line];
        if (_core.Cursor.Column < line.Length)
        {
            int col = _wordScanner.FindNextWordEnd(line, _core.Cursor.Column);
            MoveTo(new TextPosition(_core.Cursor.Line, col), selectionMode);
        }
        else if (_core.Cursor.Line + 1 < _core.Lines.Count)
        {
            MoveTo(new TextPosition(_core.Cursor.Line + 1, 0), selectionMode);
        }
    }

    /// <inheritdoc/>
    public void MoveVertical(int deltaLines, SelectionMode selectionMode = SelectionMode.None)
    {
        int nextLine = Math.Clamp(_core.Cursor.Line + deltaLines, 0, _core.Lines.Count - 1);
        int nextCol = Math.Min(_core.Cursor.Column, _core.Lines[nextLine].Length);
        MoveTo(new TextPosition(nextLine, nextCol), selectionMode);
    }

    /// <inheritdoc/>
    public void SelectWordAt(TextPosition position)
    {
        TextPosition clamped = _core.ClampPosition(position);
        (int start, int end) = _wordScanner.FindWordBounds(_core.Lines[clamped.Line], clamped.Column);
        TextPosition startPos = new(clamped.Line, start);
        TextPosition endPos = new(clamped.Line, end);
        _core.Selection = new TextSelection(startPos, endPos);
        _core.Cursor = endPos;
    }

    /// <inheritdoc/>
    public void SelectLineAt(int lineIndex)
    {
        int line = Math.Clamp(lineIndex, 0, _core.Lines.Count - 1);
        TextPosition startPos = new(line, 0);
        TextPosition endPos = line + 1 < _core.Lines.Count
            ? new TextPosition(line + 1, 0)
            : new TextPosition(line, _core.Lines[line].Length);
        _core.Selection = new TextSelection(startPos, endPos);
        _core.Cursor = endPos;
    }

    /// <inheritdoc/>
    public void SelectAll()
    {
        TextPosition end = new(_core.Lines.Count - 1, _core.Lines[^1].Length);
        _core.Selection = new TextSelection(TextPosition.Zero, end);
        _core.Cursor = end;
    }

    private string ExtractBoxSelection(TextSelection boxSel)
    {
        int minL = Math.Clamp(boxSel.MinLine, 0, _core.Lines.Count - 1);
        int maxL = Math.Clamp(boxSel.MaxLine, 0, _core.Lines.Count - 1);
        int minC = Math.Max(0, boxSel.MinColumn);
        int maxC = Math.Max(minC, boxSel.MaxColumn);
        StringBuilder sb = new();
        for (int l = minL; l <= maxL; l++)
        {
            if (l > minL)
            {
                sb.Append('\n');
            }

            string line = _core.Lines[l];
            if (minC < line.Length)
            {
                int endC = Math.Min(maxC, line.Length);
                sb.Append(line.AsSpan(minC, endC - minC));
            }
        }

        return sb.ToString();
    }
}
