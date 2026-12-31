using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Clipboard;

/// <summary>
/// Wayland clipboard protocol handler over <c>wl_data_device</c>, <c>wl_data_offer</c>, and <c>wl_data_source</c>.
/// </summary>
internal sealed unsafe class WaylandClipboard : IDisposable
{
    private const string MimeUtf8 = "text/plain;charset=utf-8";
    private const string MimePlain = "text/plain";
    private const string MimePng = "image/png";
    private const string MimeUriList = "text/uri-list";
    private const int MaxTextBytes = 8 * 1024 * 1024;
    private const int MaxPngBytes = 16 * 1024 * 1024;
    private const int MaxUriListBytes = 1024 * 1024;
    private const int ReadBudgetMs = 500;
    private const uint DndActionCopy = 1u;

    private readonly nint _display;
    private readonly nint _dataDeviceManager;
    private readonly Action<IReadOnlyList<string>>? _onFilesDropped;
    private readonly PosixPipeTransfer _pipeTransfer = new();
    private readonly Dictionary<nint, List<string>> _offerMimes = [];
    private readonly GCHandle _selfHandle;

    private nint _dataDevice;
    private nint _ownedSource;
    private nint _currentSelectionOffer;
    private nint _activeDndOffer;
    private uint _activeDndSerial;
    private bool _activeDndAccepted;
    private string? _ownedText;
    private byte[]? _ownedUtf8Bytes;
    private string? _currentSelectionMime;
    private bool _disposed;

    public WaylandClipboard(nint display, nint dataDeviceManager, nint seat, Action<IReadOnlyList<string>>? onFilesDropped = null)
    {
        _display = display;
        _dataDeviceManager = dataDeviceManager;
        _onFilesDropped = onFilesDropped;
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

        Span<WaylandBindings.WlArgument> selectionArgs = stackalloc WaylandBindings.WlArgument[2];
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

        byte[]? bytes = ReadOfferBytes(_currentSelectionOffer, mime, MaxTextBytes);
        return bytes is null ? string.Empty : Encoding.UTF8.GetString(bytes);
    }

    public byte[]? GetImagePng()
    {
        if (_disposed || _currentSelectionOffer == 0)
        {
            return null;
        }

        if (!_offerMimes.TryGetValue(_currentSelectionOffer, out List<string>? mimes)
            || mimes is null
            || !mimes.Contains(MimePng))
        {
            return null;
        }

        return ReadOfferBytes(_currentSelectionOffer, MimePng, MaxPngBytes);
    }

