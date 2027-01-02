namespace DemaConsulting.PrintMark;

/// <summary>
///     The stable <see cref="Diagnostic.Code"/> values that PrintMark reports, in one place so that the producing
///     units, the documentation of the codes, and the programs that match on a code cannot drift apart.
/// </summary>
/// <remarks>
///     <para>
///         This class lists the codes of all stages (parsing, layout, rendering, and the compiler itself). Compare a
///         <see cref="Diagnostic.Code"/> with these constants (<c>d.Code == DiagnosticCodes.UnsupportedLinkTarget</c>)
///         instead of writing the text of a code.
///     </para>
///     <para>
///         The promise for every release: a code is never renumbered, never reused for another kind of problem, and
///         never removed. A code that is no longer reported is retired: its constant stays defined, marked
///         <see cref="ObsoleteAttribute"/> (as <see cref="UnencodableCharacter"/> is), so a program that names it still
///         compiles. A new code is added at the end of the sequence, and the meaning of a code is never widened in an
///         incompatible way. The message of a diagnostic is not part of the promise and may be reworded; the code is.
///     </para>
///     <para>
///         <see cref="DiagnosticCatalog"/> describes every code here with its usual severity and a one-line meaning.
///     </para>
/// </remarks>
public static class DiagnosticCodes
{
    /// <summary>
    ///     A part of a table that PrintMark cannot render was written in a simpler form (Info): a row span is ignored, so the
    ///     cell stays in its own row, or block content in a cell (a list or code in a grid table) is written as plain text.
    /// </summary>
    public const string UnsupportedTable = "PM0001";

    /// <summary>
    ///     An image that cannot be drawn was replaced by its alternative text (Warning, Error in a strict project): the image
    ///     is inside a table cell, a heading, a caption, a line block, or a link, or its address is empty or remote (a scheme
    ///     such as <c>https:</c>) and is never fetched. A local image in the text of a paragraph is drawn on the line, and one
    ///     on a line of its own becomes a figure; their problems use PM0024 to PM0026, and an option that does nothing is
    ///     PM0044.
    /// </summary>
    public const string UnsupportedImage = "PM0002";

    /// <summary>
    ///     An HTML block was found; HTML is not interpreted, so only its text content is written.
    /// </summary>
    public const string UnsupportedHtmlBlock = "PM0003";

    /// <summary>
    ///     An inline HTML tag was found (Warning, also in strict mode: nothing of the text is lost). The tag of a known HTML
    ///     element is dropped and the text around it is kept, with a line break, bold, italic, strikethrough, and code applied;
    ///     any other tag, such as <c>&lt;file&gt;</c>, is written as literal text, as typed.
    /// </summary>
    public const string UnsupportedInlineHtml = "PM0004";

    /// <summary>
    ///     A footnote was found that cannot be placed as it is written (Warning): a footnote inside a footnote, a definition that
    ///     no reference uses, or a definition that holds a heading, table, figure, or box. Supported footnotes (the
    ///     definition of <c>[^label]</c> and the inline note <c>^[text]</c>) report nothing. A nested reference is written as
    ///     text, an unused definition is left out, and a block that a note cannot hold is written as a paragraph of its text.
    /// </summary>
    public const string UnsupportedFootnote = "PM0005";

    /// <summary>
    ///     A link target cannot be linked: it is not an absolute <c>http</c>, <c>https</c>, or <c>mailto</c> address, a heading,
    ///     or a file of the document, or it is a file outside the document and no <c>link-base-url</c> is known or no address
    ///     can be made for it under the base address; the link text is written without a link (Warning; an Error in strict
    ///     mode).
    /// </summary>
    public const string UnsupportedLinkTarget = "PM0006";

    /// <summary>
    ///     A construct that the parser does not know was found; its text content is written when it has any.
    /// </summary>
    public const string UnsupportedConstruct = "PM0007";

