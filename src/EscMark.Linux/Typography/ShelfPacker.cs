namespace EscMark.Linux.Typography;

/// <summary>
/// Reusable 2D shelf-packing allocator for placing variable-sized sprites inside a square texture atlas.
/// </summary>
internal sealed class ShelfPacker
{
    private readonly int _atlasSize;
    private readonly int _padding;
    private int _cursorX;
    private int _cursorY;
    private int _shelfHeight;

    /// <summary>Creates a shelf packer for an <paramref name="atlasSize"/> x <paramref name="atlasSize"/> texture.</summary>
    /// <param name="atlasSize">Square atlas side length in pixels.</param>
    /// <param name="padding">Minimum pixel gap kept around each allocated rectangle.</param>
    public ShelfPacker(int atlasSize, int padding = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(atlasSize);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        _atlasSize = atlasSize;
        _padding = padding;
        _cursorX = padding;
        _cursorY = padding;
    }

    /// <summary>Square atlas side length in pixels.</summary>
    public int AtlasSize => _atlasSize;

    /// <summary>
    /// Attempts to reserve a <paramref name="width"/> x <paramref name="height"/> rectangle inside the atlas.
    /// </summary>
    /// <param name="width">Requested rectangle width in pixels.</param>
    /// <param name="height">Requested rectangle height in pixels.</param>
    /// <param name="x">Allocated left coordinate in pixels when successful.</param>
    /// <param name="y">Allocated top coordinate in pixels when successful.</param>
    public bool TryAllocate(int width, int height, out int x, out int y)
    {
        if (width <= 0 || height <= 0)
        {
            x = 0;
            y = 0;
            return false;
        }

        if (_cursorX + width + _padding > _atlasSize)
        {
            _cursorX = _padding;
            _cursorY += _shelfHeight + _padding;
            _shelfHeight = 0;
        }

        if (_cursorY + height + _padding > _atlasSize)
        {
            x = 0;
            y = 0;
            return false;
        }

        x = _cursorX;
        y = _cursorY;
        _cursorX += width + _padding;
        if (height > _shelfHeight)
        {
            _shelfHeight = height;
        }

        return true;
    }
}
