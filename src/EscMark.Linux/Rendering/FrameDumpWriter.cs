using System.Text;
using EscMark.Linux.Interop;

namespace EscMark.Linux.Rendering;

/// <summary>
/// Reads rendered pixels from an SDL2 renderer and writes a binary P6 PPM image for automated visual verification.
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
        byte[] pixels = new byte[height * pitch];

        fixed (byte* ptr = pixels)
        {
            if (SdlBindings.RenderReadPixels(renderer, null, SdlBindings.PixelFormatArgb8888, ptr, pitch) != 0)
            {
                throw new InvalidOperationException("SDL_RenderReadPixels failed.");
            }
        }

        using FileStream fs = File.Create(ppmPath);
        byte[] header = Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
        fs.Write(header);

        byte[] rgbRow = new byte[width * 3];
        for (int y = 0; y < height; y++)
        {
            int srcRow = y * pitch;
            for (int x = 0; x < width; x++)
            {
                int src = srcRow + (x * 4);
                int dst = x * 3;
                rgbRow[dst] = pixels[src + 2];
                rgbRow[dst + 1] = pixels[src + 1];
                rgbRow[dst + 2] = pixels[src];
            }

            fs.Write(rgbRow);
        }
    }
}
