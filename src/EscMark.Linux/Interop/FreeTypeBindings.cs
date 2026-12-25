using System.Runtime.InteropServices;

namespace EscMark.Linux.Interop;

/// <summary>
/// Source-generated P/Invoke bindings to system <c>libfreetype.so.6</c> with LP64 x86_64 struct layouts.
/// </summary>
internal static unsafe partial class FreeTypeBindings
{
    private const string LibraryName = "libfreetype.so.6";

    public const int LoadDefault = 0x0;
    public const int LoadRender = 1 << 2;
    public const int LoadTargetLight = (1 & 15) << 16;

    // Exact LP64 x86_64 offsets inside FT_FaceRec, FT_SizeRec, and FT_GlyphSlotRec (FreeType 2 ABI).
    public const int FaceGlyphSlotOffset = 152;
    public const int FaceSizeOffset = 160;

    public const int SizeMetricsAscenderOffset = 48;
    public const int SizeMetricsDescenderOffset = 56;
    public const int SizeMetricsHeightOffset = 64;
    public const int SizeMetricsMaxAdvanceOffset = 72;

    public const int SlotAdvanceXOffset = 128;
    public const int SlotBitmapOffset = 152;
    public const int SlotBitmapLeftOffset = 192;
    public const int SlotBitmapTopOffset = 196;

    [LibraryImport(LibraryName, EntryPoint = "FT_Init_FreeType")]
    public static partial int InitFreeType(out nint library);

    [LibraryImport(LibraryName, EntryPoint = "FT_Done_FreeType")]
    public static partial int DoneFreeType(nint library);

    [LibraryImport(LibraryName, EntryPoint = "FT_New_Face", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int NewFace(nint library, string filePath, nint faceIndex, out nint face);

    [LibraryImport(LibraryName, EntryPoint = "FT_Done_Face")]
    public static partial int DoneFace(nint face);

    [LibraryImport(LibraryName, EntryPoint = "FT_Set_Pixel_Sizes")]
    [SuppressGCTransition]
    public static partial int SetPixelSizes(nint face, uint pixelWidth, uint pixelHeight);

    [LibraryImport(LibraryName, EntryPoint = "FT_Get_Char_Index")]
    [SuppressGCTransition]
    public static partial uint GetCharIndex(nint face, nuint charCode);

    [LibraryImport(LibraryName, EntryPoint = "FT_Load_Glyph")]
    public static partial int LoadGlyph(nint face, uint glyphIndex, int loadFlags);

    [LibraryImport(LibraryName, EntryPoint = "FT_Load_Char")]
    public static partial int LoadChar(nint face, nuint charCode, int loadFlags);

    [StructLayout(LayoutKind.Sequential)]
    public struct FtBitmap
    {
        public uint Rows;
        public uint Width;
        public int Pitch;
        public byte* Buffer;
        public ushort NumGrays;
        public byte PixelMode;
        public byte PaletteMode;
        public nint Palette;
    }

    public static nint GetGlyphSlot(nint face) => *(nint*)((byte*)face + FaceGlyphSlotOffset);

    public static nint GetSize(nint face) => *(nint*)((byte*)face + FaceSizeOffset);

    public static void ReadSizeMetrics(nint face, out int ascenderPx, out int descenderPx, out int heightPx, out int maxAdvancePx)
    {
        byte* sizePtr = (byte*)GetSize(face);
        long asc = *(long*)(sizePtr + SizeMetricsAscenderOffset);
        long desc = *(long*)(sizePtr + SizeMetricsDescenderOffset);
        long height = *(long*)(sizePtr + SizeMetricsHeightOffset);
        long maxAdv = *(long*)(sizePtr + SizeMetricsMaxAdvanceOffset);

        ascenderPx = (int)((asc + 32) >> 6);
        descenderPx = (int)((-desc + 32) >> 6);
        heightPx = (int)((height + 32) >> 6);
        maxAdvancePx = (int)((maxAdv + 32) >> 6);
    }

    public static void ReadGlyphBitmap(
        nint face,
        out FtBitmap bitmap,
        out int bitmapLeft,
        out int bitmapTop,
        out int advancePx)
    {
        byte* slotPtr = (byte*)GetGlyphSlot(face);
        bitmap = *(FtBitmap*)(slotPtr + SlotBitmapOffset);
        bitmapLeft = *(int*)(slotPtr + SlotBitmapLeftOffset);
        bitmapTop = *(int*)(slotPtr + SlotBitmapTopOffset);
        long advX = *(long*)(slotPtr + SlotAdvanceXOffset);
        advancePx = (int)((advX + 32) >> 6);
    }
}
