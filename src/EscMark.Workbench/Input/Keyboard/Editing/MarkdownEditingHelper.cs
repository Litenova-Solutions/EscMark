using System.Text;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Documents;

namespace EscMark.Workbench.Input.Keyboard.Editing;

/// <summary>
/// Smart Markdown editing helpers for list continuation, pipe-table cell navigation, and inline formatting.
/// </summary>
internal sealed class MarkdownEditingHelper
{
    /// <summary>
    /// Handles Enter with smart continuation for unordered lists, task lists, ordered lists, and blockquotes.
    /// Returns <see langword="true"/> when handled specially; otherwise falls back to plain newline insertion.
    /// </summary>
    public bool TryHandleSmartEnter(TextBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Selection is { IsEmpty: false })
        {
            return false;
        }

        TextPosition cursor = buffer.Cursor;
        string line = buffer.Lines[cursor.Line];
        if (cursor.Column < line.Length)
        {
            // Only strip empty markers at end of line; mid-line splits still get continuation if after marker.
            if (!TryParseListOrQuotePrefix(line, out string indent, out string marker, out string nextMarker, out int contentStart))
            {
                return false;
            }

            if (cursor.Column < contentStart)
            {
                return false;
            }

            buffer.Insert($"\n{indent}{nextMarker}");
            return true;
        }

        if (!TryParseListOrQuotePrefix(line, out string lineIndent, out string _, out string continuation, out int start))
        {
            return false;
        }

        string rest = line[start..];
        if (string.IsNullOrWhiteSpace(rest))
        {
            // Strip empty list/quote marker cleanly on Enter.
            buffer.Selection = new TextSelection(new TextPosition(cursor.Line, 0), new TextPosition(cursor.Line, line.Length));
            if (lineIndent.Length > 0)
            {
                buffer.Insert(lineIndent);
            }
            else
            {
                buffer.Backspace();
            }

            return true;
        }

