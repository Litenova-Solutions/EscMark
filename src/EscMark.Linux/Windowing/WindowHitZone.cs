namespace EscMark.Linux.Windowing;

/// <summary>
/// Platform-independent window hit-test zone replacing raw SDL2 integer hit-test codes.
/// </summary>
internal enum WindowHitZone : byte
{
    /// <summary>Ordinary client content area handled by application input.</summary>
    Normal = 0,

    /// <summary>Draggable titlebar space that moves the window.</summary>
    Draggable = 1,

    /// <summary>Top-left diagonal resize corner.</summary>
    ResizeTopLeft = 2,

    /// <summary>Top horizontal resize edge.</summary>
    ResizeTop = 3,

    /// <summary>Top-right diagonal resize corner.</summary>
    ResizeTopRight = 4,

    /// <summary>Right vertical resize edge.</summary>
    ResizeRight = 5,

    /// <summary>Bottom-right diagonal resize corner.</summary>
    ResizeBottomRight = 6,

    /// <summary>Bottom horizontal resize edge.</summary>
    ResizeBottom = 7,

    /// <summary>Bottom-left diagonal resize corner.</summary>
    ResizeBottomLeft = 8,

    /// <summary>Left vertical resize edge.</summary>
    ResizeLeft = 9,
}
