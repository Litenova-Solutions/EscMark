namespace EscMark.Markdown.Abstractions.Parsing.Extensions;

/// <summary>
/// Controls which color theme displays an image based on URL fragment hints such as <c>#gh-dark-mode-only</c>.
/// </summary>
public enum ImageThemeVisibility : byte
{
    /// <summary>Visible in both light and dark themes.</summary>
    Always = 0,

    /// <summary>Visible only when a dark theme is active.</summary>
    DarkOnly = 1,

    /// <summary>Visible only when a light theme is active.</summary>
    LightOnly = 2,
}
