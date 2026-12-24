namespace EscMark.Workbench.Documents;

/// <summary>
/// Shared word-boundary rules used by double-click selection and word-level cursor navigation across editor and preview.
/// </summary>
internal sealed class WordBoundaryScanner
{
    /// <summary>
    /// Finds the inclusive-start, exclusive-end column range of the word or token surrounding <paramref name="column"/>.
    /// </summary>
    /// <param name="line">Line text to scan.</param>
    /// <param name="column">Zero-based character column inside <paramref name="line"/>.</param>
    /// <returns>The inclusive start and exclusive end column bounds.</returns>
    public (int Start, int End) FindWordBounds(string line, int column)
    {
        if (string.IsNullOrEmpty(line))
        {
            return (0, 0);
        }

        int idx = Math.Clamp(column, 0, line.Length - 1);
        CharClass target = Classify(line[idx]);
        if (target == CharClass.Whitespace && idx > 0 && Classify(line[idx - 1]) != CharClass.Whitespace)
        {
            idx--;
            target = Classify(line[idx]);
        }

        int start = idx;
        while (start > 0 && Classify(line[start - 1]) == target)
        {
            start--;
        }

        int end = idx + 1;
        while (end < line.Length && Classify(line[end]) == target)
        {
            end++;
        }

        return (start, end);
    }

    /// <summary>
    /// Finds the previous word boundary left of <paramref name="column"/>.
    /// </summary>
    /// <param name="line">Line text to scan.</param>
    /// <param name="column">Zero-based starting column.</param>
    /// <returns>Zero-based column index of the previous word start.</returns>
    public int FindPreviousWordStart(string line, int column)
    {
        int i = Math.Clamp(column, 0, line.Length);
        while (i > 0 && Classify(line[i - 1]) == CharClass.Whitespace)
        {
            i--;
        }

        if (i == 0)
        {
            return 0;
        }

        CharClass cls = Classify(line[i - 1]);
        while (i > 0 && Classify(line[i - 1]) == cls)
        {
            i--;
        }

        return i;
    }

    /// <summary>
    /// Finds the next word boundary right of <paramref name="column"/>.
    /// </summary>
    /// <param name="line">Line text to scan.</param>
    /// <param name="column">Zero-based starting column.</param>
    /// <returns>Zero-based column index of the next word end.</returns>
    public int FindNextWordEnd(string line, int column)
    {
        int i = Math.Clamp(column, 0, line.Length);
        while (i < line.Length && Classify(line[i]) == CharClass.Whitespace)
        {
            i++;
        }

        if (i >= line.Length)
        {
            return line.Length;
        }

        CharClass cls = Classify(line[i]);
        while (i < line.Length && Classify(line[i]) == cls)
        {
            i++;
        }

        return i;
    }

    private static CharClass Classify(char ch)
    {
        if (char.IsWhiteSpace(ch))
        {
            return CharClass.Whitespace;
        }

        if (char.IsLetterOrDigit(ch) || ch == '_')
        {
            return CharClass.Word;
        }

        return CharClass.Punctuation;
    }

    private enum CharClass : byte
    {
        Whitespace = 0,
        Word = 1,
        Punctuation = 2,
    }
}
