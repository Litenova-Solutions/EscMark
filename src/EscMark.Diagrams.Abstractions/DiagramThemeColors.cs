namespace EscMark.Diagrams.Abstractions;

/// <summary>
/// Semantic color palette used when rendering diagrams and display math to SVG.
/// </summary>
public sealed class DiagramThemeColors
{
    /// <summary>
    /// Gets the canvas background color.
    /// </summary>
    public required DiagramColor Background { get; init; }

    /// <summary>
    /// Gets the default node and card surface fill color.
    /// </summary>
    public required DiagramColor Surface { get; init; }

    /// <summary>
    /// Gets the default border and connector stroke color.
    /// </summary>
    public required DiagramColor Border { get; init; }

    /// <summary>
    /// Gets the primary foreground text color.
    /// </summary>
    public required DiagramColor TextPrimary { get; init; }

    /// <summary>
    /// Gets the secondary foreground text color for labels and subtitles.
    /// </summary>
    public required DiagramColor TextSecondary { get; init; }

    /// <summary>
    /// Gets the primary accent color for highlights and key elements.
    /// </summary>
    public required DiagramColor AccentPrimary { get; init; }

    /// <summary>
    /// Gets the secondary accent color for contrasting elements.
    /// </summary>
    public required DiagramColor AccentSecondary { get; init; }

    /// <summary>
    /// Gets the semantic success accent color.
    /// </summary>
    public required DiagramColor AccentSuccess { get; init; }

    /// <summary>
    /// Gets the semantic warning accent color.
    /// </summary>
    public required DiagramColor AccentWarning { get; init; }

    /// <summary>
    /// Gets the semantic danger accent color.
    /// </summary>
    public required DiagramColor AccentDanger { get; init; }

    /// <summary>
    /// Gets a value indicating whether the theme is a dark palette.
    /// </summary>
    public required bool IsDark { get; init; }

    /// <summary>
    /// Gets a default dark palette suitable for dark editor surfaces.
    /// </summary>
    public static DiagramThemeColors DefaultDark { get; } = new()
    {
        Background = new DiagramColor(0x1E, 0x1F, 0x22),
        Surface = new DiagramColor(0x2B, 0x2D, 0x30),
        Border = new DiagramColor(0x4E, 0x51, 0x57),
        TextPrimary = new DiagramColor(0xBC, 0xBE, 0xC4),
        TextSecondary = new DiagramColor(0x8C, 0x8F, 0x97),
        AccentPrimary = new DiagramColor(0x56, 0x9C, 0xD6),
        AccentSecondary = new DiagramColor(0xC5, 0x86, 0xC0),
        AccentSuccess = new DiagramColor(0x6A, 0xAB, 0x73),
        AccentWarning = new DiagramColor(0xD7, 0xBA, 0x7D),
        AccentDanger = new DiagramColor(0xF7, 0x54, 0x64),
        IsDark = true
    };

    /// <summary>
    /// Gets a default light palette suitable for light editor surfaces.
    /// </summary>
    public static DiagramThemeColors DefaultLight { get; } = new()
    {
        Background = new DiagramColor(0xFF, 0xFF, 0xFF),
        Surface = new DiagramColor(0xF5, 0xF7, 0xFA),
        Border = new DiagramColor(0xC9, 0xCD, 0xD4),
        TextPrimary = new DiagramColor(0x1F, 0x23, 0x28),
        TextSecondary = new DiagramColor(0x59, 0x63, 0x6E),
        AccentPrimary = new DiagramColor(0x09, 0x69, 0xDA),
        AccentSecondary = new DiagramColor(0x82, 0x50, 0xDF),
        AccentSuccess = new DiagramColor(0x1A, 0x7F, 0x37),
        AccentWarning = new DiagramColor(0x9A, 0x67, 0x00),
        AccentDanger = new DiagramColor(0xCF, 0x22, 0x2E),
        IsDark = false
    };
}
