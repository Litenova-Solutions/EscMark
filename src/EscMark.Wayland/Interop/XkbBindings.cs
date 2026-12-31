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
    private static nint libraryHandle;
    private static delegate* unmanaged[Cdecl]<nint, byte*, int, nint> composeTableNewFromLocale;
    private static delegate* unmanaged[Cdecl]<nint, void> composeTableUnref;
    private static delegate* unmanaged[Cdecl]<nint, int, nint> composeStateNew;
    private static delegate* unmanaged[Cdecl]<nint, void> composeStateUnref;
    private static delegate* unmanaged[Cdecl]<nint, uint, int> composeStateFeed;
    private static delegate* unmanaged[Cdecl]<nint, int> composeStateGetStatus;
    private static delegate* unmanaged[Cdecl]<nint, byte*, nuint, int> composeStateGetUtf8;
    private static delegate* unmanaged[Cdecl]<nint, void> composeStateReset;

    public const int ContextNoFlags = 0;
    public const int KeymapFormatTextV1 = 1;
    public const int KeymapCompileNoFlags = 0;
    public const int StateModEffective = 1 << 3;
    public const int ComposeCompileNoFlags = 0;
    public const int ComposeStateNoFlags = 0;
    public const int ComposeNothing = 0;
    public const int ComposeComposing = 1;
    public const int ComposeComposed = 2;
    public const int ComposeCancelled = 3;

    public static bool ComposeAvailable =>
        composeTableNewFromLocale != null
        && composeTableUnref != null
        && composeStateNew != null
        && composeStateUnref != null
        && composeStateFeed != null
        && composeStateGetStatus != null
        && composeStateGetUtf8 != null
        && composeStateReset != null;

    public static bool TryEnsureLoaded()
    {
        lock (LoadLock)
        {
            if (loadAttempted)
            {
                return isLoaded;
            }

            loadAttempted = true;
            isLoaded = NativeLibrary.TryLoad("libxkbcommon.so.0", out libraryHandle);
            if (isLoaded && libraryHandle != 0)
            {
                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_table_new_from_locale", out nint pTableNew))
                {
                    composeTableNewFromLocale = (delegate* unmanaged[Cdecl]<nint, byte*, int, nint>)pTableNew;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_table_unref", out nint pTableUnref))
                {
                    composeTableUnref = (delegate* unmanaged[Cdecl]<nint, void>)pTableUnref;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_state_new", out nint pStateNew))
                {
                    composeStateNew = (delegate* unmanaged[Cdecl]<nint, int, nint>)pStateNew;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_state_unref", out nint pStateUnref))
                {
                    composeStateUnref = (delegate* unmanaged[Cdecl]<nint, void>)pStateUnref;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_state_feed", out nint pFeed))
                {
                    composeStateFeed = (delegate* unmanaged[Cdecl]<nint, uint, int>)pFeed;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_state_get_status", out nint pStatus))
                {
                    composeStateGetStatus = (delegate* unmanaged[Cdecl]<nint, int>)pStatus;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_state_get_utf8", out nint pUtf8))
                {
                    composeStateGetUtf8 = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>)pUtf8;
                }

                if (NativeLibrary.TryGetExport(libraryHandle, "xkb_compose_state_reset", out nint pReset))
                {
                    composeStateReset = (delegate* unmanaged[Cdecl]<nint, void>)pReset;
                }
            }

            return isLoaded;
        }
    }

    public static nint ComposeTableNewFromLocale(nint context, byte* locale, int flags)
        => composeTableNewFromLocale != null ? composeTableNewFromLocale(context, locale, flags) : 0;

    public static void ComposeTableUnref(nint table)
    {
        if (composeTableUnref != null)
        {
            composeTableUnref(table);
        }
    }

    public static nint ComposeStateNew(nint table, int flags)
        => composeStateNew != null ? composeStateNew(table, flags) : 0;

    public static void ComposeStateUnref(nint state)
    {
        if (composeStateUnref != null)
        {
            composeStateUnref(state);
        }
    }

    public static int ComposeStateFeed(nint state, uint keysym)
        => composeStateFeed != null ? composeStateFeed(state, keysym) : 0;

    public static int ComposeStateGetStatus(nint state)
        => composeStateGetStatus != null ? composeStateGetStatus(state) : ComposeNothing;

    public static int ComposeStateGetUtf8(nint state, byte* buffer, nuint size)
        => composeStateGetUtf8 != null ? composeStateGetUtf8(state, buffer, size) : 0;

    public static void ComposeStateReset(nint state)
    {
        if (composeStateReset != null)
        {
            composeStateReset(state);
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
