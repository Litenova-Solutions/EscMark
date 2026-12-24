using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Markdown.Styling;

/// <summary>
/// Semantic text styles calibrated for programming and markup syntax highlighting.
/// </summary>
internal static class SyntaxPalette
{
    internal static TextStyle Plain { get; } = new(ColorSlot.ForegroundPrimary);

    internal static TextStyle Keyword { get; } = new(ColorSlot.AccentOrange);

    internal static TextStyle Type { get; } = new(ColorSlot.AccentYellow);

    internal static TextStyle Interface { get; } = new(ColorSlot.AccentCyan);

    internal static TextStyle Method { get; } = new(ColorSlot.AccentBlue);

    internal static TextStyle Property { get; } = new(ColorSlot.AccentPurple);

    internal static TextStyle String { get; } = new(ColorSlot.AccentGreen);

    internal static TextStyle Escape { get; } = new(ColorSlot.AccentOrange);

    internal static TextStyle Number { get; } = new(ColorSlot.AccentCyan);

    internal static TextStyle Comment { get; } = new(ColorSlot.ForegroundMuted, Flags: TextStyleFlags.Italic);

    internal static TextStyle DocTag { get; } = new(ColorSlot.ForegroundSecondary, Flags: TextStyleFlags.Italic);

    internal static TextStyle Preprocessor { get; } = new(ColorSlot.AccentPurple);

    internal static TextStyle DiffAdd { get; } = new(ColorSlot.AccentGreen);

    internal static TextStyle DiffRemove { get; } = new(ColorSlot.AccentRed);

    internal static TextStyle DiffHeader { get; } = new(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold);
}
