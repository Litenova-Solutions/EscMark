using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Shell;

/// <summary>
/// Multi-buffered <c>wl_shm</c> backbuffer ring (2 initial slots, growing up to 4 on demand) tracking compositor <c>wl_buffer.release</c> events.
/// </summary>
internal sealed unsafe class ShmBufferPool : IDisposable
{
    private const int InitialSlotCount = 2;
    private const int MaxSlotCount = 4;

    private readonly nint _wlShm;
    private readonly nint[] _buffers = new nint[MaxSlotCount];
    private readonly ShmMemoryMapping?[] _mappings = new ShmMemoryMapping?[MaxSlotCount];
    private readonly bool[] _busy = new bool[MaxSlotCount];
    private readonly GCHandle _selfHandle;

    private int _allocatedSlots;
    private int _currentIndex = -1;
    private bool _disposed;

    public ShmBufferPool(nint wlShm)
    {
        _wlShm = wlShm;
        _selfHandle = GCHandle.Alloc(this);
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public int StridePixels { get; private set; }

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
            if (_buffers[candidate] != 0 && !_busy[candidate])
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
        pixels = _mappings[chosen]?.Pixels;
        stridePixels = StridePixels;
        return wlBuffer != 0 && pixels != null;
    }

    public void MarkCurrentBusy()
    {
        if (!_disposed && _currentIndex >= 0 && _currentIndex < MaxSlotCount)
        {
            _busy[_currentIndex] = true;
        }
    }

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

    private void AllocateSlot(int slotIndex, int width, int height, int strideBytes, int byteSize)
    {
        if (_wlShm == 0)
        {
            return;
        }

        ShmMemoryMapping? mapping = ShmMemoryMapping.TryCreate(byteSize);
        if (mapping is null)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> poolArgs = stackalloc WaylandBindings.WlArgument[3];
        poolArgs[0].O = 0;
        poolArgs[1].H = mapping.FileDescriptor;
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
            mapping.Dispose();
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

        WaylandBindings.MarshalVoid(pool, 1, WaylandBindings.MarshalFlagDestroy);
        mapping.CloseFileDescriptor();

        if (buffer == 0)
        {
            mapping.Dispose();
            return;
        }

        WaylandBindings.ProxyAddDispatcher(
            buffer,
            &BufferReleaseDispatcher,
            (void*)(nint)slotIndex,
            (void*)GCHandle.ToIntPtr(_selfHandle));

        _buffers[slotIndex] = buffer;
        _mappings[slotIndex] = mapping;
        _busy[slotIndex] = false;
    }

    private void DestroySlot(int slotIndex)
    {
        if (_buffers[slotIndex] != 0)
        {
            WaylandBindings.MarshalVoid(_buffers[slotIndex], 0, WaylandBindings.MarshalFlagDestroy);
            _buffers[slotIndex] = 0;
        }

        _mappings[slotIndex]?.Dispose();
        _mappings[slotIndex] = null;
        _busy[slotIndex] = false;
    }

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
        if (slotIndex >= 0 && slotIndex < self._busy.Length && self._buffers[slotIndex] == (nint)target)
        {
            self._busy[slotIndex] = false;
        }

        return 0;
    }
}
