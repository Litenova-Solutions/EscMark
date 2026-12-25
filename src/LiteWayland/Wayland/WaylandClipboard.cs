using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using LiteWayland.Interop;

namespace LiteWayland.Wayland;

/// <summary>
/// Wayland clipboard through a <c>wl_data_device</c>. This class owns the
/// current selection source when text is set locally and reads the current
/// selection offer when another client owns the selection.
/// </summary>
internal sealed unsafe class WaylandClipboard : IDisposable
{
    private const string MimeUtf8 = "text/plain;charset=utf-8";
    private const string MimePlain = "text/plain";
    private const int MaxTextBytes = 8 * 1024 * 1024;
    private const int ReadBudgetMs = 500;

    private readonly nint _display;
    private readonly nint _dataDeviceManager;
    private readonly Dictionary<nint, List<string>> _offerMimes = new();
    private readonly GCHandle _selfHandle;

    private nint _dataDevice;
    private nint _ownedSource;
    private nint _currentSelectionOffer;
    private string? _ownedText;
    private byte[]? _ownedUtf8Bytes;
    private string? _currentSelectionMime;
    private bool _disposed;

    /// <summary>Creates a clipboard and binds a data device for the given seat.</summary>
    /// <param name="display">Wayland display proxy used to flush requests.</param>
    /// <param name="dataDeviceManager">Wayland data device manager proxy.</param>
    /// <param name="seat">Wayland seat proxy that owns the data device.</param>
    public WaylandClipboard(nint display, nint dataDeviceManager, nint seat)
    {
        _display = display;
        _dataDeviceManager = dataDeviceManager;
        _selfHandle = GCHandle.Alloc(this);

        if (_dataDeviceManager == 0 || seat == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
        args[0].O = 0;
        args[1].O = seat;
        nint dataDevice = WaylandBindings.MarshalArgs(
            _dataDeviceManager,
            1,
            WaylandProtocolTables.Instance.WlDataDevice,
            WaylandBindings.ProxyGetVersion(_dataDeviceManager),
            0,
            args);
        if (dataDevice == 0)
        {
            return;
        }

        _dataDevice = dataDevice;
        WaylandBindings.ProxyAddDispatcher(
            dataDevice,
            &DataDeviceDispatcher,
            null,
            (void*)GCHandle.ToIntPtr(_selfHandle));
    }

    /// <summary>Publishes text as the current Wayland selection.</summary>
    /// <param name="text">Text to publish.</param>
    /// <param name="serial">Serial of the input event that caused the copy.</param>
    public void SetText(string text, uint serial)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_disposed)
        {
            return;
        }

        _ownedText = text;
        _ownedUtf8Bytes = Encoding.UTF8.GetBytes(text);

        if (_ownedSource != 0)
        {
            WaylandBindings.MarshalVoid(_ownedSource, 1, WaylandBindings.MarshalFlagDestroy);
            _ownedSource = 0;
        }

        if (_dataDeviceManager == 0 || _dataDevice == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> srcArgs = stackalloc WaylandBindings.WlArgument[1];
        srcArgs[0].O = 0;
        nint source = WaylandBindings.MarshalArgs(
            _dataDeviceManager,
            0,
            WaylandProtocolTables.Instance.WlDataSource,
            WaylandBindings.ProxyGetVersion(_dataDeviceManager),
            0,
            srcArgs);
        if (source == 0)
        {
            return;
        }

        _ownedSource = source;
        WaylandBindings.ProxyAddDispatcher(
            source,
            &DataSourceDispatcher,
            (void*)source,
            (void*)GCHandle.ToIntPtr(_selfHandle));

        OfferMime(source, MimeUtf8);
        OfferMime(source, MimePlain);

        WaylandBindings.WlArgument[] selectionArgs = new WaylandBindings.WlArgument[2];
        selectionArgs[0].O = source;
        selectionArgs[1].U = serial;
        WaylandBindings.MarshalArgs(
            _dataDevice,
            1,
            null,
            WaylandBindings.ProxyGetVersion(_dataDevice),
            0,
            selectionArgs);

        if (_display != 0)
        {
            WaylandBindings.DisplayFlush(_display);
        }
    }

