namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Visual surface style for workspace panes and chrome.
/// </summary>
public enum UiStyle : byte
{
    /// <summary>Sleek edge-to-edge panes separated by crisp 1px hairline dividers and slim header strips.</summary>
    Flat = 0,

    /// <summary>Soft floating rounded pane islands separated by calm canvas gaps.</summary>
    Islands = 1,

    /// <summary>Classic terminal UI with thick box-drawing pane frames, embedded border titles, and heavy borders.</summary>
    ClassicTui = 2,

    /// <summary>Monochrome shadcn/ui-inspired surface style with crisp bordered cards, badge headers, pill tabs, and high-contrast primary actions.</summary>
    Shadcn = 3,
}
