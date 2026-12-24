namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Crisp pixel-aligned vector icons rendered inside chrome buttons without relying on external icon fonts.
/// </summary>
public enum ChromeIcon : byte
{
    /// <summary>Sidebar toggle icon.</summary>
    Sidebar = 0,

    /// <summary>Single-pane rendered preview icon.</summary>
    ViewPreview = 1,

    /// <summary>Side-by-side split view icon.</summary>
    ViewSplitHorizontal = 2,

    /// <summary>Top-and-bottom stacked split view icon.</summary>
    ViewSplitVertical = 3,

    /// <summary>Raw editor lines icon.</summary>
    ViewEditor = 4,

    /// <summary>Search lens icon.</summary>
    Search = 5,

    /// <summary>Hyperlink icon.</summary>
    Links = 6,

    /// <summary>Theme contrast icon.</summary>
    Theme = 7,

    /// <summary>Help question icon.</summary>
    Help = 8,

    /// <summary>Save indicator icon.</summary>
    Save = 9,

    /// <summary>Moon icon indicating switch to dark mode.</summary>
    DarkMode = 10,

    /// <summary>Sun icon indicating switch to light mode.</summary>
    LightMode = 11,

    /// <summary>Window minimize bar icon.</summary>
    WindowMinimize = 12,

    /// <summary>Window maximize square icon.</summary>
    WindowMaximize = 13,

    /// <summary>Window close cross icon.</summary>
    WindowClose = 14,

    /// <summary>Copy-to-clipboard overlapping pages icon.</summary>
    Copy = 15,

    /// <summary>Confirmation checkmark icon.</summary>
    Check = 16,

    /// <summary>Table alignment / formatting grid icon.</summary>
    TableFormat = 17,

    /// <summary>Upward chevron for previous search match.</summary>
    ChevronUp = 18,

    /// <summary>Downward chevron for next search match.</summary>
    ChevronDown = 19,
}
