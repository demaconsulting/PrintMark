namespace DemaConsulting.PrintMark;

/// <summary>
///     The choices a caller makes when compiling Markdown into a PDF file; every one is optional and has a default
///     that gives a complete, readable document.
/// </summary>
/// <remarks>
///     <para>
///         The options are plain values that are set when the object is created (<c>init</c> only), so one instance can
///         be shared by any number of compilers and compilations. The metadata options (<see cref="Title"/>,
///         <see cref="Author"/>, <see cref="Subject"/>, <see cref="Keywords"/>, <see cref="Language"/>) are written to
///         the PDF file; the layout options (<see cref="PageSize"/>, <see cref="Justify"/>,
///         <see cref="NumberHeadings"/>) decide how the pages look.
///     </para>
///     <para>
///         <b>Reproducible output.</b> PrintMark never reads the clock, the machine, the user, the time zone, the
///         culture, or the working folder, and uses no random numbers. The same input and options give the same bytes on
///         every run of one PrintMark version (with the package versions it was built with) on the same .NET runtime, on
///         any operating system. Across .NET runtimes the bytes are identical only with
///         <see cref="CompressStreams"/> set to <see langword="false"/>, because the runtimes can compress the same
///         streams differently. Across PrintMark versions they are not promised to be identical (the producer text
///         carries the version), and they are not with <see cref="UseSystemFonts"/>, which reads the fonts of the
///         machine (the fonts of <see cref="FallbackFonts"/> are input, so they keep the output the same). The PDF file records a creation date only when <see cref="CreationDate"/> is set, with one
///         exception: PDF/A and embedded files need a date, so with <see cref="PdfA"/>, <see cref="AttachSources"/>, or
///         <see cref="Attachments"/> and
///         no date from the options or the <c>date</c> metadata the fixed date 1970-01-01 is recorded (and reported as
///         PM0033). <see cref="ModificationDate"/> and <see cref="DocumentId"/> fix the other two values that a host
///         that stores and seals documents usually wants to control. The help card <c>project/determinism</c> states
///         the guarantees in full.
///     </para>
///     <para>
///         <b>Defaults and precedence.</b> Every option has a default that is documented on its property. Of the
///         metadata options (<see cref="Title"/>, <see cref="Author"/>, <see cref="Subject"/>, <see cref="Keywords"/>,
///         <see cref="Language"/>), a value that is set wins over the metadata of the front matter and of a project (with
///         the overrides of <see cref="ProjectOverrides"/> on top of it); a value that is left unset follows it. The custom
///         properties (<see cref="CustomProperties"/>, <see cref="CustomPropertyNamespace"/>,
///         <see cref="CustomPropertyPrefix"/>, <see cref="CustomPropertiesInInfo"/>) are the host's choice and win over
///         the <c>custom-properties</c> block of the content, fact by fact. Of the
///         layout options, <see cref="PageSize"/>, <see cref="Justify"/>, and <see cref="NumberHeadings"/> are the highest
///         level of the theme (above the built-in theme, theme files, and <see cref="Themes"/>), and are
///         <see langword="null"/> to follow the theme and the project. <see cref="PdfA"/>, <see cref="AttachSources"/>, and
///         <see cref="LinkBaseUrl"/> win over the project when set. <see cref="SeverityOverrides"/> is the top level of the
///         severity layers (the project file, then <see cref="ProjectOverrides.SeverityOverrides"/>, then this option), and
///         beats strict mode for the codes it names; as a choice of the host it may lower a code below what strict mode or
///         the stage gives it, which the <c>severity</c> key of a project file may not (that key only raises).
///         <see cref="Resources"/> (and <see cref="ImageScope"/>, which it
///         supersedes) and <see cref="Themes"/> apply
///         to compilations without a project.
///     </para>
/// </remarks>
/// <example>
///     Options for a justified A4 document in British English with numbered headings and a fixed creation date, and a
///     compiler that is shared by every compilation.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var options = new CompileOptions
/// {
///     Title = "User Manual",
///     Author = "DEMA Consulting",
///     Keywords = ["manual", "pdf"],
///     Language = "en-GB",
///     PageSize = PageSize.A4,
///     Justify = true,
///     NumberHeadings = true,
///     CreationDate = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)
/// };
/// var compiler = new PrintMarkCompiler(options);
/// var pdf = compiler.Compile([new MarkdownSource("manual.md", "# Introduction\n\nText.\n")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, {result.PageCount} page(s)");
/// </code>
/// </example>
public sealed class CompileOptions
{
    /// <summary>
    ///     The language of a document when neither the options nor a project give one.
    /// </summary>
    private const string DefaultLanguage = "en-US";

