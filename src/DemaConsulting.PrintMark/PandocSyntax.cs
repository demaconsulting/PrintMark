using Markdig;
using Markdig.Extensions.DefinitionLists;
using Markdig.Extensions.Footnotes;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Parsers.Inlines;
using Markdig.Syntax;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The Markdig extension that adds the Pandoc syntax Markdig lacks: the caption-aware definition lists, the inline note,
///     the numbered cross-references, and TeX math between dollar signs.
/// </summary>
/// <remarks>
///     <para>
///         Pandoc writes the caption of a table as a paragraph that starts with a colon (<c>: Caption {#tbl:id}</c>), before
///         or after the table, and a definition as a line that starts with a colon after its term. Markdig's definition list
///         parser takes every colon line that follows a paragraph, so with definition lists on, the caption of a pipe table
///         would swallow the table as the term of a definition. The extension replaces that parser by
///         <see cref="CaptionAwareDefinitionListParser"/>, which leaves the colon lines that belong to a table alone.
///     </para>
///     <para>
///         Pandoc also writes a footnote in the text as <c>^[the note]</c>, which Markdig does not know; the extension adds
///         <see cref="InlineNoteParser"/> for it. Two references side by side (<c>[^a][^b]</c>) are read by Markdig as a
///         reference link whose label is the second one, which drops the first note; <see cref="AdjacentFootnoteParser"/>
///         closes the first reference on its own.
///     </para>
///     <para>
///         The extension holds no state and is thread-safe.
///     </para>
/// </remarks>
internal sealed class PandocSyntaxExtension : IMarkdownExtension
{
    /// <summary>
    ///     Whether the dollar signs of TeX math are read (<see cref="TexMathParser"/>).
    /// </summary>
    private readonly bool _math;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PandocSyntaxExtension"/> class with TeX math switched on.
    /// </summary>
    public PandocSyntaxExtension()
        : this(true)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PandocSyntaxExtension"/> class.
    /// </summary>
    /// <param name="math">Whether <c>$...$</c> and <c>$$...$$</c> are read as TeX math; when <see langword="false"/> the dollar signs are plain text (the metadata key <c>canvasnet-math: false</c>).</param>
    public PandocSyntaxExtension(bool math)
    {
        _math = math;
    }

    /// <summary>
    ///     Replaces the definition list parser of the pipeline by the caption-aware one.
    /// </summary>
    /// <remarks>
    ///     The extension must be added after Markdig's definition list extension, which registers the parser that is
    ///     replaced; the replacement keeps the place of the parser in the pipeline, so the order of the parsers does not
    ///     change.
    /// </remarks>
    /// <param name="pipeline">The pipeline under construction. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pipeline"/> is null.</exception>
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        // Without the definition list parser there is nothing to make aware, so a pipeline without it stays as it is
        if (pipeline.BlockParsers.FindExact<DefinitionListParser>() is not null)
        {
            pipeline.BlockParsers.Replace<DefinitionListParser>(new CaptionAwareDefinitionListParser());
        }

        // The inline note must see the caret before the emphasis parser, which would take it for a superscript marker
        if (pipeline.InlineParsers.FindExact<InlineNoteParser>() is null)
        {
            pipeline.InlineParsers.Insert(0, new InlineNoteParser());
        }

        // Two footnote references side by side are two references, not a reference link with a label
        if (pipeline.InlineParsers.FindExact<AdjacentFootnoteParser>() is null
            && pipeline.InlineParsers.FindExact<LinkInlineParser>() is { } links
            && pipeline.BlockParsers.FindExact<FootnoteParser>() is not null)
        {
            pipeline.InlineParsers.Insert(0, new AdjacentFootnoteParser(links));
        }

        // A reference such as @fig:boot or [@fig:a; @fig:b] is read before the link parser takes the bracket
        if (pipeline.InlineParsers.FindExact<CrossReferenceParser>() is null)
        {
            pipeline.InlineParsers.Insert(0, new CrossReferenceParser());
        }

        // TeX math between dollar signs is read before the emphasis parser can take the underscores and stars inside it
        if (_math && pipeline.InlineParsers.FindExact<TexMathParser>() is null)
        {
            pipeline.InlineParsers.Insert(0, new TexMathParser());
        }
    }

    /// <summary>
    ///     Does nothing: the extension changes how text is parsed and adds nothing to a renderer.
    /// </summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="renderer">The renderer.</param>
    public void Setup(MarkdownPipeline pipeline, Markdig.Renderers.IMarkdownRenderer renderer)
    {
        // Parsing only: PrintMark never renders through Markdig
    }
}

