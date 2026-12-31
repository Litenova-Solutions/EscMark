using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Document.Tabs;

/// <summary>
/// Display metadata and physical-pixel geometry for a single open document tab.
/// </summary>
public sealed class DocumentTabInfo
{
    /// <summary>Zero-based index of this tab in the open document strip.</summary>
    public required int Index { get; init; }

    /// <summary>Short title shown on the tab label.</summary>
    public required string Title { get; init; }

    /// <summary>Display path suitable for tooltips and disambiguation.</summary>
    public required string DisplayPath { get; init; }

    /// <summary>Whether the tab has unsaved edits.</summary>
    public required bool IsDirty { get; init; }

    /// <summary>Whether this tab is currently active.</summary>
    public required bool IsActive { get; init; }

    /// <summary>Whether this tab represents an unsaved untitled buffer.</summary>
    public required bool IsUntitled { get; init; }

    /// <summary>Physical-pixel bounding rectangle of the tab.</summary>
    public required PaneRect Bounds { get; init; }

    /// <summary>Physical-pixel bounding rectangle of the tab close button.</summary>
    public required PaneRect CloseButtonBounds { get; init; }
}