    /// <summary>
    ///     Gets the document title; shown by PDF readers, written to the metadata, and used in the running header.
    /// </summary>
    /// <remarks>
    ///     The title, or <see langword="null"/> (the default) to use, in this order, the <c>title</c> of the metadata (the
    ///     front matter of the sources, or the project metadata with <see cref="ProjectOverrides.Title"/> on top), the text
    ///     of the first level-1 heading, the name of the first source without its extension, and <c>Untitled</c>. A title
    ///     that is set wins over all of them, and is trimmed. A title that is empty or white space is rejected when the
    ///     compiler is created (<see cref="ArgumentException"/>).
    /// </remarks>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets the author of the document, written to the metadata.
    /// </summary>
    /// <remarks>
    ///     The author, or <see langword="null"/> (the default) to use the <c>author</c> of the metadata (the front matter, or
    ///     the project metadata with <see cref="ProjectOverrides.Author"/> on top) and record none when there is none. An
    ///     author that is set wins over the metadata, for the PDF information only: the signatory blocks of a project still
    ///     read the <c>author</c> list of the metadata.
    /// </remarks>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the subject of the document, written to the metadata.
    /// </summary>
    /// <remarks>
    ///     The subject, or <see langword="null"/> (the default) to use the <c>subject</c> of the metadata, else its
    ///     <c>description</c> (the front matter or the project metadata), and record none when there is none. A subject
    ///     that is set wins over the metadata.
    /// </remarks>
    public string? Subject { get; init; }

    /// <summary>
    ///     The copied keywords.
    /// </summary>
    private IReadOnlyList<string> _keywords = [];

    /// <summary>
    ///     Whether the keywords were set explicitly (also to an empty list).
    /// </summary>
    private bool _keywordsSet;

    /// <summary>
    ///     The language tag that was set, or <see langword="null"/> when none was.
    /// </summary>
    private string? _language = DefaultLanguage;

    /// <summary>
    ///     Whether the language was set explicitly (also to the default value).
    /// </summary>
    private bool _languageSet;

