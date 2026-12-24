using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Computed physical-pixel track and thumb rectangles for a pane or region scrollbar.
/// </summary>
public sealed class ScrollbarGeometry
{
    /// <summary>Empty scrollbar geometry indicating no overflow.</summary>
    public static ScrollbarGeometry Hidden { get; } = new()
    {
        TrackRect = PaneRect.Empty,
        ThumbRect = PaneRect.Empty,
        MaxScrollPx = 0f,
    };

    /// <summary>Clickable scrollbar track bounds.</summary>
    public required PaneRect TrackRect { get; init; }

    /// <summary>Draggable thumb bounds inside <see cref="TrackRect"/>.</summary>
    public required PaneRect ThumbRect { get; init; }

    /// <summary>Maximum scroll offset in physical pixels.</summary>
    public required float MaxScrollPx { get; init; }

    /// <summary>Whether the scrollbar is visible and interactive.</summary>
    public bool IsVisible => TrackRect.IsVisible && ThumbRect.IsVisible && MaxScrollPx > 0.5f;

    /// <summary>
    /// Computes vertical scrollbar geometry inside <paramref name="bodyRect"/> using the shared minimum thumb size.
    /// </summary>
    /// <param name="bodyRect">Scrollable body bounds.</param>
    /// <param name="scrollPx">Current vertical scroll offset in physical pixels.</param>
    /// <param name="contentHeightPx">Total scrollable content height in physical pixels.</param>
    /// <param name="trackWidthPx">Track width in physical pixels.</param>
    /// <param name="rightInsetPx">Inset from <paramref name="bodyRect"/> right edge in physical pixels.</param>
    public static ScrollbarGeometry ComputeVertical(
        PaneRect bodyRect,
        float scrollPx,
        float contentHeightPx,
        int trackWidthPx,
        int rightInsetPx)
    {
        if (!bodyRect.IsVisible || bodyRect.Height <= 8)
        {
            return Hidden;
        }

        float maxScroll = Math.Max(0f, contentHeightPx - bodyRect.Height);
        if (maxScroll <= 0.5f)
        {
            return Hidden;
        }

        int trackH = Math.Max(1, bodyRect.Height - 8);
        int trackW = Math.Max(1, trackWidthPx);
        int trackX = bodyRect.Right - trackW - Math.Max(0, rightInsetPx);
        int trackY = bodyRect.Y + 4;
        var trackRect = new PaneRect(trackX, trackY, trackW, trackH);

        float ratio = bodyRect.Height / Math.Max(1f, contentHeightPx);
        int thumbH = Math.Clamp((int)MathF.Round(trackH * ratio), WorkbenchMetrics.MinScrollbarThumbPx, trackH);
        int usableTravel = Math.Max(0, trackH - thumbH);
        float frac = Math.Clamp(scrollPx / maxScroll, 0f, 1f);
        int thumbY = trackY + (int)MathF.Round(usableTravel * frac);

        return new ScrollbarGeometry
        {
            TrackRect = trackRect,
            ThumbRect = new PaneRect(trackX, thumbY, trackW, thumbH),
            MaxScrollPx = maxScroll,
        };
    }

    /// <summary>
    /// Computes horizontal scrollbar geometry inside <paramref name="trackRect"/> using the shared minimum thumb size.
    /// </summary>
    /// <param name="trackRect">Clickable horizontal track bounds.</param>
    /// <param name="scrollPx">Current horizontal scroll offset in physical pixels.</param>
    /// <param name="maxScrollPx">Maximum horizontal scroll offset in physical pixels.</param>
    /// <param name="visibleContentPx">Visible viewport span in physical pixels.</param>
    /// <param name="totalContentPx">Total content span in physical pixels.</param>
    public static ScrollbarGeometry ComputeHorizontal(
        PaneRect trackRect,
        float scrollPx,
        float maxScrollPx,
        float visibleContentPx,
        float totalContentPx)
    {
        if (!trackRect.IsVisible || maxScrollPx <= 0.5f || totalContentPx <= 0.5f)
        {
            return Hidden;
        }

        int trackW = trackRect.Width;
        float ratio = Math.Clamp(visibleContentPx / totalContentPx, 0f, 1f);
        int thumbW = Math.Clamp((int)MathF.Round(trackW * ratio), WorkbenchMetrics.MinScrollbarThumbPx, trackW);
        int usableTravel = Math.Max(0, trackW - thumbW);
        float frac = Math.Clamp(scrollPx / maxScrollPx, 0f, 1f);
        int thumbX = trackRect.X + (int)MathF.Round(usableTravel * frac);

        return new ScrollbarGeometry
        {
            TrackRect = trackRect,
            ThumbRect = new PaneRect(thumbX, trackRect.Y, thumbW, trackRect.Height),
            MaxScrollPx = maxScrollPx,
        };
    }
}