/// <summary>
///     Markdig's definition list parser, except that a colon line that is the caption of a table is not a definition.
/// </summary>
/// <remarks>
///     <para>
///         A colon line (<c>: text</c>) is the caption of a table, and so a paragraph, in two places: directly after a
///         pipe table (the lines before it are a header row and a delimiter row, and a table is never a term), and
///         before a table (a blank line, the table, and nothing else between). A colon line right under a paragraph
///         with no blank line between them stays a definition, and so does any other colon line that follows a
///         paragraph, which is what Pandoc does too.
///     </para>
///     <para>
///         A table that follows the caption can only be recognized by reading ahead in the text of the document, because
///         Markdig opens blocks one line at a time; the lines are read from the text of the current line, which is the
///         whole text of the document.
///     </para>
/// </remarks>
internal sealed class CaptionAwareDefinitionListParser : DefinitionListParser
{
    /// <summary>
    ///     Tries to open a definition, declining when the colon line is the caption of a table.
    /// </summary>
    /// <param name="processor">The block processor positioned at the first character of the line. Must not be null.</param>
    /// <returns>
    ///     <see cref="BlockState.None"/> when the line is not a definition (so the paragraph parser reads it as the caption
    ///     paragraph), otherwise what Markdig's parser decides.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="processor"/> is null.</exception>
    public override BlockState TryOpen(BlockProcessor processor)
    {
        ArgumentNullException.ThrowIfNull(processor);

        // Only the colon marker can be a caption; the tilde marker of a definition never starts one
        if (processor.CurrentChar == ':' && processor.LastBlock is ParagraphBlock previous && IsTableCaption(processor, previous))
        {
            return BlockState.None;
        }

        return base.TryOpen(processor);
    }

    /// <summary>
    ///     Decides whether a colon line that follows a paragraph is the caption of a table.
    /// </summary>
    /// <param name="processor">The block processor at the colon line.</param>
    /// <param name="previous">The paragraph that the colon line follows (it is still open when no blank line came between them).</param>
    /// <returns><see langword="true"/> when the colon line belongs to a table.</returns>
    private static bool IsTableCaption(BlockProcessor processor, ParagraphBlock previous)
    {
        // After a pipe table the colon line is its caption, however the two are separated (with no blank line it stays
        // what it always was: part of the table paragraph)
        if (HoldsPipeTable(previous))
        {
            return true;
        }

        // Before a table the caption needs a blank line above it, or it would be the definition of the line above: the
        // colon line is on the line after the paragraph when no blank line came between them
        var adjacent = processor.LineIndex == previous.Line + previous.Lines.Count;
        return !adjacent && TableFollows(processor.Line);
    }

    /// <summary>
    ///     Determines whether a paragraph is the text of a pipe table: a header row and a delimiter row at least.
    /// </summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <returns><see langword="true"/> when the second line of the paragraph is a pipe table delimiter row.</returns>
    private static bool HoldsPipeTable(ParagraphBlock paragraph)
    {
        var lines = paragraph.Lines;
        return lines.Count >= 2
            && lines.Lines[0].Slice.ToString().Contains('|', StringComparison.Ordinal)
            && IsDelimiterRow(lines.Lines[1].Slice.ToString());
    }

    /// <summary>
    ///     Determines whether a line is the delimiter row of a pipe table: pipes, dashes, colons, and spaces only, with
    ///     at least one pipe and one dash.
    /// </summary>
    /// <param name="line">The text of the line.</param>
    /// <returns><see langword="true"/> for a delimiter row such as <c>|---|:--:|</c>.</returns>
    private static bool IsDelimiterRow(string line)
    {
        var pipes = false;
        var dashes = false;
        foreach (var c in line)
        {
            switch (c)
            {
                case '|':
                    pipes = true;
                    break;
                case '-':
                    dashes = true;
                    break;
                case ':' or ' ' or '\t' or '\r':
                    break;
                default:
                    return false;
            }
        }

        return pipes && dashes;
    }

