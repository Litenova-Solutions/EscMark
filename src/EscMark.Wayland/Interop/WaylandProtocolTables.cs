using System.Runtime.InteropServices;
using System.Text;

namespace EscMark.Wayland.Interop;

/// <summary>
/// Pinned unmanaged <c>wl_interface</c> tables for core and extension Wayland protocols.
/// </summary>
internal sealed unsafe class WaylandProtocolTables
{
    private static readonly Lazy<WaylandProtocolTables> LazyInstance = new(() => new WaylandProtocolTables());

    public static WaylandProtocolTables Instance => LazyInstance.Value;

    public const uint ShmFormatArgb8888 = 0u;
    public const uint ShmFormatXrgb8888 = 1u;
    public const uint SeatCapabilityPointer = 1u;
    public const uint SeatCapabilityKeyboard = 2u;
    public const uint BtnLeft = 0x110u;
    public const uint BtnRight = 0x111u;
    public const uint BtnMiddle = 0x112u;
    public const uint BtnSide = 0x113u;
    public const uint BtnExtra = 0x114u;
    public const uint ButtonStateReleased = 0u;
    public const uint ButtonStatePressed = 1u;
    public const uint KeyStateReleased = 0u;
    public const uint KeyStatePressed = 1u;
    public const uint AxisVerticalScroll = 0u;
    public const uint AxisHorizontalScroll = 1u;
    public const uint KeyboardKeymapFormatXkbV1 = 1u;
    public const uint XdgToplevelStateMaximized = 1u;
    public const uint XdgToplevelStateFullscreen = 2u;
    public const uint XdgToplevelStateResizing = 3u;
    public const uint XdgToplevelStateActivated = 4u;
    public const uint XdgToplevelResizeEdgeNone = 0u;
    public const uint XdgToplevelResizeEdgeTop = 1u;
    public const uint XdgToplevelResizeEdgeBottom = 2u;
    public const uint XdgToplevelResizeEdgeLeft = 4u;
    public const uint XdgToplevelResizeEdgeTopLeft = 5u;
    public const uint XdgToplevelResizeEdgeBottomLeft = 6u;
    public const uint XdgToplevelResizeEdgeRight = 8u;
    public const uint XdgToplevelResizeEdgeTopRight = 9u;
    public const uint XdgToplevelResizeEdgeBottomRight = 10u;
    public const uint ZxdgDecorationModeClientSide = 1u;
    public const uint ZxdgDecorationModeServerSide = 2u;
    public const uint CursorShapeDefault = 1u;
    public const uint CursorShapePointer = 4u;
    public const uint CursorShapeText = 9u;
    public const uint CursorShapeEwResize = 26u;
    public const uint CursorShapeNsResize = 27u;
    public const uint CursorShapeNeswResize = 28u;
    public const uint CursorShapeNwseResize = 29u;

    public WaylandBindings.WlInterface* WlDisplay { get; }
    public WaylandBindings.WlInterface* WlRegistry { get; }
    public WaylandBindings.WlInterface* WlCompositor { get; }
    public WaylandBindings.WlInterface* WlShm { get; }
    public WaylandBindings.WlInterface* WlShmPool { get; }
    public WaylandBindings.WlInterface* WlBuffer { get; }
    public WaylandBindings.WlInterface* WlSurface { get; }
    public WaylandBindings.WlInterface* WlRegion { get; }
    public WaylandBindings.WlInterface* WlSeat { get; }
    public WaylandBindings.WlInterface* WlPointer { get; }
    public WaylandBindings.WlInterface* WlKeyboard { get; }
    public WaylandBindings.WlInterface* WlDataDeviceManager { get; }
    public WaylandBindings.WlInterface* WlDataDevice { get; }
    public WaylandBindings.WlInterface* WlDataSource { get; }
    public WaylandBindings.WlInterface* WlDataOffer { get; }
    public WaylandBindings.WlInterface* WlOutput { get; }
    public WaylandBindings.WlInterface* WlCallback { get; }

