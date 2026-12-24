using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Shared styled line renderer used by both the preview pane and fenced code blocks to draw synced highlights, selections, search matches, and spans.
/// </summary>
internal sealed class StyledLineRenderer
{
    /// <summary>
    /// Draws a single <see cref="StyledLine"/> with optional cross-pane sync highlights, column selection, search match overlays, and horizontal scroll offset.
    /// </summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="line">Styled line to render.</param>
    /// <param name="lineIndex">Zero-based visual line index.</param>
    /// <param name="originX">Unscrolled horizontal text start coordinate in physical pixels.</param>
    /// <param name="topY">Top coordinate of the line cell in physical pixels.</param>
    /// <param name="cellWidthPx">Character cell advance width in physical pixels.</param>
    /// <param name="textBoxHeightPx">Height of the line highlight/background box in physical pixels.</param>
    /// <param name="horizontalScrollPx">Horizontal scroll offset applied when rendering scrollable code lines.</param>
    /// <param name="scaledHeadingLevel">Optional scaled heading level (1 to 3).</param>
    /// <param name="syncedSourceRange">Optional raw source range highlighted from the sibling pane.</param>
    /// <param name="selection">Optional column selection range on this line.</param>
    /// <param name="searchResults">Optional active search match set.</param>
    /// <param name="hoveredLinkUrl">Optional hovered hyperlink URL for underline highlighting.</param>
    /// <param name="syncAccentBarX">Optional X coordinate for a vertical left sync accent bar when any span overlaps <paramref name="syncedSourceRange"/>.</param>
    public bool DrawLine(
        PaintContext ctx,
        StyledLine line,
        int lineIndex,
        float originX,
        float topY,
        int cellWidthPx,
        int textBoxHeightPx,
        float horizontalScrollPx = 0f,
        byte scaledHeadingLevel = 0,
        SourceRange? syncedSourceRange = null,
        ColumnRange? selection = null,
        SearchResultSet? searchResults = null,
        string? hoveredLinkUrl = null,
        int? syncAccentBarX = null)
    {
        float drawX = originX - horizontalScrollPx;
        bool hasSyncedMatch = DrawSyncedHighlights(ctx, line, syncedSourceRange, drawX, topY, cellWidthPx, textBoxHeightPx);

        if (hasSyncedMatch && syncAccentBarX is { } barX)
        {
            ctx.Batch.AddRect(barX, topY, 3, textBoxHeightPx, ctx.Palette[ColorSlot.AccentBlue].WithAlpha(200));
        }

        if (selection is { IsEmpty: false } sel)
        {
            int maxCols = Math.Max(line.PlainTextLength, sel.StartColumn + 1);
            int clampedEnd = Math.Min(sel.EndColumn, maxCols);
            int clampedLen = clampedEnd - sel.StartColumn;
            if (clampedLen > 0)
            {
                ctx.Batch.AddRect(
                    drawX + (sel.StartColumn * cellWidthPx),
                    topY,
                    clampedLen * cellWidthPx,
                    textBoxHeightPx,
                    ctx.Palette.TextSelectionTint);
            }
        }

        DrawSearchMatches(ctx, lineIndex, searchResults, drawX, topY, cellWidthPx, textBoxHeightPx);
        DrawSpans(ctx, line, drawX, topY, textBoxHeightPx, scaledHeadingLevel, syncedSourceRange, selection, hoveredLinkUrl);
        return hasSyncedMatch;
    }

    /// <summary>Computes the local column range of <paramref name="span"/> that overlaps <paramref name="sourceRange"/>.</summary>
    /// <param name="span">Styled text span carrying optional source range metadata.</param>
    /// <param name="sourceRange">Target UTF-16 source range.</param>
    public static ColumnRange? GetOverlapColumns(StyledSpan span, SourceRange sourceRange)
    {
        if (span.Source is not { } src || src.Start < 0 || src.Length <= 0 || span.Text.Length == 0 || sourceRange.IsEmpty)
        {
            return null;
        }

        int ovStart = Math.Max(src.Start, sourceRange.Start);
        int ovEnd = Math.Min(src.End, sourceRange.End);
        if (ovEnd <= ovStart)
        {
            return null;
        }

        int localStart;
        int localEnd;
        if (src.Length == span.Text.Length)
        {
            localStart = ovStart - src.Start;
            localEnd = ovEnd - src.Start;
        }
        else
        {
            localStart = ((ovStart - src.Start) * span.Text.Length) / src.Length;
            localEnd = Math.Max(localStart + 1, ((ovEnd - src.Start) * span.Text.Length) / src.Length);
        }

        localStart = Math.Clamp(localStart, 0, span.Text.Length);
        localEnd = Math.Clamp(localEnd, localStart, span.Text.Length);
        return localEnd > localStart ? new ColumnRange(localStart, localEnd) : null;
    }

