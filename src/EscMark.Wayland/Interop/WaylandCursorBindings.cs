using System.Runtime.InteropServices;

namespace EscMark.Wayland.Interop;

/// <summary>
/// Source-generated P/Invoke bindings to <c>libwayland-cursor.so.0</c>.
/// </summary>
internal static unsafe partial class WaylandCursorBindings
{
    private static readonly Lock LoadLock = new();
    private static bool loadAttempted;
    private static bool isLoaded;

    public static bool TryEnsureLoaded()
    {
        lock (LoadLock)
        {
            if (loadAttempted)
            {
                return isLoaded;
            }

            loadAttempted = true;
            isLoaded = NativeLibrary.TryLoad("libwayland-cursor.so.0", out _);
            return isLoaded;
        }
    }

    [LibraryImport("libwayland-cursor.so.0", EntryPoint = "wl_cursor_theme_load", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint ThemeLoad(string? name, int size, nint shm);

    [LibraryImport("libwayland-cursor.so.0", EntryPoint = "wl_cursor_theme_destroy")]
    public static partial void ThemeDestroy(nint theme);

    [LibraryImport("libwayland-cursor.so.0", EntryPoint = "wl_cursor_theme_get_cursor", StringMarshalling = StringMarshalling.Utf8)]
    public static partial WlCursor* ThemeGetCursor(nint theme, string name);

    [LibraryImport("libwayland-cursor.so.0", EntryPoint = "wl_cursor_image_get_buffer")]
    public static partial nint ImageGetBuffer(WlCursorImage* image);

    [StructLayout(LayoutKind.Sequential)]
    public struct WlCursorImage
    {
        public uint Width;
        public uint Height;
        public uint HotspotX;
        public uint HotspotY;
        public uint Delay;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlCursor
    {
        public uint ImageCount;
        public WlCursorImage** Images;
        public byte* Name;
    }
}
