using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using LiteWayland.Interop;

namespace LiteWayland.Wayland;

/// <summary>
/// Double-buffered <c>wl_shm</c> shared-memory backbuffers.
/// Each slot owns a memfd mapping, a <c>wl_shm_pool</c> used to create one
/// <c>wl_buffer</c>, and a busy flag cleared by the compositor release event.
/// </summary>
internal sealed unsafe class ShmBufferPool : IDisposable
{
    private const int InitialSlotCount = 2;
    private const int MaxSlotCount = 4;

    private readonly nint _wlShm;
    private readonly nint[] _buffers;
    private readonly nint[] _pools;
    private readonly nint[] _mappings;
    private readonly int[] _fileDescriptors;
    private readonly int[] _byteSizes;
    private readonly bool[] _busy;
    private readonly GCHandle _selfHandle;

    private int _allocatedSlots;
    private int _currentIndex;
    private bool _disposed;

    /// <summary>Creates a buffer pool bound to a <c>wl_shm</c> proxy.</summary>
    /// <param name="wlShm">The <c>wl_shm</c> proxy, or zero when no compositor global is available.</param>
    public ShmBufferPool(nint wlShm)
    {
        _wlShm = wlShm;
        _buffers = new nint[MaxSlotCount];
        _pools = new nint[MaxSlotCount];
        _mappings = new nint[MaxSlotCount];
        _fileDescriptors = new int[MaxSlotCount];
        _byteSizes = new int[MaxSlotCount];
        _busy = new bool[MaxSlotCount];
        for (int i = 0; i < MaxSlotCount; i++)
        {
            _fileDescriptors[i] = -1;
        }

        _currentIndex = -1;
        _selfHandle = GCHandle.Alloc(this);
    }

    /// <summary>Current backbuffer width in pixels, or zero before allocation.</summary>
    public int Width { get; private set; }

    /// <summary>Current backbuffer height in pixels, or zero before allocation.</summary>
    public int Height { get; private set; }

    /// <summary>Current backbuffer stride in pixels. Rows are tightly packed.</summary>
    public int StridePixels { get; private set; }

    /// <summary>Pixel pointer of the currently acquired backbuffer, or null when none is acquired.</summary>
    public uint* CurrentPixels =>
        _disposed == false && _currentIndex >= 0 && _currentIndex < MaxSlotCount
            ? _mappings[_currentIndex] != 0 ? (uint*)_mappings[_currentIndex] : null
            : null;

    /// <summary>
    /// Ensures at least two backbuffer slots exist at the given size. Calling with the
    /// current size while buffers are valid is a no-op.
    /// </summary>
    /// <param name="width">Backbuffer width in pixels.</param>
    /// <param name="height">Backbuffer height in pixels.</param>
    public void EnsureSize(int width, int height)
    {
        if (_disposed || width <= 0 || height <= 0)
        {
            return;
        }

        if (Width == width && Height == height && _allocatedSlots >= InitialSlotCount && _buffers[0] != 0)
        {
            return;
        }

        long byteSizeLong = (long)width * height * 4;
        if (byteSizeLong <= 0 || byteSizeLong > int.MaxValue)
        {
            return;
        }

        int byteSize = (int)byteSizeLong;
        int strideBytes = width * 4;

        for (int i = 0; i < MaxSlotCount; i++)
        {
            DestroySlot(i);
        }

        Width = width;
        Height = height;
        StridePixels = width;
        _allocatedSlots = 0;
        _currentIndex = -1;

        for (int i = 0; i < InitialSlotCount; i++)
        {
            AllocateSlot(i, width, height, strideBytes, byteSize);
            if (_buffers[i] != 0)
            {
                _allocatedSlots = i + 1;
            }
        }
    }

