using System.Runtime.InteropServices;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Optional runtime-bound native <c>libwebp.so.7</c> RGBA8 decoder with seamless fallback when the system library is absent.
/// </summary>
internal static unsafe class NativeWebpDecoder
{
    private static readonly delegate* unmanaged[Cdecl]<byte*, nuint, byte*, nuint, int, byte*> DecodeRgbaInto = LoadDecodeFunction();

    public static bool IsAvailable => DecodeRgbaInto is not null;

    public static bool TryDecodeRgba(ReadOnlySpan<byte> encoded, Span<byte> destination, int width)
    {
        if (DecodeRgbaInto is null || encoded.IsEmpty || destination.IsEmpty || width <= 0)
        {
            return false;
        }

        fixed (byte* srcPtr = encoded)
        fixed (byte* dstPtr = destination)
        {
            byte* result = DecodeRgbaInto(srcPtr, (nuint)encoded.Length, dstPtr, (nuint)destination.Length, width * 4);
            return result is not null;
        }
    }

    private static delegate* unmanaged[Cdecl]<byte*, nuint, byte*, nuint, int, byte*> LoadDecodeFunction()
    {
        if (NativeLibrary.TryLoad("libwebp.so.7", out nint handle)
            || NativeLibrary.TryLoad("libwebp.so.6", out handle)
            || NativeLibrary.TryLoad("libwebp.so", out handle))
        {
            if (NativeLibrary.TryGetExport(handle, "WebPDecodeRGBAInto", out nint fnPtr))
            {
                return (delegate* unmanaged[Cdecl]<byte*, nuint, byte*, nuint, int, byte*>)fnPtr;
            }
        }

        return null;
    }
}
