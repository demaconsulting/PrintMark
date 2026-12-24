using System.IO.Compression;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Real files with unique content in a folder of their own, to be placed outside every root that a test allows, and
///     the means to tell whether a finished PDF file shows any of them: the proof that a file that a picture names was
///     never read.
/// </summary>
/// <remarks>
///     The picture files are solid green (<see cref="Red"/>, <see cref="Green"/>, <see cref="Blue"/>), a color that no
///     other test picture and no part of a page has, so a pixel of that color in a PDF image proves that the file was read
///     and drawn. The data and include files hold unique texts and colors for the diagram languages.
/// </remarks>
internal sealed class OutsideSentinel : IDisposable
{
    /// <summary>
    ///     The red level of the sentinel color.
    /// </summary>
    public const byte Red = 1;

    /// <summary>
    ///     The green level of the sentinel color.
    /// </summary>
    public const byte Green = 254;

    /// <summary>
    ///     The blue level of the sentinel color.
    /// </summary>
    public const byte Blue = 3;

    /// <summary>
    ///     The unique text that the data and include files hold.
    /// </summary>
    public const string Marker = "OUTSIDE-SENTINEL-7F3A91";

    private readonly ScratchDirectory _folder = ScratchDirectory.Create("printmark_outside_");

    /// <summary>
    ///     Initializes a new instance of the <see cref="OutsideSentinel"/> class and writes the files.
    /// </summary>
    public OutsideSentinel()
    {
        _folder.Write("sentinel.png", TestImages.Png(40, 40, Red, Green, Blue));
        _folder.WriteText("sentinel.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"40\" viewBox=\"0 0 40 40\"><rect width=\"40\" height=\"40\" fill=\"#01fe03\"/></svg>");
        _folder.WriteText("data.json", $"[{{\"a\":\"{Marker}\",\"b\":28}},{{\"a\":\"{Marker}-2\",\"b\":55}}]");
        _folder.WriteText("skin.puml", "skinparam ParticipantBackgroundColor #01fe03\n" + "skinparam ParticipantBorderColor #01fe03\n");

        // The documents and the model: the first page or slide is solid sentinel green, so that a page that was read and
        // drawn is a pixel of that color in the PDF file
        _folder.Write("sentinel.pdf", TestFormats.Pdf((Red, Green, Blue)));
        _folder.Write("sentinel.pptx", TestFormats.Pptx((Red, Green, Blue)));
        _folder.Write("sentinel.vsdx", TestFormats.Vsdx((Red, Green, Blue)));
        _folder.WriteText("part.scad", "color([1 / 255, 254 / 255, 3 / 255]) cube([30, 30, 30]);\n");
    }

    /// <summary>
    ///     Gets the path of the folder of the files, with its own separators.
    /// </summary>
    public string FolderPath => _folder.Path;

    /// <summary>
    ///     Gets the name of the folder of the files, which lies next to the other scratch folders of a test.
    /// </summary>
    public string FolderName => System.IO.Path.GetFileName(_folder.Path);

    /// <summary>
    ///     Gets the path of a file in the folder, with forward slashes (a form that a picture can name on every system).
    /// </summary>
    /// <param name="name">The name of the file.</param>
    /// <returns>The absolute path.</returns>
    public string PathOf(string name) => _folder.PathOf(name).Replace('\\', '/');

    /// <summary>
    ///     Gets the ways that a picture can name a file of the folder, as the value of an <c>href</c> of an SVG element.
    /// </summary>
    /// <param name="kind">The way: <c>absolute</c>, <c>file-uri</c>, or <c>parent</c> (a path through <c>..</c> from a sibling scratch folder).</param>
    /// <param name="name">The name of the file.</param>
    /// <returns>The reference.</returns>
    public string Reference(string kind, string name) => kind switch
    {
        "absolute" => PathOf(name),
        "file-uri" => FileUriOf(PathOf(name)),
        "parent" => $"../{FolderName}/{name}",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown way to name a file.")
    };

    /// <summary>
    ///     Makes the <c>file:</c> reference of an absolute path with forward slashes: <c>file:///</c> and the path of a
    ///     system with drive letters (<c>C:/dir/file</c>), and <c>file://</c> and the path of a system whose absolute paths
    ///     start with a slash (<c>/dir/file</c>), so that the reference has exactly three slashes before the path on every
    ///     system.
    /// </summary>
    /// <remarks>
    ///     A reference with four slashes (<c>file:////dir/file</c>) is no file reference that a renderer resolves, so it
    ///     proves nothing about the file access policy.
    /// </remarks>
    /// <param name="path">The absolute path with forward slashes.</param>
    /// <returns>The <c>file:</c> reference.</returns>
    public static string FileUriOf(string path) => "file:///" + path.TrimStart('/');

    /// <inheritdoc/>
    public void Dispose() => _folder.Dispose();

    /// <summary>
    ///     Counts the pixels of a color in the images of a PDF file: every stream that is deflated is inflated first, and the
    ///     other streams are read as they are.
    /// </summary>
    /// <remarks>
    ///     A pixel is three bytes in a row, so the count is of those triples. The colors that the tests look for are chosen so
    ///     that nothing else in a file has them.
    /// </remarks>
    /// <param name="pdf">The bytes of the PDF file.</param>
    /// <param name="red">The red level.</param>
    /// <param name="green">The green level.</param>
    /// <param name="blue">The blue level.</param>
    /// <returns>The number of pixels of the color.</returns>
    public static int CountPixels(byte[] pdf, byte red, byte green, byte blue)
    {
        var count = 0;
        foreach (var data in StreamsOf(pdf))
        {
            for (var i = 0; i + 2 < data.Length; i++)
            {
                if (data[i] == red && data[i + 1] == green && data[i + 2] == blue)
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>
    ///     Counts the pixels of the sentinel color in a PDF file.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF file.</param>
    /// <returns>The number of pixels.</returns>
    public static int CountSentinelPixels(byte[] pdf) => CountPixels(pdf, Red, Green, Blue);

    /// <summary>
    ///     Gets the decoded data of every stream of a PDF file.
    /// </summary>
    private static IEnumerable<byte[]> StreamsOf(byte[] pdf)
    {
        var start = 0;
        while (true)
        {
            var begin = IndexOf(pdf, "stream"u8, start);
            if (begin < 0)
            {
                yield break;
            }

            begin += 6;
            if (begin < pdf.Length && pdf[begin] == '\r')
            {
                begin++;
            }

            if (begin < pdf.Length && pdf[begin] == '\n')
            {
                begin++;
            }

            var end = IndexOf(pdf, "endstream"u8, begin);
            if (end < 0)
            {
                yield break;
            }

            yield return Decode(pdf.AsSpan(begin, end - begin).ToArray());
            start = end + 9;
        }
    }

    /// <summary>
    ///     Inflates the data of a stream, or returns it as it is when it is not deflated.
    /// </summary>
    private static byte[] Decode(byte[] data)
    {
        try
        {
            using var input = new MemoryStream(data, false);
            using var inflate = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            inflate.CopyTo(output);
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return data;
        }
    }

    /// <summary>
    ///     Finds a byte pattern in data.
    /// </summary>
    private static int IndexOf(byte[] data, ReadOnlySpan<byte> pattern, int start)
    {
        if (start >= data.Length)
        {
            return -1;
        }

        var found = data.AsSpan(start).IndexOf(pattern);
        return found < 0 ? -1 : start + found;
    }
}
