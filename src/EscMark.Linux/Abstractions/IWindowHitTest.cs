using EscMark.Linux.Windowing;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Evaluates borderless window edge resizing and draggable titlebar hit-testing without leaking native handles or raw SDL codes.
/// </summary>
internal interface IWindowHitTest
{
    /// <summary>Evaluates which resize edge, corner, draggable area, or client zone contains (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">Logical pointer X coordinate inside the window.</param>
    /// <param name="y">Logical pointer Y coordinate inside the window.</param>
    /// <param name="width">Window width in logical pixels.</param>
    /// <param name="height">Window height in logical pixels.</param>
    WindowHitZone HitTest(int x, int y, int width, int height);
}