    /// <summary>
    ///     Retired in version 0.1.1: this code reported a character that the bundled fonts cannot show and that was replaced
    ///     by a question mark. It is no longer reported; the same finding is <see cref="MissingGlyph"/> (<c>PM0035</c>).
    ///     The code stays defined so that the numbers of the other codes stay as they were.
    /// </summary>
#pragma warning disable S1133 // The retired code stays defined on purpose: removing a public constant breaks callers
    [Obsolete("PM0008 is no longer reported; a character that no bundled font has is reported as PM0035 (MissingGlyph).")]
    public const string UnencodableCharacter = "PM0008";
#pragma warning restore S1133

    /// <summary>
    ///     The sources contain no content, so the document is a single blank page.
    /// </summary>
    public const string EmptyDocument = "PM0009";

    /// <summary>
    ///     A link target could not be written as a clickable area of the PDF file; the link text is kept.
    /// </summary>
    public const string LinkNotWritten = "PM0010";

    /// <summary>
    ///     The accessibility check of the finished PDF file found a problem.
    /// </summary>
    public const string AccessibilityFinding = "PM0011";

    /// <summary>
    ///     A project, metadata, or theme file has a problem: bad syntax, a rejected construct (null, anchor, alias,
    ///     tag, merge key, duplicate key), a limit exceeded, a wrong value, or a file that cannot be read.
    /// </summary>
    public const string ProjectFileProblem = "PM0012";

    /// <summary>
    ///     A key is not known in the place where it is written (Warning); the message names the file, the line, and a
    ///     close known key when there is one. Keys that start with <c>x-</c> are free-form and never reported.
    /// </summary>
    public const string UnknownKey = "PM0013";

    /// <summary>
    ///     A Pandoc defaults key has no equivalent in PrintMark and is ignored (Info, also for <c>template</c>, which the
    ///     theme replaces; it never fails a strict build). A Pandoc-only attribute of a diagram fence
    ///     (<c>imageClass</c>, <c>format</c>, <c>background</c> of <c>{.mermaid ...}</c>) is reported the same way.
    /// </summary>
    public const string PandocKeyIgnored = "PM0014";

    /// <summary>
    ///     A Pandoc attribute of a heading or a bracketed span is not supported and is ignored (Info; it never fails a strict
    ///     build): a class other than <c>unnumbered</c> and <c>unlisted</c> on a heading, a <c>key=value</c> pair such as
    ///     <c>style="color:red"</c>, an identifier or an extra class on a span. The message names the attribute; the text of
    ///     the heading or span is kept. It is reported once for each attribute name in a source.
    /// </summary>
    public const string PandocAttributeIgnored = "PM0051";

    /// <summary>
    ///     Text looks like a Pandoc simple, headerless, or multiline table but fits none of the forms: no row, a table that is
    ///     not closed, or text that is not aligned with the columns (Warning; Error in strict mode). The text is written as
    ///     ordinary Markdown, which is not a table; the message says what is wrong and points to the pipe table and the grid
    ///     table.
    /// </summary>
    public const string PandocTableNotRecognized = "PM0050";

    /// <summary>
    ///     A field in a template names a value that does not exist; it expands to nothing (Info; Warning in strict mode).
    ///     A field of a stacked signatory row that no signer, no built-in row field (<c>group</c>, <c>index</c>, <c>n</c>), and
    ///     no metadata defines is reported too (Warning; Error in strict mode).
    /// </summary>
    public const string MissingField = "PM0015";

    /// <summary>
    ///     A field template is malformed, or names a field that is only known while pages are laid out (a late field
    ///     such as <c>{page}</c>) in a place that is resolved earlier (Error).
    /// </summary>
    public const string BadField = "PM0016";

    /// <summary>
    ///     A key or value belongs to a later release of PrintMark; it is ignored (Warning).
    /// </summary>
    public const string LaterFeature = "PM0017";

    /// <summary>
    ///     A font file of a theme, or a font that the host gave in <see cref="CompileOptions.FallbackFonts"/>, cannot be used
    ///     (Error: it cannot be read, has no content, is over the size limit, is not a font, uses an unsupported feature, or its
    ///     license forbids embedding), or is embedded whole because it cannot be subset (Info). The source of the diagnostic
    ///     is the font file, or the name of the <see cref="FontSource"/>.
    /// </summary>
    public const string FontProblem = "PM0018";

