using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Markdown.Layout.Blocks;

/// <summary>
/// Scans emitted <see cref="StyledLine"/> spans with <see cref="TextStyleFlags.InlineImage"/>
/// and records exact visual coordinates in <see cref="LayoutContext.InlineImages"/>.
/// </summary>
internal sealed class InlineImageRegionCollector
{
    internal static void CollectFromRange(
        List<StyledLine> lines,
        int startLineIndex,
        IReadOnlyList<InlineImageEntry> entries,
        LayoutContext context)
    {
        if (entries.Count == 0 || startLineIndex >= lines.Count)
        {
            return;
        }

        int entryIdx = 0;
        for (int lineIdx = startLineIndex; lineIdx < lines.Count && entryIdx < entries.Count; lineIdx++)
        {
            ReadOnlySpan<StyledSpan> spans = lines[lineIdx].Spans.Span;
            int col = 0;
            for (int s = 0; s < spans.Length && entryIdx < entries.Count; s++)
            {
                StyledSpan span = spans[s];
                if (span.Style.Flags.HasFlag(TextStyleFlags.InlineImage))
                {
                    InlineImageEntry entry = entries[entryIdx++];
                    context.InlineImages.Add(new InlineImageRegion
                    {
                        Id = new InlineImageId(context.InlineImages.Count),
                        VisualLineIndex = lineIdx,
                        StartColumn = col,
                        ColumnSpan = Math.Max(1, span.Length),
                        Source = entry.Source,
                        DarkSource = entry.DarkSource,
                        LightSource = entry.LightSource,
                        AltText = entry.AltText,
                        LinkTarget = entry.LinkTarget,
                        PreferredWidthPx = entry.PreferredWidthPx,
                        PreferredHeightPx = entry.PreferredHeightPx,
                        WidthPercent = entry.WidthPercent,
                        ThemeVisibility = entry.ThemeVisibility,
                        SourceOffset = entry.SourceOffset,
                    });
                }

                col += span.Length;
            }
        }
    }
}
