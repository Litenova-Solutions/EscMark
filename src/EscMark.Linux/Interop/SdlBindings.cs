using System.Runtime.InteropServices;

namespace EscMark.Linux.Interop;

/// <summary>
/// Source-generated P/Invoke bindings to system <c>libSDL2-2.0.so.0</c>.
/// </summary>
internal static unsafe partial class SdlBindings
{
    private const string LibraryName = "libSDL2-2.0.so.0";

    public const uint InitVideo = 0x00000020u;
    public const int WindowPosCentered = 0x2FFF0000;

    public const uint WindowHidden = 0x00000008u;
    public const uint WindowBorderless = 0x00000010u;
    public const uint WindowResizable = 0x00000020u;
    public const uint WindowMaximized = 0x00000080u;
    public const uint WindowAllowHighDpi = 0x00002000u;

    public const int HitTestNormal = 0;
    public const int HitTestDraggable = 1;
    public const int HitTestResizeTopLeft = 2;
    public const int HitTestResizeTop = 3;
    public const int HitTestResizeTopRight = 4;
    public const int HitTestResizeRight = 5;
    public const int HitTestResizeBottomRight = 6;
    public const int HitTestResizeBottom = 7;
    public const int HitTestResizeBottomLeft = 8;
    public const int HitTestResizeLeft = 9;

    public const uint RendererSoftware = 0x00000001u;
    public const uint RendererAccelerated = 0x00000002u;
    public const uint RendererPresentVSync = 0x00000004u;

    public const uint PixelFormatArgb8888 = 0x16362004u;
    public const uint PixelFormatAbgr8888 = 0x16762004u;
    public const int TextureAccessStatic = 0;
    public const int TextureAccessStreaming = 1;
    public const int BlendModeBlend = 1;
    public const int ScaleModeLinear = 1;

    public const uint EventQuit = 0x100u;
    public const uint EventWindow = 0x200u;
    public const uint EventKeyDown = 0x300u;
    public const uint EventTextInput = 0x303u;
    public const uint EventMouseMotion = 0x400u;
    public const uint EventMouseButtonDown = 0x401u;
    public const uint EventMouseButtonUp = 0x402u;
    public const uint EventMouseWheel = 0x403u;
    public const uint EventInvalid = 0xFFFFFFFFu;

    public const byte WindowEventExposed = 3;
    public const byte WindowEventResized = 5;
    public const byte WindowEventSizeChanged = 6;

    public const int SystemCursorArrow = 0;
    public const int SystemCursorIBeam = 1;
    public const int SystemCursorSizeNwSe = 5;
    public const int SystemCursorSizeNeSw = 6;
    public const int SystemCursorSizeNs = 7;
    public const int SystemCursorSizeWe = 8;
    public const int SystemCursorSizeAll = 9;
    public const int SystemCursorHand = 11;

    public const ushort KmodLShift = 0x0001;
    public const ushort KmodRShift = 0x0002;
    public const ushort KmodLCtrl = 0x0040;
    public const ushort KmodRCtrl = 0x0080;
    public const ushort KmodLAlt = 0x0100;
    public const ushort KmodRAlt = 0x0200;

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetHint", StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetHint(string name, string value);

    [LibraryImport(LibraryName, EntryPoint = "SDL_Init")]
    public static partial int Init(uint flags);

    [LibraryImport(LibraryName, EntryPoint = "SDL_Quit")]
    public static partial void Quit();

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetError")]
    public static partial nint GetError();

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetCurrentVideoDriver")]
    public static partial nint GetCurrentVideoDriver();

