using System.Text;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Shared internal state backing <see cref="TextBuffer"/>, <see cref="TextBufferCursor"/>, and <see cref="TextBufferEditor"/>.
/// </summary>
internal sealed class TextBufferState
{
    public List<string> Lines { get; } = [];

    public UndoHistory History { get; } = new();

    public LineOffsetIndex OffsetIndex { get; } = new();

    public LineEnding LineEnding { get; set; }

    public TextPosition Cursor { get; set; } = TextPosition.Zero;

    public TextSelection? Selection { get; set; }

    public int Version { get; set; }

    public int LastEditStartLine { get; private set; } = -1;

    public int LastEditOldLineCount { get; private set; }

    public int LastEditNewLineCount { get; private set; }

    public bool LastEditMayAffectTables { get; private set; } = true;

    public void LoadText(string content, LineEndingNormalizer normalizer)
    {
        ArgumentNullException.ThrowIfNull(content);
        Lines.Clear();
        History.Clear();
        OffsetIndex.Invalidate();
        LineEnding = normalizer.Detect(content);
        LoadLines(content);
        Cursor = ClampPosition(Cursor);
        Selection = null;
        LastEditStartLine = -1;
        LastEditOldLineCount = 0;
        LastEditNewLineCount = 0;
        LastEditMayAffectTables = true;
        Version++;
    }

    public TextPosition ClampPosition(TextPosition position)
    {
        int line = Math.Clamp(position.Line, 0, Lines.Count - 1);
        int col = Math.Clamp(position.Column, 0, Lines[line].Length);
        return new TextPosition(line, col);
    }

    public string ExtractRange(TextPosition start, TextPosition end)
    {
        if (start == end)
        {
            return string.Empty;
        }

        if (start.Line == end.Line)
        {
            return Lines[start.Line][start.Column..end.Column];
        }

        StringBuilder sb = new();
        sb.Append(Lines[start.Line].AsSpan(start.Column));
        for (int line = start.Line + 1; line < end.Line; line++)
        {
            sb.Append('\n').Append(Lines[line]);
        }

        sb.Append('\n').Append(Lines[end.Line].AsSpan(0, end.Column));
        return sb.ToString();
    }

    public TextPosition ApplyReplacement(TextPosition start, TextPosition end, string replacement)
    {
        int oldLineCount = end.Line - start.Line + 1;
        if (start.Line == end.Line && !replacement.Contains('\n'))
        {
            string line = Lines[start.Line];
            bool mayAffect = MayAffectTableOrFence(line.AsSpan()) || MayAffectTableOrFence(replacement.AsSpan());
            Lines[start.Line] = string.Concat(line.AsSpan(0, start.Column), replacement.AsSpan(), line.AsSpan(end.Column));
            LastEditStartLine = start.Line;
            LastEditOldLineCount = 1;
            LastEditNewLineCount = 1;
            LastEditMayAffectTables = mayAffect;
            return new TextPosition(start.Line, start.Column + replacement.Length);
        }

        string prefix = Lines[start.Line][..start.Column];
        string suffix = Lines[end.Line][end.Column..];
        string[] insertedLines = replacement.Split('\n');
        Lines.RemoveRange(start.Line, oldLineCount);
        LastEditStartLine = start.Line;
        LastEditOldLineCount = oldLineCount;
        LastEditNewLineCount = insertedLines.Length;
        LastEditMayAffectTables = true;

        if (insertedLines.Length == 1)
        {
            Lines.Insert(start.Line, string.Concat(prefix, insertedLines[0], suffix));
            return new TextPosition(start.Line, prefix.Length + insertedLines[0].Length);
        }

        string[] merged = new string[insertedLines.Length];
        merged[0] = string.Concat(prefix, insertedLines[0]);
        for (int i = 1; i < insertedLines.Length - 1; i++)
        {
            merged[i] = insertedLines[i];
        }

        merged[^1] = string.Concat(insertedLines[^1], suffix);
        Lines.InsertRange(start.Line, merged);
        return new TextPosition(start.Line + insertedLines.Length - 1, insertedLines[^1].Length);
    }

    private static bool MayAffectTableOrFence(ReadOnlySpan<char> text)
        => text.IndexOfAny('|', '`', '~') >= 0;

    public void CommitReplacement(
        TextPosition start,
        TextPosition end,
        string removed,
        string replacement,
        TextPosition cursorBefore,
        TextPosition cursorAfter,
        bool clearSelection)
    {
        ApplyReplacement(start, end, replacement);
        RecordEdit(start, removed, replacement, cursorBefore, cursorAfter, clearSelection);
    }

    public void RecordEdit(
        TextPosition start,
        string removed,
        string inserted,
        TextPosition cursorBefore,
        TextPosition cursorAfter,
        bool clearSelection)
    {
        History.Record(new TextEdit
        {
            Start = start,
            RemovedText = removed,
            InsertedText = inserted,
            CursorBefore = cursorBefore,
            CursorAfter = cursorAfter,
        });
        Cursor = cursorAfter;
        if (clearSelection)
        {
            Selection = null;
        }

        Version++;
    }

    public void DeleteRange(TextPosition start, TextPosition end)
    {
        TextPosition clampedStart = ClampPosition(start);
        TextPosition clampedEnd = ClampPosition(end);
        if (clampedStart >= clampedEnd)
        {
            return;
        }

        TextPosition before = Cursor;
        string removed = ExtractRange(clampedStart, clampedEnd);
        TextPosition after = ApplyReplacement(clampedStart, clampedEnd, string.Empty);
        RecordEdit(clampedStart, removed, string.Empty, before, after, clearSelection: true);
    }

    public static TextPosition AdvancePosition(TextPosition start, string text)
    {
        int line = start.Line;
        int col = start.Column;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                line++;
                col = 0;
            }
            else
            {
                col++;
            }
        }

        return new TextPosition(line, col);
    }

    private void LoadLines(string content)
    {
        if (content.Length == 0)
        {
            Lines.Add(string.Empty);
            return;
        }

        int start = 0;
        for (int i = 0; i < content.Length; i++)
        {
            if (content[i] == '\n')
            {
                int end = i > start && content[i - 1] == '\r' ? i - 1 : i;
                Lines.Add(content[start..end]);
                start = i + 1;
            }
        }

        Lines.Add(content[start..]);
    }
}
