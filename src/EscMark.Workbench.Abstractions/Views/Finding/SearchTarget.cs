namespace EscMark.Workbench.Abstractions.Views.Finding;

/// <summary>
/// Identifies which document pane a search result set belongs to.
/// </summary>
public enum SearchTarget : byte
{
    /// <summary>Rendered Markdown preview lines.</summary>
    Preview = 0,

    /// <summary>Raw Markdown editor buffer lines.</summary>
    Editor = 1,
}