    [LibraryImport(LibraryName, EntryPoint = "SDL_CreateWindow", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint CreateWindow(string title, int x, int y, int w, int h, uint flags);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetWindowTitle", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void SetWindowTitle(nint window, string title);

    [LibraryImport(LibraryName, EntryPoint = "SDL_DestroyWindow")]
    public static partial void DestroyWindow(nint window);

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetWindowSize")]
    [SuppressGCTransition]
    public static partial void GetWindowSize(nint window, out int w, out int h);

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetWindowFlags")]
    [SuppressGCTransition]
    public static partial uint GetWindowFlags(nint window);

    [LibraryImport(LibraryName, EntryPoint = "SDL_MinimizeWindow")]
    public static partial void MinimizeWindow(nint window);

    [LibraryImport(LibraryName, EntryPoint = "SDL_MaximizeWindow")]
    public static partial void MaximizeWindow(nint window);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RestoreWindow")]
    public static partial void RestoreWindow(nint window);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetWindowBordered")]
    public static partial void SetWindowBordered(nint window, [MarshalAs(UnmanagedType.Bool)] bool bordered);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetWindowResizable")]
    public static partial void SetWindowResizable(nint window, [MarshalAs(UnmanagedType.Bool)] bool resizable);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetWindowMinimumSize")]
    public static partial void SetWindowMinimumSize(nint window, int minW, int minH);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetWindowHitTest")]
    public static partial int SetWindowHitTest(
        nint window,
        delegate* unmanaged[Cdecl]<nint, SdlPoint*, nint, int> callback,
        nint callbackData);

    [LibraryImport(LibraryName, EntryPoint = "SDL_CreateRenderer")]
    public static partial nint CreateRenderer(nint window, int index, uint flags);

    [LibraryImport(LibraryName, EntryPoint = "SDL_DestroyRenderer")]
    public static partial void DestroyRenderer(nint renderer);

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetRendererOutputSize")]
    [SuppressGCTransition]
    public static partial int GetRendererOutputSize(nint renderer, out int w, out int h);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetRenderDrawBlendMode")]
    [SuppressGCTransition]
    public static partial int SetRenderDrawBlendMode(nint renderer, int blendMode);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetRenderDrawColor")]
    [SuppressGCTransition]
    public static partial int SetRenderDrawColor(nint renderer, byte r, byte g, byte b, byte a);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RenderClear")]
    public static partial int RenderClear(nint renderer);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RenderPresent")]
    public static partial void RenderPresent(nint renderer);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RenderSetClipRect")]
    [SuppressGCTransition]
    public static partial int RenderSetClipRect(nint renderer, SdlRect* rect);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RenderReadPixels")]
    public static partial int RenderReadPixels(nint renderer, SdlRect* rect, uint format, void* pixels, int pitch);

    [LibraryImport(LibraryName, EntryPoint = "SDL_CreateTexture")]
    public static partial nint CreateTexture(nint renderer, uint format, int access, int w, int h);

    [LibraryImport(LibraryName, EntryPoint = "SDL_DestroyTexture")]
    public static partial void DestroyTexture(nint texture);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetTextureBlendMode")]
    public static partial int SetTextureBlendMode(nint texture, int blendMode);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetTextureScaleMode")]
    public static partial int SetTextureScaleMode(nint texture, int scaleMode);

    [LibraryImport(LibraryName, EntryPoint = "SDL_UpdateTexture")]
    public static partial int UpdateTexture(nint texture, SdlRect* rect, void* pixels, int pitch);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RenderCopy")]
    public static partial int RenderCopy(nint renderer, nint texture, nint srcRect, ref SdlRect dstRect);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RenderGeometry")]
    public static partial int RenderGeometry(
        nint renderer,
        nint texture,
        SdlVertex* vertices,
        int numVertices,
        int* indices,
        int numIndices);

    [LibraryImport(LibraryName, EntryPoint = "SDL_PollEvent")]
    public static partial int PollEvent(SdlEvent* ev);

    [LibraryImport(LibraryName, EntryPoint = "SDL_WaitEventTimeout")]
    public static partial int WaitEventTimeout(SdlEvent* ev, int timeoutMs);

    [LibraryImport(LibraryName, EntryPoint = "SDL_RegisterEvents")]
    public static partial uint RegisterEvents(int numEvents);

    [LibraryImport(LibraryName, EntryPoint = "SDL_PushEvent")]
    public static partial int PushEvent(SdlEvent* ev);

    [LibraryImport(LibraryName, EntryPoint = "SDL_StartTextInput")]
    public static partial void StartTextInput();

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetModState")]
    public static partial ushort GetModState();

    [LibraryImport(LibraryName, EntryPoint = "SDL_GetClipboardText")]
    public static partial nint GetClipboardText();

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetClipboardText", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SetClipboardText(string text);

    [LibraryImport(LibraryName, EntryPoint = "SDL_free")]
    public static partial void Free(nint ptr);

    [LibraryImport(LibraryName, EntryPoint = "SDL_CreateSystemCursor")]
    public static partial nint CreateSystemCursor(int cursorId);

    [LibraryImport(LibraryName, EntryPoint = "SDL_SetCursor")]
    public static partial void SetCursor(nint cursor);

    [LibraryImport(LibraryName, EntryPoint = "SDL_FreeCursor")]
    public static partial void FreeCursor(nint cursor);

    [StructLayout(LayoutKind.Sequential)]
    public struct SdlPoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SdlRect
    {
        public int X;
        public int Y;
        public int W;
        public int H;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SdlFPoint
    {
        public float X;
        public float Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SdlColor
    {
        public byte R;
        public byte G;
        public byte B;
        public byte A;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SdlVertex
    {
        public SdlFPoint Position;
        public SdlColor Color;
        public SdlFPoint TexCoord;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    public struct SdlEvent
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(12)] public byte WindowEventType;
        [FieldOffset(16)] public int WindowData1;
        [FieldOffset(20)] public int WindowData2;

        // Keyboard (SDL_KeyboardEvent)
        [FieldOffset(13)] public byte KeyRepeat;
        [FieldOffset(16)] public int KeyScancode;
        [FieldOffset(20)] public int KeySym;
        [FieldOffset(24)] public ushort KeyMod;

        // Text input (SDL_TextInputEvent: text[32] at offset 12)
        [FieldOffset(12)] public fixed byte TextBytes[32];

        // Mouse motion (SDL_MouseMotionEvent)
        [FieldOffset(16)] public uint MotionState;
        [FieldOffset(20)] public int MotionX;
        [FieldOffset(24)] public int MotionY;

        // Mouse button (SDL_MouseButtonEvent)
        [FieldOffset(16)] public byte Button;
        [FieldOffset(18)] public byte ButtonClicks;
        [FieldOffset(20)] public int ButtonX;
        [FieldOffset(24)] public int ButtonY;

        // Mouse wheel (SDL_MouseWheelEvent)
        [FieldOffset(16)] public int WheelX;
        [FieldOffset(20)] public int WheelY;
        [FieldOffset(24)] public uint WheelDirection;
        [FieldOffset(28)] public float WheelPreciseX;
        [FieldOffset(32)] public float WheelPreciseY;
        [FieldOffset(36)] public int WheelMouseX;
        [FieldOffset(40)] public int WheelMouseY;
    }
}
