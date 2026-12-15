using System.Buffers.Binary;
using System.IO.Compression;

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
