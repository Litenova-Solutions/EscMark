using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Shell;

/// <summary>
/// Owns a POSIX <c>memfd_create</c> and <c>mmap</c> shared-memory mapping for a single <c>wl_shm</c> buffer slot.
/// </summary>
internal sealed unsafe class ShmMemoryMapping : IDisposable
{
    private nint _address;
    private int _byteSize;
    private int _fd = -1;

    private ShmMemoryMapping(nint address, int byteSize, int fd)
    {
        _address = address;
        _byteSize = byteSize;
        _fd = fd;
    }

    public uint* Pixels => _address != 0 ? (uint*)_address : null;

    public int FileDescriptor => _fd;

    public int ByteSize => _byteSize;

    public static ShmMemoryMapping? TryCreate(int byteSize)
    {
        if (byteSize <= 0)
        {
            return null;
        }

        int fd = LibcBindings.MemfdCreate("escmark-wayland-shm", LibcBindings.MfdCloexec);
        if (fd < 0)
        {
            return null;
        }

        if (LibcBindings.Ftruncate(fd, byteSize) != 0)
        {
            LibcBindings.Close(fd);
            return null;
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
            return null;
        }

        return new ShmMemoryMapping(mapping, byteSize, fd);
    }

    public void CloseFileDescriptor()
    {
        if (_fd >= 0)
        {
            LibcBindings.Close(_fd);
            _fd = -1;
        }
    }

    public void Dispose()
    {
        CloseFileDescriptor();
        if (_address != 0)
        {
            LibcBindings.Munmap(_address, (nuint)_byteSize);
            _address = 0;
            _byteSize = 0;
        }
    }
}
