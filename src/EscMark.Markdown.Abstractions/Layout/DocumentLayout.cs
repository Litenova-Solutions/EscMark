using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Layout.Regions;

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
        LineMemory = ReadOnlyMemory<StyledLine>.Empty,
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
    /// Contiguous memory slice over <see cref="Lines"/> for zero-overhead span indexing on hot paths.
    /// </summary>
    public ReadOnlyMemory<StyledLine> LineMemory { get; init; }

    /// <summary>
    /// Zero-overhead span over <see cref="Lines"/>.
    /// </summary>
    public ReadOnlySpan<StyledLine> LineSpan
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => LineMemory.Span;
    }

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
    /// Horizontal flowing badge and inline image strip regions located within <see cref="Lines"/>.
    /// </summary>
    public IReadOnlyList<ImageStripRegion> ImageStrips { get; init; } = [];

    /// <summary>
    /// Inline image and linked badge regions embedded inside headings, paragraphs, list items, and table cells.
    /// </summary>
    public IReadOnlyList<InlineImageRegion> InlineImages { get; init; } = [];

    /// <summary>
    /// Diagram and display math regions located within <see cref="Lines"/>.
    /// </summary>
    public IReadOnlyList<DiagramRegion> Diagrams { get; init; } = [];

    /// <summary>
    /// Collapsible HTML <c>&lt;details&gt;</c> sections located within <see cref="Lines"/>.
    /// </summary>
    public IReadOnlyList<DetailsRegion> DetailsSections { get; init; } = [];

    /// <summary>
    /// GitHub-style blockquote alert regions located within <see cref="Lines"/>.
    /// </summary>
    public IReadOnlyList<CalloutRegion> Callouts { get; init; } = [];

    /// <summary>
    /// Interactive GFM task list checkbox regions located within <see cref="Lines"/>.
    /// </summary>
    public IReadOnlyList<TaskCheckboxRegion> TaskCheckboxes { get; init; } = [];

    /// <summary>
    /// Document heading outline entries with level, plain title, visual line index, source line, and anchor slug.
    /// </summary>
    public IReadOnlyList<DocumentHeading> Headings { get; init; } = [];

    /// <summary>
    /// Finds the diagram region with the specified <paramref name="id"/>, or <see langword="null"/> if not present.
    /// </summary>
    /// <param name="id">Typed diagram identifier to look up.</param>
    /// <returns>The matching <see cref="DiagramRegion"/>, or <see langword="null"/>.</returns>
    public DiagramRegion? FindDiagram(DiagramId id)
    {
        if ((uint)id.Value < (uint)Diagrams.Count && Diagrams[id.Value].Id == id)
        {
            return Diagrams[id.Value];
        }

        for (int i = 0; i < Diagrams.Count; i++)
        {
            if (Diagrams[i].Id == id)
            {
                return Diagrams[i];
            }
        }

        return null;
    }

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
    /// Finds the nearest heading visual line strictly after or before <paramref name="currentVisualLine"/> in O(log H) time.
    /// </summary>
    /// <param name="currentVisualLine">Reference zero-based visual line index.</param>
    /// <param name="forward"><see langword="true"/> to search forward for the next heading; <see langword="false"/> to search backward.</param>
    /// <returns>The visual line index of the adjacent heading, or <see langword="null"/> if none exists.</returns>
    public int? FindAdjacentHeading(int currentVisualLine, bool forward)
    {
        int count = HeadingLineIndices.Count;
        if (count == 0)
        {
            return null;
        }

        int lo = 0;
        int hi = count;
        if (forward)
        {
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (HeadingLineIndices[mid] <= currentVisualLine)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            return lo < count ? HeadingLineIndices[lo] : null;
        }

        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (HeadingLineIndices[mid] < currentVisualLine)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo > 0 ? HeadingLineIndices[lo - 1] : null;
    }
}
