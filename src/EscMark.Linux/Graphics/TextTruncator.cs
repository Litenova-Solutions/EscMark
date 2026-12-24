using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Pure monospace text truncation and document title formatting helpers.
/// </summary>
internal static class TextTruncator
{
    /// <summary>Truncates <paramref name="text"/> to fit within <paramref name="maxPixels"/> using monospace cell width.</summary>
    /// <param name="text">Source text.</param>
    /// <param name="maxPixels">Maximum horizontal pixel budget.</param>
    /// <param name="cellWidthPx">Monospace character cell width in physical pixels.</param>
    public static ReadOnlySpan<char> TruncateToWidth(string text, int maxPixels, int cellWidthPx)
    {
        int maxChars = Math.Max(1, maxPixels / Math.Max(1, cellWidthPx));
        return text.Length <= maxChars ? text.AsSpan() : text.AsSpan(0, maxChars);
    }

    /// <summary>Formats the active document display path with an unsaved marker when modified.</summary>
    /// <param name="document">Read-only open document view.</param>
    public static string FormatDocumentTitle(IOpenDocumentView document)
    {
        string path = document.DisplayFilePath;
        return document.IsDirty ? string.Concat(path, " [+]") : path;
    }
}
