using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace OtsSoftwareTests;

/// <summary>
///     Builds small picture files from scratch for the tests of the packages that read pictures, so that no binary
///     test file has to be stored and every test sees exactly the bytes that it names.
/// </summary>
internal static class TestPictures
{
    /// <summary>
    ///     The PNG color types that <see cref="Png"/> writes.
    /// </summary>
    public enum PngColor
    {
        /// <summary>
        ///     Three samples per pixel (red, green, blue), 8 bits each.
        /// </summary>
        Rgb = 2,

        /// <summary>
        ///     Four samples per pixel (red, green, blue, alpha), 8 bits each.
        /// </summary>
        Rgba = 6
    }

    /// <summary>
    ///     Writes a PNG file of one solid color.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="color">The color type.</param>
    /// <param name="alpha">The alpha of every pixel (ignored for <see cref="PngColor.Rgb"/>).</param>
    /// <param name="interlaced">Whether the header declares Adam7 interlacing (the pixel data is then not valid).</param>
    /// <returns>The file bytes.</returns>
    public static byte[] Png(int width, int height, PngColor color, byte alpha = 255, bool interlaced = false)
    {
        var channels = color == PngColor.Rgba ? 4 : 3;
        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            // Each row starts with its filter type, 0 for none
            raw.WriteByte(0);
            for (var x = 0; x < width; x++)
            {
                raw.WriteByte(200);
                raw.WriteByte(40);
                raw.WriteByte(60);
                if (channels == 4)
                {
                    raw.WriteByte(alpha);
                }
            }
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            zlib.Write(raw.ToArray());
        }

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = (byte)color;
        header[12] = interlaced ? (byte)1 : (byte)0;

        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    /// <summary>
    ///     Damages a PNG file by flipping a bit of the checksum of its header chunk.
    /// </summary>
    /// <param name="png">A PNG file made by <see cref="Png"/>.</param>
    /// <returns>The damaged copy.</returns>
    public static byte[] WithBadChecksum(byte[] png)
    {
        var copy = (byte[])png.Clone();

        // The header chunk is 8 bytes of signature, 4 of length, 4 of type, 13 of data, and then its 4-byte checksum
        copy[8 + 4 + 4 + 13] ^= 0x01;
        return copy;
    }

