using System.Globalization;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Rendering;

/// <summary>
///     What the renderer needs to know about the document besides its pages: the metadata that is written into the
///     PDF file and the one switch that changes how it is written.
/// </summary>
/// <param name="Title">The document title, shown by PDF readers and written to the metadata. Must not be empty.</param>
/// <param name="Author">The author, or <see langword="null"/> for none.</param>
/// <param name="Subject">The subject, or <see langword="null"/> for none.</param>
/// <param name="Keywords">The keywords; empty for none.</param>
/// <param name="Language">The natural language of the document as a language tag such as <c>en-US</c>. Must not be empty.</param>
/// <param name="CreationDate">
///     The creation date to record, or <see langword="null"/> to record no date at all, which is what keeps the output
///     identical from run to run.
/// </param>
/// <param name="CompressStreams">Whether the streams of the PDF file are compressed.</param>
/// <param name="PdfA">The PDF/A-3 conformance level to identify the file with, or <see langword="null"/> for none.</param>
/// <param name="Attachments">The files to embed, or <see langword="null"/> for none.</param>
/// <param name="AttachmentDate">The creation and modification date recorded for the embedded files; they carry none when <see langword="null"/>.</param>
/// <param name="Producer">
///     The text written as the producer and the creator tool, or <see langword="null"/> for the name and version of this
///     library (<see cref="PdfRenderer.Producer"/>). A fixed text lets a test pin the output across builds.
/// </param>
/// <param name="ModificationDate">
///     The modification date to record, or <see langword="null"/> for the creation date (and none when there is none).
/// </param>
/// <param name="DocumentId">
///     The permanent part of the file identifier as 32 hexadecimal digits, or <see langword="null"/> to leave it to the PDF
///     library, which derives it from the content.
/// </param>
/// <param name="CustomProperties">
///     The custom properties to write to the XMP packet and, for some, the information dictionary, or <see langword="null"/>
///     for none. They are written with the rest of the metadata, so before the signature fields and the PDF/A claim.
/// </param>
internal sealed record RenderSettings(
    string Title,
    string? Author,
    string? Subject,
    IReadOnlyList<string> Keywords,
    string Language,
    DateTimeOffset? CreationDate,
    bool CompressStreams = true,
    PdfAConformance? PdfA = null,
    IReadOnlyList<AttachmentFile>? Attachments = null,
    DateTimeOffset? AttachmentDate = null,
    string? Producer = null,
    DateTimeOffset? ModificationDate = null,
    string? DocumentId = null,
    ResolvedProperties? CustomProperties = null);

/// <summary>
///     The product of rendering: the bytes of the PDF file and what went wrong while writing it.
/// </summary>
/// <param name="Bytes">The complete PDF file.</param>
/// <param name="Diagnostics">Problems found while rendering, for example a link that could not be written.</param>
/// <param name="InconsistentTables">
///     Where the tables stand in the source whose rows do not all span the same number of columns in the file, in the order
///     of the file; empty for a well-formed file. The compiler gives them to the accessibility findings about tables.
/// </param>
internal sealed record RenderedPdf(byte[] Bytes, IReadOnlyList<Diagnostic> Diagnostics, IReadOnlyList<TableLocation> InconsistentTables);

/// <summary>
///     Draws a laid-out document into a tagged PDF file: the last stage of the pipeline.
/// </summary>
/// <remarks>
///     <para>
///         The renderer exists so that everything PDF specific is in one place. It reads the <see cref="PageLayout"/>
///         (positions, fonts, colors, and structure elements) and knows nothing about Markdown, themes, or line breaking.
///         Each page of the layout becomes a page of the PDF file; text is drawn with the embedded fonts that layout
///         measured with (so measured and drawn widths agree), and the fonts are written as subsets by the PDF library.
///     </para>
///     <para>
///         Everything that is drawn is either tagged or an artifact: text belongs to the structure element that layout
///         attached to it (see <see cref="StructureTagger"/>), while panels, rules, underlines, strike-through lines,
///         and the running header and footer are artifacts, which assistive technology skips. Links get a clickable area
///         that is part of the link element of the structure. A justified line is drawn with explicit adjustments at each
///         space, because a PDF file cannot widen the spaces of embedded fonts any other way. A line of running text
///         (not code) ends with a blank space glyph, because text extraction does not see line ends and would otherwise
///         join the last word of a line to the first word of the next.
///     </para>
///     <para>
///         The custom properties of the document are written with the rest of the metadata (<see cref="RenderSettings.CustomProperties"/>):
///         every fact to the XMP packet, and the copies that were asked for to the information dictionary, in the
///         order given, before the pages are drawn (so before any signature field) and before the PDF/A claim.
///     </para>
///     <para>
///         Rendering is deterministic: it never reads the clock, and the only date written is the one given in the
///         settings. A renderer instance lives for one call; the static entry point is safe to call concurrently.
///     </para>
/// </remarks>
internal sealed class PdfRenderer
{
    /// <summary>
    ///     The name of this library, which starts the producer text.
    /// </summary>
    private const string ProductName = "DemaConsulting.PrintMark";

    /// <summary>
    ///     Gets the text written to the producer field and the creator tool of the PDF file: the name of this library
    ///     followed by its version, for example <c>DemaConsulting.PrintMark 0.1.0</c>.
    /// </summary>
    /// <remarks>
    ///     The version is read once from the assembly and is the same for every call of one build, so the output stays
    ///     identical for identical input. The build metadata after a plus sign (the commit) is left out, because it adds
    ///     noise without telling a reader which release made the file.
    /// </remarks>
    internal static string Producer { get; } = FormatProducer(ReadVersion());

    /// <summary>
    ///     The tolerance in points when matching a link area of the layout to a stretch of linked text.
    /// </summary>
    private const double MatchTolerance = 0.01;

    /// <summary>
    ///     Fallback thickness of an underline or strike-through line as a fraction of the font size, for fonts that do not
    ///     state one.
    /// </summary>
    private const double DefaultDecorationThickness = 0.05;

    /// <summary>
    ///     The problems found so far.
    /// </summary>
    private readonly List<Diagnostic> _diagnostics = [];

    /// <summary>
    ///     The layout being drawn.
    /// </summary>
    private readonly PageLayout _layout;

    /// <summary>
    ///     The tagger that builds the structure tree, created when the document is.
    /// </summary>
    private readonly StructureTagger _tagger;

    /// <summary>
    ///     The PDF document being written.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The zero-based index of the page being drawn.
    /// </summary>
    private int _pageIndex;

    /// <summary>
    ///     The height of the page being drawn, which the conversion from the top-down layout coordinates needs.
    /// </summary>
    private double _pageHeight;

    /// <summary>
    ///     The names of the destinations that the pages define, known before the first page is drawn so that a link can
    ///     point forward.
    /// </summary>
    private readonly HashSet<string> _known;