    /// <summary>
    /// Acquires a guaranteed-free (non-busy) backbuffer in round-robin order, growing the pool
    /// up to <see cref="MaxSlotCount"/> slots on demand so a compositor-owned buffer is never overwritten.
    /// Returns <see langword="false"/> only when all <see cref="MaxSlotCount"/> slots are simultaneously busy.
    /// </summary>
    /// <param name="wlBuffer">The acquired <c>wl_buffer</c> proxy on success.</param>
    /// <param name="pixels">First pixel of the acquired backbuffer on success.</param>
    /// <param name="stridePixels">Stride of the acquired backbuffer in pixels.</param>
    /// <returns><see langword="true"/> when a free backbuffer was acquired; <see langword="false"/> when all slots are busy.</returns>
    public bool TryAcquireFreeBackBuffer(out nint wlBuffer, out uint* pixels, out int stridePixels)
    {
        wlBuffer = 0;
        pixels = null;
        stridePixels = StridePixels;

        if (_disposed || Width <= 0 || Height <= 0 || _allocatedSlots <= 0)
        {
            return false;
        }

        int chosen = -1;
        for (int offset = 0; offset < _allocatedSlots; offset++)
        {
            int candidate = (_currentIndex + 1 + offset) % _allocatedSlots;
            if (_buffers[candidate] != 0 && _busy[candidate] == false)
            {
                chosen = candidate;
                break;
            }
        }

        if (chosen < 0 && _allocatedSlots < MaxSlotCount)
        {
            int newSlot = _allocatedSlots;
            long byteSizeLong = (long)Width * Height * 4;
            if (byteSizeLong > 0 && byteSizeLong <= int.MaxValue)
            {
                AllocateSlot(newSlot, Width, Height, Width * 4, (int)byteSizeLong);
                if (_buffers[newSlot] != 0)
                {
                    _allocatedSlots = newSlot + 1;
                    chosen = newSlot;
                }
            }
        }

        if (chosen < 0)
        {
            return false;
        }

        _currentIndex = chosen;
        wlBuffer = _buffers[chosen];
        pixels = _mappings[chosen] != 0 ? (uint*)_mappings[chosen] : null;
        stridePixels = StridePixels;
        return wlBuffer != 0 && pixels != null;
    }

    /// <summary>Marks the currently acquired slot busy after it has been attached and committed.</summary>
    public void MarkCurrentBusy()
    {
        if (_disposed || _currentIndex < 0 || _currentIndex >= MaxSlotCount)
        {
            return;
        }

        _busy[_currentIndex] = true;
    }

    /// <summary>Destroys every buffer and pool, unmaps every mapping, closes every file descriptor, and frees the dispatcher handle.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GC.SuppressFinalize(this);

        for (int i = 0; i < MaxSlotCount; i++)
        {
            DestroySlot(i);
        }

