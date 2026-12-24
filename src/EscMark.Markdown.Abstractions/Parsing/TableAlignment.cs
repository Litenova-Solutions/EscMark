namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// Horizontal alignment of a Markdown table column.
/// </summary>
public enum TableAlignment : byte
{
    /// <summary>Left-aligned column (default).</summary>
    Left = 0,

    /// <summary>Center-aligned column.</summary>
    Center = 1,

    /// <summary>Right-aligned column.</summary>
    Right = 2,
}