    public WaylandBindings.WlInterface* XdgWmBase { get; }
    public WaylandBindings.WlInterface* XdgPositioner { get; }
    public WaylandBindings.WlInterface* XdgSurface { get; }
    public WaylandBindings.WlInterface* XdgToplevel { get; }
    public WaylandBindings.WlInterface* XdgPopup { get; }
    public WaylandBindings.WlInterface* ZxdgDecorationManagerV1 { get; }
    public WaylandBindings.WlInterface* ZxdgToplevelDecorationV1 { get; }
    public WaylandBindings.WlInterface* WpFractionalScaleManagerV1 { get; }
    public WaylandBindings.WlInterface* WpFractionalScaleV1 { get; }
    public WaylandBindings.WlInterface* WpViewporter { get; }
    public WaylandBindings.WlInterface* WpViewport { get; }
    public WaylandBindings.WlInterface* WpCursorShapeManagerV1 { get; }
    public WaylandBindings.WlInterface* WpCursorShapeDeviceV1 { get; }

    private WaylandProtocolTables()
    {
        WlDisplay = WaylandBindings.GetCoreInterface("wl_display_interface");
        WlRegistry = WaylandBindings.GetCoreInterface("wl_registry_interface");
        WlCompositor = WaylandBindings.GetCoreInterface("wl_compositor_interface");
        WlShm = WaylandBindings.GetCoreInterface("wl_shm_interface");
        WlShmPool = WaylandBindings.GetCoreInterface("wl_shm_pool_interface");
        WlBuffer = WaylandBindings.GetCoreInterface("wl_buffer_interface");
        WlSurface = WaylandBindings.GetCoreInterface("wl_surface_interface");
        WlRegion = WaylandBindings.GetCoreInterface("wl_region_interface");
        WlSeat = WaylandBindings.GetCoreInterface("wl_seat_interface");
        WlPointer = WaylandBindings.GetCoreInterface("wl_pointer_interface");
        WlKeyboard = WaylandBindings.GetCoreInterface("wl_keyboard_interface");
        WlDataDeviceManager = WaylandBindings.GetCoreInterface("wl_data_device_manager_interface");
        WlDataDevice = WaylandBindings.GetCoreInterface("wl_data_device_interface");
        WlDataSource = WaylandBindings.GetCoreInterface("wl_data_source_interface");
        WlDataOffer = WaylandBindings.GetCoreInterface("wl_data_offer_interface");
        WlOutput = WaylandBindings.GetCoreInterface("wl_output_interface");
        WlCallback = WaylandBindings.GetCoreInterface("wl_callback_interface");

        XdgWmBase = AllocInterface();
        XdgPositioner = AllocInterface();
        XdgSurface = AllocInterface();
        XdgToplevel = AllocInterface();
        XdgPopup = AllocInterface();
        ZxdgDecorationManagerV1 = AllocInterface();
        ZxdgToplevelDecorationV1 = AllocInterface();
        WpFractionalScaleManagerV1 = AllocInterface();
        WpFractionalScaleV1 = AllocInterface();
        WpViewporter = AllocInterface();
        WpViewport = AllocInterface();
        WpCursorShapeManagerV1 = AllocInterface();
        WpCursorShapeDeviceV1 = AllocInterface();

        WaylandBindings.WlInterface** nullTypes = (WaylandBindings.WlInterface**)NativeMemory.AllocZeroed((nuint)(8 * sizeof(WaylandBindings.WlInterface*)));

        var xdgWmBaseMethods = AllocMessages(4);
        InitMessage(xdgWmBaseMethods, 0, "destroy", "", nullTypes);
        InitMessage(xdgWmBaseMethods, 1, "create_positioner", "n", AllocTypes1(XdgPositioner));
        InitMessage(xdgWmBaseMethods, 2, "get_xdg_surface", "no", AllocTypes2(XdgSurface, WlSurface));
        InitMessage(xdgWmBaseMethods, 3, "pong", "u", nullTypes);
        var xdgWmBaseEvents = AllocMessages(1);
        InitMessage(xdgWmBaseEvents, 0, "ping", "u", nullTypes);
        InitInterface(XdgWmBase, "xdg_wm_base", 6, xdgWmBaseMethods, 4, xdgWmBaseEvents, 1);

        var xdgPositionerMethods = AllocMessages(10);
        InitMessage(xdgPositionerMethods, 0, "destroy", "", nullTypes);
        InitMessage(xdgPositionerMethods, 1, "set_size", "ii", nullTypes);
        InitMessage(xdgPositionerMethods, 2, "set_anchor_rect", "iiii", nullTypes);
        InitMessage(xdgPositionerMethods, 3, "set_anchor", "u", nullTypes);
        InitMessage(xdgPositionerMethods, 4, "set_gravity", "u", nullTypes);
        InitMessage(xdgPositionerMethods, 5, "set_constraint_adjustment", "u", nullTypes);
        InitMessage(xdgPositionerMethods, 6, "set_offset", "ii", nullTypes);
        InitMessage(xdgPositionerMethods, 7, "set_reactive", "3", nullTypes);
        InitMessage(xdgPositionerMethods, 8, "set_parent_size", "3ii", nullTypes);
        InitMessage(xdgPositionerMethods, 9, "set_parent_configure", "3u", nullTypes);
        InitInterface(XdgPositioner, "xdg_positioner", 6, xdgPositionerMethods, 10, null, 0);

        var xdgSurfaceMethods = AllocMessages(5);
        InitMessage(xdgSurfaceMethods, 0, "destroy", "", nullTypes);
        InitMessage(xdgSurfaceMethods, 1, "get_toplevel", "n", AllocTypes1(XdgToplevel));
        InitMessage(xdgSurfaceMethods, 2, "get_popup", "n?oo", AllocTypes3(XdgPopup, XdgSurface, XdgPositioner));
        InitMessage(xdgSurfaceMethods, 3, "set_window_geometry", "iiii", nullTypes);
        InitMessage(xdgSurfaceMethods, 4, "ack_configure", "u", nullTypes);
        var xdgSurfaceEvents = AllocMessages(1);
        InitMessage(xdgSurfaceEvents, 0, "configure", "u", nullTypes);
        InitInterface(XdgSurface, "xdg_surface", 6, xdgSurfaceMethods, 5, xdgSurfaceEvents, 1);

        var xdgToplevelMethods = AllocMessages(14);
        InitMessage(xdgToplevelMethods, 0, "destroy", "", nullTypes);
        InitMessage(xdgToplevelMethods, 1, "set_parent", "?o", AllocTypes1(XdgToplevel));
        InitMessage(xdgToplevelMethods, 2, "set_title", "s", nullTypes);
        InitMessage(xdgToplevelMethods, 3, "set_app_id", "s", nullTypes);
        InitMessage(xdgToplevelMethods, 4, "show_window_menu", "ouii", AllocTypes4(WlSeat, null, null, null));
        InitMessage(xdgToplevelMethods, 5, "move", "ou", AllocTypes2(WlSeat, null));
        InitMessage(xdgToplevelMethods, 6, "resize", "ouu", AllocTypes3(WlSeat, null, null));
        InitMessage(xdgToplevelMethods, 7, "set_max_size", "ii", nullTypes);
        InitMessage(xdgToplevelMethods, 8, "set_min_size", "ii", nullTypes);
        InitMessage(xdgToplevelMethods, 9, "set_maximized", "", nullTypes);
        InitMessage(xdgToplevelMethods, 10, "unset_maximized", "", nullTypes);
        InitMessage(xdgToplevelMethods, 11, "set_fullscreen", "?o", AllocTypes1(WlOutput));
        InitMessage(xdgToplevelMethods, 12, "unset_fullscreen", "", nullTypes);
        InitMessage(xdgToplevelMethods, 13, "set_minimized", "", nullTypes);
        var xdgToplevelEvents = AllocMessages(4);
        InitMessage(xdgToplevelEvents, 0, "configure", "iia", nullTypes);
        InitMessage(xdgToplevelEvents, 1, "close", "", nullTypes);
        InitMessage(xdgToplevelEvents, 2, "configure_bounds", "4ii", nullTypes);
        InitMessage(xdgToplevelEvents, 3, "wm_capabilities", "5a", nullTypes);
        InitInterface(XdgToplevel, "xdg_toplevel", 6, xdgToplevelMethods, 14, xdgToplevelEvents, 4);

        var xdgPopupMethods = AllocMessages(3);
        InitMessage(xdgPopupMethods, 0, "destroy", "", nullTypes);
        InitMessage(xdgPopupMethods, 1, "grab", "ou", AllocTypes2(WlSeat, null));
        InitMessage(xdgPopupMethods, 2, "reposition", "3ou", AllocTypes2(XdgPositioner, null));
        var xdgPopupEvents = AllocMessages(3);
        InitMessage(xdgPopupEvents, 0, "configure", "iiii", nullTypes);
        InitMessage(xdgPopupEvents, 1, "popup_done", "", nullTypes);
        InitMessage(xdgPopupEvents, 2, "repositioned", "3u", nullTypes);
        InitInterface(XdgPopup, "xdg_popup", 6, xdgPopupMethods, 3, xdgPopupEvents, 3);

        var decorationManagerMethods = AllocMessages(2);
        InitMessage(decorationManagerMethods, 0, "destroy", "", nullTypes);
        InitMessage(decorationManagerMethods, 1, "get_toplevel_decoration", "no", AllocTypes2(ZxdgToplevelDecorationV1, XdgToplevel));
        InitInterface(ZxdgDecorationManagerV1, "zxdg_decoration_manager_v1", 1, decorationManagerMethods, 2, null, 0);

        var decorationMethods = AllocMessages(3);
        InitMessage(decorationMethods, 0, "destroy", "", nullTypes);
        InitMessage(decorationMethods, 1, "set_mode", "u", nullTypes);
        InitMessage(decorationMethods, 2, "unset_mode", "", nullTypes);
        var decorationEvents = AllocMessages(1);
        InitMessage(decorationEvents, 0, "configure", "u", nullTypes);
        InitInterface(ZxdgToplevelDecorationV1, "zxdg_toplevel_decoration_v1", 1, decorationMethods, 3, decorationEvents, 1);

        var fractionalManagerMethods = AllocMessages(2);
        InitMessage(fractionalManagerMethods, 0, "destroy", "", nullTypes);
        InitMessage(fractionalManagerMethods, 1, "get_fractional_scale", "no", AllocTypes2(WpFractionalScaleV1, WlSurface));
        InitInterface(WpFractionalScaleManagerV1, "wp_fractional_scale_manager_v1", 1, fractionalManagerMethods, 2, null, 0);

        var fractionalMethods = AllocMessages(1);
        InitMessage(fractionalMethods, 0, "destroy", "", nullTypes);
        var fractionalEvents = AllocMessages(1);
        InitMessage(fractionalEvents, 0, "preferred_scale", "u", nullTypes);
        InitInterface(WpFractionalScaleV1, "wp_fractional_scale_v1", 1, fractionalMethods, 1, fractionalEvents, 1);

        var viewporterMethods = AllocMessages(2);
        InitMessage(viewporterMethods, 0, "destroy", "", nullTypes);
        InitMessage(viewporterMethods, 1, "get_viewport", "no", AllocTypes2(WpViewport, WlSurface));
        InitInterface(WpViewporter, "wp_viewporter", 1, viewporterMethods, 2, null, 0);

        var viewportMethods = AllocMessages(3);
        InitMessage(viewportMethods, 0, "destroy", "", nullTypes);
        InitMessage(viewportMethods, 1, "set_source", "ffff", nullTypes);
        InitMessage(viewportMethods, 2, "set_destination", "ii", nullTypes);
        InitInterface(WpViewport, "wp_viewport", 1, viewportMethods, 3, null, 0);

        var cursorShapeManagerMethods = AllocMessages(3);
        InitMessage(cursorShapeManagerMethods, 0, "destroy", "", nullTypes);
        InitMessage(cursorShapeManagerMethods, 1, "get_pointer", "no", AllocTypes2(WpCursorShapeDeviceV1, WlPointer));
        InitMessage(cursorShapeManagerMethods, 2, "get_tablet_tool_v2", "no", AllocTypes2(WpCursorShapeDeviceV1, null));
        InitInterface(WpCursorShapeManagerV1, "wp_cursor_shape_manager_v1", 1, cursorShapeManagerMethods, 3, null, 0);

        var cursorShapeDeviceMethods = AllocMessages(2);
        InitMessage(cursorShapeDeviceMethods, 0, "destroy", "", nullTypes);
        InitMessage(cursorShapeDeviceMethods, 1, "set_shape", "uu", nullTypes);
        InitInterface(WpCursorShapeDeviceV1, "wp_cursor_shape_device_v1", 1, cursorShapeDeviceMethods, 2, null, 0);
    }

