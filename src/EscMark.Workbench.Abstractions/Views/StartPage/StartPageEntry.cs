using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.StartPage;

/// <summary>
/// Layout geometry and display metadata for a recent file or folder entry on the Start Page.
/// </summary>
public sealed class StartPageEntry
{
    /// <summary>Absolute path of the recent file or workspace folder.</summary>
    public required string Path { get; init; }

    /// <summary>Short display name of the file or folder.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Parent directory path displayed as secondary context.</summary>
    public required string ParentDirectory { get; init; }

    /// <summary>Whether this entry represents a folder rather than a file.</summary>
    public required bool IsFolder { get; init; }

    /// <summary>Physical-pixel bounding rectangle of the interactive row.</summary>
    public required PaneRect Bounds { get; init; }
}
