using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// A single wrapped visual line in a laid-out Markdown document, stored compactly as a value type backed by a flat span arena.
/// </summary>
public readonly struct StyledLine
{
    private const byte FlagHasSourceOffset = 1 << 0;
    private const byte FlagHasSourceLine = 1 << 1;
    private const byte FlagHasBottomRule = 1 << 2;
    private const byte FlagHasCodeBlockId = 1 << 3;
    private const byte FlagHasImageId = 1 << 4;
    private const byte FlagIsCodeFrameLine = 1 << 5;
    private const byte FlagHasImageStripId = 1 << 6;
    private const byte FlagHasDiagramId = 1 << 7;

    private readonly ReadOnlyMemory<StyledSpan> _spans;
    private readonly int _sourceOffset;
    private readonly int _sourceLineNumber;
    private readonly int _regionId;
    private readonly byte _headingLevel;
    private readonly byte _flags;

    /// <summary>
    /// Shared empty visual line value.
    /// </summary>
    public static StyledLine Empty => default;

    /// <summary>
    /// Initializes a packed visual line entry.
    /// </summary>
    /// <param name="spans">Ordered styled spans arranged left to right.</param>
    /// <param name="sourceOffset">Optional zero-based UTF-16 character offset in the raw Markdown source.</param>
    /// <param name="headingLevel">Markdown heading level (1 to 6), or 0 for non-heading lines.</param>
    /// <param name="sourceLineNumber">Optional one-based Markdown source line number.</param>
    /// <param name="hasBottomRule">Whether a divider rule should follow this line.</param>
    /// <param name="codeBlockId">Optional typed code block identifier.</param>
    /// <param name="imageId">Optional typed image identifier.</param>
    /// <param name="isCodeFrameLine">Whether this line is a non-selectable code block frame row.</param>
    /// <param name="imageStripId">Optional typed horizontal image strip identifier.</param>
    /// <param name="diagramId">Optional typed diagram or display math identifier.</param>
    public StyledLine(
        ReadOnlyMemory<StyledSpan> spans,
        int? sourceOffset = null,
        byte headingLevel = 0,
        int? sourceLineNumber = null,
        bool hasBottomRule = false,
        CodeBlockId? codeBlockId = null,
        ImageId? imageId = null,
        bool isCodeFrameLine = false,
        ImageStripId? imageStripId = null,
        DiagramId? diagramId = null)
    {
        _spans = spans;
        _sourceOffset = sourceOffset ?? 0;
        _sourceLineNumber = sourceLineNumber ?? 0;
        _headingLevel = headingLevel;

        byte flags = 0;
        if (sourceOffset.HasValue)
        {
            flags |= FlagHasSourceOffset;
        }

        if (sourceLineNumber.HasValue)
        {
            flags |= FlagHasSourceLine;
        }

        if (hasBottomRule)
        {
            flags |= FlagHasBottomRule;
        }

        if (codeBlockId.HasValue)
        {
            flags |= FlagHasCodeBlockId;
            _regionId = codeBlockId.Value.Value;
        }
        else if (imageId.HasValue)
        {
            flags |= FlagHasImageId;
            _regionId = imageId.Value.Value;
        }
        else if (imageStripId.HasValue)
        {
            flags |= FlagHasImageStripId;
            _regionId = imageStripId.Value.Value;
        }
        else if (diagramId.HasValue)
        {
            flags |= FlagHasDiagramId;
            _regionId = diagramId.Value.Value;
        }
        else
        {
            _regionId = 0;
        }

        if (isCodeFrameLine)
        {
            flags |= FlagIsCodeFrameLine;
        }

        _flags = flags;
    }

    /// <summary>
    /// Ordered styled spans arranged left to right.
    /// </summary>
    public ReadOnlyMemory<StyledSpan> Spans
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _spans;
    }

    /// <summary>
    /// Zero-based UTF-16 character offset in the Markdown source where this line originates, or <see langword="null"/> if synthetic.
    /// </summary>
    public int? SourceOffset
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasSourceOffset) != 0 ? _sourceOffset : null;
    }

    /// <summary>
    /// Markdown heading level (1 to 6), or 0 for non-heading lines.
    /// </summary>
    public byte HeadingLevel
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _headingLevel;
    }

    /// <summary>
    /// One-based Markdown source line number for this line, or <see langword="null"/> for continuation or synthetic lines.
    /// </summary>
    public int? SourceLineNumber
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasSourceLine) != 0 ? _sourceLineNumber : null;
    }

    /// <summary>
    /// Gets whether a divider rule should follow this line (for top-level headings).
    /// </summary>
    public bool HasBottomRule
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasBottomRule) != 0;
    }

    /// <summary>
    /// Typed code block identifier when this line belongs to a framed code block, or <see langword="null"/> otherwise.
    /// </summary>
    public CodeBlockId? CodeBlockId
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasCodeBlockId) != 0 ? new CodeBlockId(_regionId) : null;
    }

    /// <summary>
    /// Typed image identifier on the anchor line emitted for a standalone image region, or <see langword="null"/> otherwise.
    /// </summary>
    public ImageId? ImageId
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasImageId) != 0 ? new ImageId(_regionId) : null;
    }

    /// <summary>
    /// Typed image strip identifier on the anchor line emitted for a horizontal badge or image strip, or <see langword="null"/> otherwise.
    /// </summary>
    public ImageStripId? ImageStripId
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasImageStripId) != 0 ? new ImageStripId(_regionId) : null;
    }

    /// <summary>
    /// Typed diagram identifier on the anchor line emitted for a Mermaid or display math region, or <see langword="null"/> otherwise.
    /// </summary>
    public DiagramId? DiagramId
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagHasDiagramId) != 0 ? new DiagramId(_regionId) : null;
    }

    /// <summary>
    /// Gets whether this line is the non-selectable top or bottom frame row of a code block.
    /// </summary>
    public bool IsCodeFrameLine
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (_flags & FlagIsCodeFrameLine) != 0;
    }

    /// <summary>
    /// Gets the total UTF-16 character count across all spans on this line without allocating.
    /// </summary>
    public int PlainTextLength
    {
        get
        {
            ReadOnlySpan<StyledSpan> spans = _spans.Span;
            int total = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                total += spans[i].Length;
            }

            return total;
        }
    }

    /// <summary>
    /// Copies the plain text of all spans on this line into <paramref name="destination"/> without allocating.
    /// </summary>
    /// <param name="destination">Caller-provided destination buffer at least <see cref="PlainTextLength"/> characters long.</param>
    /// <returns>The number of characters written.</returns>
    public int CopyPlainTextTo(Span<char> destination)
    {
        ReadOnlySpan<StyledSpan> spans = _spans.Span;
        int pos = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            ReadOnlySpan<char> text = spans[i].TextSpan;
            text.CopyTo(destination[pos..]);
            pos += text.Length;
        }

        return pos;
    }

    /// <summary>
    /// Concatenates the plain text of all spans on this line into a single string.
    /// </summary>
    /// <returns>The concatenated plain text.</returns>
    public string ExtractPlainText()
    {
        ReadOnlySpan<StyledSpan> spans = _spans.Span;
        if (spans.Length == 0)
        {
            return string.Empty;
        }

        if (spans.Length == 1)
        {
            return spans[0].Text;
        }

        return string.Create(PlainTextLength, _spans, static (dest, spanMem) =>
        {
            ReadOnlySpan<StyledSpan> s = spanMem.Span;
            int pos = 0;
            for (int i = 0; i < s.Length; i++)
            {
                ReadOnlySpan<char> text = s[i].TextSpan;
                text.CopyTo(dest[pos..]);
                pos += text.Length;
            }
        });
    }
}
