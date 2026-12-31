using System.Globalization;
using System.Net;
using System.Text;
using DemaConsulting.PrintMark.Navigation;
using Markdig;
using Markdig.Extensions.CustomContainers;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Extensions.Yaml;
using Md = Markdig.Syntax;
using MdDefs = Markdig.Extensions.DefinitionLists;
using MdInlines = Markdig.Syntax.Inlines;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The outcome of parsing: the document model and everything noteworthy that happened while building it.
/// </summary>
/// <param name="Document">The parsed document; always present, empty when there was nothing to parse.</param>
/// <param name="Diagnostics">The diagnostics in the order the parser found them; empty when the input was fully supported.</param>
internal sealed record ParseResult(Document Document, IReadOnlyList<Diagnostic> Diagnostics)
{
    /// <summary>
    ///     Gets the YAML front matter blocks of the sources, in source order (one block at most per source).
    /// </summary>
    /// <remarks>
    ///     The text of a front matter block is not part of the document; it is surfaced here so that the project loader
    ///     can use it as the lowest level of the document metadata.
    /// </remarks>
    public IReadOnlyList<FrontMatter> FrontMatter { get; init; } = [];

    /// <summary>
    ///     Gets a value that tells whether the sources hold TeX math (<c>$...$</c> or <c>$$...$$</c> that was read as math).
    /// </summary>
    /// <remarks>
    ///     The compiler uses it to parse the sources again with math switched off when the metadata says
    ///     <c>canvasnet-math: false</c>, which is only known after the front matter was read; a document without math never
    ///     parses twice.
    /// </remarks>
    public bool HasMath { get; init; }
}

/// <summary>
///     The YAML front matter block of one source.
/// </summary>
/// <param name="Source">The name of the source the block was found in.</param>
/// <param name="Text">The YAML text between the two marker lines.</param>
/// <param name="LineOffset">The number of lines to add to a line of <paramref name="Text"/> to get the line in the source.</param>
internal sealed record FrontMatter(string Source, string Text, int LineOffset);

/// <summary>
///     Turns Markdown source text into the <see cref="Document"/> model, degrading anything PrintMark cannot render
///     to a readable fallback and reporting it as a <see cref="Diagnostic"/>.
/// </summary>
/// <remarks>
///     <para>
///         Parsing is delegated to Markdig (CommonMark plus strikethrough, superscript and subscript, bare-URL links, pipe
///         tables, definition lists, task lists, footnotes (the definitions of Markdig and the inline notes of Pandoc), and
///         YAML front matter, the last so that it can be skipped
///         rather than printed). Markdig's syntax tree is
///         converted at once, so no Markdig type leaves this unit and later stages stay independent of the
///         parser library.
///     </para>
///     <para>
///         The parser never fails on Markdown text: CommonMark has no syntax errors, and constructs outside the
///         supported subset (HTML, images in table cells and headings, links to anything but an absolute address) are
///         replaced by text and reported, so the author sees what was not rendered as written. Every source is parsed
///         on its own and the blocks are concatenated in the order supplied.
///     </para>
///     <para>
///         The class is stateless (the Markdig pipeline is immutable once built) and therefore thread-safe.
///     </para>
/// </remarks>
internal static partial class MarkdownParser
{
    /// <summary>
    ///     Deepest block nesting that is converted; deeper content is dropped with a diagnostic so that hostile
    ///     input cannot exhaust the stack.
    /// </summary>
    internal const int MaxNestingDepth = 64;

    /// <summary>
    ///     The longest line of a table in characters for which the column widths follow the content; a table with a
    ///     longer line takes the widths from the dashes of its separator row (the Pandoc rule) when the dashes carry a
    ///     ratio (see <see cref="MaxNeutralDashes"/>), and follows the content otherwise.
    /// </summary>
    private const int MaxPlainTableLine = 72;

    /// <summary>
    ///     The most dashes of a separator cell that are only the minimum syntax (<c>---</c>, <c>:-:</c>): when every cell of a
    ///     separator row has at most this many dashes, or all cells have the same number, the row asks for no ratio.
    /// </summary>
    private const int MaxNeutralDashes = 3;

    /// <summary>
    ///     The shared Markdig configuration; built once because building is costly and the result is immutable.
    /// </summary>
    private static readonly MarkdownPipeline Pipeline = BuildPipeline(math: true);

    /// <summary>
    ///     The Markdig configuration for a document that switched TeX math off (<c>canvasnet-math: false</c>): the same
    ///     syntax, except that the dollar signs are plain text.
    /// </summary>
    private static readonly MarkdownPipeline PipelineWithoutMath = BuildPipeline(math: false);

