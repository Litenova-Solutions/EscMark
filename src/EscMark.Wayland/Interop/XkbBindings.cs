using System.Runtime.InteropServices;

namespace EscMark.Wayland.Interop;

/// <summary>
/// Source-generated P/Invoke bindings to <c>libxkbcommon.so.0</c>.
/// </summary>
internal static unsafe partial class XkbBindings
{
    private static readonly Lock LoadLock = new();
    private static bool loadAttempted;
    private static bool isLoaded;

    public const int ContextNoFlags = 0;
    public const int KeymapFormatTextV1 = 1;
    public const int KeymapCompileNoFlags = 0;
    public const int StateModEffective = 1 << 3;

    public static bool TryEnsureLoaded()
    {
        lock (LoadLock)
        {
            if (loadAttempted)
            {
                return isLoaded;
            }

            loadAttempted = true;
            isLoaded = NativeLibrary.TryLoad("libxkbcommon.so.0", out _);
            return isLoaded;
        }
    }

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_context_new")]
    public static partial nint ContextNew(int flags);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_context_unref")]
    public static partial void ContextUnref(nint context);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_keymap_new_from_string")]
    public static partial nint KeymapNewFromString(nint context, byte* str, int format, int flags);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_keymap_unref")]
    public static partial void KeymapUnref(nint keymap);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_state_new")]
    public static partial nint StateNew(nint keymap);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_state_unref")]
    public static partial void StateUnref(nint state);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_state_update_mask")]
    public static partial uint StateUpdateMask(nint state, uint depressedMods, uint latchedMods, uint lockedMods, uint depressedLayout, uint latchedLayout, uint lockedLayout);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_state_key_get_one_sym")]
    public static partial uint StateKeyGetOneSym(nint state, uint key);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_state_key_get_utf8")]
    public static partial int StateKeyGetUtf8(nint state, uint key, byte* buffer, nuint size);

    [LibraryImport("libxkbcommon.so.0", EntryPoint = "xkb_state_mod_name_is_active", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int StateModNameIsActive(nint state, string name, int type);
}
