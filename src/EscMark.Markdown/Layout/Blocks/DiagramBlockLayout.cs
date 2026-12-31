using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout.Blocks;

/// <summary>
/// Lays out <see cref="MarkdownBlock.Diagram"/> blocks as anchor lines and records their <see cref="DiagramRegion"/> entries.
/// </summary>
internal sealed class DiagramBlockLayout : IBlockLayout
{
    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is not MarkdownBlock.Diagram diagram)
        {
            return;
        }

        DiagramId id = new(context.Diagrams.Count);
        int visualLineIndex = output.Count;
        int bqCols = diagram.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        ReadOnlyMemory<StyledSpan> bqOnlySpans = context.BuildBlockquoteOnlySpans(diagram.BlockquoteDepth);

        output.Add(new StyledLine(
            bqOnlySpans,
            diagram.SourceOffset,
            headingLevel: 0,
            sourceLineNumber: diagram.SourceLine,
            diagramId: id));

        context.Diagrams.Add(new DiagramRegion
        {
            Id = id,
            Kind = diagram.Kind,
            LanguageLabel = diagram.LanguageLabel,
            RawSource = diagram.RawSource,
            VisualLineIndex = visualLineIndex,
            SourceLineNumber = diagram.SourceLine,
            BlockquoteColumns = bqCols,
            SourceOffset = diagram.SourceOffset,
            FallbackLines = diagram.FallbackLines,
        });
    }
}