        Width = 0;
        Height = 0;
        StridePixels = 0;
        _allocatedSlots = 0;
        _currentIndex = -1;

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    /// <summary>Allocates one slot at the given geometry.</summary>
    /// <param name="slotIndex">Slot index to allocate.</param>
    /// <param name="width">Backbuffer width in pixels.</param>
    /// <param name="height">Backbuffer height in pixels.</param>
    /// <param name="strideBytes">Backbuffer stride in bytes.</param>
    /// <param name="byteSize">Backbuffer size in bytes.</param>
    private void AllocateSlot(int slotIndex, int width, int height, int strideBytes, int byteSize)
    {
        int fd = LibcBindings.MemfdCreate("litewayland-shm", LibcBindings.MfdCloexec);
        if (fd < 0)
        {
            return;
        }

        if (LibcBindings.Ftruncate(fd, byteSize) != 0)
        {
            LibcBindings.Close(fd);
            return;
        }

        nint mapping = LibcBindings.Mmap(
            0,
            (nuint)byteSize,
            LibcBindings.ProtRead | LibcBindings.ProtWrite,
            LibcBindings.MapShared,
            fd,
            0);
        if (mapping == 0 || mapping == LibcBindings.MapFailed)
        {
            LibcBindings.Close(fd);
            return;
        }

        if (_wlShm == 0)
        {
            LibcBindings.Munmap(mapping, (nuint)byteSize);
            LibcBindings.Close(fd);
            return;
        }

        Span<WaylandBindings.WlArgument> poolArgs = stackalloc WaylandBindings.WlArgument[3];
        poolArgs[0].O = 0;
        poolArgs[1].H = fd;
        poolArgs[2].I = byteSize;
        nint pool = WaylandBindings.MarshalArgs(
            _wlShm,
            0,
            WaylandProtocolTables.Instance.WlShmPool,
            WaylandBindings.ProxyGetVersion(_wlShm),
            0,
            poolArgs);
        if (pool == 0)
        {
            LibcBindings.Munmap(mapping, (nuint)byteSize);
            LibcBindings.Close(fd);
            return;
        }

        Span<WaylandBindings.WlArgument> bufferArgs = stackalloc WaylandBindings.WlArgument[6];
        bufferArgs[0].O = 0;
        bufferArgs[1].I = 0;
        bufferArgs[2].I = width;
        bufferArgs[3].I = height;
        bufferArgs[4].I = strideBytes;
        bufferArgs[5].U = WaylandProtocolTables.ShmFormatXrgb8888;
        nint buffer = WaylandBindings.MarshalArgs(
            pool,
            0,
            WaylandProtocolTables.Instance.WlBuffer,
            WaylandBindings.ProxyGetVersion(pool),
            0,
            bufferArgs);
        if (buffer == 0)
        {
            WaylandBindings.MarshalVoid(pool, 1, WaylandBindings.MarshalFlagDestroy);
            LibcBindings.Munmap(mapping, (nuint)byteSize);
            LibcBindings.Close(fd);
            return;
        }

        WaylandBindings.ProxyAddDispatcher(
            buffer,
            &BufferReleaseDispatcher,
            (void*)(nint)slotIndex,
            (void*)GCHandle.ToIntPtr(_selfHandle));

        _buffers[slotIndex] = buffer;
        _mappings[slotIndex] = mapping;
        _byteSizes[slotIndex] = byteSize;
        _busy[slotIndex] = false;
        _fileDescriptors[slotIndex] = fd;

        // The buffer holds a reference to the shared memory, so the pool can
        // be destroyed now and the file descriptor closed after creation.
        WaylandBindings.MarshalVoid(pool, 1, WaylandBindings.MarshalFlagDestroy);
        LibcBindings.Close(fd);
        _fileDescriptors[slotIndex] = -1;
        _pools[slotIndex] = 0;
    }

    /// <summary>Destroys one slot and releases its mapping and file descriptor.</summary>
    /// <param name="slotIndex">Slot index to destroy.</param>
    private void DestroySlot(int slotIndex)
    {
        if (_buffers[slotIndex] != 0)
        {
            WaylandBindings.MarshalVoid(_buffers[slotIndex], 0, WaylandBindings.MarshalFlagDestroy);
            _buffers[slotIndex] = 0;
        }

        if (_pools[slotIndex] != 0)
        {
            WaylandBindings.MarshalVoid(_pools[slotIndex], 1, WaylandBindings.MarshalFlagDestroy);
            _pools[slotIndex] = 0;
        }

        if (_mappings[slotIndex] != 0)
        {
            LibcBindings.Munmap(_mappings[slotIndex], (nuint)_byteSizes[slotIndex]);
            _mappings[slotIndex] = 0;
        }

        if (_fileDescriptors[slotIndex] >= 0)
        {
            LibcBindings.Close(_fileDescriptors[slotIndex]);
            _fileDescriptors[slotIndex] = -1;
        }

        _byteSizes[slotIndex] = 0;
        _busy[slotIndex] = false;
    }

    /// <summary>Handles the <c>wl_buffer.release</c> event by clearing the busy flag for the slot carried in the implementation pointer.</summary>
    /// <param name="implementation">Slot index passed as an integer pointer.</param>
    /// <param name="target">The <c>wl_buffer</c> proxy receiving the event.</param>
    /// <param name="opcode">Event opcode. Release is opcode 0.</param>
    /// <param name="message">Event message descriptor.</param>
    /// <param name="args">Event arguments.</param>
    /// <returns>Zero to continue dispatch.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int BufferReleaseDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (opcode != 0 || target == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not ShmBufferPool self || self._disposed)
        {
            return 0;
        }

        int slotIndex = (int)(nint)implementation;
        if (slotIndex < 0 || slotIndex >= self._busy.Length)
        {
            return 0;
        }

        if (self._buffers[slotIndex] == (nint)target)
        {
            self._busy[slotIndex] = false;
        }
        return 0;
    }
}