    /// <summary>
    ///     An image of a figure was not found, or cannot be read through the file scope; the figure is shown as a caption
    ///     with the alternative text in place of the picture (Warning; an Error in strict mode).
    /// </summary>
    public const string ImageNotFound = "PM0024";

    /// <summary>
    ///     An image file of a figure is damaged, too large, or of a kind that cannot be read; the figure is shown as a
    ///     caption with the alternative text in place of the picture (Warning; an Error in strict mode).
    /// </summary>
    public const string ImageNotDecodable = "PM0025";

    /// <summary>
    ///     A diagram (Mermaid, PlantUML, Vega-Lite, SVG) cannot be drawn and its source is shown as code instead: it has an
    ///     error in its source, or names a file (the data file of a chart) that the file scope does not allow to be read or
    ///     that is missing (Warning; an Error in strict mode). Notes of the renderer that do not stop the drawing are Info.
    ///     A diagram fence in a footnote, which cannot hold a figure, is reported with this code too.
    /// </summary>
    public const string DiagramRenderFailed = "PM0026";

    /// <summary>
    ///     The columns of a table cannot all be given the width that their words need (Warning). Two cases share the code:
    ///     the words of some column are broken between characters because the width is not enough even where long tokens break
    ///     at their natural points and at hyphens (the fifth rung of the break ladder), or the table cannot fit one character
    ///     per line in every column, so its text and padding are scaled down.
    /// </summary>
    public const string TableTooNarrow = "PM0027";

    /// <summary>
    ///     A link goes to a heading that does not exist: the file is part of the document but has no such heading, or
    ///     the anchor is not in the current file (Warning; an Error in strict mode). The link text is kept without a link.
    /// </summary>
    public const string LinkTargetNotFound = "PM0028";

    /// <summary>
    ///     The page numbers of a table of contents did not settle within the allowed number of layout passes (Warning);
    ///     the numbers of the last pass are printed.
    /// </summary>
    public const string TableOfContentsUnstable = "PM0029";

    /// <summary>
    ///     A table of contents or list found nothing to list (Info); only its title is printed.
    /// </summary>
    public const string NothingToList = "PM0030";

    /// <summary>
    ///     A theme extends itself or extends too many themes deep (Error).
    /// </summary>
    public const string ThemeCycle = "PM0020";

    /// <summary>
    ///     The first-page template of a part has another content width than the template of the part; the templates of one
    ///     part must have the same content width, while their heights and top and bottom margins may differ (Error).
    /// </summary>
    public const string GeometryMismatch = "PM0021";

    /// <summary>
    ///     A part or a template names a page template that the theme does not define (Error); the message lists the names.
    /// </summary>
    public const string UnknownTemplate = "PM0023";

    /// <summary>
    ///     An image of a page layer cannot be used: the file is missing, cannot be read, or cannot be decoded or embedded;
    ///     the layer is left out (Warning; an Error in strict mode).
    /// </summary>
    public const string ImageProblem = "PM0019";

    /// <summary>
    ///     The text of a layer does not fit its box, and what does not fit is clipped, or a signatory block is taller than a
    ///     page and cannot be placed without being split (Warning; an Error in strict mode). Signers that do not fit the box
    ///     of a signatories layer are not reported: they continue on the next page.
    /// </summary>
    public const string TextOverflow = "PM0022";

    /// <summary>
    ///     A code block with <c>wrap=false</c> is too wide even at the smallest size it is shrunk to, so its long lines
    ///     wrap after all (Warning).
    /// </summary>
    public const string CodeTooWide = "PM0031";

    /// <summary>
    ///     The data of a signatory block, the revision history, or the attachments has a problem: an entry that is neither
    ///     text nor a map, an unknown style name, a duplicate signature field name, or a duplicate attachment name (Warning);
    ///     a PDF/A level together with visible empty signature fields is an Error, because the file cannot conform and
    ///     carries no PDF/A claim; so is a signatories layer whose box has no room for a signer (no width, or padding as wide
    ///     as the box), in any mode, because every signer would be left out.
    /// </summary>
    public const string SignatoryProblem = "PM0032";