    private static WaylandBindings.WlInterface* AllocInterface()
    {
        return (WaylandBindings.WlInterface*)NativeMemory.AllocZeroed((nuint)sizeof(WaylandBindings.WlInterface));
    }

    private static WaylandBindings.WlMessage* AllocMessages(int count)
    {
        return (WaylandBindings.WlMessage*)NativeMemory.AllocZeroed((nuint)(count * sizeof(WaylandBindings.WlMessage)));
    }

    private static byte* AllocUtf8String(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        byte* ptr = (byte*)NativeMemory.AllocZeroed((nuint)(bytes.Length + 1));
        for (int i = 0; i < bytes.Length; i++)
        {
            ptr[i] = bytes[i];
        }

        return ptr;
    }

    private static WaylandBindings.WlInterface** AllocTypes1(WaylandBindings.WlInterface* t0)
    {
        WaylandBindings.WlInterface** ptr = (WaylandBindings.WlInterface**)NativeMemory.AllocZeroed((nuint)sizeof(WaylandBindings.WlInterface*));
        ptr[0] = t0;
        return ptr;
    }

    private static WaylandBindings.WlInterface** AllocTypes2(WaylandBindings.WlInterface* t0, WaylandBindings.WlInterface* t1)
    {
        WaylandBindings.WlInterface** ptr = (WaylandBindings.WlInterface**)NativeMemory.AllocZeroed((nuint)(2 * sizeof(WaylandBindings.WlInterface*)));
        ptr[0] = t0;
        ptr[1] = t1;
        return ptr;
    }

