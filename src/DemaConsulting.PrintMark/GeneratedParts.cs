using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark;

/// <summary>
///     Builds the documents of the parts that the project itself defines instead of Markdown files: the signatures part
///     (a heading, then the signatory blocks that layout adds) and the revision history (a heading and a table).
/// </summary>
/// <remarks>
///     Revisions are an ordinary table of the document model, so they use the whole table path of layout: widths,
///     themed header and borders, header repeating on every page, and tagging. The class is stateless and thread-safe.
/// </remarks>
internal static class GeneratedParts
{
    /// <summary>
    ///     Builds the document of a signatories part: its heading only; layout adds the blocks.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="theme">The theme that gives the default title.</param>
    /// <returns>The document.</returns>
    public static Document Signatories(PartSpec part, Theme theme) =>
        new([], [TitleHeading(part, part.Title ?? theme.Signatories.Title, ThemeKeys.StyleSignatoriesTitle, true)]);

    /// <summary>
    ///     Tells whether the metadata lists at least one revision (a missing key and an empty list both have none).
    /// </summary>
    /// <param name="theme">The theme that names the metadata key of the revisions.</param>
    /// <param name="metadata">The metadata that holds the list of revisions.</param>
    /// <returns><see langword="true"/> when there is at least one revision.</returns>
    public static bool HasRevisions(Theme theme, MetaMap metadata) =>
        metadata.TryGet(theme.Revisions.Key, out var value) && (value is not MetaList list || list.Items.Count > 0);

    /// <summary>
    ///     Builds the document of a revision history part: its heading and the table of revisions.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="theme">The theme with the revision style.</param>
    /// <param name="metadata">The metadata that holds the list of revisions.</param>
    /// <returns>The document.</returns>
    public static Document Revisions(PartSpec part, Theme theme, MetaMap metadata)
    {
        var style = theme.Revisions;
        var name = $"part:{part.Id}";
        var blocks = new List<Block> { TitleHeading(part, part.Title ?? style.Title, ThemeKeys.StyleRevisionsTitle) };

        IReadOnlyList<MetaValue> entries = [];
        if (metadata.TryGet(style.Key, out var value))
        {
            entries = value is MetaList list ? list.Items : [value];
        }

        var revisions = entries.Select(entry => ReadRevision(entry, style)).ToList();
        if (style.NewestFirst)
        {
            revisions.Reverse();
        }

        if (revisions.Count == 0)
        {
            blocks.Add(new Paragraph([new TextRun(style.Empty)], name, 0));
            return new Document([], blocks);
        }

        var total = style.Columns.Sum(column => column.Weight);
        var columns = style.Columns
            .Select(column => new TableColumnInfo(ToAlign(column.Align), column.Weight / total))
            .ToList();
        var header = new TableRowData(style.Columns.Select(column => Cell(column.Header)).ToList());
        var body = revisions
            .Select(revision => new TableRowData(style.Columns.Select(column => Cell(revision.GetValueOrDefault(column.Field, string.Empty))).ToList()))
            .ToList();
        blocks.Add(new TableBlock(columns, [header], body, null, name, 0));
        return new Document([], blocks);
    }

    /// <summary>
    ///     Makes the level-1 heading of a part, which is a destination like any heading (so the table of contents and the
    ///     outline list it).
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="title">The title as written.</param>
    /// <param name="titleStyle">
    ///     The name of the style that draws the title (<c>revisions-title</c> or <c>signatories-title</c>); the level and
    ///     the structure stay those of a level-1 heading.
    /// </param>
    /// <param name="spans">
    ///     Whether the title may hold character styles <c>[text]{.class}</c>, which become <see cref="Span"/> inlines that
    ///     layout styles with the theme; a title without one is a single text run, as before.
    /// </param>
    private static Heading TitleHeading(PartSpec part, string title, string titleStyle, bool spans = false)
    {
        List<IInline> content = [];
        foreach (var piece in spans ? FieldTemplate.SplitSpans(title) : [])
        {
            if (piece.Text.Length > 0)
            {
                content.Add(piece.Class is null ? new TextRun(piece.Text) : new Span(piece.Class, [new TextRun(piece.Text)]));
            }
        }

        return new Heading(1, content.Count > 0 ? content : [new TextRun(title)], string.Empty, $"part:{part.Id}", 0) { TitleStyle = titleStyle };
    }

    /// <summary>
    ///     Reads one revision: a map of values, or a plain text that is the description.
    /// </summary>
    private static Dictionary<string, string> ReadRevision(MetaValue entry, RevisionStyle style)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        if (entry is MetaMap map)
        {
            foreach (var (key, child) in map.Entries)
            {
                fields[key] = child is MetaScalar scalar
                    ? scalar.Text
                    : string.Join(", ", child.Leaves().Select(leaf => leaf.Text).Where(text => text.Length > 0));
            }
        }
        else
        {
            var field = style.Columns.Any(column => column.Field == "description") ? "description" : style.Columns[0].Field;
            fields[field] = string.Join(", ", entry.Leaves().Select(leaf => leaf.Text));
        }

        return fields;
    }

    /// <summary>
    ///     Makes a table cell from text; the lines of a multi-line text are separated by line breaks.
    /// </summary>
    private static TableCellData Cell(string text)
    {
        var inlines = new List<IInline>();
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                inlines.Add(new HardBreak());
            }

            if (lines[i].Length > 0)
            {
                inlines.Add(new TextRun(lines[i]));
            }
        }

        return new TableCellData(inlines, 1);
    }

    /// <summary>
    ///     Converts the alignment of a theme column to the alignment of a table column; a column without one has the
    ///     <see cref="ColumnAlign.Default"/> alignment, like a Markdown column with no marker, so the <c>align</c> of the
    ///     table style applies to it.
    /// </summary>
    private static ColumnAlign ToAlign(TextAlignment? alignment) =>
        alignment switch
        {
            TextAlignment.Center => ColumnAlign.Center,
            TextAlignment.Right => ColumnAlign.Right,
            TextAlignment.Left => ColumnAlign.Left,
            _ => ColumnAlign.Default
        };
}
