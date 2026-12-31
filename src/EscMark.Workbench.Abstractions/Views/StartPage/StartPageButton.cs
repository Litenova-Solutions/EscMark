using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.StartPage;

/// <summary>
/// Layout geometry and label metadata for a primary action button on the Start Page.
/// </summary>
public sealed class StartPageButton
{
    /// <summary>Action invoked when the button is clicked or triggered.</summary>
    public required StartPageAction Action { get; init; }

    /// <summary>Display label rendered on the button.</summary>
    public required string Label { get; init; }

    /// <summary>Keyboard shortcut hint displayed alongside the label.</summary>
    public required string Shortcut { get; init; }

    /// <summary>Physical-pixel bounding rectangle of the button.</summary>
    public required PaneRect Bounds { get; init; }
}
