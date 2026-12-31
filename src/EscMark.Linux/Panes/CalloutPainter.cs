using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints subtle background cards and left accent bars behind GitHub-style alert callout regions in the preview pane.
/// </summary>
internal sealed class CalloutPainter
{
    /// <summary>Creates a callout painter.</summary>
    public CalloutPainter()
    {
    }

    /// <summary>Paints all visible callout backdrops within <paramref name="bodyRect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="bodyRect">Scrollable preview body rectangle.</param>
    /// <param name="bodyTop">Top Y coordinate of the preview body content area in physical pixels.</param>
    public void Paint(PaintContext ctx, PaneRect bodyRect, int bodyTop)
    {
        IReadOnlyList<CalloutRegion> callouts = ctx.Document.Layout.Callouts;
        if (callouts.Count == 0)
        {
            return;
        }

        IPreviewPaneView preview = ctx.Preview;
        IWorkspaceLayoutView layout = ctx.Layout;
        IPreviewLineMetrics metrics = preview.LineMetrics;
        float scrollPx = preview.ScrollOffsetPx;
        int padY = layout.PanePaddingY;
        int cellW = ctx.CellWidthPx;

        int contentX = layout.PreviewContentOriginX;
        int contentW = layout.PreviewContentWidthPx;
        int textStartX = contentX + layout.PreviewTextStartOffsetPx;
        int rightEdge = Math.Min(
            contentX + contentW - Math.Max(12, cellW),
            bodyRect.Right - layout.ScrollbarTrackWidthPx - layout.ScrollbarRightInsetPx - 8);
        int cardLeft = Math.Max(bodyRect.X + 2, textStartX - 6);
        int cardWidth = Math.Max(1, rightEdge - cardLeft);

        for (int i = 0; i < callouts.Count; i++)
        {
            CalloutRegion callout = callouts[i];
            if (callout.EndVisualLineExclusive <= callout.StartVisualLine)
            {
                continue;
            }

            if (preview.IsLineHiddenByCollapsedDetails(callout.StartVisualLine))
            {
                continue;
            }

            float topY = bodyTop + padY + metrics.GetLineTopY(callout.StartVisualLine) - scrollPx;
            float bottomY = bodyTop + padY + metrics.GetLineTopY(callout.EndVisualLineExclusive) - scrollPx;
            if (bottomY < bodyRect.Y)
            {
                continue;
            }

            if (topY > bodyRect.Bottom)
            {
                break;
            }

            float height = Math.Max(1f, bottomY - topY);
            ColorSlot accentSlot = callout.Kind switch
            {
                AlertKind.Note => ColorSlot.AccentBlue,
                AlertKind.Tip => ColorSlot.AccentGreen,
                AlertKind.Important => ColorSlot.AccentPurple,
                AlertKind.Warning => ColorSlot.AccentOrange,
                AlertKind.Caution => ColorSlot.AccentRed,
                _ => ColorSlot.AccentBlue,
            };

            RgbaColor accent = ctx.Palette[accentSlot];
            RgbaColor fill = accent.WithAlpha(22);
            if (ctx.Style.HasCardFrames)
            {
                ctx.Batch.AddRoundedRect(cardLeft, topY, cardWidth, height, CornerRadiusKind.Island, fill);
            }
            else
            {
                ctx.Batch.AddRect(cardLeft, topY, cardWidth, height, fill);
            }

            ctx.Batch.AddRect(cardLeft, topY, 3, height, accent);
        }
    }
}
