namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Read-only view of a line-indexed UTF-16 text buffer and its coordinate mapping helpers.
/// </summary>
public interface IReadOnlyTextBuffer
{
    /// <summary>Line ending sequence preserved on serialization.</summary>
    LineEnding LineEnding { get; }

    /// <summary>Read-only view of all lines in the buffer (always at least one line).</summary>
    IReadOnlyList<string> Lines { get; }

    /// <summary>Number of lines in the buffer.</summary>
    int LineCount { get; }

    /// <summary>Monotonic edit version incremented on every text mutation.</summary>
    int Version { get; }

    /// <summary>Serializes the buffer back to a string using its preserved <see cref="LineEnding"/>.</summary>
    string GetText();

    /// <summary>Computes the exact UTF-16 character offset of <paramref name="lineIndex"/> in the exported text.</summary>
    /// <param name="lineIndex">Zero-based logical line index.</param>
    int GetLineOffset(int lineIndex);

    /// <summary>Computes the exact UTF-16 character offset of <paramref name="position"/> in the exported text.</summary>
    /// <param name="position">Logical position to convert.</param>
    int GetCharacterOffset(TextPosition position);

    /// <summary>Maps a UTF-16 character offset in the exported text back to a <see cref="TextPosition"/>.</summary>
    /// <param name="charOffset">Zero-based UTF-16 offset.</param>
    TextPosition GetPositionFromOffset(int charOffset);

    /// <summary>Clamps an arbitrary position to valid buffer bounds.</summary>
    /// <param name="position">Position to clamp.</param>
    TextPosition ClampPosition(TextPosition position);
}