    /// <summary>
    ///     Determines whether the lines that follow the caption paragraph that starts at a line begin a table.
    /// </summary>
    /// <remarks>
    ///     The rest of the caption paragraph is skipped, then the blank lines; a table starts with a grid table border
    ///     (<c>+---</c> or <c>+===</c>) or with a row that has a pipe and is followed by a pipe delimiter row. Nothing but
    ///     blank lines may come between the caption and the table, so a caption with text between it and a table is not
    ///     recognized.
    /// </remarks>
    /// <param name="current">The slice of the current line, whose text is the text of the document.</param>
    /// <returns><see langword="true"/> when a table follows.</returns>
    private static bool TableFollows(StringSlice current)
    {
        // The text is the whole document: continue after the end of the current line
        var text = current.Text;
        var index = current.End + 1;
        if (text is null || index >= text.Length)
        {
            return false;
        }

        // Step over the line ending of the current line, then skip the caption lines that follow the first one up to the
        // blank line, and then the blank lines
        if (text[index] == '\r')
        {
            index++;
        }

        if (index < text.Length && text[index] == '\n')
        {
            index++;
        }

        var line = ReadLine(text, ref index);
        while (line is not null && !string.IsNullOrWhiteSpace(line))
        {
            line = ReadLine(text, ref index);
        }

        while (line is not null && string.IsNullOrWhiteSpace(line))
        {
            line = ReadLine(text, ref index);
        }

        if (line is null)
        {
            return false;
        }

        var first = line.TrimStart();
        if (first.StartsWith("+-", StringComparison.Ordinal) || first.StartsWith("+=", StringComparison.Ordinal))
        {
            return true;
        }

        return line.Contains('|', StringComparison.Ordinal) && ReadLine(text, ref index) is { } second && IsDelimiterRow(second);
    }

    /// <summary>
    ///     Reads the next line of a text and moves past its line ending.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The start of the line; receives the start of the next line.</param>
    /// <returns>The line without its line ending, or <see langword="null"/> at the end of the text.</returns>
    private static string? ReadLine(string text, ref int index)
    {
        if (index >= text.Length)
        {
            return null;
        }

        var start = index;
        while (index < text.Length && text[index] is not ('\r' or '\n'))
        {
            index++;
        }

        var line = text[start..index];
        if (index < text.Length && text[index] == '\r')
        {
            index++;
        }

        if (index < text.Length && text[index] == '\n')
        {
            index++;
        }

        return line;
    }
}

/// <summary>
///     A Pandoc inline note (<c>^[the note]</c>) as Markdig's syntax tree holds it: the raw text between the brackets, which
///     the converter parses again as the content of the note.
/// </summary>
internal sealed class InlineNote : Markdig.Syntax.Inlines.LeafInline
{
    /// <summary>
    ///     Gets or sets the text between the brackets, as written (with its escapes and line ends).
    /// </summary>
    public string Content { get; set; } = string.Empty;
}

/// <summary>
///     Recognizes a Pandoc inline note: a caret and a bracketed text, <c>^[...]</c>.
/// </summary>
/// <remarks>
///     <para>
///         The brackets may nest (<c>^[see [the list] below]</c>); a backslash escapes the next character, and a code span
///         is skipped as a whole, so that a bracket inside code or behind a backslash does not count. A caret that is not
///         followed by an opening bracket, or an opening bracket that never closes, is not a note: the parser declines and
///         the caret is read as it was before (the marker of a superscript, or text).
///     </para>
///     <para>
///         The parser holds no state and is thread-safe.
///     </para>
/// </remarks>
internal sealed class InlineNoteParser : Markdig.Parsers.InlineParser
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="InlineNoteParser"/> class, which reacts to the caret.
    /// </summary>
    public InlineNoteParser()
    {
        OpeningCharacters = ['^'];
    }

    /// <summary>
    ///     Tries to read an inline note at the caret.
    /// </summary>
    /// <param name="processor">The inline processor. Must not be null.</param>
    /// <param name="slice">The text, positioned at the caret; moved past the note when one was read.</param>
    /// <returns><see langword="true"/> when a note was read.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="processor"/> is null.</exception>
    public override bool Match(Markdig.Parsers.InlineProcessor processor, ref StringSlice slice)
    {
        ArgumentNullException.ThrowIfNull(processor);

        var text = slice.Text;
        var start = slice.Start;
        if (text is null || slice.CurrentChar != '^' || slice.PeekChar() != '[')
        {
            return false;
        }

        var close = FindClose(text, start + 2, slice.End);
        if (close < 0)
        {
            return false;
        }

        var position = processor.GetSourcePosition(start, out var line, out var column);
        processor.Inline = new InlineNote
        {
            Content = text.Substring(start + 2, close - (start + 2)),
            Line = line,
            Column = column,
            Span = new SourceSpan(position, processor.GetSourcePosition(close))
        };
        slice.Start = close + 1;
        return true;
    }

    /// <summary>
    ///     Finds the bracket that closes a note.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="from">The index after the opening bracket.</param>
    /// <param name="last">The index of the last character that belongs to the paragraph.</param>
    /// <returns>The index of the closing bracket, or -1 when the note is never closed.</returns>
    private static int FindClose(string text, int from, int last)
    {
        var depth = 1;
        var index = from;
        while (index <= last)
        {
            switch (text[index])
            {
                case '\\':
                    // An escaped character never opens or closes anything
                    index += 2;
                    continue;
                case '`':
                    index = SkipCodeSpan(text, index, last);
                    continue;
                case '[':
                    depth++;
                    break;
                case ']':
                    depth--;
                    if (depth == 0)
                    {
                        return index;
                    }

                    break;
            }

            index++;
        }

        return -1;
    }

    /// <summary>
    ///     Steps over a code span that starts at a backtick; a run of backticks that is never closed is only text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of the first backtick.</param>
    /// <param name="last">The index of the last character that belongs to the paragraph.</param>
    /// <returns>The index after the code span, or after the opening run when it has no end.</returns>
    private static int SkipCodeSpan(string text, int start, int last)
    {
        var length = 0;
        while (start + length <= last && text[start + length] == '`')
        {
            length++;
        }

        var index = start + length;
        while (index <= last)
        {
            if (text[index] != '`')
            {
                index++;
                continue;
            }

            var run = 0;
            while (index + run <= last && text[index + run] == '`')
            {
                run++;
            }

            if (run == length)
            {
                return index + run;
            }

            index += run;
        }

        return start + length;
    }
}

