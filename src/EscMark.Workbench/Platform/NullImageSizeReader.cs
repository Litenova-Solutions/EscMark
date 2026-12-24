using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Platform;

/// <summary>
/// No-op <see cref="IImageSizeReader"/> used when a host does not supply an image header decoder.
/// </summary>
internal sealed class NullImageSizeReader : IImageSizeReader
{
    /// <summary>Shared singleton no-op image size reader.</summary>
    public static NullImageSizeReader Instance { get; } = new();

    /// <inheritdoc />
    public ImageDimensions? TryReadSize(string fullPath) => null;
}
