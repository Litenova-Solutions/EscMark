using System.Text;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Performs single-line, multi-line, word, line-block, and rectangular box mutations on <see cref="TextBufferState"/>.
/// </summary>
internal sealed class TextBufferEditor
{
    private readonly TextBufferState _core;
    private readonly TextBufferCursor _cursor;
    private readonly LineEndingNormalizer _lineEndingNormalizer;
    private readonly WordBoundaryScanner _wordScanner;

    /// <summary>Initializes an editor bound to <paramref name="core"/> and its collaborators.</summary>
    public TextBufferEditor(
        TextBufferState core,
        TextBufferCursor cursor,
        LineEndingNormalizer lineEndingNormalizer,
        WordBoundaryScanner wordScanner)
    {
        _core = core;
        _cursor = cursor;
        _lineEndingNormalizer = lineEndingNormalizer;
        _wordScanner = wordScanner;
    }

    /// <inheritdoc/>
    public void LoadText(string content) => _core.LoadText(content, _lineEndingNormalizer);

    /// <inheritdoc/>
    public void Insert(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return;
        }

        string normalized = _lineEndingNormalizer.NormalizeToLf(text);
        if (_core.Selection is { IsBox: true } boxSel)
        {
            ReplaceBoxSelection(boxSel, normalized);
            return;
        }