    /// <summary>
    ///     PDF/A or the attachments need a document date and none was given (use the <c>SOURCE_DATE_EPOCH</c> option or the
    ///     <c>date</c> metadata), so 1970-01-01 is recorded to keep the output reproducible (Info).
    /// </summary>
    public const string NoDocumentDate = "PM0033";

    /// <summary>
    ///     The PDF/A checker of the PDF library found something in the finished file (Warning; Error in a strict project).
    ///     The checker does not run on a file that makes no PDF/A claim because of the <see cref="SignatoryProblem"/> error.
    /// </summary>
    public const string PdfAFinding = "PM0034";

    /// <summary>
    ///     A character that none of the bundled fonts has (neither the font of the style nor any font of the fallback chain)
    ///     was replaced by a question mark (Warning; an Error in a strict project), once for each distinct character; the
    ///     message names the character. Symbols that the fallback chain draws (check marks, arrows, mathematical symbols,
    ///     emoji) are not reported. When the character is of a script that installed fonts commonly cover (CJK, Hangul, Thai,
    ///     Devanagari, Arabic, and others), the message suggests naming a font that has it in <c>typography.fallback-fonts</c>
    ///     of the theme (the font is read from the theme, so the output stays the same on every machine) first, and then, when
    ///     <see cref="CompileOptions.UseSystemFonts"/> is off, the option (<c>--system-fonts</c> of the tool) with the note that
    ///     the output then depends on the installed fonts; with the
    ///     option on, a character that no installed font that may be embedded has is reported without the suggestion of the option. A
    ///     font of <c>typography.fallback-fonts</c> that has the character draws it, so it is not reported. When the host gave
    ///     fallback fonts (<see cref="CompileOptions.FallbackFonts"/>) the message names the fonts of the compilation as
    ///     searched and the advice names that option too; without host fonts the message never mentions them. Before
    ///     version 0.1.1 this code reported a symbol replaced by a look-alike, and a
    ///     character replaced by a question mark was <c>PM0008</c>, which is no longer used.
    /// </summary>
    public const string MissingGlyph = "PM0035";

    /// <summary>
    ///     A Markdown span <c>[text]{.class}</c> names a class that the theme does not define under <c>styles.spans</c>
    ///     (Warning), once for each distinct class; the text is drawn without the style.
    /// </summary>
    public const string SpanClassUnknown = "PM0036";

    /// <summary>
    ///     A metadata override from <see cref="ProjectOverrides.Meta"/> (the <c>--meta</c> option) was ignored (Warning; an
    ///     error in a strict project): its path uses a list index that cannot be applied, such as an index past the end of
    ///     a list, an index into a text, a numeric key that a map does not have, or a nonzero index where no list exists
    ///     yet. The message names the path and the reason; the metadata is left unchanged.
    /// </summary>
    public const string MetaOverrideIgnored = "PM0037";

    /// <summary>
    ///     A diagram or an SVG picture is drawn as pixels, not as vector graphics (Warning; an Error in a strict project): the
    ///     vector drawing cannot show it exactly (a pattern, a mask, a filter that cannot be drawn for its element (a filter on a
    ///     shape, a group, text, or an image that is defined in the picture is drawn as pixels for that element alone and is only
    ///     an information note, never this warning), an image that is not embedded, a character
    ///     that no bundled font, no fallback font of the theme (<c>typography.fallback-fonts</c>) and no installed font that is on
    ///     has, or more operations than the limit), or the export of the diagram text failed
    ///     (the private scratch folder could not be made or written). The message names the reason; the picture is complete
    ///     and has the same size and place as a drawing would have, but a vector drawing was lost.
    /// </summary>
    public const string VectorFallback = "PM0038";

    /// <summary>
    ///     An appendix marker had no effect (Warning): <c>{.appendix}</c> sits on a heading below level 1, or the marker (that
    ///     one or the part key <c>appendix: true</c>) is set while heading numbering is off, so no letters are printed. The
    ///     message names the heading or the part; the document is laid out as if the marker was not there.
    /// </summary>
    public const string AppendixMarkerIgnored = "PM0042";