/// <summary>
///     Reads the first of two footnote references that stand side by side (<c>[^a][^b]</c>) as a reference on its own.
/// </summary>
/// <remarks>
///     <para>
///         CommonMark reads <c>[text][label]</c> as a reference link, and Markdig's footnotes are link reference
///         definitions, so <c>[^a][^b]</c> becomes one reference to <c>b</c> and the first note is lost. Pandoc reads two
///         footnotes. The parser reacts to the closing bracket of a reference to a defined footnote that is directly
///         followed by <c>[^</c> and lets the link parser of Markdig close that bracket as if the text ended there, which
///         makes it the shortcut reference that it is; every other bracket is left to the link parser.
///     </para>
///     <para>
///         The parser holds no state of its own beyond the link parser it hands over to and is thread-safe when that is.
///     </para>
/// </remarks>
internal sealed class AdjacentFootnoteParser : Markdig.Parsers.InlineParser
{
    /// <summary>
    ///     The link parser of the pipeline, which closes the bracket.
    /// </summary>
    private readonly LinkInlineParser _links;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AdjacentFootnoteParser"/> class, which reacts to the closing bracket.
    /// </summary>
    /// <param name="links">The link parser of the pipeline. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="links"/> is null.</exception>
    public AdjacentFootnoteParser(LinkInlineParser links)
    {
        ArgumentNullException.ThrowIfNull(links);

        _links = links;
        OpeningCharacters = [']'];
    }

    /// <summary>
    ///     Tries to close the bracket of a footnote reference that is followed by another one.
    /// </summary>
    /// <param name="processor">The inline processor. Must not be null.</param>
    /// <param name="slice">The text, positioned at the closing bracket; moved past it when the bracket was closed.</param>
    /// <returns><see langword="true"/> when the bracket was closed here; <see langword="false"/> to leave it to the link parser.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="processor"/> is null.</exception>
    public override bool Match(Markdig.Parsers.InlineProcessor processor, ref StringSlice slice)
    {
        ArgumentNullException.ThrowIfNull(processor);

        var text = slice.Text;
        var close = slice.Start;
        if (text is null || slice.CurrentChar != ']' || slice.PeekChar() != '[' || slice.PeekChar(2) != '^')
        {
            return false;
        }

        // The label of the reference that the bracket closes: the caret and the text back to the opening bracket
        var open = close - 1;
        while (open >= 0 && text[open] is not ('[' or ']' or ' ' or '\t' or '\r' or '\n'))
        {
            open--;
        }

        if (open < 0 || text[open] != '[' || open + 1 >= close || text[open + 1] != '^')
        {
            return false;
        }

        if (!processor.Document.TryGetLinkReferenceDefinition(text.Substring(open + 1, close - open - 1), out var definition)
            || definition is not FootnoteLinkReferenceDefinition)
        {
            return false;
        }

        // Hand the bracket to the link parser with the text cut off after it, so that it cannot see the next bracket
        var end = slice.End;
        slice.End = close;
        try
        {
            return _links.Match(processor, ref slice);
        }
        finally
        {
            slice.End = end;
        }
    }
}

