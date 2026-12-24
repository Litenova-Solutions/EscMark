namespace EscMark.Workbench.Abstractions.Views.Finding;

/// <summary>
/// Immutable search match collection and active selection for a single <see cref="SearchTarget"/>.
/// </summary>
public sealed class SearchResultSet
{
    /// <summary>Target pane whose coordinates <see cref="Matches"/> use.</summary>
    public required SearchTarget Target { get; init; }

    /// <summary>Ordered matches found within the target document.</summary>
    public required IReadOnlyList<SearchMatch> Matches { get; init; }

    /// <summary>Zero-based index of the active match inside <see cref="Matches"/>, or <c>-1</c> when empty.</summary>
    public required int ActiveIndex { get; init; }

    /// <summary>Whether the result set contains no matches.</summary>
    public bool IsEmpty => Matches.Count == 0;

    /// <summary>Returns the currently highlighted match, or <see langword="null"/> when none is active.</summary>
    public SearchMatch? ActiveMatch
        => ActiveIndex >= 0 && ActiveIndex < Matches.Count ? Matches[ActiveIndex] : null;

    /// <summary>Creates an empty result set for <paramref name="target"/>.</summary>
    /// <param name="target">Target pane.</param>
    public static SearchResultSet Empty(SearchTarget target) => new()
    {
        Target = target,
        Matches = [],
        ActiveIndex = -1,
    };
}