    /// <summary>
    ///     Writes a 24-bit uncompressed BMP file of one solid color.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] Bmp(int width, int height)
    {
        var stride = ((width * 3) + 3) & ~3;
        var size = 54 + (stride * height);
        var file = new byte[size];
        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), size);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(22), height);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(28), 24);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(34), stride * height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = 54 + (y * stride) + (x * 3);
                file[offset] = 60;
                file[offset + 1] = 40;
                file[offset + 2] = 200;
            }
        }

        return file;
    }

    /// <summary>
    ///     The red, green, and blue of the solid color that every picture of this class has (the JPEG, being lossy, has
    ///     it within a few levels).
    /// </summary>
    public static readonly byte[] SolidRgb = [200, 40, 60];

    /// <summary>
    ///     Writes a GIF file of one solid color: a global color table of 256 entries whose first entry is the solid color,
    ///     and LZW data that restarts the code table with a clear code, so that every pixel is one literal code.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels; the picture may have at most 250 pixels.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] Gif(int width, int height)
    {
        const int clearCode = 256;
        const int endCode = 257;
        const int codeBits = 9;
        var pixels = width * height;
        if (pixels > 250)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "At most 250 pixels keep the code size at 9 bits.");
        }

        // The codes: clear, one literal code of index 0 for each pixel, end of information
        var codes = new List<int> { clearCode };
        codes.AddRange(Enumerable.Repeat(0, pixels));
        codes.Add(endCode);

        // Pack the codes, 9 bits each, least significant bit first
        var packed = new List<byte>();
        var buffer = 0;
        var bufferBits = 0;
        foreach (var code in codes)
        {
            buffer |= code << bufferBits;
            bufferBits += codeBits;
            while (bufferBits >= 8)
            {
                packed.Add((byte)(buffer & 0xFF));
                buffer >>= 8;
                bufferBits -= 8;
            }
        }

        if (bufferBits > 0)
        {
            packed.Add((byte)(buffer & 0xFF));
        }

        using var file = new MemoryStream();
        file.Write("GIF89a"u8);
        var screen = new byte[7];
        BinaryPrimitives.WriteInt16LittleEndian(screen.AsSpan(0), (short)width);
        BinaryPrimitives.WriteInt16LittleEndian(screen.AsSpan(2), (short)height);
        screen[4] = 0xF7; // a global color table of 256 entries
        file.Write(screen);
        var table = new byte[768];
        SolidRgb.CopyTo(table, 0);
        file.Write(table);
        var descriptor = new byte[10];
        descriptor[0] = 0x2C;
        BinaryPrimitives.WriteInt16LittleEndian(descriptor.AsSpan(5), (short)width);
        BinaryPrimitives.WriteInt16LittleEndian(descriptor.AsSpan(7), (short)height);
        file.Write(descriptor);
        file.WriteByte(8); // the minimum code size
        for (var offset = 0; offset < packed.Count; offset += 255)
        {
            var count = Math.Min(255, packed.Count - offset);
            file.WriteByte((byte)count);
            file.Write(packed.GetRange(offset, count).ToArray());
        }

        file.WriteByte(0);
        file.WriteByte(0x3B);
        return file.ToArray();
    }

    /// <summary>
    ///     Writes a baseline TIFF file of one solid color: little-endian, 8 bits for each of red, green, and blue,
    ///     uncompressed, in one strip.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] Tiff(int width, int height)
    {
        const int entries = 9;
        var ifdSize = 2 + (entries * 12) + 4;
        var bitsOffset = 8 + ifdSize;
        var dataOffset = bitsOffset + 6;
        var dataSize = width * height * 3;
        var file = new byte[dataOffset + dataSize];
        file[0] = (byte)'I';
        file[1] = (byte)'I';
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(2), 42);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), 8);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(8), entries);

        // The entries, sorted by tag: a tag, a type (3 = SHORT, 4 = LONG), a count, and the value or its offset
        var position = 10;
        void Entry(int tag, int type, int count, int value)
        {
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(position), (short)tag);
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(position + 2), (short)type);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(position + 4), count);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(position + 8), value);
            position += 12;
        }

        Entry(256, 4, 1, width);
        Entry(257, 4, 1, height);
        Entry(258, 3, 3, bitsOffset);
        Entry(259, 3, 1, 1);
        Entry(262, 3, 1, 2);
        Entry(273, 4, 1, dataOffset);
        Entry(277, 3, 1, 3);
        Entry(278, 4, 1, height);
        Entry(279, 4, 1, dataSize);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(bitsOffset), 8);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(bitsOffset + 2), 8);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(bitsOffset + 4), 8);
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            SolidRgb.CopyTo(file, dataOffset + (pixel * 3));
        }

        return file;
    }

    /// <summary>
    ///     Returns a JPEG file of 8 by 4 pixels in one solid color. The file was written by CanvasNet from a vector picture
    ///     of that color (a JPEG encoder cannot be built from scratch in a few lines) and is stored as text so that no binary
    ///     test file is needed.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] Jpeg8By4() => Convert.FromBase64String(
        "/9j/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsN" +
        "FBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAEAAgDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAA" +
        "AgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKT" +
        "lJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcF" +
        "BAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJma" +
        "oqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwDxqiiivkj+0D//2Q==");

    /// <summary>
    ///     The two palette entries (red, green, blue each) of the files that <see cref="PngPalette"/> writes.
    /// </summary>
    public static readonly byte[] PaletteEntries = [200, 40, 60, 10, 20, 30];

    /// <summary>
    ///     Writes a PNG file with a palette (color type 3, 8 bits for each index) whose pixels alternate between the two
    ///     entries of <see cref="PaletteEntries"/>, with an optional transparency chunk.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="transparency">The alpha of each palette entry for a <c>tRNS</c> chunk, or null for none.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] PngPalette(int width, int height, byte[]? transparency = null)
    {
        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            // Each row starts with its filter type, 0 for none, followed by one palette index for each pixel
            raw.WriteByte(0);
            for (var x = 0; x < width; x++)
            {
                raw.WriteByte((byte)(x % 2));
            }
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            zlib.Write(raw.ToArray());
        }

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 3;

        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(file, "IHDR", header);
        Chunk(file, "PLTE", PaletteEntries);
        if (transparency is not null)
        {
            Chunk(file, "tRNS", transparency);
        }

        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    /// <summary>
    ///     Returns the data of the <c>IDAT</c> chunks of a PNG file, joined: the compressed pixel data that a reader that
    ///     passes the file through must keep byte for byte.
    /// </summary>
    /// <param name="png">A PNG file.</param>
    /// <returns>The joined data of the image data chunks.</returns>
    public static byte[] ImageData(byte[] png)
    {
        using var data = new MemoryStream();

        // The signature takes 8 bytes; each chunk is 4 bytes of length, 4 of type, the data, and 4 of checksum
        var offset = 8;
        while (offset < png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            if (Encoding.ASCII.GetString(png, offset + 4, 4) == "IDAT")
            {
                data.Write(png, offset + 8, length);
            }

            offset += 12 + length;
        }

        return data.ToArray();
    }

    /// <summary>
    ///     Writes one PNG chunk: length, type, data, and the checksum of type and data.
    /// </summary>
    /// <param name="file">The file being written.</param>
    /// <param name="type">The four-letter chunk type.</param>
    /// <param name="data">The chunk data.</param>
    private static void Chunk(Stream file, string type, byte[] data)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        file.Write(length);
        var body = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++)
        {
            body[i] = (byte)type[i];
        }

        data.CopyTo(body, 4);
        file.Write(body);
        var crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(body));
        file.Write(crc);
    }

    /// <summary>
    ///     Computes the CRC-32 checksum that PNG chunks carry.
    /// </summary>
    /// <param name="data">The bytes to sum.</param>
    /// <returns>The checksum.</returns>
    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
