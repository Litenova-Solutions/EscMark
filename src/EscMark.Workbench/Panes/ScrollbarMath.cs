using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Workbench.Panes;

/// <summary>
/// Pure geometry helpers for document pane scrollbars and vertical thumb dragging.
/// </summary>
internal static class ScrollbarMath
{
    /// <summary>Returns the scrollable body rectangle below a pane's document header strip.</summary>
    public static PaneRect CreateDocumentBodyRect(PaneRect paneRect, int headerHeightPx)
        => new(paneRect.X, paneRect.Y + headerHeightPx + 2, paneRect.Width, Math.Max(1, paneRect.Height - headerHeightPx - 4));

    /// <summary>Computes the drag grab offset inside a vertical scrollbar thumb.</summary>
    public static int ComputeVerticalDragOffsetY(ScrollbarGeometry geometry, int pointerY)
        => geometry.ThumbRect.Contains(geometry.ThumbRect.X, pointerY)
            ? pointerY - geometry.ThumbRect.Y
            : geometry.ThumbRect.Height / 2;

    /// <summary>Maps a pointer Y coordinate during thumb dragging to a clamped vertical scroll offset in physical pixels.</summary>
    public static float ComputeVerticalScrollFromDragY(ScrollbarGeometry geometry, int dragOffsetY, int pointerY, float maxScrollPx)
    {
        int travel = Math.Max(1, geometry.TrackRect.Height - geometry.ThumbRect.Height);
        float thumbTop = Math.Clamp(pointerY - dragOffsetY - geometry.TrackRect.Y, 0f, travel);
        return Math.Clamp((thumbTop / travel) * geometry.MaxScrollPx, 0f, maxScrollPx);
    }
}