    /// <summary>
    ///     Gets the keywords of the document, written to the metadata.
    /// </summary>
    /// <remarks>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///     The list must not be null and must not contain null entries; a compiler rejects null entries. A list that is
    ///     set, also an empty one, takes the place of the keywords of a project; leave it unset to use those.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the list that is set is null.</exception>
    public IReadOnlyList<string> Keywords
    {
        get => _keywords;
        init
        {
            _keywords = ReadOnlyCopy.Of(value);
            _keywordsSet = true;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the keywords were set, so that they take the place of the keywords of a project.
    /// </summary>
    internal bool KeywordsSet => _keywordsSet;

    /// <summary>
    ///     Gets the natural language of the document as a language tag, written to the file so that screen readers
    ///     pronounce the text correctly.
    /// </summary>
    /// <remarks>
    ///     A tag such as <c>en-US</c> or <c>de</c>: letters, digits, and hyphens, starting with a language of two or three
    ///     letters. The default is <c>en-US</c>. A tag that is set, also <c>en-US</c>, takes the place of the language of a
    ///     project (its <c>language</c> metadata, or <c>lang</c>); leave it unset to use that. A value that is not a language
    ///     tag is rejected when the compiler is created (<see cref="ArgumentException"/>), while one that comes from the
    ///     metadata is reported as a diagnostic of the compilation instead.
    /// </remarks>
    public string Language
    {
        get => _language!;
        init
        {
            _language = value;
            _languageSet = true;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the language was set, so that it takes the place of the language of a project.
    /// </summary>
    internal bool LanguageSet => _languageSet;

    /// <summary>
    ///     Gets the paper size of the pages.
    /// </summary>
    /// <remarks>
    ///     The paper size, or <see langword="null"/> (the default) to use the page size of the theme (US Letter in the
    ///     built-in theme). A size that is given counts above every theme file, so it is the highest level of the theme
    ///     precedence.
    /// </remarks>
    public PageSize? PageSize { get; init; }

    /// <summary>
    ///     Gets a value indicating whether paragraphs are justified: stretched to the full text width, except the last
    ///     line of a paragraph.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) to follow the theme (ragged right in the built-in theme);
    ///     <see langword="true"/> or <see langword="false"/> overrides every theme file.
    /// </remarks>
    public bool? Justify { get; init; }

    /// <summary>
    ///     Gets a value indicating whether headings are numbered by their place in the outline (1, 1.1, 1.2, 2, and so
    ///     on) and the number is printed as part of the heading.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) to follow the project and the theme (off in the built-in theme);
    ///     <see langword="true"/> or <see langword="false"/> overrides them.
    /// </remarks>
    public bool? NumberHeadings { get; init; }

    /// <summary>
    ///     Gets the creation date to record in the PDF file.
    /// </summary>
    /// <remarks>
    ///     The date, or <see langword="null"/> (the default) to record no date, which keeps the output identical from run to
    ///     run. A caller that wants a date can pass a fixed one, for example from the <c>SOURCE_DATE_EPOCH</c>
    ///     environment variable. The date is stored to the whole second and with its offset from UTC: the same instant
    ///     with another offset is a different file. It is also the default of <see cref="ModificationDate"/>.
    /// </remarks>
    public DateTimeOffset? CreationDate { get; init; }

    /// <summary>
    ///     Gets the modification date to record in the PDF file.
    /// </summary>
    /// <remarks>
    ///     The date, or <see langword="null"/> (the default) to record the effective creation date as the modification
    ///     date (<see cref="CreationDate"/>, or the date that PDF/A and embedded files need), or none when the file has no
    ///     creation date. The date is written to the information dictionary and to the XMP packet, to the whole second and
    ///     with its offset from UTC. It does not change the date of the embedded files.
    /// </remarks>
    public DateTimeOffset? ModificationDate { get; init; }

    /// <summary>
    ///     Gets the permanent part of the file identifier of the PDF file, as exactly 32 hexadecimal digits (16 bytes; upper
    ///     or lower case).
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) leaves the identifier to the PDF library, which derives it from the content
    ///     of the file: the same content gives the same identifier and any change gives a new one. A value sets the first
    ///     element of the <c>/ID</c> array of the file, the permanent part, which a host can use as a stable identity of a
    ///     document across revisions; the second element stays derived from the content, so it still tells two
    ///     different files with the same identifier apart. The compiler rejects a value that is not 32 hexadecimal digits
    ///     with an <see cref="ArgumentException"/>.
    /// </remarks>
    public string? DocumentId { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the streams of the PDF file are compressed.
    /// </summary>
    /// <remarks>
    ///     <see langword="true"/> by default, which gives the smallest file. Set to <see langword="false"/> to get a
    ///     file that is identical on every .NET runtime (two runtimes can compress the same streams differently), at the
    ///     cost of a larger file. With the same runtime the output is identical for identical input either way.
    /// </remarks>
    public bool CompressStreams { get; init; } = true;

    /// <summary>
    ///     Gets the resolver through which every file that the content of the compilation names is read: the picture files
    ///     of the Markdown, the data files and includes that a diagram or an SVG names, the font files and images that
    ///     <see cref="Themes"/> name, and the files that the Markdown links to.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see langword="null"/> by default: nothing is read through it (a figure whose picture is a file is then
    ///         replaced by text and reported, while diagrams written in the Markdown are still drawn, as vector graphics).
    ///         A <see cref="DemaConsulting.FileScope.Scope"/> is a resolver, so it can be used here to read files with the
    ///         roots and link mode of the scope; <see cref="DemaConsulting.FileScope.MemoryResources"/> serves files that the
    ///         host holds in memory, so a document can be compiled with no file on disk: the Markdown as
    ///         <see cref="MarkdownSource"/> values, the resources here, and the PDF as a stream or bytes. To serve some
    ///         files from memory and the rest from a scope, put the memory first:
    ///         <c>memory.Overlay(scope)</c> (the other order, <c>scope.Overlay(memory)</c>, lets the scope refuse a
    ///         rooted path or one that leaves its folder before memory is asked, which is what a scope does; only a
    ///         <see cref="DemaConsulting.FileScope.MemoryResources"/> layer, whose paths are logical, passes an absolute path
    ///         on to the layer below). Every reference that a file makes starts from the location of that file: a Markdown
    ///         source has the location of its <see cref="MarkdownSource.Name"/>.
    ///     </para>
    ///     <para>
    ///         The resolver is the whole file policy of the content, so a host that confines file access hands over a
    ///         confined scope, and a resolver that refuses a file is reported (PM0024 for a picture, PM0026 for a diagram,
    ///         PM0018 and PM0019 for a theme) with the reason of the resolver. This option applies to compilations without a
    ///         project, which brings its own scope; it wins over <see cref="ImageScope"/>, and over the scope that the overload
    ///         which writes a file is given (that scope then only writes the PDF file). The caller owns the resolver and must not
    ///         dispose it before the compilation ends; it may be shared by concurrent compilations.
    ///     </para>
    /// </remarks>
    public DemaConsulting.FileScope.IResourceResolver? Resources { get; init; }

    /// <summary>
    ///     Gets the limits that apply to every resource that is read through <see cref="Resources"/> (or the scope that
    ///     stands in its place).
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) is <c>new ResourceLimits()</c>: at most 16 MiB for each resource and no limit
    ///     on the number of resources. A resource over the limit is refused and reported with the reason, and a limit on the
    ///     number counts the distinct resources of one compilation. A negative limit makes the compiler throw
    ///     <see cref="ArgumentOutOfRangeException"/> when it is created.
    /// </remarks>
    public DemaConsulting.FileScope.ResourceLimits? ResourceLimits { get; init; }

    /// <summary>
    ///     Gets the file scope through which the image files of the Markdown are read; superseded by <see cref="Resources"/>.
    /// </summary>
    /// <remarks>
    ///     Still supported and not obsolete: a <see cref="DemaConsulting.FileScope.Scope"/> is a resolver, so this option
    ///     behaves like <see cref="Resources"/> set to the scope, and is used only when <see cref="Resources"/> is
    ///     <see langword="null"/>. <see langword="null"/> by default: image files cannot be read (a figure whose picture is a
    ///     file is then replaced by text and reported), while diagrams written in the Markdown are still drawn, as vector
    ///     graphics, under every scope (an element with a filter is drawn as pixels for that element alone, with an information note);
    ///     one that cannot be drawn as vectors is drawn as pixels, with a warning
    ///     (<c>PM0038</c>, an error in a strict project) that says why. A file named in a Markdown source is looked for
    ///     relative to the folder of that source, as the source name is a path of the scope. The caller owns the scope and
    ///     must not dispose it before the compilation ends. A project brings its own scope and resource path, so this option
    ///     applies to compilations without a project. It is also the scope through which the font files and images that
    ///     <see cref="Themes"/> name are read when the compilation has no scope of its own (the scope of the overload that
    ///     writes a file takes precedence over it). When you create the scope with <c>Scope.Create</c>, every root must
    ///     already be an existing regular file or folder, otherwise FileScope throws <c>PathException</c>; the scope may be shared by
    ///     concurrent compilations but must not be disposed while they run.
    /// </remarks>
    public DemaConsulting.FileScope.Scope? ImageScope { get; init; }

    /// <summary>
    ///     Gets the base address that links to files outside the document are made absolute with.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default: a relative link to a file that is not part of the document is written as
    ///     text and reported. With an absolute <c>http</c> or <c>https</c> address such as
    ///     <c>https://example.com/repo/blob/main/</c>, the path of the file relative to the folder of the project (the base
    ///     folder of the file scope without a project) is appended to it. A project can set the same with
    ///     <c>link-base-url</c>; this option wins. A compiler rejects a value that is not such an address.
    /// </remarks>
    public string? LinkBaseUrl { get; init; }

    /// <summary>
    ///     Gets the PDF/A-3 level that the PDF file is identified with.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) to follow the project (<c>pdfa</c>, none when the project says nothing);
    ///     a value overrides the project. With a level other than <see cref="PdfALevel.None"/> the file records a creation and
    ///     modification date, taken from <see cref="CreationDate"/>, else from the <c>date</c> metadata of the project, else
    ///     1970-01-01 (reported as PM0033), and the finished file is checked with the PDF/A checker (findings are
    ///     reported as PM0034).
    /// </remarks>
    public PdfALevel? PdfA { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the Markdown sources are embedded in the PDF file as associated files.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) to follow the project (<c>attachments.sources</c>, off when the project says nothing);
    ///     <see langword="true"/> or <see langword="false"/> overrides it. Every source is embedded as UTF-8 text with the
    ///     relationship <c>Source</c> and the same fixed date as the PDF file, so the output stays reproducible. A source is
    ///     named by its path relative to the folder of the project file, or to the folder that all the sources share when
    ///     there is no project file (a source outside that folder keeps only its file name), so the names, and the file, do
    ///     not depend on the folder that the build runs in. This option decides only whether the sources are embedded:
    ///     the files of <see cref="Attachments"/> are embedded whatever its value.
    /// </remarks>
    public bool? AttachSources { get; init; }

    /// <summary>
    ///     The copied severity overrides.
    /// </summary>
    private IReadOnlyDictionary<string, DiagnosticSeverity> _severityOverrides = SeverityPolicy.None;

    /// <summary>
    ///     Gets the severities that replace the severity of the diagnostics of the named codes, by code: the top level of
    ///     the severity layers.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Empty by default (no override). A read-only copy of the dictionary that was set, compared by ordinal keys,
    ///         so changing that dictionary afterwards has no effect; it must not be null
    ///         (<see cref="ArgumentNullException"/>). Each key is a code of <see cref="DiagnosticCatalog"/> written as in
    ///         <see cref="DiagnosticCodes"/> (<c>PM0027</c>); a code that is not defined is refused when the compiler is
    ///         created (<see cref="ArgumentException"/>), so that a typo does not silently do nothing. Each value is
    ///         <see cref="DiagnosticSeverity.Info"/>, <see cref="DiagnosticSeverity.Warning"/>, or
    ///         <see cref="DiagnosticSeverity.Error"/>; there is no level that hides a diagnostic (lower it to Info and
    ///         filter).
    ///     </para>
    ///     <para>
    ///         <b>Layers.</b> For one code, the last layer that names it wins: the severity that the stage reports (with
    ///         strict mode applied), then the <c>severity</c> key of the project file, then
    ///         <see cref="ProjectOverrides.SeverityOverrides"/>, then this option. The two overrides are the host's choice,
    ///         so they may set any code to any level, also below what the stage or strict mode gives it. The project file is
    ///         content, and it may only raise a code: it never takes one below the level the stage gives it (strict mode of
    ///         the project or of the host included), with or without <see cref="ProjectOverrides.Strict"/> (the refusal is
    ///         reported once as <see cref="DiagnosticCodes.SeverityOverrideRefused"/>, information, which names the code and
    ///         the level that stays). A project that was loaded keeps that rule when it is compiled by this compiler. An
    ///         override beats strict mode in both directions, for the code it names only: with a strict project,
    ///         <c>PM0035 = Warning</c> leaves a missing
    ///         glyph a warning that does not fail the build, and <c>PM0027 = Error</c> makes a broken word an error that
    ///         strict mode alone would not; every other code follows strict mode as before. The override applies to every
    ///         diagnostic of that code, after all stages, so <see cref="CompileResult.Success"/> follows the final
    ///         severity. It changes the severity only: the fallback that was applied (the <c>?</c> of PM0035, the broken
    ///         word of PM0027) is still applied.
    ///     </para>
    ///     <para>
    ///         The diagnostics of loading a project were already settled when the project was loaded; this option is also
    ///         applied to them (so a load warning can be raised to an error of the result, and the project is still
    ///         compiled), and to every diagnostic of the compilation.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the dictionary that is set is null.</exception>
    public IReadOnlyDictionary<string, DiagnosticSeverity> SeverityOverrides
    {
        get => _severityOverrides;
        init => _severityOverrides = new Dictionary<string, DiagnosticSeverity>(value ?? throw new ArgumentNullException(nameof(value)), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets the text that replaces the producer and the creator tool of the PDF file, a seam for tests.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) writes the name and version of the library, which changes with every
    ///     release and CI run. A test that compares the bytes of a file with a stored hash sets a fixed text so that the
    ///     hash does not depend on the build. Not part of the public API.
    /// </remarks>
    internal string? ProducerOverride { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the fonts installed on the machine are used as the last resort for a character
    ///     that no bundled font and no theme font has.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see langword="false"/> by default: nothing about the installed fonts is consulted, and the output is the same
    ///         on every machine. With <see langword="true"/> an installed font draws a character only when nothing else has it
    ///         (the bundled fonts and the fonts of the theme always win, so text that they cover is unchanged; the fonts of
    ///         <c>typography.fallback-fonts</c> of the theme come before the installed fonts and are the way to a result that does not
    ///         depend on the machine), only a font
    ///         whose license flag allows embedding in a PDF file is used (a font that forbids it is never used, so PDF/A
    ///         stays valid), and the choice is the same for the same machine. Each installed font that was used is reported
    ///         once as <see cref="DiagnosticCodes.SystemFontUsed"/> (PM0046, information, which a strict build accepts), and a
    ///         character that no installed font has is still reported as <see cref="DiagnosticCodes.MissingGlyph"/> (PM0035).
    ///     </para>
    ///     <para>
    ///         The document then depends on the machine that builds it: another machine with other fonts gives other output.
    ///         The text is drawn character by character without shaping or right-to-left reordering, so a script that needs
    ///         them (Arabic, Devanagari, Thai) is drawn in isolated forms in logical order; the option suits occasional
    ///         characters (CJK ideographs, Hangul, kana) better than text in those scripts. A project file has no key for it,
    ///         because the machine is the business of whoever runs the build, as for <see cref="ProjectOverrides.Strict"/>; it
    ///         applies to compilations of Markdown sources and of a loaded project alike.
    ///     </para>
    /// </remarks>
    public bool UseSystemFonts { get; init; }

    /// <summary>
    ///     Gets the log that receives the identity of every file that the compilation reads, or <see langword="null"/> to
    ///     record none.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default. A host that writes an output file passes the log to
    ///     <see cref="ProjectOverrides.ReadLog"/> as well, and refuses to replace a file that the log
    ///     <see cref="FileReadLog.Contains"/> afterwards. For a compilation of Markdown sources the log gets the files that
    ///     the sources and the themes were read from by their factories, and the includes,
    ///     pictures, diagram data, and fonts that the compilation read through <see cref="Resources"/> (or the scope);
    ///     for a loaded project the compilation records into the log of the project (<see cref="ProjectOverrides.ReadLog"/>).
    ///     The overloads of <see cref="PrintMarkCompiler"/> that write a file use it too and refuse an output that was read.
    /// </remarks>
    public FileReadLog? ReadLog { get; init; }

    /// <summary>
    ///     Gets the source of the installed faces that replaces the catalog of the machine, a seam for tests.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> (the default) reads the fonts that are installed on the machine. A test gives the faces of a
    ///     fixture folder, or a source that fails when asked, to prove what is consulted. Only used with
    ///     <see cref="UseSystemFonts"/>. Not part of the public API.
    /// </remarks>
    internal Func<IEnumerable<DemaConsulting.Fonts.FontFace>>? SystemFaceSource { get; init; }

    /// <summary>
    ///     The copied theme sources.
    /// </summary>
    private IReadOnlyList<ThemeSource> _themes = [];

    /// <summary>
    ///     Gets the themes, given as text, that style a compilation of Markdown sources.
    /// </summary>
    /// <remarks>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default,
    ///     which gives the built-in theme. The list must not be null and must not contain null entries. The themes are
    ///     layered in list order above the built-in theme, so a later theme wins over an earlier one for the keys they
    ///     share and the keys that a theme does not mention survive. <see cref="PageSize"/>, <see cref="Justify"/>, and
    ///     <see cref="NumberHeadings"/> still count above every theme. The fonts and images that a theme names are read
    ///     through the scope that the compilation is given (the scope of the overload that writes a file), else through
    ///     <see cref="ImageScope"/>; with neither, they cannot be read and are reported (PM0018, PM0019). A project
    ///     compilation does not use this option: give the themes of a project to <see cref="ProjectOverrides.Themes"/>
    ///     when it is loaded.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the list that is set is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the list that is set contains a null entry.</exception>
    public IReadOnlyList<ThemeSource> Themes
    {
        get => _themes;
        init
        {
            var copy = ReadOnlyCopy.Of(value);
            if (copy.Any(theme => theme is null))
            {
                throw new ArgumentException("The themes must be a list without null entries.", nameof(value));
            }

            _themes = copy;
        }
    }

    /// <summary>
    ///     The copied attachment sources.
    /// </summary>
    private IReadOnlyList<AttachmentSource> _attachments = [];

    /// <summary>
    ///     Gets the files, held in memory, that are embedded in the PDF file as associated files of PDF/A-3: the
    ///     machine-readable record that belongs to the document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///         The list must not be null and must not contain null entries. The option applies to compilations of Markdown
    ///         sources and of a loaded project alike, and a non-empty list is itself the request to attach: it is not
    ///         switched off by <see cref="AttachSources"/> set to <see langword="false"/>.
    ///     </para>
    ///     <para>
    ///         <b>Order and names.</b> The files are embedded in this order: the Markdown sources (when
    ///         <see cref="AttachSources"/>, else <c>attachments.sources</c> of the project, asks for them), in the order of
    ///         the sources; then the files of the project (the project file, the theme files, and <c>attachments.files</c>),
    ///         in the order of the project; then this list, in list order. The first file that has a name keeps it. A later
    ///         entry of this list whose name is taken (by a source, by a file of the project, or by an earlier entry) is
    ///         left out and reported as <see cref="DiagnosticCodes.AttachmentProblem"/> (PM0058, an error by default); an
    ///         entry with a name or media type that is not valid is reported the same way. The other attachments and the
    ///         PDF file are still produced. A host that wants to accept a duplicate sets that code in
    ///         <see cref="SeverityOverrides"/>.
    ///     </para>
    ///     <para>
    ///         <b>Reproducible output.</b> The list order is the embedded order (nothing is sorted), the bytes are those of
    ///         the sources, and every file gets the document date (<see cref="CreationDate"/>, else the <c>date</c> metadata,
    ///         else 1970-01-01, reported as PM0033), so the same input gives the same file whichever array instance or moment
    ///         the bytes came from. The files are written as they are, but an attached PDF file is checked by the PDF/A
    ///         checker when <see cref="PdfA"/> is set.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the list that is set is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the list that is set contains a null entry.</exception>
    public IReadOnlyList<AttachmentSource> Attachments
    {
        get => _attachments;
        init
        {
            var copy = ReadOnlyCopy.Of(value);
            if (copy.Any(attachment => attachment is null))
            {
                throw new ArgumentException("The attachments must be a list without null entries.", nameof(value));
            }

            _attachments = copy;
        }
    }

    /// <summary>
    ///     The copied fallback font sources.
    /// </summary>
    private IReadOnlyList<FontSource> _fallbackFonts = [];

    /// <summary>
    ///     Gets the fonts, held in memory, that draw the characters that no bundled font and no fallback font of the theme
    ///     has (Chinese and Japanese ideographs, Hangul, and other scripts that the bundled fonts lack).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///         The list must not be null and must not contain null entries. The fonts are loaded once by the compiler, not
    ///         once per compilation, and the option applies to compilations of Markdown sources and of a loaded project
    ///         alike. This is the route for a program that has no theme folder to put a font file next to (a web server,
    ///         for example); a document whose theme ships its own fonts names them in <c>typography.fallback-fonts</c>
    ///         instead.
    ///     </para>
    ///     <para>
    ///         <b>Order.</b> A character is drawn with the first of these that has it: the face of its style, the bundled
    ///         fonts, the <c>typography.fallback-fonts</c> of the theme (in the order of the theme), the fonts of this list
    ///         (in list order), the installed fonts (only with <see cref="UseSystemFonts"/>), and at last a question mark
    ///         (<see cref="DiagnosticCodes.MissingGlyph"/>, PM0035). So a text that the bundled fonts and the fonts of the
    ///         theme cover is drawn exactly as it is without this option, and the Latin text keeps the font of its style.
    ///         Fonts of one family (a regular, a bold, and an italic file that declare the same family name) make one stage
    ///         of the chain in which the face that matches the weight and slant of the text best is used, so list the
    ///         files of a family together.
    ///     </para>
    ///     <para>
    ///         <b>Not content.</b> The fonts are never read through <see cref="Resources"/> or a scope (the host gave the
    ///         bytes), so a font file that the document names cannot reach them, and a host font is not a family that a
    ///         theme or a picture can select by name. Unlike the installed fonts, the fonts of this list are part of the
    ///         input: the output is the same on every machine. A font that cannot be used (a collection, a damaged file, a
    ///         license that forbids embedding, or a file over the size limit of <see cref="ResourceLimits"/>) is reported
    ///         as <see cref="DiagnosticCodes.FontProblem"/> (PM0018) with the name of the <see cref="FontSource"/>, in every
    ///         compilation of the compiler, and the characters that only it had are reported as PM0035.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the list that is set is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the list that is set contains a null entry.</exception>
    public IReadOnlyList<FontSource> FallbackFonts
    {
        get => _fallbackFonts;
        init
        {
            var copy = ReadOnlyCopy.Of(value);
            if (copy.Any(font => font is null))
            {
                throw new ArgumentException("The fallback fonts must be a list without null entries.", nameof(value));
            }

            _fallbackFonts = copy;
        }
    }

    /// <summary>
    ///     The default namespace of the custom properties: <c>https://github.com/demaconsulting/PrintMark/ns/properties/1.0/</c>.
    /// </summary>
    /// <remarks>
    ///     A reader program that looks for a fact by its default address (<c>PdfDocument.FindXmpProperty(ns, name)</c> of
    ///     DemaConsulting.PdfKit) names this constant instead of copying the text. It is the namespace that
    ///     <see cref="CustomPropertyNamespace"/> and the <c>namespace</c> key of the <c>custom-properties</c> block leave
    ///     unset.
    /// </remarks>
    public const string DefaultCustomPropertyNamespace = "https://github.com/demaconsulting/PrintMark/ns/properties/1.0/";

    /// <summary>
    ///     The default prefix of the custom properties in the XMP packet: <c>printmark</c>.
    /// </summary>
    public const string DefaultCustomPropertyPrefix = "printmark";

    /// <summary>
    ///     The copied custom properties.
    /// </summary>
    private IReadOnlyDictionary<string, string> _customProperties = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>
    ///     Gets the named facts that are written to the PDF file as custom properties, by name: the machine-readable record
    ///     that a program reads back without parsing the text of the document (a document number, a digest, a build
    ///     number).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Empty by default. A read-only copy of the dictionary that was set, compared by ordinal keys, so changing that
    ///         dictionary afterwards has no effect. It must not be null (<see cref="ArgumentNullException"/>) and must not
    ///         contain a null key or a null value (<see cref="ArgumentException"/>). The value is literal text: it is never
    ///         expanded as a field template, so a digest or a text with braces is written exactly as given (only a line
    ///         break is normalized to a line feed, because XMP cannot keep a carriage return). It applies to compilations
    ///         of Markdown sources and of a loaded project alike.
    ///     </para>
    ///     <para>
    ///         <b>Names and places.</b> A name is an XML name without a colon (an NCName such as <c>DocNumber</c>,
    ///         <c>doc-number</c>, or <c>doc.number</c>) of at most 127 UTF-8 bytes. Every fact is written to the XMP metadata
    ///         packet under <see cref="CustomPropertyNamespace"/> (always, and it is the only place PDF/A-4 allows). It is
    ///         also written to the information dictionary when <see cref="CustomPropertiesInInfo"/> is
    ///         <see langword="true"/> (and the <c>info</c> key of the front matter asks for it), unless its name is one of
    ///         the nine standard keys of that dictionary. At most 256 facts are written (the first 256 in ordinal order of
    ///         the name). A fact that is not valid is left out and reported as
    ///         <see cref="DiagnosticCodes.PropertyProblem"/> (PM0059, an error by default); a copy that cannot be written to
    ///         the information dictionary is reported as <see cref="DiagnosticCodes.PropertyNotInInfo"/> (PM0060).
    ///     </para>
    ///     <para>
    ///         <b>The host wins.</b> The <c>custom-properties</c> block of the front matter and of a project supplies facts
    ///         too; a fact of this option replaces the fact of the same name of the content, and a name of this option that
    ///         is not valid still reserves the name, so the content cannot supply a value that the host tried to control.
    ///         The facts are written in ordinal order of the name, so the same facts give the same bytes whatever the order
    ///         in which they were given.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Write two facts and read one back from the finished file.
    ///     <code language="csharp">
    /// using System;
    /// using System.Collections.Generic;
    /// using DemaConsulting.PdfKit;
    /// using DemaConsulting.PrintMark;
    ///
    /// var options = new CompileOptions
    /// {
    ///     CustomProperties = new Dictionary&lt;string, string&gt;
    ///     {
    ///         ["DocNumber"] = "DOC-100",
    ///         ["Digest"] = "sha256:9f2c"
    ///     }
    /// };
    /// var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", "# Report\n")], out var result);
    /// using var document = PdfDocument.Open(pdf);
    /// Console.WriteLine(document.FindXmpProperty(CompileOptions.DefaultCustomPropertyNamespace, "DocNumber"));
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">Thrown when the dictionary that is set is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the dictionary that is set has a null key or a null value.</exception>
    public IReadOnlyDictionary<string, string> CustomProperties
    {
        get => _customProperties;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (name, text) in value)
            {
                if (name is null || text is null)
                {
                    throw new ArgumentException("The custom properties must not have a null name or a null value.", nameof(value));
                }

                copy[name] = text;
            }

            _customProperties = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(copy);
        }
    }

    /// <summary>
    ///     Gets the namespace of the custom properties in the XMP packet, or <see langword="null"/> (the default) to use the
    ///     <c>namespace</c> of the <c>custom-properties</c> block, else <see cref="DefaultCustomPropertyNamespace"/>.
    /// </summary>
    /// <remarks>
    ///     An absolute URI without white space or control characters that is not one of the namespaces that the PDF library
    ///     manages itself (such as the Dublin Core namespace). A value that is set wins over the block of the content, and
    ///     one that is not usable writes no custom property at all (PM0059): the facts could not be found by their address.
    /// </remarks>
    public string? CustomPropertyNamespace { get; init; }

    /// <summary>
    ///     Gets the prefix of the custom properties in the XMP packet, or <see langword="null"/> (the default) to use the
    ///     <c>prefix</c> of the <c>custom-properties</c> block, else <see cref="DefaultCustomPropertyPrefix"/>.
    /// </summary>
    /// <remarks>
    ///     An XML name without a colon that does not start with <c>xml</c> (in any letter case) and is not the prefix of a
    ///     namespace that the PDF library manages (<c>dc</c>, <c>xmp</c>, <c>pdf</c>, <c>rdf</c>, and the like). The prefix is
    ///     only a label: a reader finds a fact by its namespace and name. A value that is set wins over the block of the
    ///     content; one that is not usable writes no custom property at all (PM0059).
    /// </remarks>
    public string? CustomPropertyPrefix { get; init; }

    /// <summary>
    ///     Gets whether every custom property is also copied to the information dictionary of the PDF file, or
    ///     <see langword="null"/> (the default) to follow the <c>info</c> key of the <c>custom-properties</c> block, which is
    ///     off unless it says <c>true</c>.
    /// </summary>
    /// <remarks>
    ///     The XMP packet always has the facts; the copy is for readers that only know the information dictionary. The
    ///     dictionary is deprecated in PDF 2.0, has no namespace, and PDF/A-4 allows only its <c>/ModDate</c> entry, so the
    ///     copy is off by default. A value that is set, <see langword="true"/> or <see langword="false"/>, wins over the
    ///     block of the content. A fact whose name cannot be an entry of the dictionary stays in XMP and is reported as
    ///     <see cref="DiagnosticCodes.PropertyNotInInfo"/> (PM0060).
    /// </remarks>
    public bool? CustomPropertiesInInfo { get; init; }
}
