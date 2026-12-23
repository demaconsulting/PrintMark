using Markdig;
using Markdig.Extensions.DefinitionLists;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The Markdig extension that makes Pandoc's table caption syntax and Markdig's definition lists live together.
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
///         The extension holds no state and is thread-safe.
///     </para>
/// </remarks>
internal sealed class PandocSyntaxExtension : IMarkdownExtension
{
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
