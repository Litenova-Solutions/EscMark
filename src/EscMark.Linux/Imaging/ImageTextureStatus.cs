namespace EscMark.Linux.Imaging;

/// <summary>
/// Availability state of a local preview image texture in <see cref="ImageTextureCache"/>.
/// </summary>
internal enum ImageTextureStatus
{
    /// <summary>The image texture is uploaded on the GPU and ready to draw.</summary>
    Ready,

    /// <summary>The image is currently being decoded on a background worker.</summary>
    Loading,

    /// <summary>The image file could not be read, decoded, or uploaded.</summary>
    Unavailable,
}
