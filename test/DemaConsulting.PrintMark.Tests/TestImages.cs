using System.IO.Compression;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Makes small image files for the tests of image layers, so that no binary fixtures are checked in.
/// </summary>
internal static class TestImages
{
    /// <summary>
    ///     Makes a PNG with 8-bit RGB pixels of one color (no alpha channel, not interlaced).
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="red">The red component.</param>
    /// <param name="green">The green component.</param>
    /// <param name="blue">The blue component.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] Png(int width, int height, byte red = 200, byte green = 40, byte blue = 40) =>
        PngOf(width, height, 2, red, green, blue);

    /// <summary>
    ///     Makes a PNG with an alpha channel, which the PDF library cannot embed as it is.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] PngWithAlpha(int width, int height) => PngOf(width, height, 6, 10, 20, 30);

    /// <summary>
    ///     Makes the skeleton of a baseline JPEG file: the markers that tell the size and the color components, with no
    ///     image data; enough for a PDF library that embeds the file without decoding it.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] Jpeg(int width, int height) =>
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
        0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
        0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00,
        0x00,
        0xFF, 0xD9
    ];

    /// <summary>
    ///     Makes a PNG with an alpha channel whose pixels are half transparent (so that an image with a soft mask is
    ///     needed to keep the transparency).
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] PngTranslucent(int width, int height)
    {
        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < width; x++)
            {
                raw.Write([200, 40, 40, (byte)(x % 2 == 0 ? 255 : 100)]);
            }
        }

        return Assemble(width, height, 6, 0, Deflate(raw.ToArray()), null);
    }

    /// <summary>
    ///     Makes an interlaced (Adam7) PNG with 8-bit RGB pixels, a kind that the PDF library cannot embed as it is.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] PngInterlaced(int width, int height)
    {
        (int X, int Y, int Dx, int Dy)[] passes = [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)];
        using var raw = new MemoryStream();
        foreach (var (x0, y0, dx, dy) in passes)
        {
            if (x0 >= width || y0 >= height)
            {
                continue;
            }

            for (var y = y0; y < height; y += dy)
            {
                raw.WriteByte(0);
                for (var x = x0; x < width; x += dx)
                {
                    raw.Write([(byte)(x * 255 / width), (byte)(y * 255 / height), 128]);
                }
            }
        }

        return Assemble(width, height, 2, 1, Deflate(raw.ToArray()), null);
    }

    /// <summary>
    ///     Makes a PNG with a palette of three colors.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="transparency">The content of the <c>tRNS</c> chunk (one alpha value per leading palette entry), or <see langword="null"/> for none.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] PngPalette(int width, int height, byte[]? transparency = null)
    {
        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < width; x++)
            {
                raw.WriteByte((byte)(x % 3));
            }
        }

        return Assemble(width, height, 3, 0, Deflate(raw.ToArray()), [255, 0, 0, 0, 255, 0, 0, 0, 255], 8, transparency);
    }

    /// <summary>
    ///     Makes a PNG with 16-bit RGB pixels (no alpha channel, not interlaced), which the PDF library embeds as it is.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] PngRgb16(int width, int height)
    {
        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < width; x++)
            {
                raw.Write([0x80, 0x00, 0x40, 0x00, 0xC0, 0x00]);
            }
        }

        return Assemble(width, height, 2, 0, Deflate(raw.ToArray()), null, 16);
    }

    /// <summary>
    ///     Damages the content of the first <c>IDAT</c> chunk of a PNG so that its checksum no longer matches.
    /// </summary>
    /// <param name="png">The bytes of a PNG file.</param>
    /// <returns>A copy with a damaged chunk.</returns>
    public static byte[] WithBadCrc(byte[] png)
    {
        var copy = (byte[])png.Clone();
        var at = IndexOf(copy, "IDAT") + 4;
        copy[at] ^= 0xFF;
        return copy;
    }

    private static int IndexOf(byte[] data, string type)
    {
        for (var i = 0; i + 4 <= data.Length; i++)
        {
            if (data[i] == type[0] && data[i + 1] == type[1] && data[i + 2] == type[2] && data[i + 3] == type[3])
            {
                return i;
            }
        }

        return -1;
    }

    private static byte[] Deflate(byte[] raw)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            zlib.Write(raw);
        }

        return compressed.ToArray();
    }

    private static byte[] Assemble(int width, int height, byte colorType, byte interlace, byte[] compressed, byte[]? palette, byte bitDepth = 8, byte[]? transparency = null)
    {
        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        WriteInt(header, 0, width);
        WriteInt(header, 4, height);
        header[8] = bitDepth;
        header[9] = colorType;
        header[12] = interlace;
        Chunk(file, "IHDR", header);
        if (palette is not null)
        {
            Chunk(file, "PLTE", palette);
        }

        if (transparency is not null)
        {
            Chunk(file, "tRNS", transparency);
        }

        Chunk(file, "IDAT", compressed);
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    private static byte[] PngOf(int width, int height, byte colorType, byte red, byte green, byte blue)
    {
        var channels = colorType == 6 ? 4 : 3;
        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < width; x++)
            {
                raw.WriteByte(red);
                raw.WriteByte(green);
                raw.WriteByte(blue);
                if (channels == 4)
                {
                    raw.WriteByte(255);
                }
            }
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            zlib.Write(raw.ToArray());
        }

        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        WriteInt(header, 0, width);
        WriteInt(header, 4, height);
        header[8] = 8;
        header[9] = colorType;
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    private static void WriteInt(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static void Chunk(Stream stream, string type, byte[] data)
    {
        var length = new byte[4];
        WriteInt(length, 0, data.Length);
        stream.Write(length);
        var body = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++)
        {
            body[i] = (byte)type[i];
        }

        data.CopyTo(body, 4);
        stream.Write(body);
        var crc = new byte[4];
        WriteInt(crc, 0, unchecked((int)Crc32(body)));
        stream.Write(crc);
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
