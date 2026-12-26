using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Shell;

/// <summary>
/// Manages fractional and integer DPI scaling, <c>wp_viewport</c> destination mapping, and opaque surface region hints.
/// </summary>
internal sealed unsafe class SurfaceScaleController : IDisposable
{
    private const int TargetWlSurface = 1;
    private const int TargetFractionalScale = 2;

    private readonly WaylandGlobals _globals;
    private readonly WaylandProtocolTables _tables;
    private readonly nint _surface;
    private readonly Action<float> _onScaleChanged;
    private GCHandle _selfHandle;

    private nint _fractionalScale;
    private nint _viewport;
    private float _dpiScale;
    private bool _hasFractionalScaleEvent;
    private bool _disposed;

    public SurfaceScaleController(
        WaylandGlobals globals,
        WaylandProtocolTables tables,
        nint surface,
        float initialScale,
        Action<float> onScaleChanged)
    {
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(onScaleChanged);

        _globals = globals;
        _tables = tables;
        _surface = surface;
        _dpiScale = initialScale > 0.25f ? initialScale : 1.0f;
        _onScaleChanged = onScaleChanged;
        _selfHandle = GCHandle.Alloc(this);

        _ = WaylandBindings.ProxyAddDispatcher(
            _surface,
            &ScaleDispatcher,
            (void*)(nint)TargetWlSurface,
            (void*)GCHandle.ToIntPtr(_selfHandle));

        if (_globals.FractionalScaleManager != 0)
        {
            Span<WaylandBindings.WlArgument> fsArgs = stackalloc WaylandBindings.WlArgument[2];
            fsArgs[0].O = 0;
            fsArgs[1].O = _surface;
            _fractionalScale = WaylandBindings.MarshalArgs(_globals.FractionalScaleManager, 1u, _tables.WpFractionalScaleV1, 1u, 0u, fsArgs);
            if (_fractionalScale != 0)
            {
                _ = WaylandBindings.ProxyAddDispatcher(
                    _fractionalScale,
                    &ScaleDispatcher,
                    (void*)(nint)TargetFractionalScale,
                    (void*)GCHandle.ToIntPtr(_selfHandle));
            }
        }

        if (_globals.Viewporter != 0)
        {
            Span<WaylandBindings.WlArgument> vpArgs = stackalloc WaylandBindings.WlArgument[2];
            vpArgs[0].O = 0;
            vpArgs[1].O = _surface;
            _viewport = WaylandBindings.MarshalArgs(_globals.Viewporter, 1u, _tables.WpViewport, 1u, 0u, vpArgs);
        }
    }

    public float DpiScale => _dpiScale;

    public SurfaceSize ComputePhysicalSize(SurfaceSize logicalSize)
        => new(
            Math.Max(1, (int)MathF.Round(logicalSize.Width * _dpiScale)),
            Math.Max(1, (int)MathF.Round(logicalSize.Height * _dpiScale)));

    public void UpdateOpaqueRegion(SurfaceSize logicalSize)
    {
        if (_disposed || _globals.Compositor == 0 || _surface == 0 || _tables.WlRegion == null)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> createArgs = stackalloc WaylandBindings.WlArgument[1];
        createArgs[0].O = 0;
        nint region = WaylandBindings.MarshalArgs(_globals.Compositor, 1u, _tables.WlRegion, 1u, 0u, createArgs);
        if (region == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> addArgs = stackalloc WaylandBindings.WlArgument[4];
        addArgs[0].I = 0;
        addArgs[1].I = 0;
        addArgs[2].I = logicalSize.Width;
        addArgs[3].I = logicalSize.Height;
        WaylandBindings.MarshalArgs(region, 1u, null, 1u, 0u, addArgs);

        Span<WaylandBindings.WlArgument> setArgs = stackalloc WaylandBindings.WlArgument[1];
        setArgs[0].O = region;
        WaylandBindings.MarshalArgs(_surface, 4u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, setArgs);

        WaylandBindings.MarshalVoid(region, 0u, WaylandBindings.MarshalFlagDestroy);
    }

    public void ApplyViewportOrScale(SurfaceSize logicalSize)
    {
        if (_disposed)
        {
            return;
        }

        if (_viewport != 0)
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
            args[0].I = logicalSize.Width;
            args[1].I = logicalSize.Height;
            WaylandBindings.MarshalArgs(_viewport, 2u, null, 1u, 0u, args);
        }
        else if (_globals.CompositorVersion >= 3u)
        {
            int intScale = Math.Max(1, (int)MathF.Round(_dpiScale));
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
            args[0].I = intScale;
            WaylandBindings.MarshalArgs(_surface, 8u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, args);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Utf8Marshaler.DestroyProxy(ref _viewport, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _fractionalScale, releaseOpcode: 0u, hasDestructor: true);

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ScaleDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (target == null || args == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not SurfaceScaleController self || self._disposed)
        {
            return 0;
        }

        int tag = (int)(nint)implementation;
        if (tag == TargetWlSurface && opcode == 2u && !self._hasFractionalScaleEvent)
        {
            int scale = args[0].I;
            if (scale > 0)
            {
                self.ApplyScale(scale);
            }
        }
        else if (tag == TargetFractionalScale && opcode == 0u)
        {
            uint scale120 = args[0].U;
            if (scale120 > 0u)
            {
                self._hasFractionalScaleEvent = true;
                self.ApplyScale(scale120 / 120.0f);
            }
        }

        return 0;
    }

    private void ApplyScale(float nextScale)
    {
        if (MathF.Abs(nextScale - _dpiScale) < 0.002f)
        {
            return;
        }

        _dpiScale = nextScale;
        _onScaleChanged(nextScale);
    }
}
