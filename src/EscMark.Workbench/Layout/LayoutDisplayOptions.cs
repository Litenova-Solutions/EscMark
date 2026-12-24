using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Layout;

/// <summary>
/// Active display options that affect workspace pane layout.
/// </summary>
internal sealed class LayoutDisplayOptions
{
    /// <summary>Active visual surface style.</summary>
    public required UiStyle Style { get; init; }

    /// <summary>Active document view mode.</summary>
    public required ViewMode ViewMode { get; init; }

    /// <summary>Whether the workspace file tree sidebar is visible.</summary>
    public required bool ShowFileTree { get; init; }

    /// <summary>Whether the top menu bar is visible.</summary>
    public required bool ShowMenuBar { get; init; }
}
