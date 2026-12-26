using System.Runtime.InteropServices;

namespace EscMark.Wayland.Interop;

/// <summary>
/// Source-generated P/Invoke bindings to <c>libwayland-client.so.0</c>.
/// </summary>
internal static unsafe partial class WaylandBindings
{
    private const string LibName = "libwayland-client.so.0";

    private static readonly Lock LoadLock = new();
    private static nint libraryHandle;
    private static bool loadAttempted;
    private static bool isLoaded;

    public const uint MarshalFlagDestroy = 1u;

    public static bool TryEnsureLoaded()
    {
        lock (LoadLock)
        {
            if (loadAttempted)
            {
                return isLoaded;
            }

            loadAttempted = true;
            isLoaded = NativeLibrary.TryLoad(LibName, out libraryHandle);
            return isLoaded;
        }
    }

    public static WlInterface* GetCoreInterface(string symbolName)
    {
        if (TryEnsureLoaded() == false)
        {
            return null;
        }

        try
        {
            return (WlInterface*)NativeLibrary.GetExport(libraryHandle, symbolName);
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    public static nint MarshalVoid(nint proxy, uint opcode, uint flags = 0)
    {
        return ProxyMarshalArrayFlags(proxy, opcode, null, ProxyGetVersion(proxy), flags, null);
    }

    public static nint MarshalArgs(nint proxy, uint opcode, WlInterface* iface, uint version, uint flags, Span<WlArgument> args)
    {
        if (args.Length == 0)
        {
            return ProxyMarshalArrayFlags(proxy, opcode, iface, version, flags, null);
        }

        fixed (WlArgument* argsPtr = args)
        {
            return ProxyMarshalArrayFlags(proxy, opcode, iface, version, flags, argsPtr);
        }
    }

    public static double FixedToDouble(int wlFixed) => wlFixed / 256.0;

    public static int DoubleToFixed(double value) => (int)Math.Round(value * 256.0);

    [LibraryImport(LibName, EntryPoint = "wl_display_connect", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint DisplayConnect(string? name);

    [LibraryImport(LibName, EntryPoint = "wl_display_disconnect")]
    public static partial void DisplayDisconnect(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_get_fd")]
    public static partial int DisplayGetFd(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_flush")]
    public static partial int DisplayFlush(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_roundtrip")]
    public static partial int DisplayRoundtrip(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_dispatch")]
    public static partial int DisplayDispatch(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_dispatch_pending")]
    public static partial int DisplayDispatchPending(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_prepare_read")]
    public static partial int DisplayPrepareRead(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_read_events")]
    public static partial int DisplayReadEvents(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_cancel_read")]
    public static partial void DisplayCancelRead(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_display_get_error")]
    public static partial int DisplayGetError(nint display);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_marshal_array_flags")]
    public static partial nint ProxyMarshalArrayFlags(nint proxy, uint opcode, WlInterface* iface, uint version, uint flags, WlArgument* args);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_add_dispatcher")]
    public static partial int ProxyAddDispatcher(nint proxy, delegate* unmanaged[Cdecl]<void*, void*, uint, WlMessage*, WlArgument*, int> dispatcher, void* implementation, void* data);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_destroy")]
    public static partial void ProxyDestroy(nint proxy);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_get_version")]
    public static partial uint ProxyGetVersion(nint proxy);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_get_id")]
    public static partial uint ProxyGetId(nint proxy);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_set_user_data")]
    public static partial void ProxySetUserData(nint proxy, nint data);

    [LibraryImport(LibName, EntryPoint = "wl_proxy_get_user_data")]
    public static partial nint ProxyGetUserData(nint proxy);

    [StructLayout(LayoutKind.Sequential)]
    public struct WlMessage
    {
        public byte* Name;
        public byte* Signature;
        public WlInterface** Types;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlInterface
    {
        public byte* Name;
        public int Version;
        public int MethodCount;
        public WlMessage* Methods;
        public int EventCount;
        public WlMessage* Events;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlArray
    {
        public nuint Size;
        public nuint Alloc;
        public void* Data;
    }

    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public struct WlArgument
    {
        [FieldOffset(0)] public int I;
        [FieldOffset(0)] public uint U;
        [FieldOffset(0)] public int F;
        [FieldOffset(0)] public byte* S;
        [FieldOffset(0)] public nint O;
        [FieldOffset(0)] public uint N;
        [FieldOffset(0)] public WlArray* A;
        [FieldOffset(0)] public int H;
    }
}