    /// <summary>
    ///     The token and the progress sink of the compilation, which the page loop reports to and checks.
    /// </summary>
    private readonly CompileControl _control;

    /// <summary>
    ///     The destinations of the pages with the page they are on and the height of that page.
    /// </summary>
    private readonly List<(PdfPage Page, double PageHeight, PlacedDestination Destination)> _destinations = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfRenderer"/> class for one rendering.
    /// </summary>
    /// <param name="layout">The layout to draw.</param>
    /// <param name="document">The PDF document that receives the pages, already set up for tagging.</param>
    /// <param name="control">The token and the progress sink of the compilation.</param>
    private PdfRenderer(PageLayout layout, PdfDocument document, CompileControl control)
    {
        _layout = layout;
        _document = document;
        _control = control;
        _tagger = new StructureTagger(document.StructureBuilder);
        _known = layout.Pages
            .SelectMany(page => page.Items.OfType<PlacedDestination>())
            .Select(destination => destination.Name)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    ///     Builds the producer text from a version string.
    /// </summary>
    /// <param name="version">
    ///     The informational version of the library, possibly with build metadata after a plus sign, or
    ///     <see langword="null"/> when none is known.
    /// </param>
    /// <returns>
    ///     The name of the library followed by a space and the version without its build metadata, or the name alone when
    ///     no version is left.
    /// </returns>
    internal static string FormatProducer(string? version)
    {
        // Build metadata (the commit) starts at the first plus sign; everything before it is the release version
        var plus = version?.IndexOf('+') ?? -1;
        var release = (plus >= 0 ? version![..plus] : version)?.Trim();

        // Without any version the name alone is still a true statement about the producer
        return string.IsNullOrEmpty(release) ? ProductName : $"{ProductName} {release}";
    }

    /// <summary>
    ///     Reads the version of this library from its assembly.
    /// </summary>
    /// <returns>
    ///     The informational version, or the assembly version when the assembly has no informational version, or
    ///     <see langword="null"/> when neither is available.
    /// </returns>
    private static string? ReadVersion()
    {
        // The informational version carries the release as the build was given it; the assembly version is the fallback
        var assembly = typeof(PdfRenderer).Assembly;
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString();
    }

    /// <summary>
    ///     Tells whether a PDF/A level cannot be claimed for a layout: it has visible empty signature fields, which have
    ///     no appearance, so the file would not conform (ISO 19005-3, 6.3.3). The renderer then reports an error and
    ///     leaves the PDF/A identification out; the compiler skips the PDF/A checker for such a file.
    /// </summary>
    /// <param name="layout">The layout to draw. Must not be null.</param>
    /// <returns><see langword="true"/> when the layout has at least one signature field.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="layout"/> is null.</exception>
    internal static bool RefusesPdfA(PageLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

        return layout.Pages.Any(page => page.Items.OfType<PlacedSignatureField>().Any());
    }

    /// <summary>
    ///     Renders a laid-out document as a tagged PDF file.
    /// </summary>
    /// <param name="layout">The layout to draw. Must not be null.</param>
    /// <param name="settings">The metadata and options. Must not be null.</param>
    /// <param name="control">
    ///     The token and the progress sink of the compilation, or <see langword="null"/> for a rendering that is never
    ///     cancelled and reports nothing.
    /// </param>
    /// <returns>The bytes of the PDF file, the diagnostics, and the tables whose rows differ in the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="layout"/> or <paramref name="settings"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the title or the language of <paramref name="settings"/> is null, empty, or white space.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when the token of <paramref name="control"/> is cancelled.</exception>
    /// <remarks>
    ///     A PDF/A level together with visible empty signature fields cannot give a conforming file: an empty field has
    ///     no appearance, which ISO 19005-3 (6.3.3) requires for every visible field. That combination is reported once
    ///     as an error, and the file then carries no PDF/A identification, so it makes no claim that it cannot keep.
    ///     Every page is announced as a <see cref="CompilePhase.Rendering"/> report before it is drawn, and the token is
    ///     checked again before the file is saved (<c>ToArray</c> cannot be interrupted), so a cancelled rendering returns no bytes.
    /// </remarks>
    public static RenderedPdf Render(PageLayout layout, RenderSettings settings, CompileControl? control = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.Language);

        // The identification is decided before the metadata is written: it cannot be taken back afterwards
        var fieldsConflict = settings.PdfA is not null && RefusesPdfA(layout);

        using var document = PdfDocument.Create();
        var metadataProblems = ApplyMetadata(document, settings, identifyPdfA: !fieldsConflict);

        control ??= CompileControl.None;
        var renderer = new PdfRenderer(layout, document, control);
        renderer._diagnostics.AddRange(metadataProblems);
        if (fieldsConflict)
        {
            renderer._diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Error,
                DiagnosticCodes.SignatoryProblem,
                "PDF/A cannot be combined with empty signature fields: they have no appearance, which PDF/A (ISO 19005-3, 6.3.3) requires for every visible field, so the file would not conform; turn off 'signature-fields' or 'pdfa'.",
                null,
                null));
        }

        renderer.DrawPages();
        AddAttachments(document, settings);

        // The last boundary before the file is saved: saving is one call that cannot be interrupted, so a cancelled
        // compilation is stopped here and no bytes are returned
        control.Check(CompileControl.Checkpoints.RenderSave);
        var bytes = document.ToArray(new PdfSaveOptions { CompressStreams = settings.CompressStreams });
        return new RenderedPdf(bytes, renderer._diagnostics, renderer._tagger.InconsistentTables());
    }

    /// <summary>
    ///     Writes the metadata: the information dictionary, the XMP packet, the language, and the PDF/UA identification.
    /// </summary>
    /// <param name="document">The document to describe.</param>
    /// <param name="settings">The metadata.</param>
    /// <param name="identifyPdfA">
    ///     Whether the PDF/A level of <paramref name="settings"/> is written; <see langword="false"/> leaves the file
    ///     without a PDF/A claim.
    /// </param>
    /// <returns>The problems of the custom properties that the PDF library refused (PM0059); empty when there are none.</returns>
    private static List<Diagnostic> ApplyMetadata(PdfDocument document, RenderSettings settings, bool identifyPdfA)
    {
        // The XMP packet must exist before the PDF/UA identification is added, which extends it instead of replacing it
        // The one producer text feeds both places: PDF/A requires the information dictionary and the XMP packet to agree
        var producer = settings.Producer ?? Producer;
        document.SetXmpMetadata(BuildXmp(settings, producer));

        var structure = document.StructureBuilder;
        document.Language = settings.Language.Trim();
        structure.EnablePdfUa(settings.Title);

        var info = document.Info;
        info.Producer = producer;
        info.Author = settings.Author;
        info.Subject = settings.Subject;
        info.Keywords = settings.Keywords.Count > 0 ? string.Join(", ", settings.Keywords) : null;
        if (settings.CreationDate is { } date)
        {
            info.CreationDate = date;
        }

        // The modification date is its own value, and follows the creation date when none was given
        if ((settings.ModificationDate ?? settings.CreationDate) is { } modified)
        {
            info.ModificationDate = modified;
        }

        if (settings.DocumentId is { } id)
        {
            // The permanent part of the identifier; the library writes it and derives the changing part from the content
            document.Trailer[new PdfName("ID")] = new PdfArray([
                new PdfString(Convert.FromHexString(id), PdfStringFormat.Hexadecimal),
                new PdfString(new byte[id.Length / 2], PdfStringFormat.Hexadecimal)]);
        }

        // The custom properties are part of the metadata: written now they come before the signature fields that the pages add
        // (a property written after a signature would break it) and before the PDF/A claim below
        var problems = ApplyCustomProperties(document, settings.CustomProperties);

        // PDF/A synchronizes the XMP packet with the information dictionary, so it comes after both are complete
        if (identifyPdfA && settings.PdfA is { } level)
        {
            document.EnablePdfA(level);
        }

        return problems;
    }

    /// <summary>
    ///     Tells whether the information dictionary of a file of a PDF/A level may hold custom entries: PDF/A-4 allows only
    ///     <c>/ModDate</c> there (the properties stay in the XMP packet), the other parts and a file without a claim allow
    ///     them.
    /// </summary>
    /// <param name="level">The PDF/A level of the file, or <see langword="null"/> for none.</param>
    /// <returns><see langword="false"/> for PDF/A-4 (<c>A4</c>, <c>A4e</c>, and <c>A4f</c>); otherwise <see langword="true"/>.</returns>
    internal static bool AllowsCustomInfo(PdfAConformance? level) =>
        level is not (PdfAConformance.A4 or PdfAConformance.A4e or PdfAConformance.A4f);

    /// <summary>
    ///     Writes the custom properties: each fact to the XMP packet under the namespace and prefix, then each copy to the
    ///     information dictionary, in the order given (which the resolver made ordinal).
    /// </summary>
    /// <remarks>
    ///     The resolver has checked every name and value by the rules of this library, so the PDF library should accept
    ///     them all. A refusal anyway (its rules can change) is reported as PM0059 and the file is still written, so a
    ///     library update cannot crash a build.
    /// </remarks>
    /// <param name="document">The document to describe.</param>
    /// <param name="properties">The properties, or <see langword="null"/> for none.</param>
    /// <returns>The problems; empty when every property was written.</returns>
    private static List<Diagnostic> ApplyCustomProperties(PdfDocument document, ResolvedProperties? properties)
    {
        var problems = new List<Diagnostic>();
        if (properties is null)
        {
            return problems;
        }

        foreach (var (name, value) in properties.Facts)
        {
            try
            {
                document.SetXmpProperty(properties.Namespace, properties.Prefix, name, value);
            }
            catch (ArgumentException ex)
            {
                problems.Add(RefusedProperty(name, "the XMP metadata", ex));
            }
        }

        foreach (var (name, value) in properties.InfoEntries)
        {
            try
            {
                document.Info.SetCustomEntry(name, value);
            }
            catch (ArgumentException ex)
            {
                problems.Add(RefusedProperty(name, "the information dictionary", ex));
            }
        }

        return problems;
    }

    /// <summary>
    ///     Makes the report of a custom property that the PDF library refused.
    /// </summary>
    /// <param name="name">The name of the property.</param>
    /// <param name="place">Where it was to be written.</param>
    /// <param name="refusal">The exception of the PDF library.</param>
    /// <returns>The diagnostic (an error).</returns>
    private static Diagnostic RefusedProperty(string name, string place, ArgumentException refusal) =>
        new(
            DiagnosticSeverity.Error,
            DiagnosticCodes.PropertyProblem,
            $"The custom property '{name}' was not written to {place}: the PDF library refused it ({refusal.Message}).",
            null,
            null);

    /// <summary>
    ///     Embeds the attachments as associated files, with the fixed date of the settings so that output is reproducible.
    /// </summary>
    /// <param name="document">The document that receives the files.</param>
    /// <param name="settings">The attachments and their date.</param>
    private static void AddAttachments(PdfDocument document, RenderSettings settings)
    {
        foreach (var attachment in settings.Attachments ?? [])
        {
            document.EmbeddedFileBuilder.Add(
                attachment.Name,
                attachment.Bytes,
                new PdfEmbeddedFileOptions
                {
                    MediaType = attachment.MediaType,
                    Description = attachment.Description,
                    CreationDate = settings.AttachmentDate,
                    ModificationDate = settings.AttachmentDate,
                    Relationship = attachment.Relationship
                });
        }
    }

    /// <summary>
    ///     Builds the XMP metadata packet with the standard schemas for author, subject, keywords, language, producer, and
    ///     dates; the title is added by the PDF library when the PDF/UA identification is written.
    /// </summary>
    /// <param name="settings">The metadata.</param>
    /// <param name="producer">The text for the producer and the creator tool, the same as in the information dictionary.</param>
    /// <returns>The packet as an XML document; user text is escaped by the XML writer.</returns>
    private static XDocument BuildXmp(RenderSettings settings, string producer)
    {
        XNamespace x = "adobe:ns:meta/";
        XNamespace rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
        XNamespace dc = "http://purl.org/dc/elements/1.1/";
        XNamespace pdf = "http://ns.adobe.com/pdf/1.3/";
        XNamespace xmp = "http://ns.adobe.com/xap/1.0/";
        XNamespace xml = XNamespace.Xml;

        var description = new XElement(
            rdf + "Description",
            new XAttribute(rdf + "about", string.Empty),
            new XAttribute(XNamespace.Xmlns + "dc", dc.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "pdf", pdf.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "xmp", xmp.NamespaceName),
            new XElement(dc + "language", new XElement(rdf + "Bag", new XElement(rdf + "li", XmlSafe(settings.Language.Trim())))),
            new XElement(pdf + "Producer", XmlSafe(producer)),
            new XElement(xmp + "CreatorTool", XmlSafe(producer)));

        // Optional fields are only written when they have a value, in a fixed order, so that the packet is reproducible
        if (!string.IsNullOrWhiteSpace(settings.Author))
        {
            description.Add(new XElement(dc + "creator", new XElement(rdf + "Seq", new XElement(rdf + "li", XmlSafe(settings.Author)))));
        }

        if (!string.IsNullOrWhiteSpace(settings.Subject))
        {
            description.Add(new XElement(
                dc + "description",
                new XElement(rdf + "Alt", new XElement(rdf + "li", new XAttribute(xml + "lang", "x-default"), XmlSafe(settings.Subject)))));
        }

        if (settings.Keywords.Count > 0)
        {
            description.Add(new XElement(pdf + "Keywords", XmlSafe(string.Join(", ", settings.Keywords))));
        }

        // XMP dates are ISO 8601 with the offset from UTC, to the whole second
        static string XmpDate(DateTimeOffset date) =>
            date.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + date.ToString("zzz", CultureInfo.InvariantCulture);

        if (settings.CreationDate is { } date)
        {
            description.Add(new XElement(xmp + "CreateDate", XmpDate(date)));
        }

        if ((settings.ModificationDate ?? settings.CreationDate) is { } modified)
        {
            description.Add(new XElement(xmp + "ModifyDate", XmpDate(modified)));
        }

        return new XDocument(
            new XProcessingInstruction("xpacket", "begin=\"\" id=\"W5M0MpCehiHzreSzNTczkc9d\""),
            new XElement(x + "xmpmeta", new XAttribute(XNamespace.Xmlns + "x", x.NamespaceName), new XElement(rdf + "RDF", new XAttribute(XNamespace.Xmlns + "rdf", rdf.NamespaceName), description)),
            new XProcessingInstruction("xpacket", "end=\"w\""));
    }

    /// <summary>
    ///     Removes the characters that XML cannot hold (control characters and unpaired surrogates), so that user text can
    ///     never make the metadata invalid. Valid characters, including a genuine U+FFFD replacement character, are kept.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without characters that are not allowed in XML.</returns>
    private static string XmlSafe(string text)
    {
        var result = new System.Text.StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            var c = text[index++];
            if (char.IsHighSurrogate(c) && index < text.Length && char.IsLowSurrogate(text[index]))
            {
                // A valid pair is a character outside the Basic Multilingual Plane, which XML allows
                result.Append(c).Append(text[index++]);
            }
            else if (!char.IsSurrogate(c) && XmlConvert.IsXmlChar(c))
            {
                // An unpaired surrogate (or a control character) is dropped; U+FFFD is an ordinary XML character
                result.Append(c);
            }
        }

        return result.ToString();
    }

    /// <summary>
    ///     Draws every page and then ends the structure of the document.
    /// </summary>
    private void DrawPages()
    {
        for (var index = 0; index < _layout.Pages.Count; index++)
        {
            // A page boundary: the page is announced (the progress callback may cancel here) before it is drawn
            var page = _layout.Pages[index];
            var identity = page.Identity;
            _control.Advance(new CompileProgress(
                CompilePhase.Rendering,
                identity?.PartId,
                identity is null ? 0 : identity.PartIndex + 1,
                _layout.PartCount,
                index + 1,
                _layout.PageCount));
            _pageIndex = _document.PageCount;
            var width = page.Geometry?.Width ?? _layout.Setup.Width;
            _pageHeight = page.Geometry?.Height ?? _layout.Setup.Height;
            var pdfPage = _document.AddPage(new PdfRectangle(0, 0, width, _pageHeight));
            var content = pdfPage.BeginContent();
            DrawPage(page, pdfPage, content);
            content.Finish();
            _destinations.AddRange(page.Items.OfType<PlacedDestination>().Select(destination => (pdfPage, _pageHeight, destination)));
        }

        RegisterNavigation();

        if (_layout.Labels is { Count: > 0 } labels)
        {
            _document.SetPageLabels(labels.Select(label => new PdfPageLabelRange(
                label.StartPageIndex,
                label.Style switch
                {
                    PageNumberStyle.Arabic => PdfPageLabelStyle.DecimalArabic,
                    PageNumberStyle.LowerRoman => PdfPageLabelStyle.LowerRoman,
                    PageNumberStyle.UpperRoman => PdfPageLabelStyle.UpperRoman,
                    PageNumberStyle.LowerAlpha => PdfPageLabelStyle.LowerLetters,
                    PageNumberStyle.UpperAlpha => PdfPageLabelStyle.UpperLetters,
                    _ => PdfPageLabelStyle.None
                },
                label.Prefix,
                label.FirstNumber)));
        }

        // Elements that run over several pages stay open until here; every element must end before the file is saved
        _tagger.Finish();
    }

    /// <summary>
    ///     Registers the named destinations of the pages and writes the outline (the bookmarks) from the headings.
    /// </summary>
    private void RegisterNavigation()
    {
        // A little room above the row lets the heading land with its space above it instead of touching the window edge
        const double landingMargin = 4;
        var targets = new Dictionary<string, PdfDestinationTarget>(StringComparer.Ordinal);
        foreach (var (page, pageHeight, destination) in _destinations.OrderBy(entry => entry.Destination.Name, StringComparer.Ordinal))
        {
            var top = Math.Min(pageHeight, pageHeight - destination.Bounds.Y + landingMargin);
            var target = PdfDestinationTarget.Position(page, 0, top);
            targets[destination.Name] = target;
            _document.NamedDestinationBuilder.Set(destination.Name, target);
        }

        // The outline nests by depth; the layout gives depths without gaps, so the parent of an entry is the last
        // entry of the depth above it
        var parents = new List<PdfOutlineItemBuilder>();
        foreach (var entry in _layout.Outline.Where(entry => targets.ContainsKey(entry.Dest)))
        {
            var depth = Math.Clamp(entry.Depth, 1, parents.Count + 1);
            var item = depth == 1
                ? _document.OutlineBuilder.Add(entry.Title, targets[entry.Dest], entry.IsOpen)
                : parents[depth - 2].Add(entry.Title, targets[entry.Dest], entry.IsOpen);
            parents.RemoveRange(depth - 1, parents.Count - (depth - 1));
            parents.Add(item);
        }
    }

    /// <summary>
    ///     Draws the items of one page in order.
    /// </summary>
    /// <param name="page">The page of the layout.</param>
    /// <param name="pdfPage">The PDF page that receives the drawing.</param>
    /// <param name="content">The content builder of the PDF page.</param>
    private void DrawPage(Page page, PdfPage pdfPage, PdfContentBuilder content)
    {
        var items = page.Items;

        // Decoration of the layers that goes behind the content (and the boxes of the header and footer cells)
        foreach (var decoration in items.OfType<PlacedDecoration>().Where(item => !item.Over))
        {
            DrawDecoration(pdfPage, content, decoration);
        }

        // Panels and bars are drawn first, in as few rectangles as possible: a panel that layout cut into one rectangle
        // per line would show hairline seams between the lines in some viewers, and nothing is ever drawn under text
        foreach (var (bounds, color) in MergeFills(items))
        {
            DrawRectangle(content, bounds, color);
        }

        for (var i = 0; i < items.Count; i++)
        {
            switch (items[i])
            {
                case PlacedRule rule:
                    DrawRectangle(content, rule.Bounds, rule.Color);
                    break;
                case PlacedText { Role: ItemRole.Content } text:
                    // The clickable areas of a line directly follow the line in the layout
                    DrawContent(pdfPage, content, text, FollowingLinks(items, i + 1));
                    break;
                case PlacedText { Role: ItemRole.Decoration } decoration:
                    // Text that is not part of the structure, such as the repeated header of a table
                    DrawDecorationText(content, decoration, false);
                    break;
                case PlacedCellAnchor anchor:
                    // An empty table cell draws nothing but must exist in the structure
                    _tagger.Enter(anchor.Node);
                    break;
                case PlacedSignatureField field:
                    AddSignatureField(pdfPage, field);
                    break;
                case PlacedImage picture:
                    DrawFigure(content, picture);
                    if (picture.Link is { } pictureLink)
                    {
                        // An equation in link text is part of the link: its area is clickable too
                        AddLinkArea(pdfPage, pictureLink, picture.Bounds, picture.Node?.Alt ?? string.Empty);
                    }

                    break;
                case PlacedText text:
                    DrawRunning(content, text);
                    break;
            }

            // Fills were drawn above; link areas are handled together with their line of text and need no drawing
        }

        foreach (var decoration in items.OfType<PlacedDecoration>().Where(item => item.Over))
        {
            DrawDecoration(pdfPage, content, decoration);
        }
    }

    /// <summary>
    ///     Adds an empty PDF signature field to the page and puts its widget into the structure as a form element of the cell,
    ///     so that assistive technology reaches it. A field that cannot be added (a name that is used twice) is reported and skipped.
    /// </summary>
    /// <param name="pdfPage">The PDF page.</param>
    /// <param name="field">The field.</param>
    private void AddSignatureField(PdfPage pdfPage, PlacedSignatureField field)
    {
        var cell = _tagger.Enter(field.Node);
        var bounds = field.Bounds;
        var rectangle = new PdfRectangle(bounds.X, _pageHeight - bounds.Bottom, bounds.X + bounds.Width, _pageHeight - bounds.Y);
        try
        {
            PdfDocumentSigner.AddEmptySignatureField(_document, field.Name, _pageIndex, rectangle);
        }
        catch (Exception ex) when (ex is ArgumentException or PdfSigningException)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.SignatoryProblem,
                $"The signature field '{field.Name}' was left out: {ex.Message}",
                null,
                null));
            return;
        }

        var annotations = pdfPage.GetAnnotations();
        var form = _document.StructureBuilder.BeginElement(PdfStandardStructureType.Form, cell);
        form.AddAnnotation(pdfPage, annotations[^1]);
        form.End();
    }

    /// <summary>
    ///     Draws one piece of layer decoration: opacity, rotation, and clipping are set for it alone.
    /// </summary>
    /// <param name="pdfPage">The PDF page.</param>
    /// <param name="content">The content builder.</param>
    /// <param name="item">The decoration.</param>
    private void DrawDecoration(PdfPage pdfPage, PdfContentBuilder content, PlacedDecoration item)
    {
        var bounds = item.Bounds;
        content.SaveState();
        if (item.Opacity < 1)
        {
            content.SetGraphicsState(new PdfExtGState { FillAlpha = item.Opacity, StrokeAlpha = item.Opacity });
        }

        if (item.Rotate != 0)
        {
            var centerX = bounds.X + (bounds.Width / 2);
            var centerY = _pageHeight - (bounds.Y + (bounds.Height / 2));
            content.Translate(centerX, centerY).Rotate(item.Rotate).Translate(-centerX, -centerY);
        }

        switch (item)
        {
            case PlacedShape shape:
                DrawShape(content, shape);
                break;
            case PlacedPicture picture:
                content.Rectangle(bounds.X, _pageHeight - bounds.Bottom, bounds.Width, bounds.Height).Clip().EndPath();
                using (content.Artifact(PdfArtifactType.Layout))
                {
                    content.DrawImage(
                        picture.Image,
                        picture.Draw.X,
                        _pageHeight - picture.Draw.Bottom,
                        picture.Draw.Width,
                        picture.Draw.Height);
                }

                break;
            case PlacedTextBlock block:
                content.Rectangle(bounds.X, _pageHeight - bounds.Bottom, bounds.Width, bounds.Height).Clip().EndPath();
                foreach (var line in block.Lines)
                {
                    if (line.Role == ItemRole.Content)
                    {
                        DrawContent(pdfPage, content, line, []);
                    }
                    else
                    {
                        DrawDecorationText(content, line, block.Watermark);
                    }
                }

                break;
        }

        content.RestoreState();
    }

    /// <summary>
    ///     Draws the picture of a figure, tagged with its figure element, or as an artifact when it is decoration.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="picture">The picture.</param>
    private void DrawFigure(PdfContentBuilder content, PlacedImage picture)
    {
        var bounds = picture.Bounds;
        if (picture.Node is null)
        {
            using (content.Artifact(PdfArtifactType.Layout))
            {
                DrawPicture(content, picture);
            }

            return;
        }

        var element = _tagger.Enter(picture.Node);
        element.BoundingBox = new PdfRectangle(bounds.X, _pageHeight - bounds.Bottom, bounds.X + bounds.Width, _pageHeight - bounds.Y);
        using (content.Tag(element))
        {
            // A formula is drawn as glyphs of a math font that text extraction cannot map back to the TeX that was written, so the
            // drawing is a span whose replacement text is that TeX (the same text as the alternate description of the element)
            if (picture.Node.Kind == StructureKind.Formula && picture.Node.Alt is { Length: > 0 } tex)
            {
                var properties = new PdfDictionary();
                properties.Add(ActualTextKey, PdfString.FromText(tex));
                content.BeginMarkedContent(SpanTag, properties);
                DrawPicture(content, picture);
                content.EndMarkedContent();
                return;
            }

            DrawPicture(content, picture);
        }
    }

    /// <summary>
    ///     Draws the art of a figure inside the marked content or artifact that the caller has opened: the image, or the
    ///     drawing as paths and text.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="picture">The picture.</param>
    private void DrawPicture(PdfContentBuilder content, PlacedImage picture)
    {
        var bounds = picture.Bounds;
        if (picture.Drawing is { } drawing)
        {
            VectorPainter.Draw(content, drawing, bounds.X, bounds.Y, bounds.Width, bounds.Height, _pageHeight);
            return;
        }

        content.DrawImage(picture.Image!, bounds.X, _pageHeight - bounds.Bottom, bounds.Width, bounds.Height);
    }

    /// <summary>
    ///     Draws the filled and outlined box of a shape layer as a layout artifact, so that assistive technology skips it.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="shape">The shape: its bounds, optional fill, optional stroke with its width, and the corner radius.</param>
    /// <remarks>
    ///     The outline lies inside the bounds, like a border, so that a box of the size of the page keeps its whole
    ///     edge. A shape without a fill and without a stroke draws nothing. The caller has already set opacity and rotation.
    /// </remarks>
    private void DrawShape(PdfContentBuilder content, PlacedShape shape)
    {
        var bounds = shape.Bounds;
        using (content.Artifact(PdfArtifactType.Layout))
        {
            if (shape.Fill is { } fill)
            {
                content.SetFillColor(ToPdfColor(fill)).RoundedRectangle(bounds.X, _pageHeight - bounds.Bottom, bounds.Width, bounds.Height, shape.Radius).Fill();
            }

            if (shape.Stroke is { } stroke && shape.StrokeWidth > 0)
            {
                // The outline lies inside the box, like a border, so that a box of the size of the page keeps its edge
                var half = shape.StrokeWidth / 2;
                content.SetStrokeColor(ToPdfColor(stroke))
                    .SetLineWidth(shape.StrokeWidth)
                    .RoundedRectangle(
                        bounds.X + half,
                        _pageHeight - bounds.Bottom + half,
                        Math.Max(0, bounds.Width - shape.StrokeWidth),
                        Math.Max(0, bounds.Height - shape.StrokeWidth),
                        Math.Max(0, shape.Radius - half))
                    .Stroke();
            }
        }
    }

    /// <summary>
    ///     Draws one line of text of a text layer (not part of the content) as an artifact: a watermark is a pagination
    ///     artifact of the watermark subtype, every other decoration text a layout artifact.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="line">The line with its runs and its baseline, measured from the top of the page.</param>
    /// <param name="watermark">Whether the line belongs to a watermark.</param>
    /// <remarks>The text is marked as an artifact, so it is never read as content and never tagged.</remarks>
    private void DrawDecorationText(PdfContentBuilder content, PlacedText line, bool watermark)
    {
        var baseline = _pageHeight - line.Baseline;
        DrawPanels(content, line);
        using (watermark ? content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Watermark) : content.Artifact(PdfArtifactType.Layout))
        {
            foreach (var run in line.Runs)
            {
                DrawRun(content, run, baseline, 0);
            }
        }
    }

    /// <summary>
    ///     Draws the panels behind the runs of a line that states a background (a span with a background color), each as a
    ///     layout artifact, before the text so that the text is drawn on top.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="line">The line.</param>
    private void DrawPanels(PdfContentBuilder content, PlacedText line)
    {
        foreach (var run in line.Runs.Where(run => run.Background is not null))
        {
            DrawRectangle(content, new Area(run.X, line.Bounds.Y, run.Width, line.Bounds.Height), run.Background!.Value);
        }
    }

    /// <summary>
    ///     Joins the fills of a page that touch each other vertically, have the same left edge, width, and color, into
    ///     single rectangles.
    /// </summary>
    /// <param name="items">The items of the page in drawing order.</param>
    /// <returns>The rectangles to fill, in the order of their first fill.</returns>
    private static List<(Area Bounds, Rgb Color)> MergeFills(IReadOnlyList<PlacedItem> items)
    {
        var merged = new List<(Area Bounds, Rgb Color)>();
        foreach (var fill in items.OfType<PlacedFill>())
        {
            // The fill continues the latest rectangle of the same look that ends where this one starts
            var index = merged.FindLastIndex(m =>
                m.Color == fill.Color
                && Math.Abs(m.Bounds.X - fill.Bounds.X) <= MatchTolerance
                && Math.Abs(m.Bounds.Width - fill.Bounds.Width) <= MatchTolerance
                && Math.Abs(m.Bounds.Bottom - fill.Bounds.Y) <= MatchTolerance);
            if (index < 0)
            {
                merged.Add((fill.Bounds, fill.Color));
            }
            else
            {
                var above = merged[index].Bounds;
                merged[index] = (new Area(above.X, above.Y, above.Width, fill.Bounds.Bottom - above.Y), fill.Color);
            }
        }

        return merged;
    }

    /// <summary>
    ///     Collects the link areas that directly follow a line of text.
    /// </summary>
    /// <param name="items">The items of the page.</param>
    /// <param name="start">The index of the item after the line.</param>
    /// <returns>The link areas up to the next item that is not a link area.</returns>
    private static List<PlacedLink> FollowingLinks(IReadOnlyList<PlacedItem> items, int start)
    {
        var links = new List<PlacedLink>();
        for (var i = start; i < items.Count && items[i] is PlacedLink; i++)
        {
            links.Add((PlacedLink)items[i]);
        }

        return links;
    }

    /// <summary>
    ///     Draws a line of document content: panels behind runs, the text tagged with its structure elements, and the
    ///     decorations of the runs.
    /// </summary>
    /// <param name="pdfPage">The PDF page.</param>
    /// <param name="content">The content builder of the PDF page.</param>
    /// <param name="line">The line to draw.</param>
    /// <param name="areas">The link areas of the line.</param>
    private void DrawContent(PdfPage pdfPage, PdfContentBuilder content, PlacedText line, List<PlacedLink> areas)
    {
        // Layout must give every line of content its element; checking before the runs are looked at means that a line
        // without runs, which would draw nothing, cannot slip through unnoticed either
        if (line.Node is null)
        {
            throw new InvalidOperationException("A line of content has no structure element.");
        }

        // Panels behind runs go first so that the text is drawn on top of them
        DrawPanels(content, line);

        // Draw the text in stretches that belong to the same element: the line's own element, or a link inside it
        var baseline = _pageHeight - line.Baseline;
        var start = 0;
        while (start < line.Runs.Count)
        {
            var link = line.Runs[start].Link;
            var end = start + 1;
            while (end < line.Runs.Count && ReferenceEquals(line.Runs[end].Link, link))
            {
                end++;
            }

            var node = link ?? line.Node;
            var element = _tagger.Enter(node);
            using (content.Tag(element))
            {
                for (var i = start; i < end; i++)
                {
                    // Text extraction does not see line ends, so a line of running text ends with a (blank) space glyph to
                    // keep the words of consecutive lines apart; code keeps its text exactly as written
                    var endsLine = i == line.Runs.Count - 1 && line.Node.Kind != StructureKind.CodeBlock
                        && (line.Runs[i].Fragment is null || line.Runs[i].Fragment!.IsLast)
                        && !line.Runs[i].WordContinues;
                    DrawRun(content, line.Runs[i], baseline, line.ExtraSpace, endsLine);
                }
            }

            if (link is not null)
            {
                AddLinkArea(pdfPage, line, link, start, end, areas);
            }

            start = end;
        }

        // Underlines and strike-through lines are decoration, drawn over the text
        foreach (var run in line.Runs)
        {
            DrawDecorations(content, run, line.Baseline);
        }
    }

    /// <summary>
    ///     Draws a line of running text (header or footer) as a pagination artifact.
    /// </summary>
    /// <param name="content">The content builder of the PDF page.</param>
    /// <param name="line">The line to draw.</param>
    private void DrawRunning(PdfContentBuilder content, PlacedText line)
    {
        var subtype = line.Role == ItemRole.Header ? PdfArtifactSubtype.Header : PdfArtifactSubtype.Footer;
        var baseline = _pageHeight - line.Baseline;
        DrawPanels(content, line);
        using (content.Artifact(PdfArtifactType.Pagination, subtype))
        {
            foreach (var run in line.Runs)
            {
                DrawRun(content, run, baseline, line.ExtraSpace);
            }
        }
    }

    /// <summary>
    ///     The marked-content tag of the replacement-text span around a piece of a long word (ISO 32000-2, 14.9.4).
    /// </summary>
    private static readonly PdfName SpanTag = PdfName.Of("Span");

    /// <summary>
    ///     The property-list key of the replacement text of a span.
    /// </summary>
    private static readonly PdfName ActualTextKey = PdfName.Of("ActualText");

    /// <summary>
    ///     Draws one run of text with its font, size, and color.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="run">The run.</param>
    /// <param name="baseline">The baseline in PDF coordinates (from the bottom of the page).</param>
    /// <param name="extraSpace">Points added to each space of the line by justification.</param>
    /// <param name="endsLine">
    ///     <see langword="true"/> to draw a space after the text, because the run ends a line of running text.
    /// </param>
    private static void DrawRun(PdfContentBuilder content, PlacedRun run, double baseline, double extraSpace, bool endsLine = false)
    {
        // The space that ends a line is not part of a replaced word: it is drawn after the span, as a run of its own, so
        // that it still separates the words of extracted text
        if (run.Fragment is not null && endsLine)
        {
            DrawRun(content, run, baseline, extraSpace);
            DrawRun(content, run with { Text = " ", X = run.X + run.Width, Width = 0, Fragment = null, Underline = false, Strikethrough = false, Background = null }, baseline, 0);
            return;
        }

        var text = endsLine ? run.Text + " " : run.Text;

        // A text with a character that another face draws (a check mark, an arrow, an emoji) is several stretches of one
        // face each, the same stretches that measured it; a text of one face is one stretch
        var stretches = run.Face.Runs(text);
        if (stretches.Count == 0)
        {
            stretches = [new FaceRun(run.Face, text)];
        }

        content.SetFillColor(ToPdfColor(run.Color));

        // A piece of a long word that a line broke inside carries the whole word as its replacement text (the first piece)
        // or an empty one (the later pieces), so that text extraction and copy-paste give the word back unbroken
        var replaced = run.Fragment is not null;
        if (replaced)
        {
            var properties = new PdfDictionary();
            properties.Add(ActualTextKey, PdfString.FromText(run.Fragment!.IsFirst ? run.Fragment.Whole : string.Empty));
            content.BeginMarkedContent(SpanTag, properties);
        }

        content.BeginText().SetFont(stretches[0].Face.Font, run.Size);

        // Letter spacing is graphics state that outlives the text object, so it is set for this run only and put back
        // after it; a run without it writes nothing, which keeps the output of text without letter spacing as it was
        if (run.LetterSpacing != 0)
        {
            content.SetCharacterSpacing(run.LetterSpacing);
        }

        content.MoveText(run.X, baseline);

        // A superscript or subscript is drawn shifted from the baseline; the rise is graphics state, so it is put back
        // after the run, and a run without one writes nothing, which keeps the output of ordinary text as it was
        if (run.Rise != 0)
        {
            content.SetTextRise(run.Rise);
        }

        for (var i = 0; i < stretches.Count; i++)
        {
            if (i > 0)
            {
                content.SetFont(stretches[i].Face.Font, run.Size);
            }

            ShowStretch(content, stretches[i], extraSpace, run.Size);
        }

        if (run.Rise != 0)
        {
            content.SetTextRise(0);
        }

        if (run.LetterSpacing != 0)
        {
            content.SetCharacterSpacing(0);
        }

        content.EndText();
        if (replaced)
        {
            content.EndMarkedContent();
        }
    }

    /// <summary>
    ///     Shows the text of one stretch of one face, widening its spaces by the extra space of justification.
    /// </summary>
    /// <param name="content">The content builder, inside a text object with the font of the stretch set.</param>
    /// <param name="stretch">The stretch.</param>
    /// <param name="extraSpace">Points added to each space of the line by justification.</param>
    /// <param name="size">The font size in points.</param>
    private static void ShowStretch(PdfContentBuilder content, FaceRun stretch, double extraSpace, double size)
    {
        var (face, text) = stretch;
        var hasSpace = text.Contains(' ', StringComparison.Ordinal);
        if (face.Kerning && hasSpace)
        {
            ShowPieces(content, text, face, extraSpace, size);
        }
        else if (extraSpace > 0 && hasSpace)
        {
            content.ShowText(SpacedItems(text, extraSpace, size));
        }
        else
        {
            // One piece: PdfKit draws it with the kerning that FontFace.Measure asks it to measure with
            content.ShowText(text, face.Kerning);
        }
    }

    /// <summary>
    ///     Draws a kerned text piece by piece (the words and the spaces of <see cref="FontFace.Pieces"/>), widening each
    ///     space by the extra space of justification.
    /// </summary>
    /// <remarks>
    ///     Every word is shown by PdfKit with its kerning, the same pairs that <see cref="FontFace.Measure"/> measures
    ///     with, so a drawn word is exactly as wide as it was measured; the pieces follow each other in one text object.
    ///     A widened space is shown as the space with a position adjustment (in thousandths of the font size, subtracted
    ///     from the position, so extra width is negative), so that readers that look at the text and not at the positions
    ///     still see the word gap.
    /// </remarks>
    /// <param name="content">The content builder, inside a text object with the font set.</param>
    /// <param name="text">The text of the run.</param>
    /// <param name="face">The face the run is drawn with.</param>
    /// <param name="extraSpace">Points to add to each space.</param>
    /// <param name="size">The font size in points.</param>
    private static void ShowPieces(PdfContentBuilder content, string text, FontFace face, double extraSpace, double size)
    {
        var spaceAdjustment = -extraSpace / size * 1000.0;
        foreach (var piece in FontFace.Pieces(text))
        {
            if (piece == " " && extraSpace > 0)
            {
                content.ShowText(PdfTextItem.FromString(piece), PdfTextItem.FromDouble(spaceAdjustment));
            }
            else
            {
                content.ShowText(piece, face.Kerning);
            }
        }
    }

    /// <summary>
    ///     Splits a text that is drawn without kerning into the strings and adjustments that draw it with justification.
    /// </summary>
    /// <remarks>
    ///     Each space that widens is part of the text item, not replaced by the adjustment, so that readers that look at
    ///     the text and not at the positions still see the word gap. An adjustment is in thousandths of the font size and
    ///     subtracts from the position: a positive number moves the next letter closer, so extra width is negative.
    /// </remarks>
    /// <param name="text">The text of the run.</param>
    /// <param name="extraSpace">Points to add to each space.</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The texts and adjustments for a text-showing operator.</returns>
    private static PdfTextItem[] SpacedItems(string text, double extraSpace, double size)
    {
        var spaceAdjustment = -extraSpace / size * 1000.0;
        var items = new List<PdfTextItem>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ')
            {
                items.Add(PdfTextItem.FromString(text.Substring(start, i + 1 - start)));
                items.Add(PdfTextItem.FromDouble(spaceAdjustment));
                start = i + 1;
            }
        }

        if (start < text.Length)
        {
            items.Add(PdfTextItem.FromString(text[start..]));
        }

        return [.. items];
    }

    /// <summary>
    ///     Adds the clickable areas of a stretch of linked text.
    /// </summary>
    /// <param name="pdfPage">The PDF page.</param>
    /// <param name="line">The line of text.</param>
    /// <param name="link">The link element of the stretch.</param>
    /// <param name="start">The index of the first run of the stretch.</param>
    /// <param name="end">The index after the last run of the stretch.</param>
    /// <param name="areas">The link areas of the line.</param>
    private void AddLinkArea(PdfPage pdfPage, PlacedText line, StructureNode link, int start, int end, List<PlacedLink> areas)
    {
        var first = line.Runs[start];
        var last = line.Runs[end - 1];

        // Prefer the area that layout placed; derive the same rectangle from the runs when layout did not give one
        var bounds = areas
            .Where(area => ReferenceEquals(area.Node, link) && Math.Abs(area.Bounds.X - first.X) <= MatchTolerance)
            .Select(area => area.Bounds)
            .FirstOrDefault();
        if (bounds.Width <= 0)
        {
            bounds = new Area(first.X, line.Bounds.Y, last.X + last.Width - first.X, line.Bounds.Height);
        }

        AddLinkArea(pdfPage, link, bounds, LinkText(line.Runs, start, end));
    }

    /// <summary>
    ///     Adds one clickable area of a link: of a stretch of linked text, or of an equation in link text.
    /// </summary>
    /// <param name="pdfPage">The PDF page.</param>
    /// <param name="link">The link element; it must be open, so the content of the area was just drawn.</param>
    /// <param name="bounds">The area in layout coordinates.</param>
    /// <param name="text">The text of the area, which describes the link for assistive technology (the TeX of an equation).</param>
    private void AddLinkArea(PdfPage pdfPage, StructureNode link, Area bounds, string text)
    {
        var height = _pageHeight;
        var area = new PdfRectangle(bounds.X, height - bounds.Bottom, bounds.Right, height - bounds.Y);

        // The destination of a link inside the document must be one that the pages define
        if (link.Dest is not null)
        {
            if (!_known.Contains(link.Dest))
            {
                _diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.LinkNotWritten,
                    $"The link destination '{link.Dest}' is not in the document; the link text was written without a link.",
                    null,
                    null));
                return;
            }

            var label = text.Trim();
            _tagger.AddDestinationArea(pdfPage, link, area, link.Dest, label.Length > 0 ? label : link.Dest);
            return;
        }

        // The PDF library accepts ASCII addresses only; the absolute form escapes everything else
        if (link.Uri is null || !Uri.TryCreate(link.Uri, UriKind.Absolute, out var target) || target.AbsoluteUri.Length == 0)
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.LinkNotWritten,
                $"The link target '{link.Uri}' is not a valid address; the link text was written without a link.",
                null,
                null));
            return;
        }

        var description = text.Trim();
        if (description.Length == 0)
        {
            description = target.AbsoluteUri;
        }

        _tagger.AddLinkArea(pdfPage, link, area, target.AbsoluteUri, description);
    }

    /// <summary>
    ///     Gets the text that describes a stretch of linked text: the text of its runs, with a word that a line broke inside
    ///     given once as the original word.
    /// </summary>
    /// <remarks>
    ///     A piece of a broken word is not text of its own (it may end with the hyphen that a soft hyphen drew, which belongs
    ///     to the drawing and not to the word), so the description holds the whole word, as text extraction does (see
    ///     <c>/ActualText</c> of <see cref="DrawRun"/>), and the pieces of one word in several runs count once.
    /// </remarks>
    /// <param name="runs">The runs of the line.</param>
    /// <param name="start">The index of the first run of the stretch.</param>
    /// <param name="end">The index after the last run of the stretch.</param>
    /// <returns>The text of the stretch.</returns>
    private static string LinkText(IReadOnlyList<PlacedRun> runs, int start, int end)
    {
        var text = new System.Text.StringBuilder();
        for (var i = start; i < end; i++)
        {
            var fragment = runs[i].Fragment;
            if (fragment is null)
            {
                text.Append(runs[i].Text);
            }
            else if (i == start || runs[i - 1].Fragment is not { IsLast: false })
            {
                // The first run of a word in the stretch gives the whole word; the runs that continue it add nothing
                text.Append(fragment.Whole);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Draws the underline and strike-through line of a run, as artifacts.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="run">The run.</param>
    /// <param name="baseline">The baseline in layout coordinates (from the top of the page).</param>
    private void DrawDecorations(PdfContentBuilder content, PlacedRun run, double baseline)
    {
        if (!run.Underline && !run.Strikethrough)
        {
            return;
        }

        var metrics = run.Face.Font.Metrics;

        // The decorations follow the raised or lowered text (layout coordinates run downward, so a rise moves them up)
        var textBaseline = baseline - run.Rise;
        var thickness = metrics.UnderlineThickness > 0
            ? metrics.UnderlineThickness * run.Size / 1000.0
            : run.Size * DefaultDecorationThickness;

        if (run.Underline)
        {
            // The metrics give the center of the underline below the baseline (a negative number)
            var center = textBaseline - (metrics.UnderlinePosition * run.Size / 1000.0);
            DrawRectangle(content, new Area(run.X, center - (thickness / 2), run.Width, thickness), run.Color);
        }

        if (run.Strikethrough)
        {
            // Strike through the middle of the lowercase letters
            var xHeight = metrics.XHeight > 0 ? metrics.XHeight * run.Size / 1000.0 : run.Size * 0.5;
            var center = textBaseline - (xHeight / 2);
            DrawRectangle(content, new Area(run.X, center - (thickness / 2), run.Width, thickness), run.Color);
        }
    }

    /// <summary>
    ///     Fills a rectangle as a layout artifact (decoration that is not part of the document structure).
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="bounds">The rectangle in layout coordinates.</param>
    /// <param name="color">The fill color.</param>
    private void DrawRectangle(PdfContentBuilder content, Area bounds, Rgb color)
    {
        using (content.Artifact(PdfArtifactType.Layout))
        {
            content.SetFillColor(ToPdfColor(color))
                .Rectangle(bounds.X, _pageHeight - bounds.Bottom, bounds.Width, bounds.Height)
                .Fill();
        }
    }

    /// <summary>
    ///     Converts a theme color to a PDF color.
    /// </summary>
    /// <param name="color">The color with components 0 through 255.</param>
    /// <returns>The device RGB color with components 0 through 1.</returns>
    private static PdfColor ToPdfColor(Rgb color) =>
        PdfColor.FromRgb(color.Red / 255.0, color.Green / 255.0, color.Blue / 255.0);
}
