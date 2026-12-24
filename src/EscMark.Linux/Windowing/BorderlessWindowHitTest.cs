using EscMark.Linux.Abstractions;
using EscMark.Workbench.Abstractions;

namespace EscMark.Linux.Windowing;

/// <summary>
/// Evaluates borderless window edge resizing and draggable titlebar hit-testing returning platform-independent <see cref="WindowHitZone"/> values.
/// </summary>
internal sealed class BorderlessWindowHitTest : IWindowHitTest
{
    private const int ResizeSideEdgePx = 6;
    private const int ResizeTopEdgePx = 5;
    private const int ResizeBottomEdgePx = 8;
    private const int ResizeCornerPx = 14;
    private const double MinDoubleClickMs = 30.0;
    private const double MaxDoubleClickMs = 420.0;
    private const int DoubleClickSlopPx = 10;

    private readonly IWorkbench _workbench;
    private readonly TimeProvider _timeProvider;
    private long _lastTitlebarHitTimestamp;
    private int _lastTitlebarHitX;
    private int _lastTitlebarHitY;
    private float _dpiScale = 1.0f;

    /// <summary>Creates a borderless hit-test evaluator for <paramref name="workbench"/>.</summary>
    /// <param name="workbench">Active workbench aggregate root.</param>
    /// <param name="timeProvider">Clock used for titlebar double-click detection.</param>
    public BorderlessWindowHitTest(IWorkbench workbench, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Updates the active logical-to-physical DPI scale factor.</summary>
    /// <param name="dpiScale">Current display DPI scale.</param>
    public void SetDpiScale(float dpiScale) => _dpiScale = dpiScale > 0f ? dpiScale : 1.0f;

    /// <summary>Evaluates whether the window is currently maximized (set by the window host).</summary>
    public bool IsMaximized { get; set; }

    /// <summary>Evaluates only edge and corner resize zones.</summary>
    /// <param name="x">Logical pointer X coordinate.</param>
    /// <param name="y">Logical pointer Y coordinate.</param>
    /// <param name="width">Window width in logical pixels.</param>
    /// <param name="height">Window height in logical pixels.</param>
    public WindowHitZone HitTestEdges(int x, int y, int width, int height)
    {
        if (_workbench.Appearance.UseNativeWindowFrame || IsMaximized || width <= 0 || height <= 0)
        {
            return WindowHitZone.Normal;
        }

        bool nearLeft = x < ResizeCornerPx;
        bool nearRight = x >= width - ResizeCornerPx;
        bool nearTop = y < ResizeCornerPx;
        bool nearBottom = y >= height - ResizeCornerPx;

        bool onLeft = x < ResizeSideEdgePx;
        bool onRight = x >= width - ResizeSideEdgePx;
        bool onTop = y < ResizeTopEdgePx;
        bool onBottom = y >= height - ResizeBottomEdgePx;

        if ((onTop && nearLeft) || (onLeft && nearTop)) return WindowHitZone.ResizeTopLeft;
        if ((onTop && nearRight) || (onRight && nearTop)) return WindowHitZone.ResizeTopRight;
        if ((onBottom && nearLeft) || (onLeft && nearBottom)) return WindowHitZone.ResizeBottomLeft;
        if ((onBottom && nearRight) || (onRight && nearBottom)) return WindowHitZone.ResizeBottomRight;
        if (onTop) return WindowHitZone.ResizeTop;
        if (onBottom) return WindowHitZone.ResizeBottom;
        if (onLeft) return WindowHitZone.ResizeLeft;
        if (onRight) return WindowHitZone.ResizeRight;
        return WindowHitZone.Normal;
    }

    /// <inheritdoc />
    public WindowHitZone HitTest(int x, int y, int width, int height)
    {
        WindowHitZone edge = HitTestEdges(x, y, width, height);
        if (edge != WindowHitZone.Normal)
        {
            return edge;
        }

        int physX = (int)MathF.Round(x * _dpiScale);
        int physY = (int)MathF.Round(y * _dpiScale);
        if (_workbench.Layout.IsTopBarDraggablePoint(physX, physY))
        {
            long now = _timeProvider.GetTimestamp();
            double elapsedMs = _lastTitlebarHitTimestamp == 0
                ? double.MaxValue
                : _timeProvider.GetElapsedTime(_lastTitlebarHitTimestamp, now).TotalMilliseconds;

            if (elapsedMs is > MinDoubleClickMs and < MaxDoubleClickMs
                && Math.Abs(x - _lastTitlebarHitX) <= DoubleClickSlopPx
                && Math.Abs(y - _lastTitlebarHitY) <= DoubleClickSlopPx)
            {
                _lastTitlebarHitTimestamp = 0;
                return WindowHitZone.Normal;
            }

            _lastTitlebarHitTimestamp = now;
            _lastTitlebarHitX = x;
            _lastTitlebarHitY = y;
            return WindowHitZone.Draggable;
        }

        return WindowHitZone.Normal;
    }
}