    /// <summary>
    ///     A numbered cross-reference names a label that no figure, table, section, equation, or listing has (Warning;
    ///     an error in a strict project): <c>@fig:boot</c> with no <c>{#fig:boot}</c>. The reference is written as
    ///     the prefix with <c>??</c> in place of the number.
    /// </summary>
    public const string UnknownReference = "PM0039";

    /// <summary>
    ///     Two targets have the same cross-reference label (Warning; an error in a strict project): the references go to
    ///     the first one.
    /// </summary>
    public const string DuplicateLabel = "PM0040";

    /// <summary>
    ///     A cross-reference names a target that has no number (Warning; an error in a strict project): a heading in a part
    ///     or document with numbering off, or a figure, table, or listing whose caption is not numbered or that has no
    ///     caption. The reference is written as the title of the target (or <c>??</c> when it has none).
    /// </summary>
    public const string LabelWithoutNumber = "PM0041";

    /// <summary>
    ///     A link <c>#anchor</c> names no heading of its own file, and the headings of two or more other files of the document
    ///     have the anchor (Warning; an error in a strict project), so the link is not resolved to any of them (it is also
    ///     reported as <see cref="LinkTargetNotFound"/>, and its text is kept without a link). The message names the files;
    ///     write the link as <c>file.md#anchor</c> to choose one. A link that exactly one other file can answer resolves to
    ///     that heading without a message, unless the project key <c>document-wide-links</c> is <c>false</c>.
    /// </summary>
    public const string AmbiguousLinkTarget = "PM0043";

    /// <summary>
    ///     A picture option did not take effect (Warning; an error in a strict project): an attribute written after an image
    ///     or on a diagram fence (<c>{foo=1}</c>) that PrintMark and CanvasNet do not know, or a parameter of the picture
    ///     (an attribute or a part of the fragment of the address) that the kind of the picture does not use
    ///     (<c>theme=dark</c> on a PDF page, <c>param-cutoff=4</c> on a chart that has no parameter <c>cutoff</c>) or that was
    ///     given twice with different values. The message names the parameter and the picture; the picture is still drawn
    ///     without it. A value that cannot be used (a theme that does not exist, <c>size</c> together with <c>scale</c>) is a
    ///     picture that cannot be drawn and is reported as <see cref="ImageNotDecodable"/> instead.
    /// </summary>
    public const string PictureOptionIgnored = "PM0044";

    /// <summary>
    ///     TeX math could not be drawn as written (Warning; an error in a strict project): the TeX text of <c>$...$</c> or
    ///     <c>$$...$$</c> is malformed (a syntax error), uses a command or environment that CanvasNet does not support
    ///     (named in the message), is too large or too deeply nested to lay out, needs a character that no bundled font
    ///     has, or cannot be written as vector graphics, in any place that lays text out (a paragraph, a heading, a table
    ///     cell, a caption, a term, link text, and the like). The equation is then shown as its literal TeX source (with the
    ///     dollar signs), so nothing is lost, and the message says why. Math in a place that holds only plain text (the
    ///     bookmarks, the title of the file) is its TeX source and reports nothing. A document with
    ///     <c>canvasnet-math: false</c> reports nothing, because there the dollar signs are plain text.
    /// </summary>
    public const string MathProblem = "PM0045";

    /// <summary>
    ///     An installed font of the machine drew characters that no bundled and no theme font has (Info; never an error,
    ///     also in a strict project), once for each installed font that was used. It is reported only when
    ///     <see cref="CompileOptions.UseSystemFonts"/> is on. The message names the family, the file name of the font
    ///     (without its folder), and the characters it drew, and says that the document now depends on the fonts
    ///     installed on this machine: another machine, or the same machine without the font, gives another result.
    /// </summary>
    public const string SystemFontUsed = "PM0046";

