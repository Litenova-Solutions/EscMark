namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Standard desktop pointer cursor shapes supported by window surfaces.
/// </summary>
public enum SurfaceCursor : byte
{
    /// <summary>Default pointer arrow.</summary>
    Arrow = 0,

    /// <summary>Text selection I-beam.</summary>
    IBeam = 1,

    /// <summary>Interactive clickable hand pointer.</summary>
    Hand = 2,

    /// <summary>Horizontal east-west resize cursor.</summary>
    ResizeHorizontal = 3,

    /// <summary>Vertical north-south resize cursor.</summary>
    ResizeVertical = 4,

    /// <summary>Diagonal northwest-southeast resize cursor.</summary>
    ResizeTopLeftBottomRight = 5,

    /// <summary>Diagonal northeast-southwest resize cursor.</summary>
    ResizeTopRightBottomLeft = 6,
}
