using System.Buffers;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Pooled RGBA8 pixel buffer produced by a background image decode and returned to <see cref="ArrayPool{T}.Shared"/> on disposal.
/// </summary>
internal sealed class DecodedImageBuffer : IDisposable
{
    private byte[]? _buffer;

    /// <summary>Wraps a rented <see cref="ArrayPool{T}"/> RGBA8 pixel array and its exact dimensions.</summary>
    /// <param name="rentedBuffer">Array rented from <see cref="ArrayPool{T}.Shared"/>.</param>
    /// <param name="byteLength">Number of valid RGBA pixel bytes in <paramref name="rentedBuffer"/>.</param>
    /// <param name="dimensions">Decoded pixel width and height.</param>
    public DecodedImageBuffer(byte[] rentedBuffer, int byteLength, ImageDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(rentedBuffer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteLength);
        if (byteLength > rentedBuffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(byteLength));
        }

        _buffer = rentedBuffer;
        ByteLength = byteLength;
        Dimensions = dimensions;
    }

    /// <summary>Decoded image dimensions in pixels.</summary>
    public ImageDimensions Dimensions { get; }

    /// <summary>Exact number of valid RGBA8 bytes in the underlying buffer.</summary>
    public int ByteLength { get; }

    /// <summary>Returns a read-only span over the decoded RGBA8 pixels.</summary>
    public ReadOnlySpan<byte> Pixels => _buffer is { } buffer ? buffer.AsSpan(0, ByteLength) : ReadOnlySpan<byte>.Empty;

    /// <inheritdoc />
    public void Dispose()
    {
        byte[]? buffer = Interlocked.Exchange(ref _buffer, null);
        if (buffer is not null)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
