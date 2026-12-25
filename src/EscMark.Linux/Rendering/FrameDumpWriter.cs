using System.Buffers;
using System.Text;
using EscMark.Linux.Interop;

namespace EscMark.Linux.Rendering;

/// <summary>
/// Reads rendered pixels from an SDL2 renderer and writes a binary P6 PPM image in a single pooled write.
/// </summary>
internal sealed unsafe class FrameDumpWriter
{
    /// <summary>Captures the current renderer output and writes it as a binary PPM file to <paramref name="ppmPath"/>.</summary>
    /// <param name="renderer">Native SDL2 renderer handle.</param>
    /// <param name="ppmPath">Output file path.</param>
    public void WritePpm(nint renderer, string ppmPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ppmPath);

        SdlBindings.GetRendererOutputSize(renderer, out int width, out int height);
        int pitch = width * 4;
        int argbBytes = height * pitch;
        int rgbBytes = width * height * 3;
        byte[] header = Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
        int totalOutBytes = header.Length + rgbBytes;

        byte[] pixels = ArrayPool<byte>.Shared.Rent(argbBytes);
        byte[] output = ArrayPool<byte>.Shared.Rent(totalOutBytes);
        try
        {
            fixed (byte* srcPtr = pixels)
            {
                if (SdlBindings.RenderReadPixels(renderer, null, SdlBindings.PixelFormatArgb8888, srcPtr, pitch) != 0)
                {
                    throw new InvalidOperationException("SDL_RenderReadPixels failed.");
                }

                header.CopyTo(output, 0);
                fixed (byte* outBase = output)
                {
                    byte* dst = outBase + header.Length;
                    byte* src = srcPtr;
                    byte* srcEnd = srcPtr + argbBytes;
                    while (src < srcEnd)
                    {
                        dst[0] = src[2];
                        dst[1] = src[1];
                        dst[2] = src[0];
                        src += 4;
                        dst += 3;
                    }
                }
            }

            using FileStream fs = new(ppmPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 1);
            fs.Write(output.AsSpan(0, totalOutBytes));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
            ArrayPool<byte>.Shared.Return(output);
        }
    }
}