    /// <summary>
    ///     Builds the Markdig configuration.
    /// </summary>
    /// <param name="math">Whether the dollar signs of TeX math are read.</param>
    /// <returns>The immutable pipeline.</returns>
    private static MarkdownPipeline BuildPipeline(bool math) => new MarkdownPipelineBuilder()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough | EmphasisExtraOptions.Superscript | EmphasisExtraOptions.Subscript)
        .UseAutoLinks()
        .UsePipeTables(new PipeTableOptions { InferColumnWidthsFromSeparator = true })
        .UseGridTables()
        .UseFootnotes()
        .UseDefinitionLists()
        .Use(new PandocSyntaxExtension(math))
        .UseTaskLists()
        .UseCustomContainers()
        .UseYamlFrontMatter()
        .Build();

    /// <summary>
    ///     Parses several Markdown sources into one document.
    /// </summary>
    /// <remarks>
    ///     Sources are parsed independently so that a front matter block or link reference definition stays with the
    ///     source that contains it, then their blocks are concatenated in the order given. Heading identifiers are
    ///     made unique across all sources.
    /// </remarks>
    /// <param name="sources">The sources to parse, in document order. May be empty. Must not be null or contain null.</param>
    /// <param name="links">
    ///     Which files make up the document and how to link to files outside it, or <see langword="null"/> to compare
    ///     the names of the sources only.
    /// </param>
    /// <param name="math">
    ///     Whether <c>$...$</c> and <c>$$...$$</c> are read as TeX math (the default); <see langword="false"/> leaves the
    ///     dollar signs as plain text, which is what <c>canvasnet-math: false</c> asks for.
    /// </param>
    /// <param name="includes">
    ///     Reads the files that fenced code blocks include (<c>include="..."</c>), or <see langword="null"/> when there is
    ///     nothing to read them through, which reports each include as a file that cannot be read.
    /// </param>
    /// <param name="cancellationToken">Cancels the parse; it is checked before each source is parsed, registered, and converted.</param>
    /// <param name="checkpoint">The test seam of the named checkpoints (see <see cref="CompileControl.Checkpoint"/>), or <see langword="null"/>.</param>
    /// <returns>The document and the diagnostics found; never null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sources"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="sources"/> contains a null element.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static ParseResult Parse(IReadOnlyList<MarkdownSource> sources, LinkTargets? links = null, bool math = true, IncludeReader? includes = null, CancellationToken cancellationToken = default, Action<string>? checkpoint = null)
    {
        ArgumentNullException.ThrowIfNull(sources);

        // One converter spans all sources: it owns the diagnostics list and the document-wide heading identifiers
        var targets = links ?? LinkTargets.ForNames(sources.Where(source => source is not null).ToList(), null, string.Empty, false);
        var converter = new Converter(targets, math, includes ?? new IncludeReader(null));
        var blocks = new List<Block>();
        var names = new List<string>(sources.Count);

        // Parse every source first: a link may point to a heading of a file that comes later, so the anchors of all
        // files must be known before the first link is converted
        var syntax = new List<Md.MarkdownDocument?>(sources.Count);
        var prepared = new List<PandocPreprocessed>(sources.Count);
        foreach (var source in sources)
        {
            // A source boundary: no further source is parsed once the compilation is cancelled
            CompileControl.CheckAt(cancellationToken, checkpoint, CompileControl.Checkpoints.ParseSource);
            if (source is null)
            {
                throw new ArgumentException("Sources must not contain null.", nameof(sources));
            }

            names.Add(source.Name);

            // A typed file (code, text, or a picture) is not Markdown: nothing of it is parsed, so it has no front matter and no headings
            if (source.Content is not null)
            {
                prepared.Add(PandocPreprocessor.Run(string.Empty));
                syntax.Add(null);
                continue;
            }

            // The Pandoc list markers become ordinary ones of the same width before Markdig reads the text
            prepared.Add(PandocPreprocessor.Run(source.Text));
            syntax.Add(Converter.TryParse(prepared[^1].Text, math));
        }

        for (var index = 0; index < sources.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            converter.RegisterHeadings(sources[index].Name, index, syntax[index]);
        }

        // Convert the syntax trees to the format-independent model
        for (var index = 0; index < sources.Count; index++)
        {
            // The conversion reads the files that code blocks include, so it stops before the next source
            cancellationToken.ThrowIfCancellationRequested();
            converter.ConvertSource(sources[index], syntax[index], blocks, prepared[index]);
        }

        return new ParseResult(new Document(names, blocks), converter.Diagnostics) { FrontMatter = converter.FrontMatter, HasMath = converter.HasMath };
    }

    /// <summary>
    ///     Converts one Markdig syntax tree at a time into model blocks, collecting diagnostics along the way.
    /// </summary>
    /// <remarks>
    ///     Instances hold the per-parse state (diagnostics, used heading identifiers, and the source and line being
    ///     converted) and are therefore not thread-safe; <see cref="Parse"/> creates one per call.
    /// </remarks>
    private sealed partial class Converter
    {
        /// <summary>
        ///     Which files make up the document, for links between them.
        /// </summary>
        private readonly LinkTargets _links;

        /// <summary>
        ///     The anchors of the headings of every source, by source name.
        /// </summary>
        private readonly Dictionary<string, AnchorTable> _anchors = new(StringComparer.Ordinal);

        /// <summary>
        ///     The names of the sources in document order, the order in which their anchors were registered, so that "the
        ///     first file that has an anchor" does not depend on the order of a dictionary.
        /// </summary>
        private readonly List<string> _anchorOrder = [];

        /// <summary>
        ///     The anchor of every heading block, found before the conversion because links may point forward.
        /// </summary>
        private readonly Dictionary<Md.HeadingBlock, (string Anchor, string Destination, bool HasAttributes, HeadingAttributes? Attributes)> _headingAnchors = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     Whether the dollar signs of TeX math are read, also in the text that is parsed again (a footnote, a table cell).
        /// </summary>
        private readonly bool _math;

        /// <summary>
        ///     Whether any TeX math was read.
        /// </summary>
        private bool _hasMath;

        /// <summary>
        ///     Reads the files that fenced code blocks include.
        /// </summary>
        private readonly IncludeReader _includes;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Converter"/> class.
        /// </summary>
        /// <param name="links">Which files make up the document.</param>
        /// <param name="math">Whether the dollar signs of TeX math are read.</param>
        /// <param name="includes">Reads the files that fenced code blocks include.</param>
        public Converter(LinkTargets links, bool math, IncludeReader includes)
        {
            _links = links;
            _math = math;
            _includes = includes;
        }

        /// <summary>
        ///     Gets a value that tells whether TeX math was read.
        /// </summary>
        public bool HasMath => _hasMath;

        /// <summary>
        ///     The identifiers already given to headings, so that later headings can be made unique.
        /// </summary>
        private readonly HashSet<string> _usedIds = new(StringComparer.Ordinal);

        /// <summary>
        ///     The diagnostics collected so far, in discovery order.
        /// </summary>
        private readonly List<Diagnostic> _diagnostics = [];

        /// <summary>
        ///     The name of the source being converted.
        /// </summary>
        private string _source = string.Empty;

        /// <summary>
        ///     The one-based line of the block being converted, used to locate diagnostics found inside inline content.
        /// </summary>
        private int _line = 1;

        /// <summary>
        ///     Whether the inline content being converted is the text of a paragraph, where a local image is drawn on the
        ///     line (<see cref="InlineImage"/>) instead of being written as its alternative text.
        /// </summary>
        private bool _inlineImages;

        /// <summary>
        ///     The text of the source being converted, to measure the lines of a table.
        /// </summary>
        private string _text = string.Empty;

        /// <summary>
        ///     The task boxes that start a list item, which are the state of the item and not text.
        /// </summary>
        private readonly HashSet<TaskList> _taskBoxes = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The caption that was read ahead for the table that follows, or <see langword="null"/>.
        /// </summary>
        private List<IInline>? _pendingCaption;

        /// <summary>
        ///     The label (<c>tbl:id</c>) of the caption that was read ahead, or <see langword="null"/>.
        /// </summary>
        private string? _pendingCaptionLabel;

        /// <summary>
        ///     The number of footnotes whose content is being converted; a footnote inside a footnote is not supported.
        /// </summary>
        private int _noteDepth;

        /// <summary>
        ///     Gets the diagnostics collected so far.
        /// </summary>
        public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

        /// <summary>
        ///     The front matter blocks found so far, in source order.
        /// </summary>
        private readonly List<FrontMatter> _frontMatter = [];

        /// <summary>
        ///     Gets the front matter blocks found so far.
        /// </summary>
        public IReadOnlyList<FrontMatter> FrontMatter => _frontMatter;

        /// <summary>
        ///     Parses one text with Markdig.
        /// </summary>
        /// <remarks>
        ///     Markdig refuses text whose elements nest beyond its own depth limit by throwing an
        ///     <see cref="ArgumentException"/>. That is the only failure Markdown text can cause, and it must not stop
        ///     the document, so the failure is returned as <see langword="null"/>.
        /// </remarks>
        /// <param name="text">The Markdown text.</param>
        /// <param name="math">Whether the dollar signs of TeX math are read.</param>
        /// <returns>The syntax tree, or <see langword="null"/> when the text is nested too deeply.</returns>
        public static Md.MarkdownDocument? TryParse(string text, bool math = true)
        {
            try
            {
                return Markdown.Parse(text, math ? Pipeline : PipelineWithoutMath);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        ///     Works out the anchors of the headings of a source, in document order.
        /// </summary>
        /// <param name="source">The name of the source.</param>
        /// <param name="index">The zero-based position of the source in the document, which names its destinations.</param>
        /// <param name="syntax">The syntax tree of the source, or null when it could not be parsed.</param>
        public void RegisterHeadings(string source, int index, Md.MarkdownDocument? syntax)
        {
            var table = new AnchorTable("s" + (index + 1).ToString(CultureInfo.InvariantCulture));
            if (_anchors.TryAdd(source, table))
            {
                _anchorOrder.Add(source);
            }
            else
            {
                _anchors[source] = table;
            }
            if (syntax is null)
            {
                return;
            }

            foreach (var heading in Md.MarkdownObjectExtensions.Descendants<Md.HeadingBlock>(syntax))
            {
                var builder = new StringBuilder();
                AppendPlainText(heading.Inline, builder);
                var original = builder.ToString().Trim();
                var (anchor, destination, text) = table.Add(original, out var attributes);
                _headingAnchors[heading] = (anchor, destination, !string.Equals(text, original, StringComparison.Ordinal), attributes);
            }
        }

        /// <summary>
        ///     Appends the text that a reader sees in inline content, without converting it (so nothing is reported).
        /// </summary>
        /// <param name="container">The inline container, or null.</param>
        /// <param name="builder">Receives the text.</param>
        private static void AppendPlainText(MdInlines.ContainerInline? container, StringBuilder builder)
        {
            if (container is null)
            {
                return;
            }

            // The text of a span is the text between its brackets: the brackets and the marker are markup, so that the anchor
            // of a heading is made of the words that a reader sees
            if (MayHoldSpan(container))
            {
                var atoms = new List<SpanAtom>();
                var afterImage = false;
                CollectAtoms(container, atoms, ref afterImage);
                var matches = FindSpans(atoms);
                if (matches.Count > 0)
                {
                    AppendSpanPlainText(atoms, 0, atoms.Count, matches, builder);
                    return;
                }
            }

            foreach (var inline in container)
            {
                AppendInlinePlainText(inline, builder);
            }
        }

        /// <summary>
        ///     Appends the text of a range of atoms that hold spans, leaving out the brackets and markers of the spans.
        /// </summary>
        /// <param name="atoms">The characters and inlines.</param>
        /// <param name="from">The first index of the range.</param>
        /// <param name="to">The index after the range.</param>
        /// <param name="matches">The spans by the index of their opening bracket.</param>
        /// <param name="builder">Receives the text.</param>
        private static void AppendSpanPlainText(List<SpanAtom> atoms, int from, int to, Dictionary<int, SpanMatch> matches, StringBuilder builder)
        {
            var i = from;
            while (i < to)
            {
                if (atoms[i].Node is { } node)
                {
                    AppendInlinePlainText(node, builder);
                }
                else if (matches.TryGetValue(i, out var match))
                {
                    AppendSpanPlainText(atoms, i + 1, match.Close, matches, builder);
                    i = match.End;
                }
                else
                {
                    builder.Append(atoms[i].Char);
                }

                i++;
            }
        }

        /// <summary>
        ///     Appends the text that a reader sees in one inline, without converting it.
        /// </summary>
        /// <param name="inline">The inline.</param>
        /// <param name="builder">Receives the text.</param>
        private static void AppendInlinePlainText(MdInlines.Inline inline, StringBuilder builder)
        {
            switch (inline)
            {
                case MdInlines.LiteralInline literal:
                    builder.Append(literal.Content.ToString());
                    break;
                case MdInlines.HtmlEntityInline entity:
                    builder.Append(entity.Transcoded.ToString());
                    break;
                case MdInlines.LineBreakInline:
                    builder.Append(' ');
                    break;
                case MdInlines.CodeInline code:
                    builder.Append(code.Content);
                    break;
                case MdInlines.AutolinkInline auto:
                    builder.Append(auto.Url);
                    break;
                case TexMathNode math:
                    // An anchor is plain text: the math as typed, so the anchor matches the text that Pandoc would make
                    builder.Append(math.Source);
                    break;
                case MdInlines.HtmlInline:
                    break;
                case MdInlines.LinkDelimiterInline delimiter:
                    // A bracket that starts no link is text, followed by what comes after it
                    builder.Append(delimiter.ToLiteral());
                    AppendPlainText(delimiter, builder);
                    break;
                case MdInlines.ContainerInline nested:
                    AppendPlainText(nested, builder);
                    break;
            }
        }

        /// <summary>
        ///     Appends the converted top-level blocks of a parsed source to <paramref name="output"/>.
        /// </summary>
        /// <remarks>
        ///     A source that Markdig refused (<paramref name="syntax"/> is <see langword="null"/>) is kept verbatim as a
        ///     code block and the problem is reported.
        /// </remarks>
        /// <param name="source">The source.</param>
        /// <param name="syntax">The syntax tree of the source, or null when it could not be parsed.</param>
        /// <param name="output">Receives the converted blocks.</param>
        /// <param name="pandoc">What the Pandoc preprocessor made of the source: the text that was parsed and the list styles.</param>
        public void ConvertSource(MarkdownSource source, Md.MarkdownDocument? syntax, List<Block> output, PandocPreprocessed pandoc)
        {
            _source = source.Name;
            _text = pandoc.Text;
            _listStyles = pandoc.Lists;
            _tables = pandoc.Tables;
            _pendingCaption = null;
            _pendingCaptionLabel = null;
            _line = 1;
            ReportUnrecognizedTables(pandoc.Problems);

            if (source.Content is { } content)
            {
                // A code, text, or picture file of a project: one block, made without reading the text as Markdown
                output.Add(content.ToBlock(_source));
                return;
            }

            if (syntax is null)
            {
                Report(DiagnosticCodes.UnsupportedConstruct, "The source is nested too deeply to parse as Markdown; its text was kept as a code block.", 1);
                output.Add(new CodeBlock(source.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n'), null, _source, 1));
                return;
            }

            ConvertChildren(syntax, output, 0);
            ReportUnusedFootnotes(syntax);
        }

        /// <summary>
        ///     Reports the footnote definitions that no reference uses; Markdig leaves them out of the syntax tree, so they are
        ///     found among its definitions.
        /// </summary>
        /// <param name="syntax">The syntax tree of the source.</param>
        private void ReportUnusedFootnotes(Md.MarkdownDocument syntax)
        {
            IEnumerable<Md.LinkReferenceDefinition> definitions = Md.LinkReferenceDefinitionExtensions.GetLinkReferenceDefinitions(syntax, false)?.Links.Values ?? Enumerable.Empty<Md.LinkReferenceDefinition>();
            var unused = definitions
                .OfType<FootnoteLinkReferenceDefinition>()
                .Select(definition => definition.Footnote)
                .Where(footnote => footnote.Links.Count == 0)
                .OrderBy(footnote => footnote.Line);
            foreach (var footnote in unused)
            {
                _line = footnote.Line + 1;
                Report(DiagnosticCodes.UnsupportedFootnote, $"The footnote definition [{LabelOf(footnote.Label)}] is never referenced and was left out.", _line);
            }
        }

        /// <summary>
        ///     Converts every child of a container block, preserving order.
        /// </summary>
        /// <param name="container">The container whose children are converted.</param>
        /// <param name="output">Receives the converted blocks.</param>
        /// <param name="depth">Nesting depth of <paramref name="container"/>; limits recursion.</param>
        /// <param name="first">The index of the first child to convert; the children before it (the terms of a definition) are skipped.</param>
        private void ConvertChildren(Md.ContainerBlock container, List<Block> output, int depth, int first = 0)
        {
            // Stop descending at the nesting limit rather than risk the stack; report it once per cut-off
            if (depth > MaxNestingDepth)
            {
                Report(DiagnosticCodes.UnsupportedConstruct, "Blocks are nested too deeply; the content was dropped.", container.Line + 1);
                return;
            }

            for (var i = first; i < container.Count; i++)
            {
                var child = container[i];

                // A Pandoc caption paragraph ("Table: text") belongs to the table beside it, so it is not a paragraph
                var attachBack = i > first && IsTable(container[i - 1]) && output.Count > 0 && output[^1] is TableBlock { Caption: null };
                var attachForward = i + 1 < container.Count && IsTable(container[i + 1]);
                if ((attachBack || attachForward) && child is Md.ParagraphBlock candidate && TryReadCaption(candidate, out var caption, out var captionLabel))
                {
                    if (attachBack)
                    {
                        output[^1] = ((TableBlock)output[^1]) with { Caption = caption, Label = captionLabel };
                    }
                    else
                    {
                        _pendingCaption = caption;
                        _pendingCaptionLabel = captionLabel;
                    }

                    continue;
                }

                ConvertBlock(child, output, depth);
            }
        }

        /// <summary>
        ///     Reads a paragraph as a table caption: it starts with <c>Table:</c> or a colon and a space.
        /// </summary>
        /// <param name="paragraph">The paragraph.</param>
        /// <param name="caption">Receives the caption content without the prefix and without a trailing <c>{#id}</c>.</param>
        /// <param name="label">Receives the identifier of the trailing <c>{#id}</c> (<c>tbl:timing</c>), or <see langword="null"/> when there is none.</param>
        /// <returns><see langword="true"/> when the paragraph is a caption.</returns>
        private bool TryReadCaption(Md.ParagraphBlock paragraph, out List<IInline> caption, out string? label)
        {
            caption = [];
            label = null;
            if (paragraph.Inline?.FirstChild is not MdInlines.LiteralInline first)
            {
                return false;
            }

            var start = first.Content.ToString();
            int prefix;
            if (start.StartsWith("Table:", StringComparison.OrdinalIgnoreCase))
            {
                prefix = "Table:".Length;
            }
            else if (start.StartsWith(": ", StringComparison.Ordinal))
            {
                prefix = 1;
            }
            else
            {
                return false;
            }

            var saved = _line;
            caption = ConvertInlines(paragraph.Inline);
            _line = saved;

            // Strip the prefix from the first text and a cross-reference label such as {#tbl:id} from the last
            if (caption.Count > 0 && caption[0] is TextRun head)
            {
                var rest = head.Text[prefix..].TrimStart();
                if (rest.Length == 0)
                {
                    caption.RemoveAt(0);
                }
                else
                {
                    caption[0] = new TextRun(rest);
                }
            }

            if (caption.Count > 0 && caption[^1] is TextRun tail)
            {
                var trimmed = tail.Text.TrimEnd();
                if (trimmed.EndsWith('}'))
                {
                    var open = trimmed.LastIndexOf("{#", StringComparison.Ordinal);
                    if (open >= 0)
                    {
                        label = AnchorSlug.SplitAttributes(trimmed[open..]).Attributes?.Id;
                        trimmed = trimmed[..open].TrimEnd();
                    }
                }

                if (trimmed.Length == 0)
                {
                    caption.RemoveAt(caption.Count - 1);
                }
                else
                {
                    caption[^1] = new TextRun(trimmed);
                }
            }

            return caption.Count > 0;
        }

        /// <summary>
        ///     Converts one Markdig block, appending zero or more model blocks.
        /// </summary>
        /// <param name="block">The block to convert.</param>
        /// <param name="output">Receives the converted blocks.</param>
        /// <param name="depth">Nesting depth of <paramref name="block"/>.</param>
        private void ConvertBlock(Md.Block block, List<Block> output, int depth)
        {
            var line = block.Line + 1;
            _line = line;

            switch (block)
            {
                case YamlFrontMatterBlock frontMatter:
                    // Front matter is metadata, not text: keep it for the loader instead of printing it. Its content
                    // starts on the line after the opening marker, so line 1 of the text is line Line + 2 of the source
                    _frontMatter.Add(new FrontMatter(_source, frontMatter.Lines.ToString(), block.Line + 1));
                    break;

                case Md.LinkReferenceDefinitionGroup:
                case Md.LinkReferenceDefinition:
                    // Reference definitions only feed link resolution: they are not text
                    break;

                case Md.HeadingBlock heading:
                    var content = ConvertInlines(heading.Inline);
                    _headingAnchors.TryGetValue(heading, out var known);
                    if (known.HasAttributes && content.Count > 0 && content[^1] is TextRun last)
                    {
                        // The trailing {#id .class} names and classifies the heading; it is not part of the text
                        var kept = StripHeadingAttributes(last.Text);
                        if (kept.Length == 0)
                        {
                            content.RemoveAt(content.Count - 1);
                        }
                        else
                        {
                            content[^1] = new TextRun(kept);
                        }
                    }

                    output.Add(ApplyHeadingAttributes(new Heading(heading.Level, content, MakeId(content), _source, line) { Anchor = known.Anchor, Destination = known.Destination }, known.Attributes));
                    break;

                case Md.ParagraphBlock paragraph:
                    if (!TryConvertPandocParagraph(paragraph, output, line) && !TryConvertFigure(paragraph, output, line))
                    {
                        // Only the text of a paragraph can hold a picture that is drawn on the line
                        _inlineImages = true;
                        var paragraphContent = ConvertInlines(paragraph.Inline);
                        _inlineImages = false;
                        AddParagraph(paragraphContent, output, line);
                    }

                    break;

                case Md.ListBlock list:
                    output.Add(ConvertList(list, depth));
                    break;

                case MdDefs.DefinitionList definitions:
                    output.Add(ConvertDefinitionList(definitions, depth));
                    break;

                case Md.QuoteBlock quote:
                    output.Add(new BlockQuote(ConvertContainer(quote, depth), _source, line));
                    break;

                case Md.CodeBlock code when TryConvertInclude(code, line, output):
                    break;

                case Md.CodeBlock code:
                    output.Add((Block?)TryConvertDiagram(code, line) ?? ConvertCode(code, line));
                    break;

                case Md.ThematicBreakBlock:
                    output.Add(new ThematicBreak(_source, line));
                    break;

                case Md.HtmlBlock html when TryConvertPageBreak(html, output, line):
                    break;

                case Md.HtmlBlock html:
                    ConvertHtmlBlock(html, output, line);
                    break;

                case Table table:
                    ConvertTable(table, output, line);
                    break;

                case FootnoteGroup:
                    // The notes travel with their references (see ConvertFootnoteReference), so the group that Markdig
                    // collects at the end of the document adds nothing
                    break;

                case CustomContainer custom:
                    output.Add(ConvertAdmonition(custom, depth, line));
                    break;

                case Md.ContainerBlock container:
                    // A container the parser does not know: keep its children's text so nothing silently vanishes
                    Report(DiagnosticCodes.UnsupportedConstruct, $"The construct '{block.GetType().Name}' is not supported; the text inside it was kept, the construct itself was not.", line);
                    ConvertChildren(container, output, depth + 1);
                    break;

                case Md.LeafBlock leaf:
                    Report(DiagnosticCodes.UnsupportedConstruct, $"The construct '{block.GetType().Name}' is not supported; the text inside it was kept, the construct itself was not.", line);
                    var text = ConvertInlines(leaf.Inline);
                    if (text.Count > 0)
                    {
                        output.Add(new Paragraph(text, _source, line));
                    }

                    break;
            }
        }

        /// <summary>
        ///     Adds the paragraph of converted inlines, split around each display equation that stands in its text: the text
        ///     before it, the equation (a <see cref="MathBlock"/>), and the text after it.
        /// </summary>
        /// <remarks>
        ///     A display equation is a block that has a row of its own, so a paragraph that holds one ends before it and
        ///     goes on after it (Pandoc sets the equation on its own line in the middle of the paragraph too). Line breaks
        ///     and blanks next to the equation belong to neither part; a part with nothing else in it is left out, so an
        ///     equation alone in its paragraph is only the block. Display math inside emphasis or a link stays in its
        ///     inline and is not split out.
        /// </remarks>
        /// <param name="content">The converted inlines of the paragraph.</param>
        /// <param name="output">Receives the blocks.</param>
        /// <param name="line">The line where the paragraph starts.</param>
        private void AddParagraph(List<IInline> content, List<Block> output, int line)
        {
            if (!content.Any(inline => inline is InlineMath { Display: true }))
            {
                output.Add(new Paragraph(content, _source, line));
                return;
            }

            var part = new List<IInline>();
            var partLine = line;
            static bool IsBlank(IInline inline) => inline is SoftBreak or HardBreak || (inline is TextRun run && run.Text.Trim().Length == 0);
            void EndPart()
            {
                // Breaks and blanks around an equation are only the wrapping of the source
                while (part.Count > 0 && IsBlank(part[0]))
                {
                    part.RemoveAt(0);
                }

                while (part.Count > 0 && IsBlank(part[^1]))
                {
                    part.RemoveAt(part.Count - 1);
                }

                if (part.Count > 0)
                {
                    output.Add(new Paragraph(part.ToList(), _source, partLine));
                }

                part.Clear();
            }

            foreach (var inline in content)
            {
                if (inline is InlineMath { Display: true } math)
                {
                    EndPart();
                    var mathLine = math.Line > 0 ? math.Line : line;
                    // The label is shown by the number of the equation, so the source that stands in for the equation has none
                    output.Add(new MathBlock(math.Tex, math.Label is null ? math.Source : "$$" + math.Tex + "$$", _source, mathLine) { Label = math.Label });
                    partLine = mathLine;
                    continue;
                }

                part.Add(inline);
            }

            EndPart();
        }

        /// <summary>
        ///     Converts the children of a container block into a new list of model blocks.
        /// </summary>
        /// <param name="container">The container whose children are converted.</param>
        /// <param name="depth">Nesting depth of <paramref name="container"/>.</param>
        /// <returns>The converted child blocks.</returns>
        private List<Block> ConvertContainer(Md.ContainerBlock container, int depth)
        {
            var blocks = new List<Block>();
            ConvertChildren(container, blocks, depth + 1);
            return blocks;
        }

        /// <summary>
        ///     Converts a Markdig list into a model list with its items.
        /// </summary>
        /// <param name="list">The Markdig list.</param>
        /// <param name="depth">Nesting depth of the list.</param>
        /// <returns>The model list.</returns>
        private ListBlock ConvertList(Md.ListBlock list, int depth)
        {
            var items = new List<ListItem>();
            foreach (var child in list.OfType<Md.ListItemBlock>())
            {
                // A task item starts with the box of the task list extension; the box is a state of the item, not text
                var task = ReadTaskState(child);
                var blocks = ConvertContainer(child, depth);
                if (task != TaskState.None && blocks.Count > 0 && blocks[0] is Paragraph first)
                {
                    blocks[0] = first with { Content = TrimStart(first.Content) };
                }

                items.Add(new ListItem(blocks, _source, child.Line + 1) { Task = task });
            }

            // A numbered list may start anywhere; an unparsable start falls back to 1
            var start = list.IsOrdered && int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 1;
            return ApplyListStyle(new ListBlock(list.IsOrdered, start, !list.IsLoose, items, _source, list.Line + 1), list.Line + 1);
        }

        /// <summary>
        ///     Reads whether a list item is a task: its first paragraph starts with the box of the task list extension.
        /// </summary>
        /// <param name="item">The Markdig list item.</param>
        /// <returns>The state of the task, or <see cref="TaskState.None"/> for an ordinary item.</returns>
        private TaskState ReadTaskState(Md.ListItemBlock item)
        {
            if (item.FirstOrDefault() is not Md.ParagraphBlock { Inline.FirstChild: TaskList box })
            {
                return TaskState.None;
            }

            _taskBoxes.Add(box);
            return box.Checked ? TaskState.Checked : TaskState.Unchecked;
        }

        /// <summary>
        ///     Removes the white space at the start of inline content (the space between the box of a task and its text).
        /// </summary>
        /// <param name="content">The inline content.</param>
        /// <returns>The content without leading white space in its first text.</returns>
        private static List<IInline> TrimStart(IReadOnlyList<IInline> content)
        {
            var result = content.ToList();
            if (result.Count > 0 && result[0] is TextRun head)
            {
                var rest = head.Text.TrimStart();
                if (rest.Length == 0)
                {
                    result.RemoveAt(0);
                }
                else
                {
                    result[0] = new TextRun(rest);
                }
            }

            return result;
        }

        /// <summary>
        ///     Converts a Markdig definition list into a model list: each run of terms with the definitions that follow it.
        /// </summary>
        /// <remarks>
        ///     Markdig makes one item for each colon line; a colon line without terms of its own (a second definition of
        ///     the same term) belongs to the entry before it, so that the model holds one entry for each term.
        /// </remarks>
        /// <param name="list">The Markdig definition list.</param>
        /// <param name="depth">Nesting depth of the list.</param>
        /// <returns>The model list.</returns>
        private DefinitionList ConvertDefinitionList(MdDefs.DefinitionList list, int depth)
        {
            var entries = new List<(List<DefinitionTerm> Terms, List<DefinitionBody> Definitions)>();
            foreach (var item in list.OfType<MdDefs.DefinitionItem>())
            {
                // The terms are the leading children of the item; everything after them is the definition
                var terms = new List<DefinitionTerm>();
                var first = 0;
                while (first < item.Count && item[first] is MdDefs.DefinitionTerm term)
                {
                    _line = term.Line + 1;
                    terms.Add(new DefinitionTerm(ConvertInlines(term.Inline)));
                    first++;
                }

                var blocks = new List<Block>();
                ConvertChildren(item, blocks, depth + 1, first);
                if (terms.Count > 0 || entries.Count == 0)
                {
                    entries.Add((terms, [new DefinitionBody(blocks)]));
                }
                else
                {
                    entries[^1].Definitions.Add(new DefinitionBody(blocks));
                }
            }

            return new DefinitionList(
                entries.Select(entry => new DefinitionItem(entry.Terms, entry.Definitions)).ToList(),
                _source,
                list.Line + 1);
        }

        /// <summary>
        ///     Reads a paragraph that holds nothing but one image (and perhaps Pandoc attributes after it) as a figure.
        /// </summary>
        /// <remarks>
        ///     The alternative text of the image is the caption (the Pandoc rule); an image without alternative text uses
        ///         its title, and an image with neither is decorative. An image in running text is an inline image (see
        ///     <see cref="ConvertImage"/>). A remote image (an address with a scheme) is never fetched: its alternative
        ///     text is written instead and the image is reported.
        /// </remarks>
        /// <param name="paragraph">The paragraph.</param>
        /// <param name="output">Receives the figure, or the replacement paragraph for a remote image.</param>
        /// <param name="line">One-based line where the paragraph starts.</param>
        /// <returns><see langword="true"/> when the paragraph was a standalone image and was converted.</returns>
        private bool TryConvertFigure(Md.ParagraphBlock paragraph, List<Block> output, int line)
        {
            if (paragraph.Inline?.FirstChild is not MdInlines.LinkInline { IsImage: true } image)
            {
                return false;
            }

            // Only attributes such as {width=50%} may follow the image, possibly on the same line after a space
            var trailing = new StringBuilder();
            for (var next = image.NextSibling; next is not null; next = next.NextSibling)
            {
                switch (next)
                {
                    case MdInlines.LiteralInline literal:
                        trailing.Append(literal.Content.ToString());
                        break;
                    case MdInlines.LineBreakInline:
                        break;
                    default:
                        return false;
                }
            }

            var attributeText = trailing.ToString().Trim();
            if (attributeText.Length > 0 && !(attributeText.StartsWith('{') && attributeText.EndsWith('}')))
            {
                return false;
            }

            var attributes = ParseAttributes(attributeText);
            var (url, fragment) = SplitAddress(image.Url ?? string.Empty);
            var title = string.IsNullOrWhiteSpace(image.Title) ? null : image.Title.Trim();
            var caption = ConvertInlines(image);
            _line = line;
            var alt = InlineText.ToTitleText(caption).Trim();
            if (caption.Count == 0 || alt.Length == 0)
            {
                caption = title is null ? [] : [new TextRun(title)];
                alt = title ?? string.Empty;
            }

            if (attributes.TryGetValue("alt", out var altOverride) && altOverride.Length > 0)
            {
                alt = altOverride;
            }

            // Remote images are never fetched
            if (url.Length == 0 || HasScheme(url))
            {
                Report(DiagnosticCodes.UnsupportedImage, $"The image '{image.Url}' is not a local file and is never fetched; its alternative text was written instead.", line, _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning);
                output.Add(new Paragraph([new TextRun(alt.Length > 0 ? alt : "[image]")], _source, line));
                return true;
            }

            // Whatever is neither PrintMark's nor CanvasNet's is reported, so that an option that does nothing is never silent
            var extension = ExtensionOf(url);
            ReportUnknownPictureAttributes(attributeText, $"the image '{image.Url}'", line, fence: false, extension);
            var picture = new PictureRef(url, null, extension, title, ReadSize(attributes, "width"), ReadSize(attributes, "height"), fragment, ReadPictureOptions(attributeText, extension));
            output.Add(new FigureBlock(picture, alt, caption, null, _source, line) { Label = attributes.GetValueOrDefault("#") });
            return true;
        }

        /// <summary>
        ///     Reads a fenced code block of a diagram language (Mermaid, PlantUML, Vega-Lite, MathML, or OpenSCAD with the
        ///     class <c>draw</c>) as a figure.
        /// </summary>
        /// <remarks>
        ///     The first word of the info string names the language; the rest is read as attributes, with or without
        ///     braces (<c>mermaid {caption="Flow" width=60%}</c>). The Pandoc form names the language as a class in the
        ///     braces (<c>{.mermaid caption="Flow" imageClass=mermaid}</c>) and is the same diagram. The code block is kept
        ///     as the fallback that is shown when the diagram cannot be drawn.
        /// </remarks>
        /// <param name="code">The Markdig code block.</param>
        /// <param name="line">One-based line where the block starts.</param>
        /// <returns>The figure, or <see langword="null"/> when the block is not a diagram.</returns>
        private FigureBlock? TryConvertDiagram(Md.CodeBlock code, int line)
        {
            if (code is not Md.FencedCodeBlock { Info: { } info } fenced || string.IsNullOrWhiteSpace(info))
            {
                return null;
            }

            // Markdig keeps the first word as the info and everything after it as the arguments
            info = info.Trim();
            var arguments = fenced.Arguments ?? string.Empty;
            Dictionary<string, string> attributes;
            (string Extension, string Name) kind;
            string attributeText;
            if (info.StartsWith('{'))
            {
                // The Pandoc form: the language is the first class that names a diagram
                attributeText = info + " " + arguments;
                attributes = ParseAttributes(attributeText);
                kind = attributes.Keys
                    .Where(key => key.Length > 1 && key[0] == '.')
                    .Select(key => DiagramKind(key[1..]))
                    .FirstOrDefault(found => found.Extension.Length > 0);
            }
            else
            {
                var words = info.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
                kind = DiagramKind(words[0]);
                attributeText = string.Join(" ", words.Length > 1 ? words[1] : string.Empty, arguments);
                attributes = ParseAttributes(attributeText);
            }

            if (string.IsNullOrEmpty(kind.Extension))
            {
                return null;
            }

            // A model is common in documentation as highlighted code, so it is drawn only when the block asks for the picture
            // with the class draw ({.openscad .draw}) or the word draw (openscad draw); otherwise the block stays code
            if (kind.Extension == ".scad" && !attributes.ContainsKey(".draw") && !attributes.ContainsKey("draw"))
            {
                return null;
            }

            var (extension, name) = kind;

            // The attributes that only a Pandoc filter reads (imageClass and format) are not used; the parameters of the picture
            // (page, view, theme, scale, size, background, param-NAME, ...) are passed to CanvasNet, which reports the ones
            // that its format does not use; anything else is not an option of a picture at all
            ReportUnknownPictureAttributes(
                attributeText,
                extension switch { ".scad" => "an OpenSCAD model", ".mml" => "a MathML equation", _ => $"a {name} diagram" },
                line,
                fence: true,
                extension);
            var fallback = ConvertCode(code, line, withOptions: false);
            var caption = attributes.TryGetValue("caption", out var captionText) && captionText.Length > 0
                ? new List<IInline> { new TextRun(captionText) }
                : [];
            var alt = $"{name} {extension switch { ".scad" => "model", ".mml" => "equation", _ => "diagram" }}";
            if (captionText is { Length: > 0 })
            {
                alt = captionText;
            }

            if (attributes.TryGetValue("alt", out var altText) && altText.Length > 0)
            {
                alt = altText;
            }
            var picture = new PictureRef(null, fallback.Text, extension, null, ReadSize(attributes, "width"), ReadSize(attributes, "height"), null, ReadPictureOptions(attributeText, extension));
            return new FigureBlock(picture, alt, caption, fallback, _source, line) { Label = attributes.GetValueOrDefault("#") };
        }

        /// <summary>
        ///     Names the diagram language that a fence word or a class stands for.
        /// </summary>
        /// <param name="word">The language word or class, without a leading dot, in any case.</param>
        /// <returns>The file extension that selects the renderer and the display name; empty strings when the word is not a diagram language.</returns>
        private static (string Extension, string Name) DiagramKind(string word) => word.ToLowerInvariant() switch
        {
            "mermaid" => (".mmd", "Mermaid"),
            "plantuml" or "puml" => (".puml", "PlantUML"),
            "vega-lite" or "vegalite" or "vl" => (".vl.json", "Vega-Lite"),
            "openscad" or "scad" => (".scad", "OpenSCAD"),
            "mathml" or "mml" => (".mml", "MathML"),
            _ => (string.Empty, string.Empty)
        };

        /// <summary>
        ///     Reads <c>key=value</c> pairs (a value may be quoted) from attribute text, with or without surrounding braces;
        ///     words that are not pairs (<c>#id</c>, <c>.class</c>) are ignored.
        /// </summary>
        /// <param name="text">The attribute text.</param>
        /// <returns>The pairs by lower-case key; a later pair replaces an earlier one.</returns>
        private static Dictionary<string, string> ParseAttributes(string text)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (key, value, hasValue) in ScanAttributes(text))
            {
                if (!hasValue)
                {
                    // A bare word is a switch (line-numbers) or a class (.csharp); an #id is kept under the key # (it is
                    // the cross-reference label of a figure or a listing), as written
                    if (key.Length > 1 && key.StartsWith('#'))
                    {
                        result["#"] = key[1..];
                    }
                    else if (key.Length > 0 && !key.StartsWith('#'))
                    {
                        result[key.ToLowerInvariant()] = string.Empty;
                    }
                }
                else if (key.Length > 0)
                {
                    result[key.ToLowerInvariant()] = value;
                }
            }

            return result;
        }

        /// <summary>
        ///     Splits attribute text into its words and <c>key=value</c> pairs in the order written, keeping the case of the
        ///     keys (a value may be quoted); the surrounding braces are optional.
        /// </summary>
        /// <param name="text">The attribute text.</param>
        /// <returns>Each word or pair; <c>HasValue</c> is <see langword="false"/> for a bare word.</returns>
        private static List<(string Key, string Value, bool HasValue)> ScanAttributes(string text)
        {
            var result = new List<(string Key, string Value, bool HasValue)>();
            var span = text.Trim();
            if (span.StartsWith('{') && span.EndsWith('}'))
            {
                span = span[1..^1];
            }

            var i = 0;
            while (i < span.Length)
            {
                while (i < span.Length && char.IsWhiteSpace(span[i]))
                {
                    i++;
                }

                var keyStart = i;
                while (i < span.Length && span[i] != '=' && !char.IsWhiteSpace(span[i]))
                {
                    i++;
                }

                var key = span[keyStart..i];
                if (i >= span.Length || span[i] != '=')
                {
                    result.Add((key, string.Empty, false));
                    continue;
                }

                i++;
                string value;
                if (i < span.Length && span[i] is '"' or '\'')
                {
                    var quote = span[i++];
                    var valueStart = i;
                    while (i < span.Length && span[i] != quote)
                    {
                        i++;
                    }

                    value = span[valueStart..i];
                    i = Math.Min(i + 1, span.Length);
                }
                else
                {
                    var valueStart = i;
                    while (i < span.Length && !char.IsWhiteSpace(span[i]))
                    {
                        i++;
                    }

                    value = span[valueStart..i];
                }

                result.Add((key, value, true));
            }

            return result;
        }

        /// <summary>
        ///     Tells whether an attribute names a parameter of the picture that CanvasNet reads: <c>page</c> (a PDF or Visio
        ///     page), <c>slide</c>, <c>view</c>, <c>azimuth</c>, <c>elevation</c>, <c>projection</c> (a model), <c>theme</c>
        ///     (a Mermaid diagram), <c>display</c> (an equation), <c>define-NAME</c> (a model variable), <c>param-NAME</c> (a
        ///     chart parameter), <c>scale</c>, <c>size</c>, and <c>background</c> (the size and the surface of any picture), and
        ///     <c>dpi</c> (the resolution of the pixels of a PDF, slide, or Visio page, which PrintMark reads itself).
        /// </summary>
        /// <param name="key">The attribute name, in any case.</param>
        /// <returns><see langword="true"/> for a parameter of the picture.</returns>
        private static bool IsPictureOption(string key) =>
            key.ToLowerInvariant() is "page" or "slide" or "view" or "azimuth" or "elevation" or "projection" or "theme" or "display" or "scale" or "size" or "background" or "dpi"
            || (key.Length > 7 && key.StartsWith("define-", StringComparison.OrdinalIgnoreCase))
            || (key.Length > 6 && key.StartsWith("param-", StringComparison.OrdinalIgnoreCase));

        /// <summary>
        ///     Reports the attributes written after a picture that nothing reads: the ones that are neither PrintMark's
        ///     (<c>width</c>, <c>height</c>, <c>alt</c>, <c>caption</c>, <c>#id</c>, <c>.class</c>) nor a parameter of the picture
        ///     (see <see cref="IsPictureOption"/>). An option that does nothing is never silent: it is
        ///     <see cref="DiagnosticCodes.PictureOptionIgnored"/>, a warning (an error in a strict project).
        /// </summary>
        /// <remarks>
        ///     The two attributes that only a Pandoc filter reads on a diagram fence (<c>imageClass</c> and <c>format</c>) keep
        ///     their note (<see cref="DiagnosticCodes.PandocKeyIgnored"/>, information): they are part of the Pandoc form that
        ///     PrintMark accepts and that has no meaning here, not a mistake. The word <c>draw</c> that asks for a model on a
        ///     fence is read by PrintMark.
        /// </remarks>
        /// <param name="attributeText">The attribute text, with or without braces.</param>
        /// <param name="subject">What the attributes belong to, for the message (<c>the image 'a.png'</c>, <c>a Mermaid diagram</c>).</param>
        /// <param name="line">One-based line of the picture.</param>
        /// <param name="fence">Whether the picture is a diagram fence, where <c>draw</c>, <c>imageClass</c>, and <c>format</c> are known words.</param>
        /// <param name="extension">The kind of the picture as a file extension with the dot, which tells whether it takes <c>dpi</c>.</param>
        private void ReportUnknownPictureAttributes(string attributeText, string subject, int line, bool fence, string extension)
        {
            var unknown = new List<string>();
            var pandocOnly = new List<string>();
            foreach (var (key, value, _) in ScanAttributes(attributeText))
            {
                // A class (.draw) and an id (#fig:x) are PrintMark's, as are the words that it reads itself
                if (key.Length == 0 || key[0] is '.' or '#')
                {
                    continue;
                }

                var lower = key.ToLowerInvariant();
                if (lower == "dpi")
                {
                    ReportBadDpi(value, subject, line, extension);
                    continue;
                }

                if (lower is "width" or "height" or "alt" or "caption" || IsPictureOption(key) || (fence && lower == "draw"))
                {
                    continue;
                }

                // A Pandoc-only word is listed in lower case, any other unknown attribute as written
                if (fence && lower is "imageclass" or "format")
                {
                    AddOnce(pandocOnly, lower);
                }
                else
                {
                    AddOnce(unknown, key);
                }
            }

            if (pandocOnly.Count > 0)
            {
                Report(
                    DiagnosticCodes.PandocKeyIgnored,
                    $"The attribute{(pandocOnly.Count > 1 ? "s" : string.Empty)} {string.Join(", ", pandocOnly.Select(key => $"'{key}'"))} of {subject} {(pandocOnly.Count > 1 ? "have" : "has")} no effect in PrintMark and {(pandocOnly.Count > 1 ? "are" : "is")} ignored.",
                    line,
                    DiagnosticSeverity.Info);
            }

            if (unknown.Count > 0)
            {
                Report(
                    DiagnosticCodes.PictureOptionIgnored,
                    $"The attribute{(unknown.Count > 1 ? "s" : string.Empty)} {string.Join(", ", unknown.Select(key => $"'{key}'"))} of {subject} {(unknown.Count > 1 ? "are not picture options and are" : "is not a picture option and is")} ignored. "
                    + "A picture takes width, height, alt, caption, an #id, and the options page, slide, view, azimuth, elevation, projection, theme, display, scale, size, background, dpi (a PDF, slide, or Visio page), define-NAME, and param-NAME.",
                    line,
                    _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning);
            }
        }

        /// <summary>
        ///     Adds a word to a list unless the list already has it.
        /// </summary>
        /// <param name="list">The list.</param>
        /// <param name="word">The word.</param>
        private static void AddOnce(List<string> list, string word)
        {
            if (!list.Contains(word))
            {
                list.Add(word);
            }
        }

        /// <summary>
        ///     Reports a <c>dpi</c> that is not used: one that is not a number from 36 to 1200, or one written on a picture that
        ///     is not a PDF, slide, or Visio page. The picture is drawn at the resolution of the figure style
        ///     (<see cref="DiagnosticCodes.PictureOptionIgnored"/>, a warning, and an error in a strict project).
        /// </summary>
        /// <param name="value">The value as written.</param>
        /// <param name="subject">What the attribute belongs to, for the message.</param>
        /// <param name="line">One-based line of the picture.</param>
        /// <param name="extension">The kind of the picture as a file extension with the dot.</param>
        private void ReportBadDpi(string value, string subject, int line, string extension)
        {
            string reason;
            if (!PictureRef.TakesDpi(extension))
            {
                reason = $"is not used by a '{extension.TrimStart('.')}' picture (only the pages of a PDF file, a PowerPoint slide, and a Visio page have a resolution)";
            }
            else if (!PictureRef.TryReadDpi(value, out _))
            {
                reason = $"is not a number from {PictureRef.MinDpi:0} to {PictureRef.MaxDpi:0}";
            }
            else
            {
                return;
            }

            Report(
                DiagnosticCodes.PictureOptionIgnored,
                $"The attribute 'dpi={value}' of {subject} {reason} and is ignored; the picture is drawn at the dpi of the figure style.",
                line,
                _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning);
        }

        /// <summary>
        ///     Reads the parameters of a picture from the attributes written after it (<c>{page=2 view=front}</c>), in the
        ///     order written and with the names as written, which CanvasNet reads (the name of a model variable keeps its case).
        /// </summary>
        /// <param name="attributeText">The attribute text, with or without braces.</param>
        /// <param name="extension">The kind of the picture as a file extension with the dot; a <c>dpi</c> is kept only for a PDF, slide, or Visio page and only when it is a number from 36 to 1200 (<see cref="ReportUnknownPictureAttributes"/> reports the others).</param>
        /// <returns>The parameters, or <see langword="null"/> when there are none.</returns>
        private static List<KeyValuePair<string, string>>? ReadPictureOptions(string attributeText, string extension)
        {
            var options = ScanAttributes(attributeText)
                .Where(pair => pair.HasValue && IsPictureOption(pair.Key)
                    && (!pair.Key.Equals("dpi", StringComparison.OrdinalIgnoreCase) || (PictureRef.TakesDpi(extension) && PictureRef.TryReadDpi(pair.Value, out _))))
                .Select(pair => new KeyValuePair<string, string>(pair.Key, pair.Value))
                .ToList();
            return options.Count == 0 ? null : options;
        }

        /// <summary>
        ///     Splits the address of an image at the first <c>#</c> into the path of the file and the fragment that names a
        ///     page, slide, or view (<c>report.pdf#page=2</c>); only the path is percent-decoded, because CanvasNet reads the
        ///     fragment as written (a <c>#</c> in a file name is written <c>%23</c>).
        /// </summary>
        /// <param name="address">The address as written in Markdown.</param>
        /// <returns>The decoded path and the fragment (<see langword="null"/> when there is none or it is empty).</returns>
        private static (string Path, string? Fragment) SplitAddress(string address)
        {
            var trimmed = address.Trim();
            var hash = trimmed.IndexOf('#', StringComparison.Ordinal);
            if (hash < 0)
            {
                return (DecodeUrl(trimmed), null);
            }

            var fragment = trimmed[(hash + 1)..];
            return (DecodeUrl(trimmed[..hash]), fragment.Length == 0 ? null : fragment);
        }

        /// <summary>
        ///     Reads a requested size from the attributes: a percentage, a length with a unit, or pixels (a bare number or
        ///     <c>px</c>, a pixel being 0.75 points).
        /// </summary>
        /// <param name="attributes">The attributes.</param>
        /// <param name="key">The attribute to read.</param>
        /// <returns>The length, or <see langword="null"/> when the attribute is missing or not a length.</returns>
        private static Theming.Length? ReadSize(Dictionary<string, string> attributes, string key) =>
            attributes.TryGetValue(key, out var text) ? PictureRef.ReadSize(text) : null;

        /// <summary>
        ///     Decodes the percent escapes of an image path as written in Markdown.
        /// </summary>
        /// <param name="url">The address as written.</param>
        /// <returns>The decoded path; the text as written when it is not a valid escape sequence.</returns>
        private static string DecodeUrl(string url)
        {
            try
            {
                return Uri.UnescapeDataString(url.Trim());
            }
            catch (UriFormatException)
            {
                return url.Trim();
            }
        }

        /// <summary>
        ///     Tests whether a link target has a form that never names a file relative to the linking file: a scheme, a
        ///     rooted path (<c>/</c> or <c>\</c>, which includes a UNC path), or a drive letter.
        /// </summary>
        /// <remarks>
        ///     Used on the target as written and again on its percent-decoded path, so that an escape cannot turn an
        ///     unsupported target into one that is resolved against the base address.
        /// </remarks>
        /// <param name="target">The trimmed target or decoded path; must not be empty.</param>
        /// <returns><see langword="true"/> when the target cannot be resolved as a relative file path.</returns>
        private static bool IsRootedOrSchemeTarget(string target) =>
            HasScheme(target) || target.StartsWith('/') || target.StartsWith('\\')
            || (target.Length >= 2 && char.IsAsciiLetter(target[0]) && target[1] == ':');

        /// <summary>
        ///     Tests whether an address starts with a scheme (<c>https:</c>, <c>data:</c>), which makes it not a local file.
        /// </summary>
        /// <param name="url">The address.</param>
        /// <returns><see langword="true"/> when the address has a scheme of two or more characters (a drive letter is not one).</returns>
        private static bool HasScheme(string url)
        {
            var colon = url.IndexOf(':', StringComparison.Ordinal);
            return colon >= 2 && url[..colon].All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '-' or '.');
        }

        /// <summary>
        ///     Gets the kind of an image from its path: the extension in lower case, <c>.vl.json</c> counting as one.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The extension with the dot; empty when the path has none.</returns>
        private static string ExtensionOf(string path)
        {
            var lower = path.ToLowerInvariant();
            return lower.EndsWith(".vl.json", StringComparison.Ordinal) ? ".vl.json" : Path.GetExtension(lower);
        }

        /// <summary>
        ///     Converts a fenced or indented code block.
        /// </summary>
        /// <param name="code">The Markdig code block.</param>
        /// <param name="line">One-based line where the block starts.</param>
        /// <param name="withOptions">Whether the attributes of the fence are read as options of the block.</param>
        /// <returns>The model code block.</returns>
        private CodeBlock ConvertCode(Md.CodeBlock code, int line, bool withOptions = true)
        {
            // Normalize line endings (CRLF and a lone CR both become LF) and drop the trailing blank lines the parser keeps, so the text is stable
            var text = code.Lines.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');

            // The language is the first word of the info string after the opening fence, or the first class of a Pandoc
            // attribute block ({.csharp font-size=8pt}); the rest are attributes that style this block
            string? language = null;
            CodeOptions? options = null;
            if (code is Md.FencedCodeBlock fenced && !string.IsNullOrWhiteSpace(fenced.Info))
            {
                var info = fenced.Info.Trim();
                var arguments = (fenced.Arguments ?? string.Empty).Trim();
                if (info.StartsWith('{'))
                {
                    var attributes = ParseAttributes(info + " " + arguments);
                    language = attributes.Keys.FirstOrDefault(key => key.StartsWith('.') && key is not (".numberlines" or ".number-lines"))?[1..];
                    options = withOptions ? ReadCodeOptions(attributes) : null;
                }
                else
                {
                    language = info.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries)[0];
                    var rest = info.Length > language.Length ? info[language.Length..] + " " + arguments : arguments;
                    options = withOptions && rest.Trim().Length > 0 ? ReadCodeOptions(ParseAttributes(rest)) : null;
                }
            }

            return new CodeBlock(text, language, _source, line, options);
        }

        /// <summary>
        ///     Reads what the attributes of a code fence ask for.
        /// </summary>
        /// <param name="attributes">The attributes, with bare words and classes as keys of empty value.</param>
        /// <returns>The options, or <see langword="null"/> when no attribute is one that code blocks use.</returns>
        private static CodeOptions? ReadCodeOptions(Dictionary<string, string> attributes)
        {
            double? fontSize = null;
            foreach (var key in new[] { "font-size", "fontsize", "size" })
            {
                if (attributes.TryGetValue(key, out var sizeText))
                {
                    var trimmed = sizeText.Trim();
                    if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    {
                        fontSize = number;
                    }
                    else if (Theming.Length.TryParse(trimmed, out var length) && length.Unit != Theming.LengthUnit.Percent)
                    {
                        fontSize = length.ToPoints(0);
                    }

                    break;
                }
            }

            if (fontSize is { } size && !(size is >= 3 and <= 72))
            {
                fontSize = null;
            }

            var numbers = Flag(attributes, "line-numbers", "linenumbers", "numbers", ".numberlines", ".number-lines", "numberlines");
            var first = 1;
            foreach (var key in new[] { "start", "startfrom", "first-line", "line-start" })
            {
                if (attributes.TryGetValue(key, out var startText) && int.TryParse(startText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var start) && start >= 0)
                {
                    first = start;
                    numbers = true;
                    break;
                }
            }

            var highlight = new List<LineRange>();
            foreach (var key in new[] { "highlight", "hl_lines", "hl-lines", "highlight-lines" })
            {
                if (attributes.TryGetValue(key, out var ranges))
                {
                    highlight.AddRange(ReadRanges(ranges));
                    break;
                }
            }

            bool? wrap = null;
            if (attributes.ContainsKey("wrap"))
            {
                wrap = Flag(attributes, "wrap");
            }
            else if (attributes.ContainsKey("nowrap"))
            {
                wrap = false;
            }

            var caption = attributes.TryGetValue("caption", out var captionText) && captionText.Trim().Length > 0 ? captionText.Trim() : null;
            var label = attributes.GetValueOrDefault("#");
            if (fontSize is null && !numbers && highlight.Count == 0 && wrap is null && caption is null && label is null)
            {
                return null;
            }

            return new CodeOptions(fontSize, numbers, first, highlight, wrap, caption, label);
        }

        /// <summary>
        ///     Reads a switch from the attributes: a bare word or <c>=true</c> is on, <c>=false</c> (or <c>no</c>, <c>off</c>, <c>0</c>) is off.
        /// </summary>
        /// <param name="attributes">The attributes.</param>
        /// <param name="keys">The names the switch is known by.</param>
        /// <returns>The value of the first key that is present; <see langword="false"/> when none is.</returns>
        private static bool Flag(Dictionary<string, string> attributes, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (attributes.TryGetValue(key, out var value))
                {
                    return value.Trim().ToLowerInvariant() is not ("false" or "no" or "off" or "0");
                }
            }

            return false;
        }

        /// <summary>
        ///     Reads line ranges such as <c>1,3-5</c>.
        /// </summary>
        /// <param name="text">The ranges, separated by commas or spaces.</param>
        /// <returns>The ranges that are well formed.</returns>
        private static IEnumerable<LineRange> ReadRanges(string text)
        {
            foreach (var part in text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries))
            {
                var ends = part.Split('-', 2);
                if (int.TryParse(ends[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var from) && from >= 0)
                {
                    var to = ends.Length > 1 && int.TryParse(ends[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : from;
                    yield return new LineRange(from, Math.Max(from, to));
                }
            }
        }

        /// <summary>
        ///     Converts a fenced div (<c>::: note</c> or <c>::: {custom-style="Warning"}</c>) to an admonition box.
        /// </summary>
        /// <param name="container">The Markdig custom container.</param>
        /// <param name="depth">Nesting depth of the container.</param>
        /// <param name="line">One-based line where the box starts.</param>
        /// <returns>The admonition.</returns>
        private Admonition ConvertAdmonition(CustomContainer container, int depth, int line)
        {
            var text = ((container.Info ?? string.Empty) + " " + (container.Arguments ?? string.Empty)).Trim();
            string kind;
            string? title = null;
            if (text.StartsWith('{'))
            {
                var attributes = ParseAttributes(text);
                kind = attributes.TryGetValue("custom-style", out var style) && style.Length > 0
                    ? style
                    : attributes.Keys.FirstOrDefault(key => key.StartsWith('.'))?[1..] ?? "note";
                title = attributes.TryGetValue("title", out var given) && given.Length > 0 ? given : null;
            }
            else
            {
                var words = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
                kind = words.Length > 0 ? words[0] : "note";
                if (words.Length > 1)
                {
                    var attributes = ParseAttributes(words[1]);
                    title = attributes.TryGetValue("title", out var given) && given.Length > 0 ? given : null;
                }
            }

            kind = string.Join('-', kind.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return new Admonition(kind, title, ConvertContainer(container, depth), _source, line);
        }

        /// <summary>
        ///     Converts an HTML block to its text content, or drops it when it is only a comment.
        /// </summary>
        /// <param name="html">The Markdig HTML block.</param>
        /// <param name="output">Receives the fallback paragraph, if any.</param>
        /// <param name="line">One-based line where the block starts.</param>
        private void ConvertHtmlBlock(Md.HtmlBlock html, List<Block> output, int line)
        {
            // Comments are invisible by definition, so dropping them loses nothing and needs no report
            if (html.Type == Md.HtmlBlockType.Comment)
            {
                return;
            }

            Report(DiagnosticCodes.UnsupportedHtmlBlock, "HTML blocks are not rendered; only their text content was kept.", line);

            var text = StripTags(html.Lines.ToString());
            if (text.Length > 0)
            {
                output.Add(new Paragraph([new TextRun(text)], _source, line));
            }
        }

        /// <summary>
        ///     Converts a table to the table model: columns, header and body rows, and the caption that was read for it.
        /// </summary>
        /// <param name="table">The Markdig table.</param>
        /// <param name="output">Receives the table block.</param>
        /// <param name="line">One-based line where the table starts.</param>
        private void ConvertTable(Table table, List<Block> output, int line)
        {
            var caption = _pendingCaption;
            _pendingCaption = null;
            var label = _pendingCaptionLabel;
            _pendingCaptionLabel = null;
            var header = new List<TableRowData>();
            var body = new List<TableRowData>();
            var spanReported = false;
            foreach (var row in table.OfType<TableRow>())
            {
                _line = row.Line + 1;
                var cells = new List<TableCellData>();
                foreach (var cell in row.OfType<TableCell>())
                {
                    if (cell.RowSpan > 1 && !spanReported)
                    {
                        spanReported = true;
                        Report(DiagnosticCodes.UnsupportedTable, "A row span of a table is not supported; the cell was written in one row.", _line, DiagnosticSeverity.Info);
                    }

                    cells.Add(new TableCellData(ConvertCell(cell), Math.Max(cell.ColumnSpan, 1)));
                }

                (row.IsHeader ? header : body).Add(new TableRowData(cells));
            }

            if (header.Count == 0 && body.Count == 0)
            {
                return;
            }

            var columnCount = Math.Max(
                table.ColumnDefinitions?.Count ?? 0,
                header.Concat(body).Select(row => row.Cells.Sum(cell => cell.ColumnSpan)).DefaultIfEmpty(0).Max());
            var useWidths = LongestLine(table) > MaxPlainTableLine && SeparatorCarriesRatio(table);
            var columns = new List<TableColumnInfo>(columnCount);
            for (var i = 0; i < columnCount; i++)
            {
                var definition = table.ColumnDefinitions is { } definitions && i < definitions.Count ? definitions[i] : null;
                var align = definition?.Alignment switch
                {
                    TableColumnAlign.Left => ColumnAlign.Left,
                    TableColumnAlign.Center => ColumnAlign.Center,
                    TableColumnAlign.Right => ColumnAlign.Right,
                    _ => ColumnAlign.Default
                };
                double? width = useWidths && definition is { Width: > 0 } ? definition.Width / 100.0 : null;
                columns.Add(new TableColumnInfo(align, width));
            }

            // Relative widths only make sense when every column has one
            if (columns.Any(column => column.RelativeWidth is null))
            {
                columns = columns.Select(column => column with { RelativeWidth = null }).ToList();
            }

            output.Add(new TableBlock(columns, header, body, caption, _source, line) { Label = label });
        }

        /// <summary>
        ///     Converts the content of a table cell to inlines; the paragraphs of a cell are separated by hard breaks.
        /// </summary>
        /// <param name="cell">The Markdig cell.</param>
        /// <returns>The inline content.</returns>
        private List<IInline> ConvertCell(TableCell cell)
        {
            var content = new List<IInline>();
            var reported = false;
            foreach (var block in cell)
            {
                if (content.Count > 0)
                {
                    content.Add(new HardBreak());
                }

                if (block is Md.ParagraphBlock paragraph)
                {
                    content.AddRange(ConvertInlines(paragraph.Inline));
                    continue;
                }

                // Anything else (a list or code in a grid table cell) is written as its plain text
                if (!reported)
                {
                    reported = true;
                    Report(DiagnosticCodes.UnsupportedTable, "Block content in a table cell is written as plain text.", cell.Line + 1, DiagnosticSeverity.Info);
                }

                AddText(content, PlainTextOf(block));
            }

            return content;
        }

        /// <summary>
        ///     Collects the text of a block and everything inside it, one line per leaf block.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <returns>The text.</returns>
        private string PlainTextOf(Md.Block block)
        {
            switch (block)
            {
                case Md.ContainerBlock container:
                    return string.Join(' ', container.Select(PlainTextOf).Where(text => text.Length > 0));
                case Md.LeafBlock { Inline: { } inline }:
                    return InlineText.ToPlainText(ConvertInlines(inline));
                case Md.LeafBlock leaf:
                    return string.Join(' ', leaf.Lines.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        ///     Determines whether the separator row of a table carries column width ratios: its dash counts are neither all equal
        ///     nor all at most <see cref="MaxNeutralDashes"/>, so the author chose the proportions on purpose (the Pandoc rule).
        /// </summary>
        /// <remarks>
        ///     A table whose separator carries no ratio (<c>| --- | --- |</c>, the shortest separator <c>|-|-|</c>) is laid out by
        ///     its content, like an automatic table of CSS. Markdig reports a percentage for every column, equal ones included,
        ///     so the dash counts are read from the second line of the table in the source text. A table whose separator cannot
        ///     be read (a grid table, a different number of cells than columns) keeps the percentages of Markdig.
        /// </remarks>
        /// <param name="table">The Markdig table.</param>
        /// <returns><see langword="false"/> when the dashes carry no ratio; otherwise <see langword="true"/>.</returns>
        private bool SeparatorCarriesRatio(Table table)
        {
            var counts = SeparatorDashCounts(table);
            return counts is null || (counts.Any(count => count != counts[0]) && counts.Any(count => count > MaxNeutralDashes));
        }

        /// <summary>
        ///     Counts the dashes in every cell of the separator row (the second line) of a pipe table in the source text.
        /// </summary>
        /// <param name="table">The Markdig table.</param>
        /// <returns>The dash count of each column; <see langword="null"/> when the line is not a pipe-table separator with one cell for every column.</returns>
        private int[]? SeparatorDashCounts(Table table)
        {
            var start = table.Span.Start;
            var end = Math.Min(table.Span.End + 1, _text.Length);
            if (start < 0 || start >= end || table.ColumnDefinitions is not { Count: > 0 } definitions)
            {
                return null;
            }

            var lines = _text[start..end].Split('\n', 3);
            if (lines.Length < 2)
            {
                return null;
            }

            // The text of the line after a block quote or list indent; a grid table (+---+) is not a pipe table
            var separator = lines[1].TrimEnd('\r').TrimStart(' ', '\t', '>');
            if (separator.StartsWith('+'))
            {
                return null;
            }

            var counts = new List<int>();
            var dashes = 0;
            var escaped = false;
            foreach (var character in separator)
            {
                if (character == '|' && !escaped)
                {
                    counts.Add(dashes);
                    dashes = 0;
                }
                else
                {
                    dashes += character == '-' ? 1 : 0;
                }

                escaped = character == '\\' && !escaped;
            }

            counts.Add(dashes);

            // A separator that does not start or end with a pipe has no empty cell there
            if (separator.TrimEnd().EndsWith('|') || counts[^1] == 0)
            {
                counts.RemoveAt(counts.Count - 1);
            }

            if (separator.StartsWith('|') && counts.Count > 0)
            {
                counts.RemoveAt(0);
            }

            return counts.Count == definitions.Count ? [.. counts] : null;
        }

        /// <summary>
        ///     Measures the longest line of the source text of a table.
        /// </summary>
        /// <param name="table">The Markdig table.</param>
        /// <returns>The length of the longest line in characters; 0 when the text of the table is not known.</returns>
        private int LongestLine(Table table)
        {
            var start = table.Span.Start;
            var end = Math.Min(table.Span.End + 1, _text.Length);
            if (start < 0 || start >= end)
            {
                return 0;
            }

            return _text[start..end]
                .Split('\n')
                .Select(text => text.TrimEnd('\r', ' ').Length)
                .Max();
        }

        /// <summary>
        ///     Converts a reference to a footnote definition (<c>[^label]</c>) into a model reference that carries the note.
        /// </summary>
        /// <remarks>
        ///     Every reference converts the definition again, so each reference has a note of its own (Pandoc does the same
        ///     when a label is used twice). A reference inside a note is not supported and is written as text.
        /// </remarks>
        /// <param name="footnote">The Markdig footnote definition that the reference points to.</param>
        /// <param name="output">Receives the model reference.</param>
        private void ConvertFootnoteReference(Footnote footnote, List<IInline> output)
        {
            var label = LabelOf(footnote.Label);
            if (_noteDepth > 0)
            {
                Report(DiagnosticCodes.UnsupportedFootnote, $"A footnote inside a footnote is not supported; the reference to [{label}] was written as text.", _line);
                AddText(output, $"[{label}]");
                return;
            }

            var saved = _line;
            _noteDepth++;
            List<Block> blocks;
            try
            {
                blocks = ConvertContainer(footnote, 1);
            }
            finally
            {
                _noteDepth--;
            }

            _line = saved;

            // When the definition ends in a block that is not a paragraph, Markdig adds a paragraph for the arrow back to the
            // reference; it is empty once the arrow is dropped
            if (blocks.Count > 0 && blocks[^1] is Paragraph { Content.Count: 0 })
            {
                blocks.RemoveAt(blocks.Count - 1);
            }

            output.Add(new FootnoteRef(label, KeepNoteBlocks(blocks, label)));
        }

        /// <summary>
        ///     Converts an inline note (<c>^[text]</c>) into a model reference that carries the note.
        /// </summary>
        /// <remarks>
        ///     The text between the brackets is inline content, so it is parsed again and must come out as one paragraph; a
        ///     text that does not (it holds a blank line, or a construct that makes another kind of block) is kept as the
        ///     literal text of one paragraph.
        /// </remarks>
        /// <param name="note">The Markdig inline note.</param>
        /// <param name="output">Receives the model reference.</param>
        private void ConvertInlineNote(InlineNote note, List<IInline> output)
        {
            if (_noteDepth > 0)
            {
                Report(DiagnosticCodes.UnsupportedFootnote, "A footnote inside a footnote is not supported; the inner note was written as text.", _line);
                AddText(output, "^[" + note.Content + "]");
                return;
            }

            var saved = _line;
            var content = new List<IInline>();
            _noteDepth++;
            try
            {
                var syntax = TryParse(note.Content, _math);
                if (syntax is { Count: 1 } && syntax[0] is Md.ParagraphBlock paragraph)
                {
                    content = ConvertInlines(paragraph.Inline);
                }
                else
                {
                    AddText(content, note.Content);
                }
            }
            finally
            {
                _noteDepth--;
            }

            _line = saved;
            output.Add(new FootnoteRef(string.Empty, [new Paragraph(content, _source, saved)]));
        }

        /// <summary>
        ///     Keeps the blocks that a footnote can hold; the others are written as a paragraph of their text and reported.
        /// </summary>
        /// <remarks>
        ///     A note holds paragraphs, lists, quotations, and code. A heading would join the outline of the document, and a
        ///     table, a figure, or a box would not fit in the strip that a page gives to its notes.
        /// </remarks>
        /// <param name="blocks">The converted blocks of the note.</param>
        /// <param name="label">The label of the note, for the message.</param>
        /// <returns>The blocks of the note.</returns>
        private List<Block> KeepNoteBlocks(List<Block> blocks, string label)
        {
            for (var i = 0; i < blocks.Count; i++)
            {
                if (blocks[i] is not (Heading or TableBlock or FigureBlock or Admonition))
                {
                    continue;
                }

                var block = blocks[i];
                Report(
                    DiagnosticCodes.UnsupportedFootnote,
                    $"A footnote cannot hold a {BlockName(block)}; the {BlockName(block)} in the footnote [{label}] was written as a paragraph of its text.",
                    block.Line);
                blocks[i] = new Paragraph([new TextRun(ReadableText(block))], block.SourceName, block.Line);

                // A diagram (a figure with source text) that a note cannot draw is a diagram that is not drawn
                if (block is FigureBlock { Fallback: not null })
                {
                    Report(
                        DiagnosticCodes.DiagramRenderFailed,
                        $"The diagram in the footnote [{label}] cannot be drawn there and is not shown; put the diagram in the text, and refer to it from the footnote.",
                        block.Line,
                        _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning);
                }
            }

            return blocks;
        }

        /// <summary>
        ///     Names a kind of block for a message.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <returns>The name of the kind in lower case.</returns>
        private static string BlockName(Block block) => block switch
        {
            Heading => "heading",
            TableBlock => "table",
            FigureBlock => "figure",
            _ => "box"
        };

        /// <summary>
        ///     Gets the text that a reader sees in a block that a footnote cannot hold.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <returns>The text; empty when the block has none.</returns>
        private static string ReadableText(Block block) => block switch
        {
            Heading heading => InlineText.ToPlainText(heading.Content),
            Paragraph paragraph => InlineText.ToPlainText(paragraph.Content),
            FigureBlock figure => figure.Caption.Count > 0 ? InlineText.ToPlainText(figure.Caption) : figure.Alt,
            Admonition box => string.Join(' ', box.Blocks.Select(ReadableText).Where(text => text.Length > 0)),
            TableBlock table => string.Join(
                "; ",
                table.Header.Concat(table.Body).Select(row => string.Join(' ', row.Cells.Select(cell => InlineText.ToPlainText(cell.Content))))),
            _ => string.Empty
        };

        /// <summary>
        ///     Converts the inline content of a leaf block.
        /// </summary>
        /// <param name="container">The inline container, or null for a block without inline content.</param>
        /// <returns>The converted inlines with adjacent text merged; empty when there is no content.</returns>
        private List<IInline> ConvertInlines(MdInlines.ContainerInline? container)
        {
            var result = new List<IInline>();
            if (container is null)
            {
                return result;
            }

            // A container that can hold a span marker takes the span pass; every other container (nearly all of them) keeps
            // the plain path below, so that a document without spans is converted exactly as before
            if (MayHoldSpan(container) && TryConvertSpans(container, result))
            {
                return ResolveHtmlTags(result);
            }

            // Pandoc attributes after an image in running text ({width=50%}) belong to the image
            var afterImage = false;
            foreach (var inline in container)
            {
                if (afterImage && inline is MdInlines.LiteralInline { Content: var content } && content.ToString() is { } text
                    && text.StartsWith('{') && text.IndexOf('}', StringComparison.Ordinal) is var close and > 0)
                {
                    ApplyImageAttributes(result, text[..(close + 1)]);
                    AddText(result, text[(close + 1)..]);
                    afterImage = false;
                    continue;
                }

                afterImage = inline is MdInlines.LinkInline { IsImage: true };
                ConvertInline(inline, result);
            }

            return ResolveHtmlTags(result);
        }

        /// <summary>
        ///     Tells whether the literal text of a container can hold the closing part of a span (<c>]{</c>), which is the
        ///     cheap test that keeps the span pass away from every container without one.
        /// </summary>
        /// <param name="container">The container.</param>
        /// <returns><see langword="true"/> when consecutive literals of the container contain <c>]{</c>.</returns>
        private static bool MayHoldSpan(MdInlines.ContainerInline container)
        {
            var tail = string.Empty;
            return HoldsMarker(container, ref tail);
        }

        /// <summary>
        ///     Looks for the closing part of a span in the literals of a container, including those inside a bracket that
        ///     Markdig left open (a <c>LinkDelimiterInline</c> holds everything after an unmatched <c>[</c>).
        /// </summary>
        /// <param name="container">The container.</param>
        /// <param name="tail">The last characters of the literal before, which a marker may begin in.</param>
        /// <returns><see langword="true"/> when a marker was found.</returns>
        private static bool HoldsMarker(MdInlines.ContainerInline container, ref string tail)
        {
            foreach (var inline in container)
            {
                if (inline is MdInlines.LiteralInline literal)
                {
                    var text = tail + literal.Content.ToString();
                    if (text.Contains("]{", StringComparison.Ordinal))
                    {
                        return true;
                    }

                    tail = text.Length > 2 ? text[^2..] : text;
                }
                else if (inline is MdInlines.LinkDelimiterInline delimiter)
                {
                    tail = string.Empty;
                    if (HoldsMarker(delimiter, ref tail))
                    {
                        return true;
                    }
                }
                else
                {
                    tail = string.Empty;
                }
            }

            return false;
        }

        /// <summary>
        ///     One character of the text of a container, or one inline that is not text, for the span pass.
        /// </summary>
        /// <param name="Char">The character; ignored for an inline.</param>
        /// <param name="Inert">Whether the character can never be a bracket of a span (an escaped character).</param>
        /// <param name="Node">The Markdig inline, or <see langword="null"/> for a character.</param>
        private readonly record struct SpanAtom(char Char, bool Inert, MdInlines.Inline? Node);

        /// <summary>
        ///     A span that the pass found: where it opens and closes, where its marker ends, and its class.
        /// </summary>
        /// <param name="Close">The index of the closing bracket.</param>
        /// <param name="End">The index of the last character of the marker <c>{.class}</c>.</param>
        /// <param name="ClassName">The class name; empty when the attribute list has no class, which makes the brackets markup only.</param>
        /// <param name="Dropped">The attributes of the list that are not supported (identifiers, key-value pairs, more classes), or <see langword="null"/>.</param>
        private readonly record struct SpanMatch(int Close, int End, string ClassName, IReadOnlyList<string>? Dropped = null);

        /// <summary>
        ///     Converts the inlines of a container that holds <c>[text]{.class}</c> markers into model inlines with spans.
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         The pass works on the siblings of one container: the characters of the literals and the other inlines
        ///         (emphasis, code, links) in order. A <c>[</c> opens a span, and a <c>]</c> followed by <c>{.class}</c> closes the
        ///         nearest opener that is still open; a span may hold emphasis, code, links, and other spans. A bracket that is
        ///         escaped, one without its partner, and an empty <c>[]{.class}</c> stay text. Markdig's own generic attributes
        ///         are not used, because they would swallow every <c>{field}</c> that a document writes.
        ///     </para>
        ///     <para>
        ///         Nothing is converted until a span is found, so a container whose markers turn out to be text is converted
        ///         by the plain path without any inline having been converted twice.
        ///     </para>
        /// </remarks>
        /// <param name="container">The container.</param>
        /// <param name="output">Receives the converted inlines.</param>
        /// <returns><see langword="true"/> when at least one span was found; otherwise nothing was written.</returns>
        private bool TryConvertSpans(MdInlines.ContainerInline container, List<IInline> output)
        {
            var atoms = new List<SpanAtom>();
            var afterImage = false;
            CollectAtoms(container, atoms, ref afterImage);
            var matches = FindSpans(atoms);
            if (matches.Count == 0)
            {
                return false;
            }

            BuildSpans(atoms, 0, atoms.Count, matches, output);
            return true;
        }

        /// <summary>
        ///     Turns the children of a container into atoms: every character of a literal, and every other inline as one atom.
        ///     A bracket that Markdig left open is written back as its characters followed by what it holds, so that the text
        ///     inside it takes part in the pass like any other.
        /// </summary>
        /// <param name="container">The container.</param>
        /// <param name="atoms">Receives the atoms.</param>
        /// <param name="afterImage">Whether the inline before was an image, whose attributes in braces are dropped.</param>
        private static void CollectAtoms(MdInlines.ContainerInline container, List<SpanAtom> atoms, ref bool afterImage)
        {
            foreach (var inline in container)
            {
                if (inline is MdInlines.LiteralInline literal)
                {
                    var text = literal.Content.ToString();

                    // The attributes after an image belong to the image, as on the plain path
                    if (afterImage && text.StartsWith('{') && text.IndexOf('}', StringComparison.Ordinal) is var close and > 0)
                    {
                        text = text[(close + 1)..];
                    }

                    afterImage = false;
                    for (var i = 0; i < text.Length; i++)
                    {
                        atoms.Add(new SpanAtom(text[i], i == 0 && literal.IsFirstCharacterEscaped, null));
                    }
                }
                else if (inline is MdInlines.LinkDelimiterInline delimiter)
                {
                    afterImage = false;
                    atoms.AddRange(delimiter.ToLiteral().Select(c => new SpanAtom(c, false, null)));
                    CollectAtoms(delimiter, atoms, ref afterImage);
                }
                else
                {
                    afterImage = inline is MdInlines.LinkInline { IsImage: true };
                    atoms.Add(new SpanAtom('\0', true, inline));
                }
            }
        }

        /// <summary>
        ///     Finds the spans among the atoms of a container.
        /// </summary>
        /// <param name="atoms">The characters and inlines.</param>
        /// <returns>The spans by the index of their opening bracket.</returns>
        private static Dictionary<int, SpanMatch> FindSpans(List<SpanAtom> atoms)
        {
            var matches = new Dictionary<int, SpanMatch>();
            var open = new Stack<int>();
            var i = 0;
            while (i < atoms.Count)
            {
                var atom = atoms[i];
                if (atom.Node is null && !atom.Inert && atom.Char == '[')
                {
                    open.Push(i);
                }
                else if (atom.Node is null && !atom.Inert && atom.Char == ']' && open.Count > 0)
                {
                    var opener = open.Pop();
                    if (i > opener + 1 && TryReadMarker(atoms, i + 1, out var className, out var end, out var dropped))
                    {
                        matches[opener] = new SpanMatch(i, end, className, dropped);
                        i = end;
                    }
                }

                i++;
            }

            return matches;
        }

        /// <summary>
        ///     Reads an attribute list such as <c>{.class}</c> or <c>{.class key=value}</c> at an atom index.
        /// </summary>
        /// <param name="atoms">The characters and inlines.</param>
        /// <param name="start">The index of the opening brace.</param>
        /// <param name="className">Receives the class name, which is empty when the list has no class.</param>
        /// <param name="end">Receives the index of the closing brace.</param>
        /// <param name="dropped">Receives the attributes that are not supported, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when a valid marker starts at the index.</returns>
        private static bool TryReadMarker(List<SpanAtom> atoms, int start, out string className, out int end, out IReadOnlyList<string>? dropped)
        {
            className = string.Empty;
            dropped = null;
            end = start;
            if (start + 2 >= atoms.Count || !IsPlain(atoms[start], '{'))
            {
                return false;
            }

            var name = new StringBuilder();
            for (var i = start + 1; i < atoms.Count; i++)
            {
                if (atoms[i].Node is not null || atoms[i].Inert)
                {
                    // An inline or an escaped character is text, so the marker is not one
                    return false;
                }

                if (atoms[i].Char == '}')
                {
                    end = i;
                    return TryReadSpanAttributes(name.ToString(), out className, out dropped);
                }

                name.Append(atoms[i].Char);
            }

            return false;
        }

        /// <summary>
        ///     Tells whether an atom is a given character that is neither an inline nor escaped.
        /// </summary>
        /// <param name="atom">The atom.</param>
        /// <param name="value">The character.</param>
        /// <returns><see langword="true"/> when the atom is that character, written without an escape.</returns>
        private static bool IsPlain(SpanAtom atom, char value) => atom.Node is null && !atom.Inert && atom.Char == value;

        /// <summary>
        ///     Converts a range of atoms into model inlines, turning the spans that were found into <see cref="Span"/> inlines.
        /// </summary>
        /// <param name="atoms">The characters and inlines.</param>
        /// <param name="from">The first index of the range.</param>
        /// <param name="to">The index after the range.</param>
        /// <param name="matches">The spans by the index of their opening bracket.</param>
        /// <param name="output">Receives the converted inlines.</param>
        private void BuildSpans(List<SpanAtom> atoms, int from, int to, Dictionary<int, SpanMatch> matches, List<IInline> output)
        {
            var text = new StringBuilder();
            void Flush()
            {
                AddText(output, text.ToString());
                text.Clear();
            }

            var i = from;
            while (i < to)
            {
                var atom = atoms[i];
                if (atom.Node is { } node)
                {
                    Flush();
                    var converted = new List<IInline>();
                    ConvertInline(node, converted);
                    foreach (var inline in converted)
                    {
                        if (inline is TextRun run)
                        {
                            AddText(output, run.Text);
                        }
                        else
                        {
                            output.Add(inline);
                        }
                    }
                }
                else if (matches.TryGetValue(i, out var match))
                {
                    Flush();
                    var content = new List<IInline>();
                    BuildSpans(atoms, i + 1, match.Close, matches, content);
                    AddSpan(output, match, ResolveHtmlTags(content));
                    i = match.End;
                }
                else
                {
                    text.Append(atom.Char);
                }

                i++;
            }

            Flush();
        }

        /// <summary>
        ///     Converts one Markdig inline, appending zero or more model inlines.
        /// </summary>
        /// <param name="inline">The inline to convert.</param>
        /// <param name="output">Receives the converted inlines.</param>
        private void ConvertInline(MdInlines.Inline inline, List<IInline> output)
        {
            // Diagnostics found here name the line the inline is on, which for a paragraph that spans several lines is
            // more precise than the line where the block starts
            if (inline.Line >= 0)
            {
                _line = inline.Line + 1 + _lineBase;
            }

            switch (inline)
            {
                case MdInlines.LiteralInline literal:
                    AddText(output, literal.Content.ToString());
                    break;

                case MdInlines.HtmlEntityInline entity:
                    AddText(output, entity.Transcoded.ToString());
                    break;

                case MdInlines.LineBreakInline lineBreak:
                    output.Add(lineBreak.IsHard ? new HardBreak() : new SoftBreak());
                    break;

                case MdInlines.CodeInline code:
                    output.Add(new CodeSpan(code.Content));
                    break;

                case MdInlines.EmphasisInline emphasis:
                    ConvertEmphasis(emphasis, output);
                    break;

                case TaskList box:
                    // The box that starts a task item is read from the list item (see ConvertList) and adds no text; the
                    // task list extension also finds a box in the middle of an item, which is only text
                    if (!_taskBoxes.Contains(box))
                    {
                        AddText(output, box.Checked ? "[x]" : "[ ]");
                    }

                    break;

                case MdInlines.AutolinkInline auto:
                    var address = auto.IsEmail ? "mailto:" + auto.Url : auto.Url;
                    AddLink(output, address, [new TextRun(auto.Url)]);
                    break;

                case MdInlines.LinkInline link when link.IsImage:
                    ConvertImage(link, output);
                    break;

                case MdInlines.LinkInline link:
                    // A picture inside a link would need a clickable area of its own, so it is written as its alternative text
                    var imagesAllowed = _inlineImages;
                    _inlineImages = false;
                    var linkContent = ConvertInlines(link);
                    _inlineImages = imagesAllowed;
                    AddLink(output, link.Url ?? string.Empty, WithoutReferences(linkContent));
                    break;

                case MdInlines.HtmlInline html when html.Tag.StartsWith("<!--", StringComparison.Ordinal):
                    // An inline comment is invisible by definition, like a comment block: dropping it loses nothing
                    break;

                case MdInlines.HtmlInline html:
                    ConvertHtmlTag(html.Tag, output);
                    break;

                case FootnoteLink { IsBackLink: true }:
                    // The return arrow Markdig appends to a footnote definition is not part of the author's text
                    break;

                case FootnoteLink footnoteLink:
                    ConvertFootnoteReference(footnoteLink.Footnote, output);
                    break;

                case InlineNote inlineNote:
                    ConvertInlineNote(inlineNote, output);
                    break;

                case CrossReferenceNode reference:
                    output.Add(new CrossReference(reference.Items, reference.Text));
                    break;

                case TexMathNode math:
                    _hasMath = true;
                    output.Add(new InlineMath(math.Tex, math.Display, math.Source) { Label = math.Label, Line = _line });
                    break;

                case MdInlines.LinkDelimiterInline delimiter:
                    // A bracket that did not start a link (Markdig keeps it open when a real link follows in the paragraph) is
                    // an ordinary character, as in CommonMark and Pandoc: write it, `[` or `![`, and then what follows it
                    AddText(output, delimiter.ToLiteral());
                    foreach (var child in delimiter)
                    {
                        ConvertInline(child, output);
                    }

                    break;

                case MdInlines.ContainerInline container:
                    // An unknown wrapper: keep what is inside it, but not the construct itself
                    Report(DiagnosticCodes.UnsupportedConstruct, $"The inline construct '{inline.GetType().Name}' is not supported; the text inside it was kept, the construct itself was not.", _line);
                    foreach (var child in container)
                    {
                        ConvertInline(child, output);
                    }

                    break;

                default:
                    Report(DiagnosticCodes.UnsupportedConstruct, $"The inline construct '{inline.GetType().Name}' is not supported and was dropped.", _line);
                    break;
            }
        }

        /// <summary>
        ///     Writes the cross-references among the inlines of a link as the text that was typed, because a link cannot hold
        ///     a link and the text of a link is the author's.
        /// </summary>
        /// <param name="content">The converted inlines of the link text.</param>
        /// <returns>The inlines with each cross-reference (also inside emphasis) replaced by its text.</returns>
        private static List<IInline> WithoutReferences(List<IInline> content)
        {
            for (var i = 0; i < content.Count; i++)
            {
                content[i] = content[i] switch
                {
                    CrossReference reference => new TextRun(reference.Text),
                    Emphasis emphasis => new Emphasis(WithoutReferences([.. emphasis.Content])),
                    Strong strong => new Strong(WithoutReferences([.. strong.Content])),
                    _ => content[i]
                };
            }

            return content;
        }

        /// <summary>
        ///     Maps a Markdig emphasis run to italic, bold, strikethrough, superscript, or subscript content.
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         The tilde marks deleted text when written twice (<c>~~x~~</c>) and a subscript when written once
        ///         (<c>H~2~O</c>), and the caret marks a superscript (<c>x^2^</c>); star and underscore choose the weight by
        ///         how many were written. A run of tildes or carets of any other length is read as the nearest kind.
        ///     </para>
        ///     <para>
        ///         Pandoc allows no white space inside a superscript or subscript unless it is escaped with a backslash
        ///         (<c>P~a\ cat~</c>), so a run that holds a blank is not one: it is written as the text it was typed as,
        ///         with the markers. An escaped blank becomes a no-break space.
        ///     </para>
        /// </remarks>
        /// <param name="emphasis">The Markdig emphasis run.</param>
        /// <param name="output">Receives the model inline for the run (or the text and content of a run that is not one).</param>
        private void ConvertEmphasis(MdInlines.EmphasisInline emphasis, List<IInline> output)
        {
            var content = ConvertInlines(emphasis);

            if (emphasis.DelimiterChar == '~' && emphasis.DelimiterCount == 1)
            {
                AddScript(content, "~", marked => new Subscript(marked), output);
                return;
            }

            if (emphasis.DelimiterChar == '^')
            {
                AddScript(content, "^", marked => new Superscript(marked), output);
                return;
            }

            if (emphasis.DelimiterChar == '~')
            {
                output.Add(new Strikethrough(content));
                return;
            }

            output.Add(emphasis.DelimiterCount switch
            {
                1 => new Emphasis(content),
                2 => new Strong(content),
                _ => new Strong([new Emphasis(content)])
            });
        }

        /// <summary>
        ///     Adds the content of a superscript or subscript run, or the text it was written as when it holds white space.
        /// </summary>
        /// <param name="content">The converted content of the run.</param>
        /// <param name="marker">The marker character that delimits the run.</param>
        /// <param name="create">Makes the inline of the run from its content.</param>
        /// <param name="output">Receives the inline, or the marker, the content, and the marker.</param>
        private static void AddScript(List<IInline> content, string marker, Func<List<IInline>, IInline> create, List<IInline> output)
        {
            // A backslash before a blank escapes it: the blank is part of the script and does not break the line
            for (var i = 0; i < content.Count; i++)
            {
                if (content[i] is TextRun run && run.Text.Contains("\\ ", StringComparison.Ordinal))
                {
                    content[i] = new TextRun(run.Text.Replace("\\ ", "\u00A0", StringComparison.Ordinal));
                }
            }

            var hasBlank = content.Any(inline => inline switch
            {
                TextRun text => text.Text.Any(c => char.IsWhiteSpace(c) && c != '\u00A0'),
                SoftBreak or HardBreak => true,
                _ => false
            });

            if (!hasBlank && content.Count > 0)
            {
                output.Add(create(content));
                return;
            }

            AddText(output, marker);
            foreach (var inline in content)
            {
                if (inline is TextRun text)
                {
                    AddText(output, text.Text);
                }
                else
                {
                    output.Add(inline);
                }
            }

            AddText(output, marker);
        }

        /// <summary>
        ///     Reads an image inside running text as a picture that is drawn on the line, or as its alternative text.
        /// </summary>
        /// <remarks>
        ///     A local image in the text of a paragraph (a list item and a quotation hold paragraphs too) is an
        ///     <see cref="InlineImage"/>. An image in a table cell, a heading, a caption, a line block or a link, with an
        ///     empty address, or with a remote address (never fetched) is written as its alternative text and reported
        ///     with <see cref="DiagnosticCodes.UnsupportedImage"/>: a warning, an error when the project is strict, so a
        ///     picture that is lost cannot go unnoticed in a build that must be clean.
        /// </remarks>
        /// <param name="image">The Markdig image.</param>
        /// <param name="output">Receives the inline image or the fallback text.</param>
        private void ConvertImage(MdInlines.LinkInline image, List<IInline> output)
        {
            var (url, fragment) = SplitAddress(image.Url ?? string.Empty);

            // The alternative text may itself hold an image; it is never drawn
            var allowed = _inlineImages;
            _inlineImages = false;
            var alt = ConvertInlines(image);
            _inlineImages = allowed;

            var severity = _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
            if (url.Length > 0 && !HasScheme(url) && allowed)
            {
                var title = string.IsNullOrWhiteSpace(image.Title) ? null : image.Title.Trim();
                var altText = InlineText.ToTitleText(alt).Trim();
                output.Add(new InlineImage(new PictureRef(url, null, ExtensionOf(url), title, null, null, fragment), altText.Length > 0 ? altText : title ?? string.Empty));
                return;
            }

            var reason = url.Length == 0 || HasScheme(url)
                ? "is not a local file and is never fetched"
                : "is inside a table cell, a heading, a caption, a line block or a link, where it is not placed";
            Report(DiagnosticCodes.UnsupportedImage, $"The image '{image.Url}' {reason}; it was replaced by its alternative text. Put a local image inside the text of a paragraph to draw it on the line.", _line, severity);

            // Keep the alternative text so the sentence still reads; without one, mark where the image was
            if (alt.Count == 0)
            {
                alt.Add(new TextRun("[image]"));
            }

            output.AddRange(alt);
        }

        /// <summary>
        ///     Applies the Pandoc attributes written after an image (<c>{width=50% height=2em alt=".."}</c>) to the inline
        ///     image before them, and reports the ones that nothing reads (<see cref="ReportUnknownPictureAttributes"/>); they
        ///     are dropped when the image was written as text.
        /// </summary>
        /// <param name="inlines">The converted inlines; the last one is the image when it has attributes.</param>
        /// <param name="attributeText">The attribute text with its braces.</param>
        private void ApplyImageAttributes(List<IInline> inlines, string attributeText)
        {
            if (inlines.Count == 0 || inlines[^1] is not InlineImage image)
            {
                return;
            }

            // Whatever is neither PrintMark's nor CanvasNet's is reported, as it is for a figure
            ReportUnknownPictureAttributes(attributeText, $"the image '{image.Picture.DisplayPath ?? image.Picture.Path}'", _line, fence: false, image.Picture.Extension);
            var attributes = ParseAttributes(attributeText);
            var picture = image.Picture with
            {
                Width = ReadSize(attributes, "width") ?? image.Picture.Width,
                Height = ReadSize(attributes, "height") ?? image.Picture.Height,
                Options = ReadPictureOptions(attributeText, image.Picture.Extension) ?? image.Picture.Options
            };
            inlines[^1] = image with
            {
                Picture = picture,
                Alt = attributes.TryGetValue("alt", out var alt) && alt.Length > 0 ? alt : image.Alt
            };
        }

        /// <summary>
        ///     Adds a link to an address or to a heading of the document, or the link text alone (with a diagnostic) when
        ///     the target cannot be followed.
        /// </summary>
        /// <param name="output">Receives the link or the fallback text.</param>
        /// <param name="address">The link target as written.</param>
        /// <param name="content">The link text.</param>
        private void AddLink(List<IInline> output, string address, List<IInline> content)
        {
            // Absolute web and mail addresses can be followed from a printed or archived PDF
            if (Uri.TryCreate(address, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto))
            {
                // A link with no text would be unreadable and inaccessible, so show the address itself
                if (content.Count == 0)
                {
                    content.Add(new TextRun(address));
                }

                output.Add(new Link(uri.AbsoluteUri, content));
                return;
            }

            // A relative address names a heading of the document, or a file that the document does not contain
            var failure = ResolveRelative(address, out var destination, out var url);
            if (failure is null)
            {
                if (content.Count == 0)
                {
                    AddText(content, address);
                }

                output.Add(destination is not null
                    ? new Link(string.Empty, content) { Destination = destination }
                    : new Link(url!, content));
                return;
            }

            Report(failure.Value.Code, failure.Value.Message, _line, failure.Value.Severity);

            // A link without text would vanish, so show the address as the text instead of losing it
            if (content.Count == 0)
            {
                AddText(output, address);
                return;
            }

            foreach (var inline in content)
            {
                if (inline is TextRun run)
                {
                    AddText(output, run.Text);
                }
                else
                {
                    output.Add(inline);
                }
            }
        }

        /// <summary>
        ///     Resolves a link target that is not an absolute web or mail address.
        /// </summary>
        /// <remarks>
        ///     A target is a heading of this file (<c>#anchor</c>), or a file, optionally with an anchor
        ///     (<c>other.md#anchor</c>, <c>../folder/other.md</c>), resolved against the folder of the file that holds the
        ///     link. A file of the document gives a destination; any other file, including one outside the project folder,
        ///     gives an absolute address when a base address is known: the path is resolved against it as a relative
        ///     reference, so <c>../</c> steps up from the base address. Only the address is made; the file is never opened.
        /// </remarks>
        /// <param name="address">The target as written.</param>
        /// <param name="destination">Receives the destination name for a target inside the document.</param>
        /// <param name="url">Receives the absolute address for a file outside the document.</param>
        /// <returns><see langword="null"/> when the target was resolved; otherwise the diagnostic to report.</returns>
        private (string Code, string Message, DiagnosticSeverity Severity)? ResolveRelative(string address, out string? destination, out string? url)
        {
            destination = null;
            url = null;

            // Strict mode makes every unresolved link an error: a target that cannot be linked (this one, a file outside the
            // document without a base address) as well as a heading that does not exist
            var severity = _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
            var unsupported = (DiagnosticCodes.UnsupportedLinkTarget,
                $"The link target '{address}' is not an absolute http, https, or mailto address, a heading, or a file of the document; the link text was written without a link.",
                severity);
            var trimmed = address.Trim();
            if (trimmed.Length == 0 || IsRootedOrSchemeTarget(trimmed))
            {
                return unsupported;
            }

            // Split "path?query#fragment"; the query means nothing in a file
            var hash = trimmed.IndexOf('#', StringComparison.Ordinal);
            var fragment = hash >= 0 ? DecodeUrl(trimmed[(hash + 1)..]) : string.Empty;
            var path = hash >= 0 ? trimmed[..hash] : trimmed;
            var query = path.IndexOf('?', StringComparison.Ordinal);
            path = DecodeUrl(query >= 0 ? path[..query] : path);

            // The decoded path is what is resolved, so it is checked again: a percent-encoded rooted path, drive letter,
            // or scheme (an encoded slash, backslash, or colon) is as unsupported as the same target written plainly
            if (path.Length > 0 && IsRootedOrSchemeTarget(path.Trim()))
            {
                return unsupported;
            }

            var targetSource = _source;
            if (path.Length > 0)
            {
                var folder = Project.ProjectPaths.FolderOf(_source);
                if (!Project.ProjectPaths.TryResolve(path, folder, folder, out var resolved, out _))
                {
                    return unsupported;
                }

                if (!_links.TryFindSource(resolved, out targetSource!))
                {
                    url = _links.MakeUrl(resolved, fragment);
                    if (url is not null)
                    {
                        return null;
                    }

                    // The message asks for a base address only when none is set; with one set the target itself cannot be
                    // addressed (for example the project folder itself, or a project folder above the file scope)
                    var message = LinkTargets.IsValidBaseUrl(_links.BaseUrl)
                        ? $"The link target '{address}' is not part of the document and has no address under the base address; the link text was written without a link."
                        : $"The link target '{address}' is not part of the document; set 'link-base-url' to link to files outside it. The link text was written without a link.";
                    return (DiagnosticCodes.UnsupportedLinkTarget, message, severity);
                }
            }

            if (!_anchors.TryGetValue(targetSource, out var table))
            {
                return (DiagnosticCodes.LinkTargetNotFound, $"The link target '{address}' has no headings to link to; the link text was written without a link.", severity);
            }

            if (fragment.Length == 0)
            {
                // A link to a file goes to its first heading
                destination = table.First;
                return destination is not null
                    ? null
                    : (DiagnosticCodes.LinkTargetNotFound, $"The file of the link target '{address}' has no heading to link to; the link text was written without a link.", severity);
            }

            if (table.TryFind(fragment, out var found))
            {
                destination = found;
                return null;
            }

            // Pandoc makes one document of all the input files, so the identifiers of their headings are one set: a link
            // that names no heading of its own file may name the one heading of another file that has the anchor. The
            // candidates are in document order, the order in which Pandoc would pick the first
            if (path.Length == 0 && _links.DocumentWide)
            {
                var candidates = new List<(string Source, string Destination)>();
                foreach (var name in _anchorOrder)
                {
                    if (!string.Equals(name, _source, StringComparison.Ordinal) && _anchors[name].TryFind(fragment, out var elsewhere))
                    {
                        candidates.Add((name, elsewhere));
                    }
                }

                if (candidates.Count == 1 || candidates.Count > 1 && _links.FirstAnchorWins)
                {
                    destination = candidates[0].Destination;
                    return null;
                }

                if (candidates.Count > 1)
                {
                    Report(
                        DiagnosticCodes.AmbiguousLinkTarget,
                        $"The link target '{address}' is not a heading of {targetSource} and is the anchor of headings in {candidates.Count} other files ({string.Join(", ", candidates.Select(candidate => candidate.Source))}), so it is not resolved; Pandoc would link to the one in {candidates[0].Source}. Write the link as '<file>{address}' to choose one or, for an imported Pandoc definition, set 'x-printmark: {{anchors: first}}'.",
                        _line,
                        severity);
                }
            }

            return (DiagnosticCodes.LinkTargetNotFound, $"The link target '{address}' does not name a heading of {targetSource}; the link text was written without a link.", severity);
        }

        /// <summary>
        ///     Returns the label of a footnote as the author wrote it, without the caret that Markdig keeps.
        /// </summary>
        /// <param name="label">The label as stored by Markdig (for example <c>^1</c>), or null when it has none.</param>
        /// <returns>The label without a leading caret (for example <c>1</c>); empty when there is no label.</returns>
        private static string LabelOf(string? label) => label?.TrimStart('^') ?? string.Empty;

        /// <summary>
        ///     The HTML elements that authors write as markup inside prose, in lower case. A tag of one of them is dropped and
        ///     its content kept (with a few mapped to PrintMark styles, see <see cref="ResolveHtmlTags"/>); a tag of any other
        ///     name is written as literal text.
        /// </summary>
        /// <remarks>
        ///     The list is the formatting, grouping, list, table, heading, and sectioning elements of HTML, including the
        ///     obsolete formatting elements that old Markdown still uses. It leaves out the elements whose names are
        ///     everyday words that authors use as placeholders in running text, such as <c>input</c>, <c>output</c>,
        ///     <c>source</c>, <c>title</c>, <c>data</c>, <c>label</c>, <c>link</c>, <c>form</c>, and <c>option</c>, and names
        ///     that are not HTML at all, such as <c>file</c>, <c>name</c>, or <c>path</c>. <c>wbr</c> is on the list and is
        ///     not reported: <see cref="ConvertHtmlTag"/> turns it into a break hint, and only a stray closing tag of it is
        ///     dropped like any other known tag.
        /// </remarks>
        private static readonly HashSet<string> KnownHtmlElements = new(StringComparer.Ordinal)
        {
            "a", "abbr", "acronym", "address", "article", "aside", "b", "bdi", "bdo", "big", "blockquote", "br", "caption",
            "center", "cite", "code", "dd", "del", "details", "dfn", "div", "dl", "dt", "em", "figcaption", "figure", "font",
            "footer", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "i", "img", "ins", "kbd", "li", "main", "mark", "nav",
            "ol", "p", "pre", "q", "rp", "rt", "ruby", "s", "samp", "section", "small", "span", "strike", "strong", "sub",
            "summary", "sup", "table", "tbody", "td", "tfoot", "th", "thead", "tr", "tt", "u", "ul", "var", "wbr"
        };

        /// <summary>
        ///     An opening or closing tag of a known HTML element between the conversion of the inlines of a container and the
        ///     pairing of the tags in <see cref="ResolveHtmlTags"/>; it never leaves the parser.
        /// </summary>
        /// <param name="Name">The lower case element name.</param>
        /// <param name="Closing">Whether it is a closing tag.</param>
        /// <param name="Tag">The tag as written, for the message when it is dropped.</param>
        /// <param name="Line">The source line of the tag.</param>
        /// <param name="Reported">Whether the tag was already reported when it was read (it is not for the elements of
        /// <see cref="DrawnHtmlElements"/>, which are reported only when pairing fails and the tag is dropped).</param>
        private sealed record HtmlTagMarker(string Name, bool Closing, string Tag, int Line, bool Reported) : IInline
        {
            /// <inheritdoc/>
            public string PlainText => string.Empty;
        }

        /// <summary>
        ///     Converts an inline HTML tag: <c>&lt;wbr&gt;</c> becomes a break hint (a zero-width space, not reported), the
        ///     tag of any other known element is dropped (a line break becomes a hard break, and the tags of bold, italic,
        ///     strikethrough, superscript, subscript, and code are paired later), and any other tag is written as literal
        ///     text. Both of the last two are reported as <see cref="DiagnosticCodes.UnsupportedInlineHtml"/>, except the tags
        ///     of <see cref="DrawnHtmlElements"/>, which are drawn and reported only if the pairing drops them.
        /// </summary>
        /// <param name="tag">The tag as written, such as <c>&lt;b&gt;</c> or <c>&lt;br/&gt;</c>.</param>
        /// <param name="output">Receives the converted inline.</param>
        private void ConvertHtmlTag(string tag, List<IInline> output)
        {
            if (!TryReadHtmlTag(tag, out var name, out var closing) || !KnownHtmlElements.Contains(name))
            {
                // An unknown name such as <file> is almost always a placeholder that the author meant to show, and dropping it
                // silently changes the sentence: keep it as typed, and say so
                Report(DiagnosticCodes.UnsupportedInlineHtml, $"The inline HTML '{tag}' is not a known HTML element and is not rendered; it was written as text.", _line);
                AddText(output, tag);
                return;
            }

            if (name == "wbr" && !closing)
            {
                // <wbr> is a legitimate break opportunity, not an unsupported construct: it is the zero-width space, the
                // break hint that the line breaker already honors, so nothing is reported
                AddText(output, "\u200B");
                return;
            }

            // The elements that are drawn (superscript, subscript, strikethrough) are not reported here: the pairing reports
            // only the tag that it really drops. Every other known tag keeps its report
            var drawn = DrawnHtmlElements.Contains(name);
            if (!drawn)
            {
                Report(DiagnosticCodes.UnsupportedInlineHtml, $"The inline HTML '{tag}' is not interpreted; its meaning was applied where PrintMark has an equivalent (line break, bold, italic, strikethrough, code), otherwise the tag was dropped and its text kept.", _line);
            }

            if (name == "br")
            {
                if (!closing)
                {
                    output.Add(new HardBreak());
                }

                return;
            }

            output.Add(new HtmlTagMarker(name, closing, tag, _line, !drawn));
        }

        /// <summary>
        ///     The HTML elements that PrintMark draws (superscript, subscript, and strikethrough) and therefore does not
        ///     report with <see cref="DiagnosticCodes.UnsupportedInlineHtml"/> when their tags pair; an unpaired tag of one of
        ///     them is dropped and is reported.
        /// </summary>
        private static readonly HashSet<string> DrawnHtmlElements = new(StringComparer.Ordinal)
        {
            "sup", "sub", "del", "s", "strike"
        };

        /// <summary>
        ///     Reads the element name of an inline HTML tag.
        /// </summary>
        /// <param name="tag">The tag as written.</param>
        /// <param name="name">Receives the lower case name.</param>
        /// <param name="closing">Receives whether it is a closing tag.</param>
        /// <returns><see langword="true"/> when the tag starts with <c>&lt;</c>, an optional slash, and an element name.</returns>
        private static bool TryReadHtmlTag(string tag, out string name, out bool closing)
        {
            name = string.Empty;
            closing = false;
            var i = 1;
            if (tag.Length < 3 || tag[0] != '<')
            {
                return false;
            }

            if (tag[i] == '/')
            {
                closing = true;
                i++;
            }

            var start = i;
            while (i < tag.Length && (char.IsAsciiLetterOrDigit(tag[i]) || tag[i] == '-'))
            {
                i++;
            }

            if (i == start || !char.IsAsciiLetter(tag[start]))
            {
                return false;
            }

            name = tag[start..i].ToLowerInvariant();
            return true;
        }

        /// <summary>
        ///     Pairs the tags of known HTML elements in a converted inline list: <c>b</c> and <c>strong</c> become bold,
        ///     <c>i</c>, <c>em</c>, <c>cite</c>, <c>dfn</c>, and <c>var</c> italic, <c>s</c>, <c>strike</c>, and <c>del</c>
        ///     strikethrough, <c>sup</c> superscript, <c>sub</c> subscript (nothing in a script is read as white space or
        ///     changed, unlike <c>^x^</c>), and <c>code</c>, <c>kbd</c>, <c>samp</c>, and <c>tt</c> code; every other tag, and a
        ///     tag without its partner, is dropped and the content kept. A dropped tag that was not reported when it was read
        ///     (see <see cref="DrawnHtmlElements"/>) is reported here.
        /// </summary>
        /// <param name="items">The converted inlines of one container.</param>
        /// <returns>The list without tag markers; the same list when it had none.</returns>
        private List<IInline> ResolveHtmlTags(List<IInline> items)
        {
            if (!items.Exists(item => item is HtmlTagMarker))
            {
                return items;
            }

            var result = new List<IInline>();
            ResolveHtmlRange(items, 0, items.Count, result);
            return result;
        }

        /// <summary>
        ///     Resolves the tag markers of a range of a list, appending the result.
        /// </summary>
        /// <param name="items">The list.</param>
        /// <param name="from">The index of the first item.</param>
        /// <param name="to">The index after the last item.</param>
        /// <param name="output">Receives the inlines without markers.</param>
        private void ResolveHtmlRange(List<IInline> items, int from, int to, List<IInline> output)
        {
            var i = from;
            while (i < to)
            {
                var item = items[i];
                if (item is not HtmlTagMarker marker)
                {
                    if (item is TextRun run)
                    {
                        AddText(output, run.Text);
                    }
                    else
                    {
                        output.Add(item);
                    }

                    i++;
                    continue;
                }

                var close = marker.Closing || !IsStyleElement(marker.Name) ? -1 : FindClosingTag(items, i, to, marker.Name);
                if (close < 0)
                {
                    // Dropped: a tag without formatting, a closing tag, or an opening tag that nothing closes
                    if (!marker.Reported)
                    {
                        var missing = marker.Closing ? "opening" : "closing";
                        Report(DiagnosticCodes.UnsupportedInlineHtml, $"The inline HTML '{marker.Tag}' has no matching {missing} tag, so it was dropped and its text kept.", marker.Line);
                    }

                    i++;
                    continue;
                }

                var content = new List<IInline>();
                ResolveHtmlRange(items, i + 1, close, content);
                if (content.Count > 0)
                {
                    output.Add(Style(marker.Name, content));
                }

                i = close + 1;
            }
        }

        /// <summary>
        ///     Tells whether PrintMark has a style for the tags of an element.
        /// </summary>
        /// <param name="name">The lower case element name.</param>
        /// <returns><see langword="true"/> for bold, italic, strikethrough, superscript, subscript, and code elements.</returns>
        private static bool IsStyleElement(string name) =>
            name is "b" or "strong" or "i" or "em" or "cite" or "dfn" or "var" or "s" or "strike" or "del" or "sup" or "sub" or "code" or "kbd" or "samp" or "tt";

        /// <summary>
        ///     Finds the closing tag that belongs to an opening tag, skipping the pairs of the same element inside it.
        /// </summary>
        /// <param name="items">The list.</param>
        /// <param name="open">The index of the opening tag.</param>
        /// <param name="to">The index after the last item to look at.</param>
        /// <param name="name">The element name.</param>
        /// <returns>The index of the closing tag, or -1 when there is none.</returns>
        private static int FindClosingTag(List<IInline> items, int open, int to, string name)
        {
            var depth = 0;
            for (var j = open + 1; j < to; j++)
            {
                if (items[j] is not HtmlTagMarker other || other.Name != name)
                {
                    continue;
                }

                if (!other.Closing)
                {
                    depth++;
                }
                else if (depth == 0)
                {
                    return j;
                }
                else
                {
                    depth--;
                }
            }

            return -1;
        }

        /// <summary>
        ///     Makes the inline that an element with a style stands for.
        /// </summary>
        /// <param name="name">The lower case element name; one for which <see cref="IsStyleElement"/> is true.</param>
        /// <param name="content">The content between the tags.</param>
        /// <returns>The bold, italic, strikethrough, superscript, subscript, or code inline.</returns>
        private static IInline Style(string name, List<IInline> content) => name switch
        {
            "b" or "strong" => new Strong(content),
            "i" or "em" or "cite" or "dfn" or "var" => new Emphasis(content),
            "s" or "strike" or "del" => new Strikethrough(content),
            "sup" => new Superscript(content),
            "sub" => new Subscript(content),
            _ => new CodeSpan(InlineText.ToPlainText(content))
        };

        /// <summary>
        ///     Appends text to an inline list, merging it into a preceding text run so layout sees whole runs.
        /// </summary>
        /// <param name="output">The list to append to.</param>
        /// <param name="text">The text to append; ignored when empty.</param>
        private static void AddText(List<IInline> output, string text)
        {
            if (text.Length == 0)
            {
                return;
            }

            if (output.Count > 0 && output[^1] is TextRun previous)
            {
                output[^1] = new TextRun(previous.Text + text);
            }
            else
            {
                output.Add(new TextRun(text));
            }
        }

        /// <summary>
        ///     Derives a document-unique heading identifier from the heading text.
        /// </summary>
        /// <remarks>
        ///     The base identifier is the GitHub slug of <see cref="AnchorSlug"/> (lower case; letters, digits, marks,
        ///     underscores, and hyphens kept; spaces become hyphens, runs of hyphens are preserved; other punctuation is
        ///     dropped), so the identifier and the anchor that links use are made by one algorithm. A heading without
        ///     any of those gets the base identifier <c>heading</c>. A repeated identifier gets a numeric suffix.
        /// </remarks>
        /// <param name="content">The heading content.</param>
        /// <returns>The identifier; never empty.</returns>
        private string MakeId(IReadOnlyList<IInline> content)
        {
            // Every heading needs an identifier, also one made only of punctuation or without text (the slug is then "heading")
            var slug = AnchorSlug.Slug(InlineText.ToPlainText(content));

            // Make the identifier unique by appending the first free counter
            var candidate = slug;
            var counter = 0;
            while (!_usedIds.Add(candidate))
            {
                counter++;
                candidate = slug + "-" + counter.ToString(CultureInfo.InvariantCulture);
            }

            return candidate;
        }

        /// <summary>
        ///     Records a diagnostic against the current source; a warning unless another severity is given.
        /// </summary>
        /// <param name="code">The stable diagnostic code.</param>
        /// <param name="message">The human-readable message.</param>
        /// <param name="line">The one-based line the diagnostic refers to.</param>
        /// <param name="severity">The severity.</param>
        private void Report(string code, string message, int line, DiagnosticSeverity severity = DiagnosticSeverity.Warning) =>
            _diagnostics.Add(new Diagnostic(severity, code, message, _source, line));

        /// <summary>
        ///     Reduces HTML source to its text: tags are removed, entities decoded, and whitespace collapsed.
        /// </summary>
        /// <param name="html">The HTML source.</param>
        /// <returns>The visible text; empty when the markup holds none.</returns>
        private static string StripTags(string html)
        {
            // Remove everything between angle brackets, replacing each tag by a space so adjacent words stay apart
            // A greater-than sign inside a quoted attribute value (title="a > b") does not end the tag
            var builder = new StringBuilder(html.Length);
            var inTag = false;
            var quote = '\0';
            foreach (var character in html)
            {
                if (!inTag)
                {
                    if (character == '<')
                    {
                        inTag = true;
                        builder.Append(' ');
                    }
                    else
                    {
                        builder.Append(character);
                    }
                }
                else if (quote != '\0')
                {
                    // Inside a quoted attribute value only the closing quote matters
                    if (character == quote)
                    {
                        quote = '\0';
                    }
                }
                else if (character is '"' or '\'')
                {
                    quote = character;
                }
                else if (character == '>')
                {
                    inTag = false;
                }
            }

            var decoded = WebUtility.HtmlDecode(builder.ToString());
            return string.Join(' ', decoded.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