    /// <summary>
    /// Returns the current selection text. Locally owned text is returned
    /// without a roundtrip. Foreign selection text is read through a pipe
    /// with a bounded time and size budget.
    /// </summary>
    /// <returns>Selection text, or null when no usable selection exists.</returns>
    public string? GetText()
    {
        if (_disposed)
        {
            return null;
        }

        if (_ownedSource != 0 && _ownedText is not null)
        {
            return _ownedText;
        }

        string? mime = _currentSelectionMime;
        if (_currentSelectionOffer == 0 || mime is null)
        {
            return null;
        }

        int[] fds = new int[2] { -1, -1 };
        fixed (int* fdsPtr = fds)
        {
            if (LibcBindings.Pipe2(fdsPtr, LibcBindings.OCloexec) != 0)
            {
                if (fds[0] >= 0)
                {
                    LibcBindings.Close(fds[0]);
                }

                if (fds[1] >= 0)
                {
                    LibcBindings.Close(fds[1]);
                }

                return null;
            }
        }

        int readFd = fds[0];
        int writeFd = fds[1];
        try
        {
            byte* mimePtr = AllocUtf8(mime);
            try
            {
                WaylandBindings.WlArgument[] args = new WaylandBindings.WlArgument[2];
                args[0].S = mimePtr;
                args[1].H = writeFd;
                WaylandBindings.MarshalArgs(
                    _currentSelectionOffer,
                    1,
                    null,
                    WaylandBindings.ProxyGetVersion(_currentSelectionOffer),
                    0,
                    args);
            }
            finally
            {
                FreeUtf8(mimePtr);
            }

            LibcBindings.Close(writeFd);
            writeFd = -1;

            if (_display != 0)
            {
                WaylandBindings.DisplayFlush(_display);
            }

            return ReadPipeText(readFd);
        }
        finally
        {
            if (writeFd >= 0)
            {
                LibcBindings.Close(writeFd);
            }

            if (readFd >= 0)
            {
                LibcBindings.Close(readFd);
            }
        }
    }

    /// <summary>Destroys offers, the owned source, and the data device, and frees the dispatcher handle.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GC.SuppressFinalize(this);

        List<nint> offersToDestroy = new(_offerMimes.Keys);
        _offerMimes.Clear();
        if (_currentSelectionOffer != 0 && offersToDestroy.Contains(_currentSelectionOffer) == false)
        {
            offersToDestroy.Add(_currentSelectionOffer);
        }

        foreach (nint offer in offersToDestroy)
        {
            if (offer != 0)
            {
                WaylandBindings.MarshalVoid(offer, 2, WaylandBindings.MarshalFlagDestroy);
            }
        }

        _currentSelectionOffer = 0;
        _currentSelectionMime = null;

        if (_ownedSource != 0)
        {
            WaylandBindings.MarshalVoid(_ownedSource, 1, WaylandBindings.MarshalFlagDestroy);
            _ownedSource = 0;
        }

        _ownedText = null;
        _ownedUtf8Bytes = null;

