using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     The kind of a part of a document; the kind decides which keys of the part are valid.
/// </summary>
internal enum PartKind
{
    /// <summary>
    ///     Flowing Markdown content from files.
    /// </summary>
    Content,

    /// <summary>
    ///     A page built from a template only, with no flowing content (a cover; not rendered yet).
    /// </summary>
    Cover,

    /// <summary>
    ///     A page built from a template only, with no flowing content, that closes the document (a back cover).
    /// </summary>
    BackCover,
    /// <summary>
    ///     A table of contents (not rendered yet).
    /// </summary>
    Toc
}

/// <summary>
///     Where a part may start.
/// </summary>
internal enum PartStart
{
    /// <summary>
    ///     Directly after the previous part, on the same page when it fits.
    /// </summary>
    Any,

    /// <summary>
    ///     On a new page.
    /// </summary>
    Next,

    /// <summary>
    ///     On the next right-hand page (a later step).
    /// </summary>
    Recto,

    /// <summary>
    ///     On the next left-hand page (a later step).
    /// </summary>
    Verso
}

/// <summary>
///     The numbering style of a page run.
/// </summary>
internal enum PageNumberStyle
{
    /// <summary>1, 2, 3.</summary>
    Arabic,

    /// <summary>i, ii, iii.</summary>
    LowerRoman,

    /// <summary>I, II, III.</summary>
    UpperRoman,

    /// <summary>a, b, c.</summary>
    LowerAlpha,

    /// <summary>A, B, C.</summary>
    UpperAlpha
}

/// <summary>
///     Whether pages that are inserted to make a part start on a given side take a number of the run.
/// </summary>
internal enum BlankPolicy
{
    /// <summary>Inserted blank pages take a number.</summary>
    Count,

    /// <summary>Inserted blank pages take no number.</summary>
    Skip
}

/// <summary>
///     One part of a document.
/// </summary>
/// <remarks>
///     A frozen contract type: later steps add members and enum cases, never change what is here.
/// </remarks>
/// <param name="Id">The identifier of the part, unique within the document.</param>
/// <param name="Kind">The kind of the part.</param>
/// <param name="Template">The name of the page template for the pages of the part, or null for the theme default.</param>
/// <param name="FirstTemplate">The name of the page template for the first page of the part, or null.</param>
/// <param name="Start">Where the part starts.</param>
/// <param name="Run">The name of the page run the part joins.</param>
/// <param name="Restart">Whether the numbering of the run restarts at this part.</param>
/// <param name="EachFile">Whether each matched file becomes a part of its own (expanded when the project is loaded).</param>
/// <param name="Numbered">Whether the headings of the part take section numbers when heading numbering is on.</param>
/// <param name="Sources">
///     The Markdown files of a content part as scope paths. In a <see cref="ProjectFile"/> these are the entries as
///     written (literal paths or glob patterns) resolved against the folder; <see cref="ProjectLoader"/> replaces them with
///     the files they match, in the order written.
/// </param>
internal sealed record PartSpec(
    string Id,
    PartKind Kind,
    string? Template,
    string? FirstTemplate,
    PartStart Start,
    string Run,
    bool Restart,
    IReadOnlyList<string> Sources,
    bool EachFile = false,
    bool Numbered = true);

/// <summary>
///     A page run: a sequence of pages that are numbered together.
/// </summary>
/// <param name="Style">The numbering style.</param>
/// <param name="Start">The number of the first page of the run.</param>
/// <param name="Blanks">Whether inserted blank pages are numbered.</param>
/// <param name="Prefix">The text printed before the number (also the PDF page label prefix), or null.</param>
internal sealed record RunSpec(PageNumberStyle Style, int Start, BlankPolicy Blanks, string? Prefix = null);

/// <summary>
///     Where the output goes.
/// </summary>
/// <param name="Template">The output name template as written in the project (static fields allowed), or null.</param>
/// <param name="Path">The resolved output path, or null when there is none.</param>
internal sealed record OutputSpec(string? Template, string? Path);

/// <summary>
///     Everything the pipeline needs to know about one document: resolved metadata, parts, page runs, theme, output, and
///     strictness.
/// </summary>
/// <remarks>
///     A frozen contract type: later steps add members, never change what is here. <paramref name="Theme"/> is the
///     built-in theme until the theme layering step replaces it with the layered result.
/// </remarks>
/// <param name="Metadata">The layered metadata.</param>
/// <param name="Parts">The parts in document order (only content parts are laid out today).</param>
/// <param name="Runs">The page runs by name.</param>
/// <param name="Theme">The theme.</param>
/// <param name="Output">The output.</param>
/// <param name="Strict">Whether warnings were treated as errors.</param>
internal sealed record DocumentSpec(
    MetaMap Metadata,
    IReadOnlyList<PartSpec> Parts,
    IReadOnlyDictionary<string, RunSpec> Runs,
    Theme Theme,
    OutputSpec Output,
    bool Strict);
