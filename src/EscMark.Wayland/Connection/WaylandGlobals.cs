using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Connection;

/// <summary>
/// Binds required and optional Wayland compositor globals through <c>wl_registry</c> and owns their proxy lifetimes.
/// </summary>
internal sealed unsafe class WaylandGlobals : IDisposable
{
    private readonly WaylandProtocolTables _tables;
    private GCHandle _selfHandle;
    private nint _registry;
    private nint _compositor;
    private nint _shm;
    private nint _seat;
    private nint _dataDeviceManager;
    private nint _xdgWmBase;
    private nint _decorationManager;
    private nint _fractionalScaleManager;
    private nint _viewporter;
    private nint _cursorShapeManager;
    private bool _disposed;

    public WaylandGlobals(WaylandConnection connection, WaylandProtocolTables tables)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(tables);

        _tables = tables;
        _selfHandle = GCHandle.Alloc(this);
        try
        {
            Span<WaylandBindings.WlArgument> regArgs = stackalloc WaylandBindings.WlArgument[1];
            regArgs[0].O = 0;
            _registry = WaylandBindings.MarshalArgs(connection.Display, 1u, _tables.WlRegistry, 1u, 0u, regArgs);
            if (_registry == 0)
            {
                throw new InvalidOperationException("Failed to obtain wl_registry.");
            }

            _ = WaylandBindings.ProxyAddDispatcher(
                _registry,
                &RegistryDispatcher,
                null,
                (void*)GCHandle.ToIntPtr(_selfHandle));

            if (connection.Roundtrip() < 0)
            {
                throw new InvalidOperationException("Initial Wayland registry roundtrip failed.");
            }

            if (_compositor == 0 || _shm == 0 || _xdgWmBase == 0)
            {
                throw new InvalidOperationException("Wayland compositor is missing required wl_compositor, wl_shm, or xdg_wm_base globals.");
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public nint Compositor => _compositor;

    public uint CompositorVersion { get; private set; }

    public nint Shm => _shm;

    public nint Seat => _seat;

    public uint SeatVersion { get; private set; }

    public nint DataDeviceManager => _dataDeviceManager;

    public nint XdgWmBase => _xdgWmBase;

    public uint XdgWmBaseVersion { get; private set; }

    public nint DecorationManager => _decorationManager;

    public nint FractionalScaleManager => _fractionalScaleManager;

    public nint Viewporter => _viewporter;

    public nint CursorShapeManager => _cursorShapeManager;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Utf8Marshaler.DestroyProxy(ref _cursorShapeManager, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _viewporter, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _fractionalScaleManager, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _decorationManager, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _xdgWmBase, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _dataDeviceManager, releaseOpcode: 0u, hasDestructor: false);
        Utf8Marshaler.DestroyProxy(ref _seat, releaseOpcode: 3u, hasDestructor: SeatVersion >= 5u);
        Utf8Marshaler.DestroyProxy(ref _shm, releaseOpcode: 0u, hasDestructor: false);
        Utf8Marshaler.DestroyProxy(ref _compositor, releaseOpcode: 0u, hasDestructor: false);
        Utf8Marshaler.DestroyProxy(ref _registry, releaseOpcode: 0u, hasDestructor: false);

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int RegistryDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u || target == null || args == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not WaylandGlobals self || self._disposed)
        {
            return 0;
        }

        self.BindIfRecognized(args[0].U, Marshal.PtrToStringUTF8((nint)args[1].S), args[2].U);
        return 0;
    }

    private void BindIfRecognized(uint name, string? ifaceName, uint version)
    {
        if (string.IsNullOrEmpty(ifaceName))
        {
            return;
        }

        switch (ifaceName)
        {
            case "wl_compositor" when _compositor == 0:
                CompositorVersion = Math.Min(version, 6u);
                _compositor = BindGlobal(name, ifaceName, _tables.WlCompositor, CompositorVersion);
                break;

            case "wl_shm" when _shm == 0:
                _shm = BindGlobal(name, ifaceName, _tables.WlShm, 1u);
                break;

            case "wl_seat" when _seat == 0:
                SeatVersion = Math.Min(version, 8u);
                _seat = BindGlobal(name, ifaceName, _tables.WlSeat, SeatVersion);
                break;

            case "wl_data_device_manager" when _dataDeviceManager == 0:
                _dataDeviceManager = BindGlobal(name, ifaceName, _tables.WlDataDeviceManager, Math.Min(version, 3u));
                break;

            case "xdg_wm_base" when _xdgWmBase == 0:
                XdgWmBaseVersion = Math.Min(version, 6u);
                _xdgWmBase = BindGlobal(name, ifaceName, _tables.XdgWmBase, XdgWmBaseVersion);
                break;

            case "zxdg_decoration_manager_v1" when _decorationManager == 0:
                _decorationManager = BindGlobal(name, ifaceName, _tables.ZxdgDecorationManagerV1, 1u);
                break;

            case "wp_fractional_scale_manager_v1" when _fractionalScaleManager == 0:
                _fractionalScaleManager = BindGlobal(name, ifaceName, _tables.WpFractionalScaleManagerV1, 1u);
                break;

            case "wp_viewporter" when _viewporter == 0:
                _viewporter = BindGlobal(name, ifaceName, _tables.WpViewporter, 1u);
                break;

            case "wp_cursor_shape_manager_v1" when _cursorShapeManager == 0:
                _cursorShapeManager = BindGlobal(name, ifaceName, _tables.WpCursorShapeManagerV1, 1u);
                break;
        }
    }

    private nint BindGlobal(uint name, string ifaceName, WaylandBindings.WlInterface* iface, uint version)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(ifaceName + "\0");
        fixed (byte* namePtr = utf8)
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[4];
            args[0].U = name;
            args[1].S = namePtr;
            args[2].U = version;
            args[3].O = 0;
            return WaylandBindings.MarshalArgs(_registry, 0u, iface, version, 0u, args);
        }
    }
}
