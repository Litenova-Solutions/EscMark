using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using Sdcb.SimdCodecs.Png;

namespace EscMark.Tests.Fixtures;

internal readonly record struct RgbImage(int Width, int Height, byte[] Rgb);

internal static class PngImageCodec
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static RgbImage ReadPpm(string ppmPath)
    {
        byte[] data = File.ReadAllBytes(ppmPath);
        int pos = 0;
        string magic = ReadPpmToken(data, ref pos);
        if (!string.Equals(magic, "P6", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unsupported PPM magic '{magic}' in {ppmPath}.");
        }

        int width = int.Parse(ReadPpmToken(data, ref pos), CultureInfo.InvariantCulture);
        int height = int.Parse(ReadPpmToken(data, ref pos), CultureInfo.InvariantCulture);
        int maxVal = int.Parse(ReadPpmToken(data, ref pos), CultureInfo.InvariantCulture);
        if (maxVal != 255 || width <= 0 || height <= 0)
        {
            throw new InvalidDataException($"Invalid PPM header ({width}x{height}, max={maxVal}) in {ppmPath}.");
        }

        // Single whitespace delimiter follows maxVal in P6 format.
        pos++;
        int expectedBytes = width * height * 3;
        if (pos + expectedBytes > data.Length)
        {
            throw new InvalidDataException($"Truncated PPM pixel payload in {ppmPath}.");
        }

        byte[] rgb = new byte[expectedBytes];
        Buffer.BlockCopy(data, pos, rgb, 0, expectedBytes);
        return new RgbImage(width, height, rgb);
    }

    public static RgbImage ReadPng(string pngPath)
    {
        byte[] bytes = File.ReadAllBytes(pngPath);
        if (!PngImageDecoder.TryReadInfo(bytes, out var info))
        {
            throw new InvalidDataException($"Invalid PNG header in {pngPath}.");
        }

        int width = info.Width;
        int height = info.Height;
        byte[] rgba = new byte[width * height * 4];
        if (!PngImageDecoder.TryDecodeIntoRgba8(bytes, rgba))
        {
            throw new InvalidDataException($"Failed to decode PNG pixels in {pngPath}.");
        }

        byte[] rgb = new byte[width * height * 3];
        for (int i = 0, j = 0; i < rgba.Length && j + 2 < rgb.Length; i += 4, j += 3)
        {
            rgb[j] = rgba[i];
            rgb[j + 1] = rgba[i + 1];
            rgb[j + 2] = rgba[i + 2];
        }

        return new RgbImage(width, height, rgb);
    }

    public static void WritePng(string pngPath, RgbImage image)
    {
        string? dir = Path.GetDirectoryName(pngPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using var ms = new MemoryStream();
        ms.Write(PngSignature);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[..4], image.Width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.Slice(4, 4), image.Height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 2; // RGB color type
        ihdr[10] = 0; // deflate compression
        ihdr[11] = 0; // adaptive filter
        ihdr[12] = 0; // non-interlaced
        WriteChunk(ms, "IHDR"u8, ihdr);

        byte[] compressed;
        using (var idatStream = new MemoryStream())
        {
            using (var zlib = new ZLibStream(idatStream, CompressionLevel.Optimal, leaveOpen: true))
            {
                int stride = image.Width * 3;
                byte[] rowBuf = new byte[stride + 1];
                rowBuf[0] = 0; // filter None
                for (int y = 0; y < image.Height; y++)
                {
                    Buffer.BlockCopy(image.Rgb, y * stride, rowBuf, 1, stride);
                    zlib.Write(rowBuf, 0, rowBuf.Length);
                }
            }

            compressed = idatStream.ToArray();
        }

        WriteChunk(ms, "IDAT"u8, compressed);
        WriteChunk(ms, "IEND"u8, ReadOnlySpan<byte>.Empty);

        File.WriteAllBytes(pngPath, ms.ToArray());
    }

    private static string ReadPpmToken(byte[] data, ref int pos)
    {
        while (pos < data.Length)
        {
            byte b = data[pos];
            if (b == (byte)'#')
            {
                while (pos < data.Length && data[pos] != (byte)'\n')
                {
                    pos++;
                }
            }
            else if (b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            {
                pos++;
            }
            else
            {
                break;
            }
        }

        int start = pos;
        while (pos < data.Length)
        {
            byte b = data[pos];
            if (b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'#')
            {
                break;
            }

            pos++;
        }

        return Encoding.ASCII.GetString(data, start, pos - start);
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> chunkType, ReadOnlySpan<byte> payload)
    {
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBytes, payload.Length);
        output.Write(lenBytes);
        output.Write(chunkType);
        output.Write(payload);

        uint crc = 0xFFFFFFFFu;
        crc = UpdateCrc(crc, chunkType);
        crc = UpdateCrc(crc, payload);
        crc ^= 0xFFFFFFFFu;

        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        output.Write(crcBytes);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        for (int i = 0; i < data.Length; i++)
        {
            crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1u) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}