    private byte[]? ReadOfferBytes(nint offer, string mime, int maxBytes)
    {
        if (!_pipeTransfer.TryCreatePipe(out int readFd, out int writeFd))
        {
            return null;
        }

        try
        {
            byte* mimePtr = Utf8Marshaler.AllocNullTerminated(mime);
            try
            {
                Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
                args[0].S = mimePtr;
                args[1].H = writeFd;
                WaylandBindings.MarshalArgs(
                    offer,
                    1,
                    null,
                    WaylandBindings.ProxyGetVersion(offer),
                    0,
                    args);
            }
            finally
            {
                Utf8Marshaler.Free(mimePtr);
            }

            LibcBindings.Close(writeFd);
            writeFd = -1;

            if (_display != 0)
            {
                WaylandBindings.DisplayFlush(_display);
            }

            return _pipeTransfer.ReadBytes(readFd, maxBytes, ReadBudgetMs);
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

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GC.SuppressFinalize(this);

        List<nint> offersToDestroy = [.. _offerMimes.Keys];
        _offerMimes.Clear();
        if (_currentSelectionOffer != 0 && !offersToDestroy.Contains(_currentSelectionOffer))
        {
            offersToDestroy.Add(_currentSelectionOffer);
        }

        if (_activeDndOffer != 0 && !offersToDestroy.Contains(_activeDndOffer))
        {
            offersToDestroy.Add(_activeDndOffer);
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
        _activeDndOffer = 0;
        _activeDndSerial = 0;
        _activeDndAccepted = false;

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

    private static void OfferMime(nint source, string mime)
    {
        byte* mimePtr = Utf8Marshaler.AllocNullTerminated(mime);
        try
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
            args[0].S = mimePtr;
            WaylandBindings.MarshalArgs(source, 0, null, WaylandBindings.ProxyGetVersion(source), 0, args);
        }
        finally
        {
            Utf8Marshaler.Free(mimePtr);
        }
    }

    private string? GetPreferredMime(nint offer)
    {
        if (!_offerMimes.TryGetValue(offer, out List<string>? mimes) || mimes is null)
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

    private void AcceptDndOffer(nint offer, uint serial)
    {
        if (offer == 0)
        {
            return;
        }

        byte* mimePtr = Utf8Marshaler.AllocNullTerminated(MimeUriList);
        try
        {
            Span<WaylandBindings.WlArgument> acceptArgs = stackalloc WaylandBindings.WlArgument[2];
            acceptArgs[0].U = serial;
            acceptArgs[1].S = mimePtr;
            WaylandBindings.MarshalArgs(offer, 0, null, WaylandBindings.ProxyGetVersion(offer), 0, acceptArgs);
        }
        finally
        {
            Utf8Marshaler.Free(mimePtr);
        }

        if (WaylandBindings.ProxyGetVersion(offer) >= 3u)
        {
            Span<WaylandBindings.WlArgument> actionArgs = stackalloc WaylandBindings.WlArgument[2];
            actionArgs[0].U = DndActionCopy;
            actionArgs[1].U = DndActionCopy;
            WaylandBindings.MarshalArgs(offer, 4, null, WaylandBindings.ProxyGetVersion(offer), 0, actionArgs);
        }

        _activeDndAccepted = true;
    }

    private void ClearActiveDndOffer(bool destroyProxy)
    {
        nint offer = _activeDndOffer;
        _activeDndOffer = 0;
        _activeDndSerial = 0;
        _activeDndAccepted = false;

        if (destroyProxy && offer != 0 && offer != _currentSelectionOffer)
        {
            WaylandBindings.MarshalVoid(offer, 2, WaylandBindings.MarshalFlagDestroy);
            _offerMimes.Remove(offer);
        }
    }

    private static List<string> ParseUriList(byte[]? bytes)
    {
        List<string> paths = [];
        if (bytes is null || bytes.Length == 0)
        {
            return paths;
        }

        string text = Encoding.UTF8.GetString(bytes);
        string[] lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (Uri.TryCreate(line, UriKind.Absolute, out Uri? uri) && uri.IsFile)
            {
                string localPath = uri.LocalPath;
                if (!string.IsNullOrWhiteSpace(localPath))
                {
                    paths.Add(localPath);
                }
            }
        }

        return paths;
    }

    private bool OfferAdvertisesMime(nint offer, string mime)
    {
        return _offerMimes.TryGetValue(offer, out List<string>? mimes)
            && mimes is not null
            && mimes.Contains(mime);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataDeviceDispatcher(
        void* implementation,
        void* data,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (message == null || args == null || !TryGetSelf(data, out WaylandClipboard? self) || self is null)
        {
            return 0;
        }

        switch (opcode)
        {
            case 0: // data_offer(id)
            {
                nint offer = args[0].O;
                if (offer != 0)
                {
                    self._offerMimes[offer] = [];
                    WaylandBindings.ProxyAddDispatcher(offer, &DataOfferDispatcher, (void*)offer, (void*)GCHandle.ToIntPtr(self._selfHandle));
                }

                break;
            }

            case 1: // enter(serial, surface, x, y, id)
            {
                uint serial = args[0].U;
                nint newOffer = args[4].O;
                if (self._activeDndOffer != 0 && self._activeDndOffer != newOffer)
                {
                    self.ClearActiveDndOffer(destroyProxy: true);
                }

                self._activeDndOffer = newOffer;
                self._activeDndSerial = serial;
                self._activeDndAccepted = false;

                if (newOffer != 0 && self.OfferAdvertisesMime(newOffer, MimeUriList))
                {
                    self.AcceptDndOffer(newOffer, serial);
                }

                break;
            }

            case 2: // leave()
            {
                self.ClearActiveDndOffer(destroyProxy: true);
                break;
            }

            case 3: // motion(time, x, y)
            {
                if (self._activeDndOffer != 0
                    && !self._activeDndAccepted
                    && self.OfferAdvertisesMime(self._activeDndOffer, MimeUriList))
                {
                    self.AcceptDndOffer(self._activeDndOffer, self._activeDndSerial);
                }

                break;
            }

            case 4: // drop()
            {
                nint offer = self._activeDndOffer;
                self._activeDndOffer = 0;
                self._activeDndSerial = 0;
                self._activeDndAccepted = false;

                if (offer == 0)
                {
                    break;
                }

                byte[]? uriBytes = self.OfferAdvertisesMime(offer, MimeUriList)
                    ? self.ReadOfferBytes(offer, MimeUriList, MaxUriListBytes)
                    : null;

                if (WaylandBindings.ProxyGetVersion(offer) >= 3u)
                {
                    WaylandBindings.MarshalVoid(offer, 3);
                }

                if (offer != self._currentSelectionOffer)
                {
                    WaylandBindings.MarshalVoid(offer, 2, WaylandBindings.MarshalFlagDestroy);
                    self._offerMimes.Remove(offer);
                }

                List<string> paths = ParseUriList(uriBytes);
                if (paths.Count > 0)
                {
                    self._onFilesDropped?.Invoke(paths);
                }

                break;
            }

            case 5: // selection(id)
            {
                nint newOffer = args[0].O;
                if (self._currentSelectionOffer != 0
                    && self._currentSelectionOffer != newOffer
                    && self._currentSelectionOffer != self._activeDndOffer)
                {
                    nint previous = self._currentSelectionOffer;
                    WaylandBindings.MarshalVoid(previous, 2, WaylandBindings.MarshalFlagDestroy);
                    self._offerMimes.Remove(previous);
                }

                self._currentSelectionOffer = newOffer;
                self._currentSelectionMime = newOffer != 0 ? self.GetPreferredMime(newOffer) : null;
                break;
            }
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataOfferDispatcher(
        void* implementation,
        void* data,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (opcode != 0 || message == null || args == null || !TryGetSelf(data, out WaylandClipboard? self) || self is null)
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

        if (!self._offerMimes.TryGetValue(offer, out List<string>? mimes) || mimes is null)
        {
            mimes = [];
            self._offerMimes[offer] = mimes;
        }

        if (!mimes.Contains(mime))
        {
            mimes.Add(mime);
        }

        if (offer == self._currentSelectionOffer)
        {
            self._currentSelectionMime = self.GetPreferredMime(offer);
        }

        if (offer == self._activeDndOffer
            && !self._activeDndAccepted
            && string.Equals(mime, MimeUriList, StringComparison.Ordinal))
        {
            self.AcceptDndOffer(offer, self._activeDndSerial);
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataSourceDispatcher(
        void* implementation,
        void* data,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (!TryGetSelf(data, out WaylandClipboard? self) || self is null)
        {
            return 0;
        }

        if (opcode == 1 && args != null)
        {
            int fd = args[1].H;
            try
            {
                self._pipeTransfer.WriteBytes(fd, self._ownedUtf8Bytes);
            }
            finally
            {
                LibcBindings.Close(fd);
            }
        }
        else if (opcode == 2)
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
        }

        return 0;
    }
}
