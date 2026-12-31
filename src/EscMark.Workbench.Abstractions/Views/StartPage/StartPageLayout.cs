namespace EscMark.Workbench.Abstractions.Views.StartPage;

/// <summary>
/// Computed layout snapshot for the Start Page displayed when no workspace is open.
/// </summary>
public sealed class StartPageLayout
{
    /// <summary>Shared empty layout when the Start Page is inactive.</summary>
    public static StartPageLayout Empty { get; } = new()
    {
        HasWorkspace = false,
        Actions = [],
        RecentFiles = [],
        RecentFolders = [],
    };

    /// <summary>Whether a workspace folder is currently open.</summary>
    public required bool HasWorkspace { get; init; }

    /// <summary>Primary action buttons shown on the Start Page.</summary>
    public required IReadOnlyList<StartPageButton> Actions { get; init; }

    /// <summary>Recent file entries laid out on the Start Page.</summary>
    public required IReadOnlyList<StartPageEntry> RecentFiles { get; init; }

    /// <summary>Recent folder entries laid out on the Start Page.</summary>
    public required IReadOnlyList<StartPageEntry> RecentFolders { get; init; }

    /// <summary>Zero-based keyboard selection index across recent entries, or <c>-1</c> if none.</summary>
    public int SelectedEntryIndex { get; init; } = -1;
}
