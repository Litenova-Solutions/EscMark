using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Result of querying <see cref="ImageTextureCache"/> for a local image texture without blocking the UI thread.
/// </summary>
internal readonly record struct ImageTextureLookup
{
    private ImageTextureLookup(ImageTextureStatus status, nint texture, ImageDimensions dimensions)
    {
        Status = status;
        Texture = texture;
        Dimensions = dimensions;
    }

    /// <summary>Current texture availability state.</summary>
    public ImageTextureStatus Status { get; }

    /// <summary>Native SDL2 texture handle when <see cref="Status"/> is <see cref="ImageTextureStatus.Ready"/>; otherwise zero.</summary>
    public nint Texture { get; }

    /// <summary>Intrinsic image dimensions when <see cref="Status"/> is <see cref="ImageTextureStatus.Ready"/>.</summary>
    public ImageDimensions Dimensions { get; }

    /// <summary>Lookup result indicating that the image is being decoded asynchronously.</summary>
    public static ImageTextureLookup Loading { get; } = new(ImageTextureStatus.Loading, nint.Zero, default);

    /// <summary>Lookup result indicating that the image cannot be rendered.</summary>
    public static ImageTextureLookup Unavailable { get; } = new(ImageTextureStatus.Unavailable, nint.Zero, default);

    /// <summary>Creates a ready lookup result carrying a valid SDL texture handle and pixel dimensions.</summary>
    /// <param name="texture">Native SDL2 texture handle.</param>
    /// <param name="dimensions">Intrinsic image pixel dimensions.</param>
    public static ImageTextureLookup Ready(nint texture, ImageDimensions dimensions)
        => new(ImageTextureStatus.Ready, texture, dimensions);
}