    private static bool DrawSyncedHighlights(
        PaintContext ctx,
        StyledLine line,
        SourceRange? syncedSourceRange,
        float drawX,
        float topY,
        int cellWidthPx,
        int textBoxHeightPx)
    {
        if (syncedSourceRange is not { IsEmpty: false } sync)
        {
            return false;
        }

        bool hasMatch = false;
        int col = 0;
        IReadOnlyList<StyledSpan> spans = line.Spans;
        for (int i = 0; i < spans.Count; i++)
        {
            StyledSpan span = spans[i];
            if (GetOverlapColumns(span, sync) is { } overlap)
            {
                hasMatch = true;
                ctx.Batch.AddRect(
                    drawX + ((col + overlap.StartColumn) * cellWidthPx),
                    topY,
                    overlap.Length * cellWidthPx,
                    textBoxHeightPx,
                    ctx.Palette[ColorSlot.AccentBlue].WithAlpha(92));
            }

            col += span.Text.Length;
        }

        return hasMatch;
    }

    private static void DrawSearchMatches(
        PaintContext ctx,
        int lineIndex,
        SearchResultSet? searchResults,
        float drawX,
        float topY,
        int cellWidthPx,
        int textBoxHeightPx)
    {
        if (searchResults is not { IsEmpty: false } results)
        {
            return;
        }

        SearchMatch? active = results.ActiveMatch;
        IReadOnlyList<SearchMatch> matches = results.Matches;
        for (int i = 0; i < matches.Count; i++)
        {
            SearchMatch match = matches[i];
            if (match.Line != lineIndex)
            {
                continue;
            }

            bool isCurrent = active is { } cur && cur == match;
            RgbaColor fill = isCurrent
                ? ctx.Palette[ColorSlot.AccentOrange].WithAlpha(115)
                : ctx.Palette.SearchMatchTint;
            ctx.Batch.AddRect(drawX + (match.StartColumn * cellWidthPx), topY, match.Length * cellWidthPx, textBoxHeightPx, fill);
        }
    }

    private static void DrawSpans(
        PaintContext ctx,
        StyledLine line,
        float drawX,
        float topY,
        int textBoxHeightPx,
        byte scaledHeadingLevel,
        SourceRange? syncedSourceRange,
        ColumnRange? selection,
        string? hoveredLinkUrl)
    {
        float x = drawX;
        int colCursor = 0;
        IReadOnlyList<StyledSpan> spans = line.Spans;
        for (int i = 0; i < spans.Count; i++)
        {
            StyledSpan span = spans[i];
            TextStyle style = span.Style;
            if (hoveredLinkUrl is not null && span.LinkTarget == hoveredLinkUrl)
            {
                style = style.WithForeground(ColorSlot.AccentCyan).WithFlags(TextStyleFlags.Underline);
            }

            int spanEnd = colCursor + span.Text.Length;
            bool overlapsSel = selection is { IsEmpty: false } sel && spanEnd > sel.StartColumn && colCursor < sel.EndColumn;
            bool overlapsSynced = syncedSourceRange is { IsEmpty: false } sync && GetOverlapColumns(span, sync) is not null;

            x = ctx.Batch.DrawTextRun(
                span.Text,
                x,
                topY,
                style,
                ctx.Palette,
                suppressBackground: overlapsSel || overlapsSynced,
                scaledHeadingLevel: scaledHeadingLevel,
                overrideLineHeightPx: textBoxHeightPx);
            colCursor = spanEnd;
        }
    }
}
