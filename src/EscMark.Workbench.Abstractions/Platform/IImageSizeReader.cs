namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Host-supplied fast header-only image dimension reader that avoids decoding full bitmaps during layout.
/// </summary>
public interface IImageSizeReader
{
    /// <summary>
    /// Attempts to read the intrinsic pixel dimensions of the image at <paramref name="fullPath"/>.
    /// </summary>
    /// <param name="fullPath">Absolute local file path to inspect.</param>
    /// <returns>The parsed <see cref="ImageDimensions"/> when supported and readable, or <see langword="null"/> otherwise.</returns>
    ImageDimensions? TryReadSize(string fullPath);
}
