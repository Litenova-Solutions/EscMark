using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Slot table owning all live <see cref="CpuRgbaImage"/> instances for one canvas.
/// </summary>
internal sealed class CpuImageStore
{
    private readonly List<CpuRgbaImage?> _slots = [];
    private readonly Stack<int> _freeSlots = new();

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

    public void Clear()
    {
        _slots.Clear();
        _freeSlots.Clear();
    }
}
