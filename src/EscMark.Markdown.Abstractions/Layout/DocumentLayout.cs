namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Width-dependent visual layout produced by <see cref="IMarkdownDocument.CreateLayout"/> for a specific column width.
/// </summary>
public sealed class DocumentLayout
{
    /// <summary>
    /// Shared empty document layout.
    /// </summary>
    public static DocumentLayout Empty { get; } = new()
    {
        MaxColumns = 0,
        Lines = [],
        BlockLineStarts = [],
        HeadingLineIndices = [],
        CodeBlocks = [],
    };

    /// <summary>
    /// Target column width used to wrap the document.
    /// </summary>
    public required int MaxColumns { get; init; }

    /// <summary>
    /// Final visual lines ready for rendering and text selection.
    /// </summary>
    public required IReadOnlyList<StyledLine> Lines { get; init; }

    /// <summary>
    /// Starting visual line index for each parsed block.
    /// </summary>
    public required IReadOnlyList<int> BlockLineStarts { get; init; }

    /// <summary>
    /// Sorted visual line indices of headings within <see cref="Lines"/>.
    /// </summary>
    public required IReadOnlyList<int> HeadingLineIndices { get; init; }

    /// <summary>
    /// Framed code block regions located within <see cref="Lines"/>.
    /// </summary>
    public required IReadOnlyList<CodeBlockRegion> CodeBlocks { get; init; }

    /// <summary>
    /// Standalone image regions located within <see cref="Lines"/>.
    /// </summary>
    public IReadOnlyList<ImageRegion> Images { get; init; } = [];

    /// <summary>
    /// Finds the code block region with the specified <paramref name="id"/>, or <see langword="null"/> if not present.
    /// </summary>
    /// <param name="id">Typed code block identifier to look up.</param>
    /// <returns>The matching <see cref="CodeBlockRegion"/>, or <see langword="null"/>.</returns>
    public CodeBlockRegion? FindCodeBlock(CodeBlockId id)
    {
        if ((uint)id.Value < (uint)CodeBlocks.Count && CodeBlocks[id.Value].Id == id)
        {
            return CodeBlocks[id.Value];
        }

        for (int i = 0; i < CodeBlocks.Count; i++)
        {
            if (CodeBlocks[i].Id == id)
            {
                return CodeBlocks[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the image region with the specified <paramref name="id"/>, or <see langword="null"/> if not present.
    /// </summary>
    /// <param name="id">Typed image identifier to look up.</param>
    /// <returns>The matching <see cref="ImageRegion"/>, or <see langword="null"/>.</returns>
    public ImageRegion? FindImage(ImageId id)
    {
        if ((uint)id.Value < (uint)Images.Count && Images[id.Value].Id == id)
        {
            return Images[id.Value];
        }

        for (int i = 0; i < Images.Count; i++)
        {
            if (Images[i].Id == id)
            {
                return Images[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the nearest heading visual line strictly after or before <paramref name="currentVisualLine"/>.
    /// </summary>
    /// <param name="currentVisualLine">Reference zero-based visual line index.</param>
    /// <param name="forward"><see langword="true"/> to search forward for the next heading; <see langword="false"/> to search backward.</param>
    /// <returns>The visual line index of the adjacent heading, or <see langword="null"/> if none exists.</returns>
    public int? FindAdjacentHeading(int currentVisualLine, bool forward)
    {
        if (forward)
        {
            for (int i = 0; i < HeadingLineIndices.Count; i++)
            {
                if (HeadingLineIndices[i] > currentVisualLine)
                {
                    return HeadingLineIndices[i];
                }
            }

            return null;
        }

        for (int i = HeadingLineIndices.Count - 1; i >= 0; i--)
        {
            if (HeadingLineIndices[i] < currentVisualLine)
            {
                return HeadingLineIndices[i];
            }
        }

        return null;
    }
}
