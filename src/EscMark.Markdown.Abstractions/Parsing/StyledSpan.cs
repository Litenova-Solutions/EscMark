using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A compact contiguous run of text sharing a semantic <see cref="TextStyle"/>, optional hyperlink target, and optional UTF-16 source range.
/// Backed by <see cref="ReadOnlyMemory{T}"/> so slices avoid allocating intermediate strings.
/// </summary>
public readonly struct StyledSpan : IEquatable<StyledSpan>
{
    private readonly int _sourceStart;
    private readonly int _sourceLength;

    /// <summary>
    /// Initializes a styled span backed by a <see cref="string"/>.
    /// </summary>
    /// <param name="text">The text content of the span.</param>
    /// <param name="style">The semantic color and decoration style.</param>
    /// <param name="linkTarget">The target URL or relative path if this span belongs to a hyperlink.</param>
    /// <param name="source">Exact UTF-16 range in the raw Markdown source, or <see langword="null"/> for synthetic spans.</param>
    public StyledSpan(
        string text,
        TextStyle style,
        string? linkTarget = null,
        SourceRange? source = null)
        : this((text ?? string.Empty).AsMemory(), style, linkTarget, source)
    {
    }

    /// <summary>
    /// Initializes a styled span backed by a zero-allocation <see cref="ReadOnlyMemory{T}"/> slice.
    /// </summary>
    /// <param name="content">The character slice backing this span.</param>
    /// <param name="style">The semantic color and decoration style.</param>
    /// <param name="linkTarget">The target URL or relative path if this span belongs to a hyperlink.</param>
    /// <param name="source">Exact UTF-16 range in the raw Markdown source, or <see langword="null"/> for synthetic spans.</param>
    public StyledSpan(
        ReadOnlyMemory<char> content,
        TextStyle style,
        string? linkTarget = null,
        SourceRange? source = null)
    {
        Content = content;
        Style = style;
        LinkTarget = linkTarget;
        if (source is { } src)
        {
            _sourceStart = src.Start;
            _sourceLength = src.Length;
        }
        else
        {
            _sourceStart = -1;
            _sourceLength = 0;
        }
    }

    /// <summary>
    /// Zero-allocation character memory slice backing this span.
    /// </summary>
    public ReadOnlyMemory<char> Content { get; }

    /// <summary>
    /// The semantic color and decoration style.
    /// </summary>
    public TextStyle Style { get; }

    /// <summary>
    /// The target URL or relative path if this span belongs to a hyperlink.
    /// </summary>
    public string? LinkTarget { get; }

    /// <summary>
    /// Exact UTF-16 range in the raw Markdown source, or <see langword="null"/> for synthetic spans.
    /// </summary>
    public SourceRange? Source
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _sourceStart >= 0 ? new SourceRange(_sourceStart, _sourceLength) : null;
    }

    /// <summary>
    /// Gets a zero-allocation <see cref="ReadOnlySpan{T}"/> view of the span text.
    /// </summary>
    public ReadOnlySpan<char> TextSpan
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Content.Span;
    }

    /// <summary>
    /// Gets the UTF-16 character length of the span without materializing a string.
    /// </summary>
    public int Length
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Content.Length;
    }

    /// <summary>
    /// Gets the span text as a <see cref="string"/>, returning the underlying string directly when the slice covers it completely.
    /// </summary>
    public string Text
    {
        get
        {
            if (Content.IsEmpty)
            {
                return string.Empty;
            }

            if (MemoryMarshal.TryGetString(Content, out string? backing, out int start, out int length)
                && start == 0
                && length == backing.Length)
            {
                return backing;
            }

            return Content.ToString();
        }
    }

    /// <summary>
    /// Returns a sub-slice of this span without allocating a new string.
    /// </summary>
    /// <param name="start">Zero-based character offset within this span.</param>
    /// <param name="length">Number of UTF-16 characters to include.</param>
    /// <param name="source">Optional updated source range for the sliced span.</param>
    /// <returns>A sliced <see cref="StyledSpan"/> preserving style and link target.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public StyledSpan Slice(int start, int length, SourceRange? source = null)
        => new(Content.Slice(start, length), Style, LinkTarget, source);

    /// <summary>
    /// Returns a copy of this span with an updated <see cref="Source"/> range.
    /// </summary>
    /// <param name="source">New source range.</param>
    /// <returns>A copy of this span with <paramref name="source"/> applied.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public StyledSpan WithSource(SourceRange? source)
        => new(Content, Style, LinkTarget, source);

    /// <inheritdoc />
    public bool Equals(StyledSpan other)
        => Style == other.Style
           && _sourceStart == other._sourceStart
           && _sourceLength == other._sourceLength
           && string.Equals(LinkTarget, other.LinkTarget, StringComparison.Ordinal)
           && Content.Span.SequenceEqual(other.Content.Span);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is StyledSpan other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(string.GetHashCode(Content.Span, StringComparison.Ordinal), Style, LinkTarget, _sourceStart, _sourceLength);

    /// <summary>Determines whether two styled spans are equal by value.</summary>
    public static bool operator ==(StyledSpan left, StyledSpan right) => left.Equals(right);

    /// <summary>Determines whether two styled spans differ by value.</summary>
    public static bool operator !=(StyledSpan left, StyledSpan right) => !left.Equals(right);
}
