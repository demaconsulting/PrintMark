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
///         <b>Reproducible output.</b> PrintMark never reads the clock. The PDF file records a creation date only when
///         <see cref="CreationDate"/> is set, with one exception: PDF/A and embedded files need a date, so with
///         <see cref="PdfA"/> or <see cref="AttachSources"/> and no date from the options or the <c>date</c> metadata the
///         fixed date 1970-01-01 is recorded (and reported as PM0033). Either way the same input and options give the
///         same bytes on every run on the same .NET runtime. Two runtimes can compress the streams of the file
///         differently: the output is then equivalent (the same decoded content) but not necessarily byte-identical.
///     </para>
/// </remarks>
public sealed class CompileOptions
{
    /// <summary>
    ///     The language of a document when neither the options nor a project give one.
    /// </summary>
    private const string DefaultLanguage = "en-US";

    /// <summary>
    ///     Gets the document title; shown by PDF readers, written to the metadata, and used in the running header.
    /// </summary>
    /// <value>
    ///     The title, or <see langword="null"/> (the default) to use the text of the first level-1 heading, then the
    ///     name of the first source without its extension, then <c>Untitled</c>.
    /// </value>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets the author of the document, written to the metadata.
    /// </summary>
    /// <value>The author, or <see langword="null"/> (the default) to record none.</value>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the subject of the document, written to the metadata.
    /// </summary>
    /// <value>The subject, or <see langword="null"/> (the default) to record none.</value>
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
    /// <value>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///     The list must not be null and must not contain null entries; a compiler rejects null entries. A list that is
    ///     set, also an empty one, takes the place of the keywords of a project; leave it unset to use those.
    /// </value>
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
    /// <value>
    ///     A tag such as <c>en-US</c> or <c>de</c>: letters, digits, and hyphens, starting with a language of two or three
    ///     letters. The default is <c>en-US</c>. A tag that is set, also <c>en-US</c>, takes the place of the language of a
    ///     project; leave it unset to use that.
    /// </value>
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
    /// <value>
    ///     The paper size, or <see langword="null"/> (the default) to use the page size of the theme (US Letter in the
    ///     built-in theme). A size that is given counts above every theme file, so it is the highest level of the theme
    ///     precedence.
    /// </value>
    public PageSize? PageSize { get; init; }

    /// <summary>
    ///     Gets a value indicating whether paragraphs are justified: stretched to the full text width, except the last
    ///     line of a paragraph.
    /// </summary>
    /// <value>
    ///     <see langword="null"/> (the default) to follow the theme (ragged right in the built-in theme);
    ///     <see langword="true"/> or <see langword="false"/> overrides every theme file.
    /// </value>
    public bool? Justify { get; init; }

    /// <summary>
    ///     Gets a value indicating whether headings are numbered by their place in the outline (1, 1.1, 1.2, 2, and so
    ///     on) and the number is printed as part of the heading.
    /// </summary>
    /// <value>
    ///     <see langword="null"/> (the default) to follow the project and the theme (off in the built-in theme);
    ///     <see langword="true"/> or <see langword="false"/> overrides them.
    /// </value>
    public bool? NumberHeadings { get; init; }

    /// <summary>
    ///     Gets the creation date to record in the PDF file.
    /// </summary>
    /// <value>
    ///     The date, or <see langword="null"/> (the default) to record no date, which keeps the output identical from run to
    ///     run. A caller that wants a date can pass a fixed one, for example from the <c>SOURCE_DATE_EPOCH</c>
    ///     environment variable. The date is stored to the whole second.
    /// </value>
    public DateTimeOffset? CreationDate { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the streams of the PDF file are compressed.
    /// </summary>
    /// <value>
    ///     <see langword="true"/> by default, which gives the smallest file. Set to <see langword="false"/> to get a
    ///     file that is identical on every .NET runtime, at the cost of a larger file.
    /// </value>
    public bool CompressStreams { get; init; } = true;

    /// <summary>
    ///     Gets the file scope through which the image files of the Markdown are read.
    /// </summary>
    /// <value>
    ///     <see langword="null"/> by default: image files cannot be read (a figure whose picture is a file is then
    ///     replaced by text and reported), while diagrams written in the Markdown are still drawn. A file named in a
    ///     Markdown source is looked for relative to the folder of that source, as the source name is a path of the
    ///     scope. The caller owns the scope and must not dispose it before the compilation ends. A project brings its
    ///     own scope and resource path, so this option applies to compilations without a project.
    /// </value>
    public DemaConsulting.FileScope.Scope? ImageScope { get; init; }

    /// <summary>
    ///     Gets the base address that links to files outside the document are made absolute with.
    /// </summary>
    /// <value>
    ///     <see langword="null"/> by default: a relative link to a file that is not part of the document is written as
    ///     text and reported. With an absolute <c>http</c> or <c>https</c> address such as
    ///     <c>https://example.com/repo/blob/main/</c>, the path of the file relative to the folder of the project (the base
    ///     folder of the file scope without a project) is appended to it. A project can set the same with
    ///     <c>link-base-url</c>; this option wins. A compiler rejects a value that is not such an address.
    /// </value>
    public string? LinkBaseUrl { get; init; }

    /// <summary>
    ///     Gets the PDF/A-3 level that the PDF file is identified with.
    /// </summary>
    /// <value>
    ///     <see langword="null"/> (the default) to follow the project (<c>pdfa</c>, none when the project says nothing);
    ///     a value overrides the project. With a level other than <see cref="PdfALevel.None"/> the file records a creation and
    ///     modification date, taken from <see cref="CreationDate"/>, else from the <c>date</c> metadata of the project, else
    ///     1970-01-01 (reported as PM0033), and the finished file is checked with the PDF/A checker (findings are
    ///     reported as PM0034).
    /// </value>
    public PdfALevel? PdfA { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the Markdown sources are embedded in the PDF file as associated files.
    /// </summary>
    /// <value>
    ///     <see langword="null"/> (the default) to follow the project (<c>attachments.sources</c>, off when the project says nothing);
    ///     <see langword="true"/> or <see langword="false"/> overrides it. Every source is embedded as UTF-8 text with the
    ///     relationship <c>Source</c> and the same fixed date as the PDF file, so the output stays reproducible. A source is
    ///     named by its path relative to the folder of the project file, or to the folder that all the sources share when
    ///     there is no project file (a source outside that folder keeps only its file name), so the names, and the file, do
    ///     not depend on the folder that the build runs in.
    /// </value>
    public bool? AttachSources { get; init; }

    /// <summary>
    ///     The copied theme sources.
    /// </summary>
    private IReadOnlyList<ThemeSource> _themes = [];

    /// <summary>
    ///     Gets the themes, given as text, that style a compilation of Markdown sources.
    /// </summary>
    /// <value>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default,
    ///     which gives the built-in theme. The list must not be null and must not contain null entries. The themes are
    ///     layered in list order above the built-in theme, so a later theme wins over an earlier one for the keys they
    ///     share and the keys that a theme does not mention survive. <see cref="PageSize"/>, <see cref="Justify"/>, and
    ///     <see cref="NumberHeadings"/> still count above every theme. The fonts and images that a theme names are read
    ///     through the scope that the compilation is given (the scope of the overload that writes a file), else through
    ///     <see cref="ImageScope"/>; with neither, they cannot be read and are reported (PM0018, PM0019). A project
    ///     compilation does not use this option: give the themes of a project to <see cref="ProjectOverrides.Themes"/>
    ///     when it is loaded.
    /// </value>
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
}