        if (_dataDevice != 0)
        {
            WaylandBindings.MarshalVoid(_dataDevice, 2, WaylandBindings.MarshalFlagDestroy);
            _dataDevice = 0;
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    /// <summary>Offers one MIME type from the owned source.</summary>
    /// <param name="source">Owned <c>wl_data_source</c> proxy.</param>
    /// <param name="mime">MIME type string to offer.</param>
    private static void OfferMime(nint source, string mime)
    {
        byte* mimePtr = AllocUtf8(mime);
        try
        {
            WaylandBindings.WlArgument[] args = new WaylandBindings.WlArgument[1];
            args[0].S = mimePtr;
            WaylandBindings.MarshalArgs(source, 0, null, WaylandBindings.ProxyGetVersion(source), 0, args);
        }
        finally
        {
            FreeUtf8(mimePtr);
        }
    }

    /// <summary>Reads selection text from a pipe until end of file, timeout, or the size cap.</summary>
    /// <param name="readFd">Pipe read file descriptor. The caller closes it.</param>
    /// <returns>Decoded selection text.</returns>
    private static string ReadPipeText(int readFd)
    {
        using MemoryStream stream = new();
        byte[] buffer = new byte[4096];
        long deadline = Environment.TickCount64 + ReadBudgetMs;
        LibcBindings.PollFd* pollFd = stackalloc LibcBindings.PollFd[1];

        while (stream.Length < MaxTextBytes)
        {
            long remainingMs = deadline - Environment.TickCount64;
            if (remainingMs <= 0)
            {
                break;
            }

            pollFd[0].Fd = readFd;
            pollFd[0].Events = LibcBindings.PollIn;
            pollFd[0].Revents = 0;
            int pollResult = LibcBindings.Poll(pollFd, 1, (int)remainingMs);

            if (pollResult < 0)
            {
                if (Marshal.GetLastPInvokeError() == LibcBindings.EIntr)
                {
                    continue;
                }

                break;
            }

            if (pollResult == 0)
            {
                break;
            }

            if ((pollFd[0].Revents & (LibcBindings.PollIn | LibcBindings.PollHup | LibcBindings.PollErr)) == 0)
            {
                break;
            }

            nint read;
            fixed (byte* bufferPtr = buffer)
            {
                read = LibcBindings.Read(readFd, bufferPtr, (nuint)buffer.Length);
            }

            if (read > 0)
            {
                int available = MaxTextBytes - (int)stream.Length;
                int toWrite = read < available ? (int)read : available;
                stream.Write(buffer, 0, toWrite);
                continue;
            }

            if (read == 0)
            {
                break;
            }

            int error = Marshal.GetLastPInvokeError();
            if (error == LibcBindings.EAgain || error == LibcBindings.EIntr)
            {
                continue;
            }

            break;
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Writes the owned UTF-8 bytes to a file descriptor.</summary>
    /// <param name="fd">Destination file descriptor. The caller closes it.</param>
    private void WriteOwnedTextToFd(int fd)
    {
        byte[]? bytes = _ownedUtf8Bytes;
        if (bytes is null || bytes.Length == 0)
        {
            return;
        }

        fixed (byte* ptr = bytes)
        {
            int offset = 0;
            while (offset < bytes.Length)
            {
                nint written = LibcBindings.Write(fd, ptr + offset, (nuint)(bytes.Length - offset));
                if (written <= 0)
                {
                    break;
                }

                offset += (int)written;
            }
        }
    }

    /// <summary>Returns the preferred offered MIME type for an offer proxy.</summary>
    /// <param name="offer">The offer proxy to inspect.</param>
    /// <returns>The preferred MIME type, or null when the offer advertised none.</returns>
    private string? GetPreferredMime(nint offer)
    {
        if (_offerMimes.TryGetValue(offer, out List<string>? mimes) == false || mimes is null)
        {
            return null;
        }

        if (mimes.Contains(MimeUtf8))
        {
            return MimeUtf8;
        }

        if (mimes.Contains(MimePlain))
        {
            return MimePlain;
        }

        return mimes.Count > 0 ? mimes[0] : null;
    }

    /// <summary>Resolves the clipboard instance carried by a dispatcher data pointer.</summary>
    /// <param name="data">Dispatcher data pointer holding a pinned handle.</param>
    /// <param name="self">Resolved clipboard instance on success.</param>
    /// <returns>True when the data pointer named a clipboard instance.</returns>
    private static bool TryGetSelf(void* data, out WaylandClipboard? self)
    {
        self = null;
        if (data == null)
        {
            return false;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)data);
        if (userData == 0)
        {
            return false;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated)
        {
            return false;
        }

        self = handle.Target as WaylandClipboard;
        return self is not null && !self._disposed;
    }

    /// <summary>Allocates a null-terminated UTF-8 string in unmanaged memory.</summary>
    /// <param name="value">Managed string to copy.</param>
    /// <returns>Unmanaged string pointer. Free it with <see cref="FreeUtf8"/>.</returns>
    private static byte* AllocUtf8(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        byte* ptr = (byte*)NativeMemory.AllocZeroed((nuint)(bytes.Length + 1));
        bytes.AsSpan().CopyTo(new Span<byte>(ptr, bytes.Length));
        return ptr;
    }

    /// <summary>Frees a string allocated by <see cref="AllocUtf8"/>.</summary>
    /// <param name="ptr">Unmanaged string pointer, or null.</param>
    private static void FreeUtf8(byte* ptr)
    {
        if (ptr != null)
        {
            NativeMemory.Free(ptr);
        }
    }

    /// <summary>
    /// Handles <c>wl_data_device</c> events. Opcode 0 is a new data offer and
    /// opcode 5 is a selection change referencing the selected offer or null.
    /// </summary>
    /// <param name="implementation">Unused implementation pointer.</param>
    /// <param name="data">Pinned clipboard instance handle pointer.</param>
    /// <param name="opcode">Event opcode.</param>
    /// <param name="message">Event message descriptor.</param>
    /// <param name="args">Event arguments.</param>
    /// <returns>Zero to continue dispatch.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataDeviceDispatcher(
        void* implementation,
        void* data,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        _ = implementation;
        if (message == null || args == null || TryGetSelf(data, out WaylandClipboard? self) == false || self is null)
        {
            return 0;
        }

        if (opcode == 0)
        {
            nint offer = args[0].O;
            if (offer == 0)
            {
                return 0;
            }

            self._offerMimes[offer] = new List<string>();
            WaylandBindings.ProxyAddDispatcher(offer, &DataOfferDispatcher, (void*)offer, (void*)GCHandle.ToIntPtr(self._selfHandle));
            return 0;
        }

        if (opcode == 5)
        {
            nint newOffer = args[0].O;
            if (self._currentSelectionOffer != 0 && self._currentSelectionOffer != newOffer)
            {
                nint previous = self._currentSelectionOffer;
                WaylandBindings.MarshalVoid(previous, 2, WaylandBindings.MarshalFlagDestroy);
                self._offerMimes.Remove(previous);
            }

            self._currentSelectionOffer = newOffer;
            self._currentSelectionMime = newOffer != 0 ? self.GetPreferredMime(newOffer) : null;
            return 0;
        }

        return 0;
    }

    /// <summary>Handles <c>wl_data_offer</c> events. Opcode 0 records one offered MIME type.</summary>
    /// <param name="implementation">Offer proxy pointer passed at registration.</param>
    /// <param name="data">Pinned clipboard instance handle pointer.</param>
    /// <param name="opcode">Event opcode.</param>
    /// <param name="message">Event message descriptor.</param>
    /// <param name="args">Event arguments.</param>
    /// <returns>Zero to continue dispatch.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataOfferDispatcher(
        void* implementation,
        void* data,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (opcode != 0 || message == null || args == null || TryGetSelf(data, out WaylandClipboard? self) == false || self is null)
        {
            return 0;
        }

        nint offer = (nint)implementation;
        if (offer == 0 || args[0].S == null)
        {
            return 0;
        }

        string? mime = Marshal.PtrToStringUTF8((nint)args[0].S);
        if (mime is null)
        {
            return 0;
        }

        if (self._offerMimes.TryGetValue(offer, out List<string>? mimes) == false || mimes is null)
        {
            mimes = new List<string>();
            self._offerMimes[offer] = mimes;
        }

        if (mimes.Contains(mime) == false)
        {
            mimes.Add(mime);
        }

        if (offer == self._currentSelectionOffer)
        {
            self._currentSelectionMime = self.GetPreferredMime(offer);
        }

        return 0;
    }