        buffer.Insert($"\n{lineIndent}{continuation}");
        return true;
    }

    /// <summary>
    /// Navigates between cells in a Markdown pipe table line on Tab or Shift+Tab.
    /// Appends a new empty row when pressing Tab in the last cell of the last table row.
    /// </summary>
    public bool TryNavigateTableCell(TextBuffer buffer, bool backward)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Selection is { IsEmpty: false })
        {
            return false;
        }

        int lineIdx = buffer.Cursor.Line;
        string line = buffer.Lines[lineIdx];
        if (!IsPipeTableLine(line))
        {
            return false;
        }

        List<(int Start, int End)> cells = ParsePipeCells(line);
        if (cells.Count == 0)
        {
            return false;
        }

        int col = buffer.Cursor.Column;
        int currentCell = FindContainingCell(cells, col);

        if (backward)
        {
            if (currentCell > 0)
            {
                buffer.MoveTo(new TextPosition(lineIdx, cells[currentCell - 1].Start));
                return true;
            }

            if (lineIdx > 0 && IsPipeTableLine(buffer.Lines[lineIdx - 1]))
            {
                int prevRowIdx = lineIdx - 1;
                if (IsSeparatorRow(buffer.Lines[prevRowIdx]) && prevRowIdx > 0 && IsPipeTableLine(buffer.Lines[prevRowIdx - 1]))
                {
                    prevRowIdx--;
                }

                List<(int Start, int End)> prevCells = ParsePipeCells(buffer.Lines[prevRowIdx]);
                if (prevCells.Count > 0)
                {
                    buffer.MoveTo(new TextPosition(prevRowIdx, prevCells[^1].Start));
                    return true;
                }
            }

            return true;
        }

        if (currentCell < cells.Count - 1)
        {
            buffer.MoveTo(new TextPosition(lineIdx, cells[currentCell + 1].Start));
            return true;
        }

        if (lineIdx + 1 < buffer.LineCount && IsPipeTableLine(buffer.Lines[lineIdx + 1]))
        {
            int nextRowIdx = lineIdx + 1;
            if (IsSeparatorRow(buffer.Lines[nextRowIdx]) && nextRowIdx + 1 < buffer.LineCount && IsPipeTableLine(buffer.Lines[nextRowIdx + 1]))
            {
                nextRowIdx++;
            }

            List<(int Start, int End)> nextCells = ParsePipeCells(buffer.Lines[nextRowIdx]);
            if (nextCells.Count > 0)
            {
                buffer.MoveTo(new TextPosition(nextRowIdx, nextCells[0].Start));
                return true;
            }
        }

        // At last cell of last table row: append a new empty row matching column count.
        string newRow = BuildEmptyTableRow(cells.Count);
        buffer.MoveTo(new TextPosition(lineIdx, line.Length));
        buffer.Insert("\n" + newRow);
        List<(int Start, int End)> createdCells = ParsePipeCells(newRow);
        if (createdCells.Count > 0)
        {
            buffer.MoveTo(new TextPosition(lineIdx + 1, createdCells[0].Start));
        }

        return true;
    }

    /// <summary>
    /// Wraps the active selection (or inserts a placeholder when empty) with inline Markdown delimiters.
    /// </summary>
    public void WrapSelectionOrPlaceholder(TextBuffer buffer, string prefix, string suffix, string placeholder)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(suffix);
        ArgumentNullException.ThrowIfNull(placeholder);

        if (buffer.Selection is { IsEmpty: false })
        {
            string selected = buffer.GetSelectedText();
            bool isAlreadyWrapped = selected.StartsWith(prefix, StringComparison.Ordinal)
                && selected.EndsWith(suffix, StringComparison.Ordinal)
                && selected.Length >= prefix.Length + suffix.Length;

            // Avoid treating bold (**text**) as italic (*text*).
            if (isAlreadyWrapped
                && prefix == "*"
                && selected.StartsWith("**", StringComparison.Ordinal)
                && !selected.StartsWith("***", StringComparison.Ordinal))
            {
                isAlreadyWrapped = false;
            }

            if (isAlreadyWrapped)
            {
                string unwrapped = selected[prefix.Length..^suffix.Length];
                TextPosition start = buffer.Selection.Value.Start;
                buffer.Insert(unwrapped);
                buffer.Selection = new TextSelection(start, TextBufferState.AdvancePosition(start, unwrapped));
                return;
            }

            TextPosition selStart = buffer.Selection.Value.Start;
            string wrapped = $"{prefix}{selected}{suffix}";
            buffer.Insert(wrapped);
            buffer.Selection = new TextSelection(selStart, TextBufferState.AdvancePosition(selStart, wrapped));
            return;
        }

        TextPosition cursor = buffer.Cursor;
        string inserted = $"{prefix}{placeholder}{suffix}";
        buffer.Insert(inserted);
        TextPosition innerStart = new(cursor.Line, cursor.Column + prefix.Length);
        TextPosition innerEnd = new(cursor.Line, cursor.Column + prefix.Length + placeholder.Length);
        buffer.Selection = new TextSelection(innerStart, innerEnd);
        buffer.MoveTo(innerEnd, SelectionMode.Linear);
        buffer.Selection = new TextSelection(innerStart, innerEnd);
    }

    /// <summary>Inserts a Markdown hyperlink template around the active selection or caret.</summary>
    public void InsertLink(TextBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        string label = buffer.Selection is { IsEmpty: false } ? buffer.GetSelectedText() : "link";
        TextPosition start = buffer.Selection is { IsEmpty: false } sel ? sel.Start : buffer.Cursor;
        string inserted = $"[{label}](https://)";
        buffer.Insert(inserted);

        int urlStartCol = start.Column + label.Length + 3;
        int urlEndCol = urlStartCol + "https://".Length;
        buffer.MoveTo(new TextPosition(start.Line, urlEndCol));
        buffer.Selection = new TextSelection(
            new TextPosition(start.Line, urlStartCol),
            new TextPosition(start.Line, urlEndCol));
    }

    private static bool TryParseListOrQuotePrefix(
        string line,
        out string indent,
        out string marker,
        out string nextMarker,
        out int contentStart)
    {
        indent = string.Empty;
        marker = string.Empty;
        nextMarker = string.Empty;
        contentStart = 0;

        int i = 0;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
        {
            i++;
        }

        if (i >= line.Length)
        {
            return false;
        }

        indent = line[..i];
        string rest = line[i..];

        // Task list: - [ ] , - [x] , - [X] , * [ ] , + [ ]
        if (rest.Length >= 6
            && (rest[0] is '-' or '*' or '+')
            && rest[1] == ' '
            && rest[2] == '['
            && (rest[3] is ' ' or 'x' or 'X')
            && rest[4] == ']'
            && rest[5] == ' ')
        {
            marker = rest[..6];
            nextMarker = $"{rest[0]} [ ] ";
            contentStart = i + 6;
            return true;
        }

        // Unordered list: - , * , +
        if (rest.Length >= 2 && (rest[0] is '-' or '*' or '+') && rest[1] == ' ')
        {
            marker = rest[..2];
            nextMarker = marker;
            contentStart = i + 2;
            return true;
        }

        // Blockquote: >
        if (rest.Length >= 2 && rest[0] == '>' && rest[1] == ' ')
        {
            marker = "> ";
            nextMarker = "> ";
            contentStart = i + 2;
            return true;
        }

        // Ordered list: 1. , 2. , ...
        int digitEnd = 0;
        while (digitEnd < rest.Length && char.IsAsciiDigit(rest[digitEnd]))
        {
            digitEnd++;
        }

        if (digitEnd > 0
            && digitEnd + 1 < rest.Length
            && (rest[digitEnd] is '.' or ')')
            && rest[digitEnd + 1] == ' '
            && int.TryParse(rest.AsSpan(0, digitEnd), out int number))
        {
            char punct = rest[digitEnd];
            marker = rest[..(digitEnd + 2)];
            nextMarker = $"{number + 1}{punct} ";
            contentStart = i + digitEnd + 2;
            return true;
        }

        return false;
    }

    private static bool IsPipeTableLine(string line)
    {
        string trimmed = line.Trim();
        return trimmed.Length >= 2 && trimmed.Contains('|', StringComparison.Ordinal) && trimmed[0] == '|';
    }

    private static bool IsSeparatorRow(string line)
    {
        string trimmed = line.Trim();
        if (!trimmed.Contains('-', StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char ch = trimmed[i];
            if (ch is not ('|' or '-' or ':' or ' ' or '\t'))
            {
                return false;
            }
        }

        return true;
    }

    private static List<(int Start, int End)> ParsePipeCells(string line)
    {
        List<(int Start, int End)> cells = [];
        int firstPipe = line.IndexOf('|');
        if (firstPipe < 0)
        {
            return cells;
        }

        int pos = firstPipe;
        while (pos < line.Length)
        {
            int nextPipe = line.IndexOf('|', pos + 1);
            if (nextPipe < 0)
            {
                break;
            }

            int start = pos + 1;
            int end = nextPipe;
            if (start < end && line[start] == ' ')
            {
                start++;
            }

            if (end > start && line[end - 1] == ' ')
            {
                end--;
            }

            cells.Add((start, end));
            pos = nextPipe;
        }

        return cells;
    }

    private static int FindContainingCell(List<(int Start, int End)> cells, int column)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            if (column <= cells[i].End + 1)
            {
                return i;
            }
        }

        return cells.Count - 1;
    }

    private static string BuildEmptyTableRow(int cellCount)
    {
        StringBuilder sb = new();
        sb.Append('|');
        for (int i = 0; i < cellCount; i++)
        {
            sb.Append("   |");
        }

        return sb.ToString();
    }
}