    /// <summary>
    ///     A face that the text asked for does not exist, so a different face of the family is drawn (Warning; an error in a
    ///     strict project): a weight or a slant that the family has no face of (<c>weight: light</c> in Noto Sans, bold or
    ///     italic text in a custom family that declares only a regular face, a numeric SVG <c>font-weight</c> that no face
    ///     has). The face of the family that is nearest to the request is drawn instead, so the text is complete but not as
    ///     designed. It is reported once for each family, requested weight, and requested slant, however many runs of text ask
    ///     for it; the message names the family, the face that was asked for, and the face that is used. A character that a
    ///     face lacks and that another family of the fallback chain draws is not a missing face and is never reported here
    ///     (<see cref="MissingGlyph"/> covers the characters that nothing draws), and neither is a family that could not be
    ///     loaded (<see cref="FontProblem"/>).
    /// </summary>
    public const string FaceNotAvailable = "PM0052";

    /// <summary>
    ///     A fenced code block that includes a file (<c>include="src/Parser.cs"</c>) could not be shown as asked (Warning; an
    ///     error in a strict project): the file is missing or may not be read through the file scope (the block is left
    ///     out), the fence has a body that is ignored, <c>lines</c> or <c>highlight</c> is not a list of ranges such as
    ///     <c>10-40,55</c> or a range lies past the end of the file, or the language is not one that the highlighter knows
    ///     (the lines are shown as plain text). The message names the file and says what was done instead. A file listed in
    ///     the <c>files</c> of a part has the same problems reported as <see cref="ProjectFileProblem"/> at its entry of the
    ///     project file.
    /// </summary>
    public const string IncludeProblem = "PM0053";

    /// <summary>
    ///     A literal output path holds field syntax such as <c>{docnumber}</c> (Warning; not an error in a strict project).
    ///     Reported by the command-line tool, not by the compiler: an output path that a host gives is used exactly as
    ///     written, so the braces become part of the file name. The message suggests naming the file with the
    ///     <c>output</c> of the project (which expands fields) and choosing the folder separately. The file is still
    ///     written; the diagnostic is a hint only. Added in 0.3.0.
    /// </summary>
    public const string OutputLooksLikeTemplate = "PM0054";

    /// <summary>
    ///     A text input is not clean UTF-8 text (Warning; an error in a strict project). It is reported for a Markdown file,
    ///     the front matter and the metadata files, a project or theme file, a code or text file that a project lists, and a
    ///     file that a fenced <c>include=</c> shows: the bytes are not valid UTF-8, or the text has a NUL byte or another C0
    ///     control character that text does not have (anything below U+0020 except tab, line feed, carriage return, and form
    ///     feed), or the file mixes encodings (UTF-8 text followed by UTF-16 text, whose every other byte is NUL). A file that
    ///     starts with a UTF-16 or UTF-32 byte order mark but is not clean text in that encoding is reported the same way.
    ///     The message names the file, the line, and the byte offset of the first offending byte, and says what the bytes look
    ///     like when the pattern is recognizable (for example UTF-16LE). The PDF file is still made: each invalid byte is shown
    ///     as U+FFFD, and a NUL or control character is kept as it was read. An include is reported at the file and line of the
    ///     fence and names the included file. Text that is valid UTF-8 but was decoded with the wrong code page earlier in a
    ///     pipeline (<c>âœ“</c> for a check mark) cannot be told from correct text and is not reported. Added in 0.3.0.
    /// </summary>
    public const string TextNotUtf8 = "PM0055";

    /// <summary>
    ///     A text input that starts with a UTF-16 or UTF-32 byte order mark was converted to UTF-8 text (Info; never an error).
    ///     The text was decoded correctly, so the output is as if the file were UTF-8; the note says which encoding the file
    ///     has and asks for UTF-8, which every other tool reads without a conversion. A file that has the byte order mark but
    ///     is not clean text in that encoding is <see cref="TextNotUtf8"/> instead. Added in 0.3.0.
    /// </summary>
    public const string TextConverted = "PM0056";

