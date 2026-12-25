using System.Buffers;
using System.Text;
using EscMark.Linux.Abstractions.Rendering;

namespace EscMark.Linux.Rendering;

/// <summary>
/// Reads rendered pixels from any <see cref="IRenderTarget"/> and writes a binary P6 PPM image in a single pooled write.
/// </summary>
internal sealed class FrameDumpWriter
{
    /// <summary>Captures the current render target output and writes it as a binary PPM file to <paramref name="ppmPath"/>.</summary>
    /// <param name="target">Active render target.</param>
    /// <param name="ppmPath">Output file path.</param>
    public void WritePpm(IRenderTarget target, string ppmPath)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(ppmPath);

        int width = target.OutputWidthPx;
        int height = target.OutputHeightPx;
        int rgbBytes = width * height * 3;
        byte[] header = Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
        int totalOutBytes = header.Length + rgbBytes;

        byte[] output = ArrayPool<byte>.Shared.Rent(totalOutBytes);
        try
        {
            header.CopyTo(output, 0);
            target.CopyRgb24To(output.AsSpan(header.Length, rgbBytes));

            using FileStream fs = new(ppmPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 1);
            fs.Write(output.AsSpan(0, totalOutBytes));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(output);
        }
    }
}
