namespace EscMark.Linux.Typography;

/// <summary>
/// Monospace face weight, slant, and gutter size variants loaded into <see cref="FontSet"/>.
/// </summary>
internal enum FontStyleVariant : byte
{
    /// <summary>Regular upright body face.</summary>
    Regular = 0,

    /// <summary>Bold upright body face.</summary>
    Bold = 1,

    /// <summary>Regular italic body face.</summary>
    Italic = 2,

    /// <summary>Bold italic body face.</summary>
    BoldItalic = 3,

    /// <summary>Smaller regular face (~80% body size) used for quiet line number gutters.</summary>
    Gutter = 4,

    /// <summary>Scaled bold heading level 1 face (~160% body size).</summary>
    Heading1 = 5,

    /// <summary>Scaled bold heading level 2 face (~135% body size).</summary>
    Heading2 = 6,

    /// <summary>Scaled bold heading level 3 face (~115% body size).</summary>
    Heading3 = 7,
}