/// <summary>
///     A numbered cross-reference as Markdig's syntax tree holds it: the references read from <c>@fig:boot</c> or from a
///     bracket group such as <c>[@fig:a; @fig:b]</c>.
/// </summary>
internal sealed class CrossReferenceNode : Markdig.Syntax.Inlines.LeafInline
{
    /// <summary>
    ///     Gets or sets the references, in the order written.
    /// </summary>
    public IReadOnlyList<ReferenceItem> Items { get; set; } = [];

    /// <summary>
    ///     Gets or sets the text of the reference as it was written, with its brackets.
    /// </summary>
    public string Text { get; set; } = string.Empty;
}

/// <summary>
///     Recognizes the numbered cross-references of pandoc-crossref: <c>@fig:id</c>, <c>@tbl:id</c>, <c>@sec:id</c>,
///     <c>@eq:id</c>, and <c>@lst:id</c>, and the bracket group of them.
/// </summary>
/// <remarks>
///     <para>
///         The forms are a bare reference (<c>@fig:boot</c>), a capitalized prefix (<c>@Fig:boot</c>), and a bracket group
///         of references separated by semicolons (<c>[@fig:a; @fig:b]</c>) in which each reference may have no prefix
///         (<c>-@fig:a</c>), a prefix of its own (<c>Panel @fig:a</c>), or the suffix <c>, page</c> that asks for the page
///         too (a form of PrintMark; pandoc-crossref has none).
///     </para>
///     <para>
///         Only the five prefixes make a reference. Any other <c>@word</c>, a citation such as <c>[@smith2020]</c>, an
///         e-mail address (the at sign after a letter, a digit, or an underscore), and a bracket that is a link or a
///         footnote reference are left as they were: the parser declines and Markdig reads the characters as before. A
///         bracket group needs every one of its references to be well formed, or it is not a reference.
///     </para>
///     <para>
///         The parser holds no state and is thread-safe.
///     </para>
/// </remarks>
internal sealed class CrossReferenceParser : Markdig.Parsers.InlineParser
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="CrossReferenceParser"/> class, which reacts to the at sign and the
    ///     opening bracket.
    /// </summary>
    public CrossReferenceParser()
    {
        OpeningCharacters = ['@', '['];
    }

    /// <summary>
    ///     Tries to read a cross-reference at the at sign or the bracket.
    /// </summary>
    /// <param name="processor">The inline processor. Must not be null.</param>
    /// <param name="slice">The text, positioned at the first character; moved past the reference when one was read.</param>
    /// <returns><see langword="true"/> when a reference was read.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="processor"/> is null.</exception>
    public override bool Match(Markdig.Parsers.InlineProcessor processor, ref StringSlice slice)
    {
        ArgumentNullException.ThrowIfNull(processor);

        var text = slice.Text;
        var start = slice.Start;
        if (text is null)
        {
            return false;
        }

        IReadOnlyList<ReferenceItem> items;
        int end;
        if (slice.CurrentChar == '@')
        {
            // An at sign after a word character belongs to an address (user@host)
            if (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_'))
            {
                return false;
            }

            if (!TryReadReference(text, start, slice.End, suppress: false, out var single, out end))
            {
                return false;
            }

            items = [single];
        }
        else if (!TryReadGroup(text, start, slice.End, out items, out end))
        {
            return false;
        }

        var position = processor.GetSourcePosition(start, out var line, out var column);
        processor.Inline = new CrossReferenceNode
        {
            Items = items,
            Text = text.Substring(start, end - start),
            Line = line,
            Column = column,
            Span = new SourceSpan(position, processor.GetSourcePosition(end - 1))
        };
        slice.Start = end;
        return true;
    }

    /// <summary>
    ///     Reads a bracket group of references.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="open">The index of the opening bracket.</param>
    /// <param name="last">The index of the last character that belongs to the paragraph.</param>
    /// <param name="items">Receives the references.</param>
    /// <param name="end">Receives the index after the closing bracket.</param>
    /// <returns><see langword="true"/> when the bracket is a group of well-formed references that is not the label of a link.</returns>
    internal static bool TryReadGroup(string text, int open, int last, out IReadOnlyList<ReferenceItem> items, out int end)
    {
        items = [];
        end = open;
        var close = open + 1;
        while (close <= last && text[close] != ']')
        {
            if (text[close] == '[')
            {
                return false;
            }

            close++;
        }

        // A link or a reference link has more behind the bracket; so does a span with attributes
        if (close > last || (close < last && text[close + 1] is '(' or '[' or '{'))
        {
            return false;
        }

        var result = new List<ReferenceItem>();
        foreach (var segment in text.Substring(open + 1, close - open - 1).Split(';'))
        {
            if (!TryReadCite(segment.Trim(), out var item))
            {
                return false;
            }

            result.Add(item);
        }

        items = result;
        end = close + 1;
        return result.Count > 0;
    }

    /// <summary>
    ///     Reads one reference of a bracket group: an optional prefix text, an optional minus sign, the reference, and an
    ///     optional suffix <c>, page</c>.
    /// </summary>
    /// <param name="segment">The trimmed text between two semicolons.</param>
    /// <param name="item">Receives the reference.</param>
    /// <returns><see langword="true"/> when the whole segment is a reference.</returns>
    private static bool TryReadCite(string segment, out ReferenceItem item)
    {
        item = null!;
        var at = segment.IndexOf('@', StringComparison.Ordinal);
        if (at < 0)
        {
            return false;
        }

        var suppress = at > 0 && segment[at - 1] == '-';
        var prefixEnd = suppress ? at - 1 : at;

        // A prefix text has to stand apart from the reference
        var prefix = segment[..prefixEnd];
        if (prefix.Length > 0 && !char.IsWhiteSpace(prefix[^1]))
        {
            return false;
        }

        prefix = prefix.Trim();
        if (!TryReadReference(segment, at, segment.Length - 1, suppress, out var read, out var end))
        {
            return false;
        }

        // Nothing may follow but the suffix that asks for the page
        var rest = segment[end..].Trim();
        var page = false;
        if (rest.Length > 0)
        {
            if (!rest.StartsWith(',') || !rest[1..].Trim().Equals("page", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            page = true;
        }

        item = read with { Prefix = prefix.Length > 0 ? prefix : null, Page = page };
        return true;
    }

    /// <summary>
    ///     Reads <c>@kind:name</c> at an at sign.
    /// </summary>
    /// <remarks>
    ///     The name is letters, digits, and underscores, and may hold hyphens, colons, dots, plus signs, and slashes inside
    ///     it; punctuation at the end of the name is not part of it (so a sentence can end with a reference).
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <param name="at">The index of the at sign.</param>
    /// <param name="last">The index of the last character that may belong to the reference.</param>
    /// <param name="suppress">Whether the minus sign that leaves the prefix out was written.</param>
    /// <param name="item">Receives the reference.</param>
    /// <param name="end">Receives the index after the name.</param>
    /// <returns><see langword="true"/> when the text is a reference with one of the five prefixes.</returns>
    private static bool TryReadReference(string text, int at, int last, bool suppress, out ReferenceItem item, out int end)
    {
        item = null!;
        end = at;
        var colon = at + 1;
        while (colon <= last && char.IsLetter(text[colon]))
        {
            colon++;
        }

        if (colon > last || text[colon] != ':' || colon == at + 1)
        {
            return false;
        }

        var word = text.Substring(at + 1, colon - at - 1);
        var kind = word.ToLowerInvariant() switch
        {
            "fig" => (LabelKind?)LabelKind.Figure,
            "tbl" => LabelKind.Table,
            "sec" => LabelKind.Section,
            "eq" => LabelKind.Equation,
            "lst" => LabelKind.Listing,
            _ => null
        };

        // Only the first letter may be a capital (Fig); FIG and fIG are not prefixes
        if (kind is null || word[1..].Any(char.IsUpper))
        {
            return false;
        }

        var index = colon + 1;
        while (index <= last && (char.IsLetterOrDigit(text[index]) || text[index] is '_' or '-' or ':' or '.' or '+' or '/'))
        {
            index++;
        }

        while (index > colon + 1 && !(char.IsLetterOrDigit(text[index - 1]) || text[index - 1] == '_'))
        {
            index--;
        }

        if (index == colon + 1 || !(char.IsLetterOrDigit(text[colon + 1]) || text[colon + 1] == '_'))
        {
            return false;
        }

        item = new ReferenceItem(kind.Value, text.Substring(colon + 1, index - colon - 1), char.IsUpper(word[0]), suppress, null, false);
        end = index;
        return true;
    }
}