    private static WaylandBindings.WlInterface** AllocTypes3(WaylandBindings.WlInterface* t0, WaylandBindings.WlInterface* t1, WaylandBindings.WlInterface* t2)
    {
        WaylandBindings.WlInterface** ptr = (WaylandBindings.WlInterface**)NativeMemory.AllocZeroed((nuint)(3 * sizeof(WaylandBindings.WlInterface*)));
        ptr[0] = t0;
        ptr[1] = t1;
        ptr[2] = t2;
        return ptr;
    }

    private static WaylandBindings.WlInterface** AllocTypes4(WaylandBindings.WlInterface* t0, WaylandBindings.WlInterface* t1, WaylandBindings.WlInterface* t2, WaylandBindings.WlInterface* t3)
    {
        WaylandBindings.WlInterface** ptr = (WaylandBindings.WlInterface**)NativeMemory.AllocZeroed((nuint)(4 * sizeof(WaylandBindings.WlInterface*)));
        ptr[0] = t0;
        ptr[1] = t1;
        ptr[2] = t2;
        ptr[3] = t3;
        return ptr;
    }

    private static void InitMessage(WaylandBindings.WlMessage* messages, int index, string name, string signature, WaylandBindings.WlInterface** types)
    {
        messages[index].Name = AllocUtf8String(name);
        messages[index].Signature = AllocUtf8String(signature);
        messages[index].Types = types;
    }

    private static void InitInterface(WaylandBindings.WlInterface* iface, string name, int version, WaylandBindings.WlMessage* methods, int methodCount, WaylandBindings.WlMessage* events, int eventCount)
    {
        iface->Name = AllocUtf8String(name);
        iface->Version = version;
        iface->MethodCount = methodCount;
        iface->Methods = methods;
        iface->EventCount = eventCount;
        iface->Events = events;
    }
}
