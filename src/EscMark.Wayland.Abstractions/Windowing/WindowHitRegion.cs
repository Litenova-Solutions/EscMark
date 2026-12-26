namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Logical hit-test classification for borderless client-side window interactions.
/// </summary>
public enum WindowHitRegion : byte
{
    /// <summary>Ordinary client area receiving pointer events normally.</summary>
    Normal = 0,

    /// <summary>Draggable titlebar area initiating interactive compositor window move.</summary>
    Draggable,

    /// <summary>Top-left window resize corner.</summary>
    ResizeTopLeft,

    /// <summary>Top window resize edge.</summary>
    ResizeTop,

    /// <summary>Top-right window resize corner.</summary>
    ResizeTopRight,

    /// <summary>Right window resize edge.</summary>
    ResizeRight,

    /// <summary>Bottom-right window resize corner.</summary>
    ResizeBottomRight,

    /// <summary>Bottom window resize edge.</summary>
    ResizeBottom,

    /// <summary>Bottom-left window resize corner.</summary>
    ResizeBottomLeft,

    /// <summary>Left window resize edge.</summary>
    ResizeLeft,
}
