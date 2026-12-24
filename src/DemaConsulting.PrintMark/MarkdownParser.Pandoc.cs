using System.Collections.Frozen;
using System.Text;
using DemaConsulting.PrintMark.Navigation;
using Markdig.Extensions.Tables;
using Md = Markdig.Syntax;
using MdInlines = Markdig.Syntax.Inlines;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The Pandoc constructs of the Markdown parser: the styles of fancy lists, the attributes of headings and spans, page
///     breaks, and line blocks.
/// </summary>
/// <remarks>
///     The constructs that Markdig does not know are either rewritten before parsing (<see cref="PandocPreprocessor"/>) or
///     read from the syntax tree here; the main file of the parser only calls the methods of this file at the places where
///     the constructs can occur.
/// </remarks>
internal static partial class MarkdownParser
{
    /// <summary>
    ///     The ways a page break is written, in lower case and without white space: the Pandoc commands of LaTeX and the tags
    ///     that HTML templates use.
    /// </summary>
    private static readonly FrozenSet<string> PageBreakMarkers = new[]
    {
        "\\newpage", "\\pagebreak", "\\clearpage", "<pagebreak/>", "<pagebreak></pagebreak>"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    ///     The text that replaces a space at the start of a line of a line block, which the line breaker would drop.
    /// </summary>
    private const char NoBreakSpace = '\u00A0';

    /// <summary>
    ///     The Pandoc part of the converter.
    /// </summary>
    private sealed partial class Converter
    {
        /// <summary>
        ///     The styles of the lists of the source being converted that were written the Pandoc way, by the line of the first
        ///     item.
        /// </summary>
        private IReadOnlyDictionary<int, PandocListStyle> _listStyles = FrozenDictionary<int, PandocListStyle>.Empty;

        /// <summary>
        ///     The tables of the source being converted that were written the Pandoc way, by the number in their placeholder.
        /// </summary>
        private IReadOnlyDictionary<int, PandocTable> _tables = FrozenDictionary<int, PandocTable>.Empty;

        /// <summary>
        ///     The number of lines to add to the line of an inline of a fragment to get its line in the source; 0 outside a
        ///     fragment.
        /// </summary>
        private int _lineBase;

        /// <summary>
        ///     The attributes that were reported as unsupported, so that each is reported once in a source.
        /// </summary>
        private readonly HashSet<string> _reportedAttributes = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gives a list the numbering that the source wrote it with.
        /// </summary>
        /// <param name="block">The list as Markdig read it (a rewritten list is an ordinary numbered list).</param>
        /// <param name="line">The one-based line of the first item.</param>
        /// <returns>The list with the style of the source, or the list itself when it was an ordinary one.</returns>
        private ListBlock ApplyListStyle(ListBlock block, int line) =>
            block.Ordered && _listStyles.TryGetValue(line, out var style)
                ? block with { StartNumber = style.Start, Numbering = style.Numbering, Delimiter = style.Delimiter }
                : block;

        /// <summary>
        ///     Removes the attribute block from the end of the text of a heading.
        /// </summary>
        /// <param name="text">The last text of the heading.</param>
        /// <returns>The text without <c>{#id .class}</c>, <c>{-}</c>, or the older <c>{#id more}</c>.</returns>
        private static string StripHeadingAttributes(string text)
        {
            var (kept, attributes) = AnchorSlug.SplitAttributes(text);
            return attributes is not null ? kept : AnchorSlug.SplitCustomId(text).Text;
        }

        /// <summary>
        ///     Applies the attributes that were written after a heading and reports those that are not supported.
        /// </summary>
        /// <remarks>
        ///     The classes <c>unnumbered</c> (also written <c>{-}</c>), <c>unlisted</c>, and <c>appendix</c> change the heading
        ///     and every class is kept in <see cref="Heading.Classes"/>; everything else (other classes, <c>key=value</c>
        ///     pairs) is reported as <see cref="DiagnosticCodes.PandocAttributeIgnored"/> once for each name in a source and
        ///     dropped from the effect (never from the text).
        /// </remarks>
        /// <param name="heading">The heading.</param>
        /// <param name="attributes">The attributes, or <see langword="null"/> for a heading without an attribute block.</param>
        /// <returns>The heading with its flags set.</returns>
        private Heading ApplyHeadingAttributes(Heading heading, HeadingAttributes? attributes)
        {
            if (attributes is null)
            {
                return heading;
            }

            var numbered = true;
            var listed = true;
            foreach (var name in attributes.Classes)
            {
                switch (name)
                {
                    case "unnumbered":
                        numbered = false;
                        break;
                    case "unlisted":
                        listed = false;
                        break;
                    case Heading.AppendixClass:
                        // Kept for the layout; it starts the appendices on a level-1 heading only
                        if (heading.Level != 1)
                        {
                            Report(
                                DiagnosticCodes.AppendixMarkerIgnored,
                                $"The class '{Heading.AppendixClass}' only starts an appendix on a level-1 heading; on a level-{heading.Level} heading it is ignored.",
                                heading.Line);
                        }

                        break;
                    default:
                        ReportAttribute("." + name, $"The class '.{name}' of a heading is not supported and was ignored (only .unnumbered and .unlisted are).", heading.Line);
                        break;
                }
            }

            foreach (var key in attributes.Pairs.Select(pair => pair.Key))
            {
                ReportAttribute(key, $"The attribute '{key}' of a heading is not supported and was ignored.", heading.Line);
            }

            return heading with { Numbered = numbered, Listed = listed, Classes = attributes.Classes };
        }

        /// <summary>
        ///     Reports an unsupported attribute once for each name in a source.
        /// </summary>
        /// <param name="name">The name of the attribute, for the once-only rule.</param>
        /// <param name="message">The message.</param>
        /// <param name="line">The one-based line.</param>
        private void ReportAttribute(string name, string message, int line)
        {
            if (_reportedAttributes.Add(_source + "\n" + name))
            {
                Report(DiagnosticCodes.PandocAttributeIgnored, message, line, DiagnosticSeverity.Info);
            }
        }

        /// <summary>
        ///     Reads an HTML block that holds nothing but a page break tag (<c>&lt;pagebreak/&gt;</c>) as a page break.
        /// </summary>
        /// <param name="html">The HTML block.</param>
        /// <param name="output">Receives the page break.</param>
        /// <param name="line">The one-based line where the block starts.</param>
        /// <returns><see langword="true"/> when the block was a page break.</returns>
        private bool TryConvertPageBreak(Md.HtmlBlock html, List<Block> output, int line)
        {
            if (!IsPageBreakText(html.Lines.ToString()))
            {
                return false;
            }

            output.Add(new PageBreak(_source, line));
            return true;
        }

        /// <summary>
        ///     Reads a paragraph as a page break or a line block when it is one.
        /// </summary>
        /// <remarks>
        ///     A page break is a paragraph that holds nothing but <c>\newpage</c>, <c>\pagebreak</c>, <c>\clearpage</c>, or the
        ///     tags <c>&lt;pagebreak/&gt;</c> and <c>&lt;pagebreak&gt;&lt;/pagebreak&gt;</c>; a marker among other text stays text, so
        ///     nothing that was written is dropped. A line block is a paragraph that starts with <c>| </c>: every line that
        ///     starts with a bar is a line of its own, and a line without a bar continues the line before it.
        /// </remarks>
        /// <param name="paragraph">The paragraph.</param>
        /// <param name="output">Receives the page break or the paragraph of the line block.</param>
        /// <param name="line">The one-based line where the paragraph starts.</param>
        /// <returns><see langword="true"/> when the paragraph was converted.</returns>
        private bool TryConvertPandocParagraph(Md.ParagraphBlock paragraph, List<Block> output, int line)
        {
            if (paragraph.Inline is not { FirstChild: { } first } container)
            {
                return false;
            }

            // The placeholder line of a table stands in the source for the lines of a simple, headerless, or multiline table
            if (first is MdInlines.LiteralInline { Content.CurrentChar: '\uE000' } && TryConvertTable(paragraph, output, line))
            {
                return true;
            }

            // Only a paragraph that starts with a backslash or a tag can be a page break, which keeps the check off other text
            if ((first is MdInlines.HtmlInline || first is MdInlines.LiteralInline { Content.CurrentChar: '\\' })
                && RawText(container) is { } raw && IsPageBreakText(raw))
            {
                output.Add(new PageBreak(_source, line));
                return true;
            }

            if (!StartsLineBlock(first))
            {
                return false;
            }

            output.Add(new Paragraph(BuildLineBlock(ConvertInlines(container)), _source, line));
            return true;
        }

        /// <summary>
        ///     Gets the text of a paragraph as it was written, with the tags of inline HTML, or nothing when it holds anything
        ///     else than text and tags.
        /// </summary>
        /// <param name="container">The inlines of the paragraph.</param>
        /// <returns>The text, or <see langword="null"/>.</returns>
        private static string? RawText(MdInlines.ContainerInline container)
        {
            var builder = new StringBuilder();
            foreach (var inline in container)
            {
                switch (inline)
                {
                    case MdInlines.LiteralInline literal:
                        builder.Append(literal.Content.ToString());
                        break;
                    case MdInlines.HtmlInline html:
                        builder.Append(html.Tag);
                        break;
                    default:
                        return null;
                }
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Tells whether a text is a page break marker: any of the spellings, in either case, with white space left out.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns><see langword="true"/> when the text is a marker and nothing else.</returns>
        private static bool IsPageBreakText(string text)
        {
            var builder = new StringBuilder(text.Length);
            foreach (var character in text.Where(character => !char.IsWhiteSpace(character)))
            {
                builder.Append(char.ToLowerInvariant(character));
            }

            return PageBreakMarkers.Contains(builder.ToString());
        }

        /// <summary>
        ///     Tells whether the first inline of a paragraph is the bar that starts a line block: a bar followed by a space, or a
        ///     bar alone on its line.
        /// </summary>
        /// <param name="first">The first inline of the paragraph.</param>
        /// <returns><see langword="true"/> when the paragraph is a line block.</returns>
        private static bool StartsLineBlock(MdInlines.Inline first)
        {
            if (first is not MdInlines.LiteralInline literal)
            {
                return false;
            }

            var text = literal.Content.ToString();
            if (text.StartsWith("| ", StringComparison.Ordinal))
            {
                return true;
            }

            // Markdig may hand over the bar and the text after it as two literals
            return text == "|" && first.NextSibling switch
            {
                null or MdInlines.LineBreakInline => true,
                MdInlines.LiteralInline next => next.Content.Length > 0 && char.IsWhiteSpace(next.Content.ToString()[0]),
                _ => false
            };
        }

        /// <summary>
        ///     Builds the inlines of a line block: the lines joined by hard breaks, without their bars.
        /// </summary>
        /// <param name="inlines">The converted inlines of the paragraph, with the bars still in the text.</param>
        /// <returns>The inlines of the lines, separated by <see cref="HardBreak"/>.</returns>
        private static List<IInline> BuildLineBlock(List<IInline> inlines)
        {
            // Cut the inlines at the breaks of the source: every part is one line of the source
            var parts = new List<List<IInline>> { new() };
            foreach (var inline in inlines)
            {
                if (inline is SoftBreak or HardBreak)
                {
                    parts.Add([]);
                }
                else
                {
                    parts[^1].Add(inline);
                }
            }

            // A part that starts with a bar begins a line; any other part continues the line before it
            var lines = new List<List<IInline>>();
            foreach (var part in parts)
            {
                if (part.Count > 0 && part[0] is TextRun { Text: var head } && (head == "|" || head.StartsWith("| ", StringComparison.Ordinal)))
                {
                    part[0] = new TextRun(KeepIndent(head[1..]));
                    lines.Add(part);
                }
                else if (lines.Count > 0)
                {
                    lines[^1].Add(new TextRun(" "));
                    lines[^1].AddRange(part);
                }
                else
                {
                    lines.Add(part);
                }
            }

            var result = new List<IInline>();
            for (var i = 0; i < lines.Count; i++)
            {
                if (i > 0)
                {
                    result.Add(new HardBreak());
                }

                foreach (var inline in lines[i])
                {
                    if (inline is TextRun { Text.Length: 0 })
                    {
                        continue;
                    }

                    if (inline is TextRun run && result.Count > 0 && result[^1] is TextRun previous)
                    {
                        result[^1] = new TextRun(previous.Text + run.Text);
                    }
                    else
                    {
                        result.Add(inline);
                    }
                }
            }

            return result;
        }

        /// <summary>
        ///     Removes the space after the bar of a line of a line block and keeps the indent after it as no-break spaces, which
        ///     the line breaker does not drop.
        /// </summary>
        /// <param name="afterBar">The text after the bar.</param>
        /// <returns>The text of the line with its indent.</returns>
        private static string KeepIndent(string afterBar)
        {
            var text = afterBar.Length > 0 && afterBar[0] == ' ' ? afterBar[1..] : afterBar;
            var indent = 0;
            while (indent < text.Length && text[indent] == ' ')
            {
                indent++;
            }

            return new string(NoBreakSpace, indent) + text[indent..];
        }

        /// <summary>
        ///     Tells whether a Markdig block is a table: a Markdig table, or the placeholder line of a Pandoc table, so that a
        ///     caption paragraph beside either of them belongs to it.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <returns><see langword="true"/> when the block is a table.</returns>
        private bool IsTable(Md.Block block) =>
            block is Table || (block is Md.ParagraphBlock paragraph && FindTable(paragraph) is not null);

        /// <summary>
        ///     Finds the Pandoc table that a paragraph stands for.
        /// </summary>
        /// <param name="paragraph">The paragraph.</param>
        /// <returns>The table, or <see langword="null"/> when the paragraph is not a placeholder of this source.</returns>
        private PandocTable? FindTable(Md.ParagraphBlock paragraph) =>
            _tables.Count > 0
            && paragraph.Inline is { FirstChild: MdInlines.LiteralInline { NextSibling: null } literal }
            && PandocPreprocessor.TryReadTablePlaceholder(literal.Content.ToString(), out var number)
            && _tables.TryGetValue(number, out var table)
                ? table
                : null;

        /// <summary>
        ///     Converts the placeholder line of a Pandoc table to the table: the cells are converted as Markdown text, so that
        ///     emphasis, links, spans, and <c>&lt;br&gt;</c> work in them, and the caption that was read beside the table is
        ///     attached.
        /// </summary>
        /// <param name="paragraph">The paragraph.</param>
        /// <param name="output">Receives the table.</param>
        /// <param name="line">The one-based line where the paragraph starts.</param>
        /// <returns><see langword="true"/> when the paragraph was a placeholder.</returns>
        private bool TryConvertTable(Md.ParagraphBlock paragraph, List<Block> output, int line)
        {
            if (FindTable(paragraph) is not { } table)
            {
                return false;
            }

            var caption = _pendingCaption;
            _pendingCaption = null;

            // The widths of the dashes only matter to a multiline table and to a table that is wider than a pipe table may be
            var useWidths = table.Multiline || table.LongestLine > MaxPlainTableLine;
            var columns = table.Alignments
                .Select((align, index) => new TableColumnInfo(align, useWidths ? table.Widths[index] : null))
                .ToList();
            var header = table.Header is null ? [] : new List<TableRowData> { ConvertTableRow(table.Header) };
            var body = table.Rows.Select(ConvertTableRow).ToList();
            output.Add(new TableBlock(columns, header, body, caption, _source, line));
            return true;
        }

        /// <summary>
        ///     Converts the cells of a Pandoc table row.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The row with its cells converted.</returns>
        private TableRowData ConvertTableRow(PandocTableRow row) =>
            new([.. row.Cells.Select(cell => new TableCellData(ConvertFragment(cell, row.Line), 1))]);

        /// <summary>
        ///     Converts a piece of Markdown text that is part of a line of the source, such as the text of a table cell, to
        ///     inlines.
        /// </summary>
        /// <remarks>
        ///     The text is parsed on its own, so a reference-style link in it finds no definition. Text that Markdig reads as
        ///     something else than a paragraph (a number sign, a bullet, a quotation mark at its start) is kept as plain text.
        /// </remarks>
        /// <param name="markdown">The text, on one line.</param>
        /// <param name="line">The one-based line of the source the text is on.</param>
        /// <returns>The inlines; empty for an empty text.</returns>
        private List<IInline> ConvertFragment(string markdown, int line)
        {
            var result = new List<IInline>();
            if (markdown.Length == 0)
            {
                return result;
            }

            var savedLine = _line;
            var savedBase = _lineBase;
            _lineBase = line - 1;
            _line = line;
            try
            {
                if (TryParse(markdown, _math) is { Count: 1 } syntax && syntax[0] is Md.ParagraphBlock { Inline: { } inline })
                {
                    return ConvertInlines(inline);
                }

                AddText(result, markdown);
                return result;
            }
            finally
            {
                _line = savedLine;
                _lineBase = savedBase;
            }
        }

        /// <summary>
        ///     Reports the text that looks like a Pandoc table and is none.
        /// </summary>
        /// <param name="problems">What the preprocessor found.</param>
        private void ReportUnrecognizedTables(IReadOnlyList<PandocTableProblem> problems)
        {
            var severity = _links.Strict ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
            foreach (var problem in problems)
            {
                Report(
                    DiagnosticCodes.PandocTableNotRecognized,
                    $"The text looks like a Pandoc table but is not one ({problem.Reason}), so it was written as ordinary text. Use a pipe table or a grid table, or complete the table as described in the help card 'markdown/tables'.",
                    problem.Line,
                    severity);
            }
        }

        /// <summary>
        ///     Reads the inside of the braces after a bracketed span as an attribute list.
        /// </summary>
        /// <param name="inner">The text between the braces.</param>
        /// <param name="className">Receives the first class, or an empty text when the list has no class.</param>
        /// <param name="dropped">Receives the attributes that are not supported, or <see langword="null"/> when there are none.</param>
        /// <returns><see langword="true"/> when the text is a list of attributes.</returns>
        private static bool TryReadSpanAttributes(string inner, out string className, out IReadOnlyList<string>? dropped)
        {
            className = string.Empty;
            dropped = null;
            if (!AnchorSlug.TryParseAttributes(inner, false, out var attributes))
            {
                return false;
            }

            var names = new List<string>();
            if (attributes.Id is not null)
            {
                names.Add("#" + attributes.Id);
            }

            if (attributes.Classes.Count > 0)
            {
                className = attributes.Classes[0];
                names.AddRange(attributes.Classes.Skip(1).Select(extra => "." + extra));
            }

            names.AddRange(attributes.Pairs.Select(pair => pair.Key));
            dropped = names.Count == 0 ? null : names;
            return true;
        }

        /// <summary>
        ///     Adds the content of a bracketed span: as a span when it has a class, as plain content when it has none, and
        ///     reports the attributes that are not supported.
        /// </summary>
        /// <param name="output">Receives the span or its content.</param>
        /// <param name="match">The span that was found.</param>
        /// <param name="content">The converted content between the brackets.</param>
        private void AddSpan(List<IInline> output, SpanMatch match, List<IInline> content)
        {
            foreach (var name in match.Dropped ?? [])
            {
                ReportAttribute(name, $"The attribute '{name}' of a bracketed span is not supported and was ignored; the text of the span was kept.", _line);
            }

            if (match.ClassName.Length > 0)
            {
                output.Add(new Span(match.ClassName, content));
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
    }
}