        TextPosition before = _core.Cursor;
        TextPosition start = _core.Selection is { IsEmpty: false } sel ? _core.ClampPosition(sel.Start) : _core.Cursor;
        TextPosition end = _core.Selection is { IsEmpty: false } sel2 ? _core.ClampPosition(sel2.End) : _core.Cursor;
        string removed = _core.ExtractRange(start, end);
        TextPosition after = _core.ApplyReplacement(start, end, normalized);
        _core.RecordEdit(start, removed, normalized, before, after, clearSelection: true);
    }

    /// <inheritdoc/>
    public void Backspace()
    {
        if (TryDeleteActiveSelection())
        {
            return;
        }

        if (_core.Cursor.Line == 0 && _core.Cursor.Column == 0)
        {
            return;
        }

        TextPosition start = _core.Cursor.Column > 0
            ? new TextPosition(_core.Cursor.Line, _core.Cursor.Column - 1)
            : new TextPosition(_core.Cursor.Line - 1, _core.Lines[_core.Cursor.Line - 1].Length);
        _core.DeleteRange(start, _core.Cursor);
    }

    /// <inheritdoc/>
    public void DeleteForward()
    {
        if (TryDeleteActiveSelection())
        {
            return;
        }

        string currentLine = _core.Lines[_core.Cursor.Line];
        if (_core.Cursor.Column < currentLine.Length)
        {
            _core.DeleteRange(_core.Cursor, new TextPosition(_core.Cursor.Line, _core.Cursor.Column + 1));
        }
        else if (_core.Cursor.Line + 1 < _core.Lines.Count)
        {
            _core.DeleteRange(_core.Cursor, new TextPosition(_core.Cursor.Line + 1, 0));
        }
    }

    /// <inheritdoc/>
    public void DeleteWordBackward()
    {
        if (_core.Selection is { IsEmpty: false })
        {
            Backspace();
            return;
        }

        if (_core.Cursor.Line == 0 && _core.Cursor.Column == 0)
        {
            return;
        }

        TextPosition start = _core.Cursor.Column > 0
            ? new TextPosition(_core.Cursor.Line, _wordScanner.FindPreviousWordStart(_core.Lines[_core.Cursor.Line], _core.Cursor.Column))
            : new TextPosition(_core.Cursor.Line - 1, _core.Lines[_core.Cursor.Line - 1].Length);
        _core.DeleteRange(start, _core.Cursor);
    }

    /// <inheritdoc/>
    public void DeleteWordForward()
    {
        if (_core.Selection is { IsEmpty: false })
        {
            DeleteForward();
            return;
        }

        string line = _core.Lines[_core.Cursor.Line];
        if (_core.Cursor.Column < line.Length)
        {
            int endCol = _wordScanner.FindNextWordEnd(line, _core.Cursor.Column);
            _core.DeleteRange(_core.Cursor, new TextPosition(_core.Cursor.Line, endCol));
        }
        else if (_core.Cursor.Line + 1 < _core.Lines.Count)
        {
            _core.DeleteRange(_core.Cursor, new TextPosition(_core.Cursor.Line + 1, 0));
        }
    }

    /// <inheritdoc/>
    public void UnindentSelection()
    {
        int firstLine = _core.Selection is { IsEmpty: false } sel ? sel.MinLine : _core.Cursor.Line;
        int lastLine = _core.Selection is { IsEmpty: false } sel2 ? sel2.MaxLine : _core.Cursor.Line;
        TextPosition start = new(firstLine, 0);
        TextPosition end = new(lastLine, _core.Lines[lastLine].Length);
        string removed = _core.ExtractRange(start, end);
        string replacement = BuildUnindentedText(firstLine, lastLine, out int cursorShift);
        if (replacement == removed)
        {
            return;
        }

        TextPosition before = _core.Cursor;
        TextPosition after = _core.ClampPosition(new TextPosition(_core.Cursor.Line, Math.Max(0, _core.Cursor.Column - cursorShift)));
        _core.CommitReplacement(start, end, removed, replacement, before, after, clearSelection: false);
    }

    /// <inheritdoc/>
    public void MoveCurrentLine(int delta)
    {
        int src = _core.Cursor.Line;
        int dst = src + delta;
        if (dst < 0 || dst >= _core.Lines.Count)
        {
            return;
        }

        int first = Math.Min(src, dst);
        int second = Math.Max(src, dst);
        TextPosition start = new(first, 0);
        TextPosition end = new(second, _core.Lines[second].Length);
        string removed = _core.ExtractRange(start, end);
        string replacement = string.Concat(_core.Lines[second], "\n", _core.Lines[first]);
        _core.CommitReplacement(start, end, removed, replacement, _core.Cursor, _core.ClampPosition(new TextPosition(dst, _core.Cursor.Column)), clearSelection: true);
    }

    /// <inheritdoc/>
    public void DeleteCurrentLine()
    {
        TextPosition start;
        TextPosition end;
        if (_core.Lines.Count == 1)
        {
            start = TextPosition.Zero;
            end = new TextPosition(0, _core.Lines[0].Length);
        }
        else if (_core.Cursor.Line + 1 < _core.Lines.Count)
        {
            start = new TextPosition(_core.Cursor.Line, 0);
            end = new TextPosition(_core.Cursor.Line + 1, 0);
        }
        else
        {
            start = new TextPosition(_core.Cursor.Line - 1, _core.Lines[_core.Cursor.Line - 1].Length);
            end = new TextPosition(_core.Cursor.Line, _core.Lines[_core.Cursor.Line].Length);
        }

        _core.DeleteRange(start, end);
    }

    /// <inheritdoc/>
    public string CutSelectionOrLine()
    {
        if (_core.Selection is { IsEmpty: false })
        {
            string selected = _cursor.GetSelectedText();
            Backspace();
            return selected;
        }

        string lineText = _core.Lines[_core.Cursor.Line] + "\n";
        DeleteCurrentLine();
        return lineText;
    }

    /// <inheritdoc/>
    public bool ReplaceDocument(string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        string normalized = _lineEndingNormalizer.NormalizeToLf(replacement);
        TextPosition start = TextPosition.Zero;
        TextPosition end = new(_core.Lines.Count - 1, _core.Lines[^1].Length);
        return ReplaceRangeIfChanged(start, end, normalized);
    }

    /// <inheritdoc/>
    public bool ReplaceLineRange(LineRange range, IReadOnlyList<string> replacementLines)
    {
        ArgumentNullException.ThrowIfNull(replacementLines);
        int clampedStart = Math.Clamp(range.StartLine, 0, Math.Max(0, _core.Lines.Count - 1));
        int clampedEndExclusive = Math.Clamp(range.EndLine, clampedStart + 1, _core.Lines.Count);
        int lastLine = clampedEndExclusive - 1;
        string normalized = _lineEndingNormalizer.NormalizeToLf(string.Join('\n', replacementLines));
        return ReplaceRangeIfChanged(new TextPosition(clampedStart, 0), new TextPosition(lastLine, _core.Lines[lastLine].Length), normalized);
    }

    private bool ReplaceRangeIfChanged(TextPosition start, TextPosition end, string normalized)
    {
        string removed = _core.ExtractRange(start, end);
        if (string.Equals(removed, normalized, StringComparison.Ordinal))
        {
            return false;
        }

        TextPosition before = _core.Cursor;
        _core.ApplyReplacement(start, end, normalized);
        _core.RecordEdit(start, removed, normalized, before, _core.ClampPosition(before), clearSelection: true);
        return true;
    }

    private bool TryDeleteActiveSelection()
    {
        if (_core.Selection is { IsBox: true, IsEmpty: false } boxSel)
        {
            ReplaceBoxSelection(boxSel, string.Empty);
            return true;
        }

        if (_core.Selection is { IsEmpty: false } sel)
        {
            _core.DeleteRange(sel.Start, sel.End);
            return true;
        }

        return false;
    }

    private string BuildUnindentedText(int firstLine, int lastLine, out int cursorShift)
    {
        StringBuilder sb = new();
        cursorShift = 0;
        for (int line = firstLine; line <= lastLine; line++)
        {
            if (line > firstLine)
            {
                sb.Append('\n');
            }

            string text = _core.Lines[line];
            int strip = text.StartsWith("  ", StringComparison.Ordinal)
                ? 2
                : (text.StartsWith(' ') || text.StartsWith('\t') ? 1 : 0);
            if (line == _core.Cursor.Line)
            {
                cursorShift = strip;
            }

            sb.Append(text.AsSpan(strip));
        }

        return sb.ToString();
    }

    private void ReplaceBoxSelection(TextSelection boxSel, string insertText)
    {
        int minL = Math.Clamp(boxSel.MinLine, 0, _core.Lines.Count - 1);
        int maxL = Math.Clamp(boxSel.MaxLine, 0, _core.Lines.Count - 1);
        int minC = Math.Max(0, boxSel.MinColumn);
        int maxC = Math.Max(minC, boxSel.MaxColumn);
        TextPosition start = new(minL, 0);
        TextPosition end = new(maxL, _core.Lines[maxL].Length);
        string removed = _core.ExtractRange(start, end);
        string[] insertLines = insertText.Split('\n');
        string replacement = BuildBoxReplacement(minL, maxL, minC, maxC, insertLines);
        int afterCol = minC + (insertLines.Length == 1 ? insertLines[0].Length : 0);
        _core.CommitReplacement(start, end, removed, replacement, _core.Cursor, _core.ClampPosition(new TextPosition(maxL, afterCol)), clearSelection: true);
    }

    private string BuildBoxReplacement(int minL, int maxL, int minC, int maxC, string[] insertLines)
    {
        StringBuilder sb = new();
        for (int l = minL; l <= maxL; l++)
        {
            if (l > minL)
            {
                sb.Append('\n');
            }

            string line = _core.Lines[l];
            string chunk = insertLines.Length == 1
                ? insertLines[0]
                : (l - minL < insertLines.Length ? insertLines[l - minL] : string.Empty);
            int s = Math.Min(minC, line.Length);
            int e = Math.Min(maxC, line.Length);
            sb.Append(line.AsSpan(0, s));
            if (minC > line.Length && chunk.Length > 0)
            {
                sb.Append(' ', minC - line.Length);
            }

            sb.Append(chunk).Append(line.AsSpan(e));
        }

        return sb.ToString();
    }
}