    /// <summary>
    ///     The <c>severity</c> key of a project file asked to lower a code below the level that it has (Info; never an
    ///     error, also in a strict project). The project file is content, and it may only raise a code: it never takes one
    ///     below the level the stage gives it, with or without strict mode (<c>strict: true</c> in the file, the
    ///     <c>--strict</c> option, or <see cref="ProjectOverrides.Strict"/>), so a warning stays a warning, a warning that
    ///     strict mode made an error stays an error, and an error that a project reports while it is loaded stays an error.
    ///     The lowering is not applied; the report names the code, the level that was asked for, and the level that stays.
    ///     It is reported once for each code, at the project file. Only the host can lower the code, with a severity
    ///     override of its own (<c>--severity</c> on the command line, <see cref="CompileOptions.SeverityOverrides"/> or
    ///     <see cref="ProjectOverrides.SeverityOverrides"/> in the library); such an override never produces the report.
    ///     It is information and not a warning because the build already fails (or is meant to) on the code that was kept,
    ///     and the report must not add a second failure in strict mode. Added in 0.3.0.
    /// </summary>
    public const string SeverityOverrideRefused = "PM0057";

    /// <summary>
    ///     An entry of <see cref="CompileOptions.Attachments"/> cannot be embedded, so it is left out (Error by default, and
    ///     not changed by strict mode, which has nothing to raise): its name is not a relative path of names (it is rooted
    ///     or has a drive, has an empty, <c>.</c>, or <c>..</c> part, or contains a colon or a control character), its media
    ///     type is not <c>type/subtype</c> without parameters, or its name is already used by an earlier attachment (a
    ///     Markdown source, a file of the project, or an earlier entry of the list; the first name wins). The PDF file and
    ///     the other attachments are still produced, but a PDF/A-3 file that lacks the record that was meant for it must
    ///     not pass unnoticed, so the code is an error; a host that accepts the loss (or wants to tell this case from the
    ///     shared <see cref="SignatoryProblem"/>) sets it in <see cref="CompileOptions.SeverityOverrides"/>. The source of
    ///     the diagnostic is the name as given, and the message says which rule the entry broke and, for a duplicate, what
    ///     holds the name. The duplicate names among the files of a project keep <see cref="SignatoryProblem"/> (a warning).
    ///     Added in 0.3.0.
    /// </summary>
    public const string AttachmentProblem = "PM0058";

    /// <summary>
    ///     A custom property, or a setting of the <c>custom-properties</c> block, is not valid, so the fact is left out (Error
    ///     by default, and not changed by strict mode, which has nothing to raise): its name is not an XML name without a
    ///     colon (an NCName) of at most 127 UTF-8 bytes, its value is not text without a control character or a lone
    ///     surrogate or is longer than 4,096 characters, its template cannot be expanded (a field without a value, a page
    ///     field, or bad syntax), it is a list or a map, the namespace or the prefix is not usable (then no fact is written,
    ///     because none could be found by its address), <c>info</c> is not a YAML boolean, a name of the host that is invalid
    ///     still reserves the name against the front matter, or more than 256 facts were given (the first 256 in ordinal
    ///     order of the name are kept). The PDF file is still produced, but a file that lacks a fact that a verifier looks
    ///     for must not pass unnoticed, so the code is an error; a host that accepts the loss sets it in
    ///     <see cref="CompileOptions.SeverityOverrides"/>. The message names the fact and the rule, and the location is the
    ///     file and line of the key (a fact of <see cref="CompileOptions.CustomProperties"/> has no location, and the message
    ///     names the entry of the dictionary). Added in 0.3.0.
    /// </summary>
    public const string PropertyProblem = "PM0059";

    /// <summary>
    ///     A custom property that was asked for in the information dictionary cannot be written there (Warning; an error in a
    ///     strict project or compilation): its name is one of the nine standard keys of the dictionary (<c>Title</c>,
    ///     <c>Author</c>, <c>Subject</c>, <c>Keywords</c>, <c>Creator</c>, <c>Producer</c>, <c>CreationDate</c>,
    ///     <c>ModDate</c>, <c>Trapped</c>) or is longer than 127 UTF-8 bytes, or the file is PDF/A-4, whose dictionary may
    ///     hold only <c>/ModDate</c> (then every fact is reported, once each). The fact stays in the XMP packet, which is
    ///     always written, so nothing is lost; only the copy is left out. A host that does not need the copy sets a severity
    ///     override or leaves <see cref="CompileOptions.CustomPropertiesInInfo"/> off. Added in 0.3.0.
    /// </summary>
    public const string PropertyNotInInfo = "PM0060";
}
