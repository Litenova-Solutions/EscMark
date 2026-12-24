namespace EscMark.Workbench.Abstractions.Views.Finding;

/// <summary>
/// Read-only view of the floating Find Bar state, query options, computed layout, and search match sets.
/// </summary>
public interface IFindBarView
{
    /// <summary>Whether the floating Find Bar is currently open.</summary>
    bool IsOpen { get; }

    /// <summary>Whether keyboard text input is currently focused on the Find Bar query box.</summary>
    bool IsInputFocused { get; }

    /// <summary>Whether an active search query is currently applied to the open document.</summary>
    bool IsActive { get; }

    /// <summary>Current search query text.</summary>
    string Query { get; }

    /// <summary>Whether search matching is case-sensitive.</summary>
    bool MatchCase { get; }

    /// <summary>Search matches computed against rendered Preview lines.</summary>
    SearchResultSet PreviewMatches { get; }

    /// <summary>Search matches computed against raw editor lines.</summary>
    SearchResultSet EditorMatches { get; }

    /// <summary>Physical-pixel layout geometry of the floating Find Bar.</summary>
    FindBarLayout Layout { get; }
}
