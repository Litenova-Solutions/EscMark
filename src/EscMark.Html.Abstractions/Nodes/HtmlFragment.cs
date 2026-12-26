namespace EscMark.Html.Abstractions.Nodes;

/// <summary>
/// Immutable parsed representation of an HTML fragment retaining its source slice and top-level nodes.
/// </summary>
public sealed class HtmlFragment
{
    /// <summary>
    /// Gets an empty HTML fragment containing no nodes.
    /// </summary>
    public static HtmlFragment Empty { get; } = new()
    {
        Source = ReadOnlyMemory<char>.Empty,
        Nodes = [],
    };

    /// <summary>
    /// Original character memory slice from which this fragment was parsed.
    /// </summary>
    public required ReadOnlyMemory<char> Source { get; init; }

    /// <summary>
    /// Ordered top-level nodes within the fragment.
    /// </summary>
    public required IReadOnlyList<HtmlNode> Nodes { get; init; }
}