    /// <summary>
    /// Handles <c>wl_data_source</c> events. Opcode 1 sends the owned text to
    /// a file descriptor and closes it. Opcode 2 is cancellation and destroys
    /// the owned source.
    /// </summary>
    /// <param name="implementation">Source proxy pointer passed at registration.</param>
    /// <param name="data">Pinned clipboard instance handle pointer.</param>
    /// <param name="opcode">Event opcode.</param>
    /// <param name="message">Event message descriptor.</param>
    /// <param name="args">Event arguments.</param>
    /// <returns>Zero to continue dispatch.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataSourceDispatcher(
        void* implementation,
        void* data,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (TryGetSelf(data, out WaylandClipboard? self) == false || self is null)
        {
            return 0;
        }

        if (opcode == 1 && args != null)
        {
            int fd = args[1].H;
            try
            {
                self.WriteOwnedTextToFd(fd);
            }
            finally
            {
                LibcBindings.Close(fd);
            }

            return 0;
        }

        if (opcode == 2)
        {
            nint source = (nint)implementation;
            if (self._ownedSource != 0 && (source == 0 || source == self._ownedSource))
            {
                nint owned = self._ownedSource;
                self._ownedSource = 0;
                self._ownedText = null;
                self._ownedUtf8Bytes = null;
                WaylandBindings.MarshalVoid(owned, 1, WaylandBindings.MarshalFlagDestroy);
            }

            return 0;
        }

        return 0;
    }
}
