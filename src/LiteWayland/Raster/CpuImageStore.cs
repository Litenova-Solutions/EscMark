using LiteWayland.Abstractions.Surface;

namespace LiteWayland.Raster;

/// <summary>
/// Slot table owning all live <see cref="CpuRgbaImage"/> instances for one canvas.
/// Handle value zero is reserved for <see cref="SurfaceImageHandle.Invalid"/>;
/// a valid handle value equals its slot index plus one.
/// </summary>
internal sealed class CpuImageStore
{
    private readonly List<CpuRgbaImage?> _slots = new();
    private readonly Stack<int> _freeSlots = new();

    /// <summary>Initializes an empty image store.</summary>
    public CpuImageStore()
    {
    }

    /// <summary>Allocates an image of the given dimensions and returns its handle.</summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <returns>Handle for the new image.</returns>
    public SurfaceImageHandle Create(int width, int height)
    {
        CpuRgbaImage image = new(width, height);

        int slot;
        if (_freeSlots.Count > 0)
        {
            slot = _freeSlots.Pop();
        }
        else
        {
            slot = _slots.Count;
            _slots.Add(null);
        }

        _slots[slot] = image;
        return new SurfaceImageHandle(slot + 1);
    }

    /// <summary>Resolves a handle to its live image.</summary>
    /// <param name="handle">Handle to resolve.</param>
    /// <param name="image">Live image when the handle is valid, otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the handle refers to a live image.</returns>
    public bool TryGet(SurfaceImageHandle handle, out CpuRgbaImage? image)
    {
        image = null;
        if (!handle.IsValid)
        {
            return false;
        }

        int slot = handle.Value - 1;
        if (slot < 0 || slot >= _slots.Count)
        {
            return false;
        }

        image = _slots[slot];
        return image is not null;
    }

    /// <summary>Releases the image for a handle and frees its slot for reuse.</summary>
    /// <param name="handle">Handle to release.</param>
    public void Destroy(SurfaceImageHandle handle)
    {
        if (!handle.IsValid)
        {
            return;
        }

        int slot = handle.Value - 1;
        if (slot < 0 || slot >= _slots.Count || _slots[slot] is null)
        {
            return;
        }

        _slots[slot] = null;
        _freeSlots.Push(slot);
    }

    /// <summary>Releases every live image and resets slot allocation.</summary>
    public void Clear()
    {
        _slots.Clear();
        _freeSlots.Clear();
    }
}
