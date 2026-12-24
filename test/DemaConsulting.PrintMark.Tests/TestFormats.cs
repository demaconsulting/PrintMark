using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Makes small files of the picture formats that CanvasNet draws besides the raster and SVG files (a PDF document, a
///     PowerPoint presentation, a Visio drawing, an OpenSCAD model), so that no binary fixtures are checked in and every
///     test sees exactly the bytes that it names.
/// </summary>
/// <remarks>
///     <para>
///         Every document has two pages (or slides), each one a single solid color that fills the whole page and that no
///         other picture of the tests has, so the pixels of a PDF file tell which page was drawn (see
///         <c>OutsideSentinel.CountPixels</c>). There is no text and no font, so the pixels do not depend on the
///         fonts of the machine. The files are original and hold nothing but rectangles.
///     </para>
///     <para>
///         The natural size (at 96 dpi, as CanvasNet gives it): the PDF pages are 192x128 pixels, the slides 480x360, the
///         first Visio page is 384x288 and the second 288x384, so a test can tell the pages of a Visio drawing by their size.
///     </para>
/// </remarks>
internal static class TestFormats
{
    /// <summary>
    ///     The color of the first page or slide (red, green, blue).
    /// </summary>
    public static readonly (byte Red, byte Green, byte Blue) First = (230, 25, 75);

    /// <summary>
    ///     The color of the second page or slide (red, green, blue).
    /// </summary>
    public static readonly (byte Red, byte Green, byte Blue) Second = (25, 190, 120);

    /// <summary>
    ///     The width in pixels of a page of <see cref="Pdf"/> at 96 dpi.
    /// </summary>
    public const int PdfWidth = 192;

    /// <summary>
    ///     The height in pixels of a page of <see cref="Pdf"/> at 96 dpi.
    /// </summary>
    public const int PdfHeight = 128;

    /// <summary>
    ///     The width in pixels of a slide of <see cref="Pptx"/> at 96 dpi.
    /// </summary>
    public const int SlideWidth = 480;

    /// <summary>
    ///     The height in pixels of a slide of <see cref="Pptx"/> at 96 dpi.
    /// </summary>
    public const int SlideHeight = 360;

    /// <summary>
    ///     Makes a PDF document of two pages of 144x96 points, each filled with one color.
    /// </summary>
    /// <param name="first">The color of the first page, or <see langword="null"/> for <see cref="First"/>.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] Pdf((byte Red, byte Green, byte Blue)? first = null)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 5 0 R] /Count 2 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 144 96] /Contents 4 0 R /Resources << >> >>",
            PdfStream(Fill(first ?? First) + " 0 0 144 96 re f"),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 144 96] /Contents 6 0 R /Resources << >> >>",
            PdfStream(Fill(Second) + " 0 0 144 96 re f")
        };

        var builder = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(builder.Length);
            builder.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xref = builder.Length;
        builder.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            builder.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        builder.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(builder.ToString());
    }

    /// <summary>
    ///     Makes a PowerPoint presentation of two slides of 5 by 3.75 inches, each filled with one color.
    /// </summary>
    /// <param name="first">The color of the first slide, or <see langword="null"/> for <see cref="First"/>.</param>
    /// <returns>The bytes of the file.</returns>
    public static byte[] Pptx((byte Red, byte Green, byte Blue)? first = null)
    {
        const string namespaces =
            "xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" "
            + "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" "
            + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
        const string relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        const string type = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string slideRelationships =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + $"<Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\" /></Relationships>";

        return Zip(
        [
            ("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\" /><Default Extension=\"xml\" ContentType=\"application/xml\" /></Types>"),
            ("_rels/.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/officeDocument\" Target=\"ppt/presentation.xml\" /></Relationships>"),
            ("ppt/presentation.xml", $"<p:presentation {namespaces}><p:sldSz cx=\"4572000\" cy=\"3429000\"/><p:sldIdLst><p:sldId id=\"256\" r:id=\"rId2\"/><p:sldId id=\"257\" r:id=\"rId3\"/></p:sldIdLst></p:presentation>"),
            ("ppt/_rels/presentation.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId2\" Type=\"{type}/slide\" Target=\"slides/slide1.xml\" /><Relationship Id=\"rId3\" Type=\"{type}/slide\" Target=\"slides/slide2.xml\" /></Relationships>"),
            ("ppt/slides/slide1.xml", Slide(namespaces, first ?? First)),
            ("ppt/slides/slide2.xml", Slide(namespaces, Second)),
            ("ppt/slides/_rels/slide1.xml.rels", slideRelationships),
            ("ppt/slides/_rels/slide2.xml.rels", slideRelationships),
            ("ppt/slideLayouts/slideLayout1.xml", $"<p:sldLayout {namespaces}><p:cSld><p:spTree></p:spTree></p:cSld></p:sldLayout>"),
            ("ppt/slideLayouts/_rels/slideLayout1.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/slideMaster\" Target=\"../slideMasters/slideMaster1.xml\" /></Relationships>"),
            ("ppt/slideMasters/slideMaster1.xml", $"<p:sldMaster {namespaces}><p:cSld><p:spTree></p:spTree></p:cSld><p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\"/><p:txStyles></p:txStyles></p:sldMaster>"),
            ("ppt/slideMasters/_rels/slideMaster1.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/theme\" Target=\"../theme/theme1.xml\" /></Relationships>"),
            ("ppt/theme/theme1.xml", "<a:theme xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" name=\"Test\"><a:themeElements><a:clrScheme name=\"Test\"><a:dk1><a:srgbClr val=\"101010\"/></a:dk1><a:lt1><a:srgbClr val=\"F0F0F0\"/></a:lt1><a:dk2><a:srgbClr val=\"202020\"/></a:dk2><a:lt2><a:srgbClr val=\"E0E0E0\"/></a:lt2><a:accent1><a:srgbClr val=\"4472C4\"/></a:accent1><a:accent2><a:srgbClr val=\"ED7D31\"/></a:accent2><a:accent3><a:srgbClr val=\"A5A5A5\"/></a:accent3><a:accent4><a:srgbClr val=\"FFC000\"/></a:accent4><a:accent5><a:srgbClr val=\"5B9BD5\"/></a:accent5><a:accent6><a:srgbClr val=\"70AD47\"/></a:accent6><a:hlink><a:srgbClr val=\"0563C1\"/></a:hlink><a:folHlink><a:srgbClr val=\"954F72\"/></a:folHlink></a:clrScheme><a:fontScheme name=\"Test\"><a:majorFont><a:latin typeface=\"Calibri Light\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:majorFont><a:minorFont><a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:minorFont></a:fontScheme></a:themeElements></a:theme>")
        ]);
    }

    /// <summary>
    ///     Makes a Visio drawing of two pages (the first 4 by 3 inches, the second 3 by 4), each filled with one color.
    /// </summary>
    /// <param name="first">The color of the first page, or <see langword="null"/> for <see cref="First"/>.</param>
    /// <returns>The bytes of the file; the same package is a <c>.vsdx</c> or a <c>.vsdm</c> file by its name.</returns>
    public static byte[] Vsdx((byte Red, byte Green, byte Blue)? first = null)
    {
        const string namespaces =
            "xmlns=\"http://schemas.microsoft.com/office/visio/2012/main\" "
            + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
        const string relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        const string type = "http://schemas.microsoft.com/visio/2010/relationships";

        return Zip(
        [
            ("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\" /><Default Extension=\"xml\" ContentType=\"application/xml\" /></Types>"),
            ("_rels/.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/document\" Target=\"visio/document.xml\" /></Relationships>"),
            ("visio/document.xml", $"<VisioDocument {namespaces}></VisioDocument>"),
            ("visio/_rels/document.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/pages\" Target=\"pages/pages.xml\" /></Relationships>"),
            ("visio/pages/pages.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Pages {namespaces}><Page ID=\"0\" Name=\"First\" NameU=\"First\"><PageSheet><Cell N=\"PageWidth\" V=\"4\"/><Cell N=\"PageHeight\" V=\"3\"/></PageSheet><Rel r:id=\"rId1\"/></Page><Page ID=\"1\" Name=\"Second\" NameU=\"Second\"><PageSheet><Cell N=\"PageWidth\" V=\"3\"/><Cell N=\"PageHeight\" V=\"4\"/></PageSheet><Rel r:id=\"rId2\"/></Page></Pages>"),
            ("visio/pages/_rels/pages.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{relationships}\"><Relationship Id=\"rId1\" Type=\"{type}/page\" Target=\"page1.xml\" /><Relationship Id=\"rId2\" Type=\"{type}/page\" Target=\"page2.xml\" /></Relationships>"),
            ("visio/pages/page1.xml", VisioPage(namespaces, 4, 3, first ?? First)),
            ("visio/pages/page2.xml", VisioPage(namespaces, 3, 4, Second))
        ]);
    }

    /// <summary>
    ///     Makes an OpenSCAD model of one cube; the picture is a shaded view of it.
    /// </summary>
    /// <param name="include">The text of an <c>include</c> statement to add, or <see langword="null"/> for none.</param>
    /// <returns>The text of the model.</returns>
    public static string Scad(string? include = null) =>
        (include is null ? string.Empty : include + "\n") + "cube([20, 10, 5]);\ntranslate([2, 1, 5]) cube([6, 4, 8]);\n";

    /// <summary>
    ///     Makes the content stream colors of a fill (<c>r g b rg</c>) for a color.
    /// </summary>
    private static string Fill((byte Red, byte Green, byte Blue) color) =>
        string.Create(CultureInfo.InvariantCulture, $"{color.Red / 255.0:F6} {color.Green / 255.0:F6} {color.Blue / 255.0:F6} rg");

    /// <summary>
    ///     Makes the object text of a PDF stream.
    /// </summary>
    private static string PdfStream(string content) => $"<< /Length {content.Length} >>\nstream\n{content}\nendstream";

    /// <summary>
    ///     Makes the XML of a slide with one rectangle over the whole slide.
    /// </summary>
    private static string Slide(string namespaces, (byte Red, byte Green, byte Blue) color) =>
        $"<p:sld {namespaces}><p:cSld><p:spTree><p:sp><p:nvSpPr><p:cNvPr id=\"2\" name=\"Fill\"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr><p:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"4572000\" cy=\"3429000\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"{color.Red:X2}{color.Green:X2}{color.Blue:X2}\"/></a:solidFill></p:spPr></p:sp></p:spTree></p:cSld></p:sld>";

    /// <summary>
    ///     Makes the XML of a Visio page with one rectangle over the whole page.
    /// </summary>
    private static string VisioPage(string namespaces, int width, int height, (byte Red, byte Green, byte Blue) color) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><PageContents {namespaces}><Shapes><Shape ID=\"1\" Type=\"Shape\"><Cell N=\"PinX\" V=\"0\"/><Cell N=\"PinY\" V=\"0\"/><Cell N=\"Width\" V=\"{width}\"/><Cell N=\"Height\" V=\"{height}\"/><Cell N=\"LocPinX\" V=\"0\"/><Cell N=\"LocPinY\" V=\"0\"/><Cell N=\"Angle\" V=\"0\"/><Cell N=\"FillForegnd\" V=\"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}\"/><Cell N=\"FillPattern\" V=\"1\"/><Cell N=\"LinePattern\" V=\"0\"/><Section N=\"Geometry\" IX=\"0\"><Row T=\"MoveTo\" IX=\"1\"><Cell N=\"X\" V=\"0\"/><Cell N=\"Y\" V=\"0\"/></Row><Row T=\"LineTo\" IX=\"2\"><Cell N=\"X\" V=\"{width}\"/><Cell N=\"Y\" V=\"0\"/></Row><Row T=\"LineTo\" IX=\"3\"><Cell N=\"X\" V=\"{width}\"/><Cell N=\"Y\" V=\"{height}\"/></Row><Row T=\"LineTo\" IX=\"4\"><Cell N=\"X\" V=\"0\"/><Cell N=\"Y\" V=\"{height}\"/></Row></Section></Shape></Shapes></PageContents>");

    /// <summary>
    ///     Makes a ZIP archive from text entries in the order given, with a fixed time so that the bytes are the same every time.
    /// </summary>
    private static byte[] Zip(IEnumerable<(string Name, string Text)> entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in entries)
            {
                var entry = archive.CreateEntry(name);
                entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var content = entry.Open();
                content.Write(new UTF8Encoding(false).GetBytes(text));
            }
        }

        return stream.ToArray();
    }
}
