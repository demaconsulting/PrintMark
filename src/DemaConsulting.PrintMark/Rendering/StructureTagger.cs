using System.Globalization;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Rendering;

/// <summary>
///     Builds the logical structure of the tagged PDF file (headings, paragraphs, lists, quotations, code, links) from
///     the structure elements that layout attached to the content, in the order the content is drawn.
/// </summary>
/// <remarks>
///     <para>
///         The tagger exists because the structure of a tagged PDF file is order sensitive: the children of an element are
///         the elements and marked-content sequences in the order they are created, and an element can only get children
///         while it is open. Layout describes the structure of every box as a <see cref="StructureNode"/> (with its
///         ancestors); the tagger keeps the matching PDF elements open exactly as long as the drawn content needs them.
///         Before a box is drawn, <see cref="Enter"/> closes the open elements that the box is not inside of and opens the
///         ones it needs, so an element that spans several lines or pages stays one element.
///     </para>
///     <para>
///         A table cell is the exception to "ended when left": the cells of a row are drawn line by line, and a row that
///         continues on the next page enters its cells again, so a cell that is left stays parked until its row is closed
///         (and is then ended before the row). That keeps every cell one element, with one cell for each column in every
///         row, however a row is split across pages. The tagger also counts the columns of every row element, so that
///         <see cref="InconsistentTables"/> can name the table the accessibility checker complains about.
///     </para>
///     <para>
///         Heading levels are taken from the outline depth that layout computed, not from the level as written, because
///         accessibility checkers require that the first heading is level 1 and that a heading is never more than one level
///         deeper than the heading before it; the size a heading is drawn in is unaffected.
///     </para>
///     <para>
///         An instance belongs to one document and is not thread safe; call <see cref="Finish"/> once, after the last
///         box, so that every element is ended and the document can be saved.
///     </para>
/// </remarks>
internal sealed class StructureTagger
{
    /// <summary>
    ///     The elements that are currently open below the document element, outermost first.
    /// </summary>
    private readonly List<(StructureNode Node, PdfStructureElementBuilder Element)> _open = [];

    /// <summary>
    ///     How many elements were begun for each node that carries an identifier, so that every element gets its own.
    /// </summary>
    private readonly Dictionary<StructureNode, int> _identifierUses = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The cell elements that were left while their row is still open, by node: a cell whose text continues on another
    ///     page is entered again later, and must then be the same element, not a second cell of the row.
    /// </summary>
    private readonly Dictionary<StructureNode, PdfStructureElementBuilder> _parked = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The audit of every table element that was begun, in the order they were begun: the nodes and the column count of
    ///     each row element, as the accessibility checker counts them.
    /// </summary>
    private readonly List<(StructureNode Node, List<int> RowSpans)> _tables = [];

    /// <summary>
    ///     The document element that every top-level element is a child of.
    /// </summary>
    private readonly PdfStructureElementBuilder _document;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureTagger"/> class and opens the document element.
    /// </summary>
    /// <param name="structure">The structure builder of the PDF document to tag. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="structure"/> is null.</exception>
    public StructureTagger(PdfStructureBuilder structure)
    {
        ArgumentNullException.ThrowIfNull(structure);

        Structure = structure;
        _document = structure.BeginElement(PdfStandardStructureType.Document);
    }

    /// <summary>
    ///     Gets the structure builder of the PDF document that is being tagged.
    /// </summary>
    public PdfStructureBuilder Structure { get; }

    /// <summary>
    ///     Gets the number of elements that are open below the document element.
    /// </summary>
    public int OpenCount => _open.Count;

    /// <summary>
    ///     Lists the tables whose rows do not all span the same number of columns, in the order the tables were begun, with
    ///     the place in the source that each came from.
    /// </summary>
    /// <remarks>
    ///     This is the audit that lets the compiler name the table when the accessibility checker reports that its rows
    ///     differ: the checker gives no page and no object, so the tagger counts the columns of every row element itself,
    ///     in the way the checker does (a cell counts as the columns it spans). It is empty for a well-formed file.
    /// </remarks>
    public IReadOnlyList<TableLocation> InconsistentTables() =>
        _tables
            .Where(table => table.RowSpans.Distinct().Count() > 1)
            .Select(table => new TableLocation(table.Node.SourceName, table.Node.Line))
            .ToList();

    /// <summary>
    ///     Maps the role of a structure node to the standard structure type that a PDF reader knows.
    /// </summary>
    /// <param name="node">The node. Must not be null.</param>
    /// <returns>The standard type; for a heading, the one that matches the outline depth.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="node"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the kind of the node is not known.</exception>
    public static PdfStandardStructureType TypeOf(StructureNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return node.Kind switch
        {
            StructureKind.Heading => HeadingType(node),
            StructureKind.Paragraph => PdfStandardStructureType.P,
            StructureKind.List => PdfStandardStructureType.L,
            StructureKind.ListItem => PdfStandardStructureType.LI,
            StructureKind.Label => PdfStandardStructureType.Lbl,
            StructureKind.ListBody => PdfStandardStructureType.LBody,
            StructureKind.BlockQuote => PdfStandardStructureType.BlockQuote,
            StructureKind.CodeBlock => PdfStandardStructureType.Code,
            StructureKind.Division => PdfStandardStructureType.Div,
            StructureKind.Link => PdfStandardStructureType.Link,
            StructureKind.Table => PdfStandardStructureType.Table,
            StructureKind.TableHead => PdfStandardStructureType.THead,
            StructureKind.TableBody => PdfStandardStructureType.TBody,
            StructureKind.TableRow => PdfStandardStructureType.TR,
            StructureKind.TableHeaderCell => PdfStandardStructureType.TH,
            StructureKind.TableCell => PdfStandardStructureType.TD,
            StructureKind.Caption => PdfStandardStructureType.Caption,
            StructureKind.Figure => PdfStandardStructureType.Figure,
            StructureKind.Toc => PdfStandardStructureType.TOC,
            StructureKind.TocItem => PdfStandardStructureType.TOCI,
            StructureKind.Note => PdfStandardStructureType.Note,
            StructureKind.Reference => PdfStandardStructureType.Reference,
            StructureKind.Formula => PdfStandardStructureType.Formula,
            _ => throw new ArgumentOutOfRangeException(nameof(node), node.Kind, "Unknown structure kind.")
        };
    }

    /// <summary>
    ///     Makes the element of a node the innermost open element, closing and opening elements as needed.
    /// </summary>
    /// <remarks>
    ///     Elements that are open and also on the path of the node stay open (so a paragraph that continues on the next
    ///     line or page remains one element); elements below the shared part are ended; missing elements are begun from
    ///     the outermost inwards, so the order of the children in the file is the order of the content.
    /// </remarks>
    /// <param name="node">The node of the content that is about to be drawn. Must not be null.</param>
    /// <returns>The open element of the node, to tag the content with.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="node"/> is null.</exception>
    public PdfStructureElementBuilder Enter(StructureNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        // Find how much of the open path is shared with the path of the node, comparing elements by reference
        var path = node.PathFromRoot();
        var shared = 0;
        while (shared < _open.Count && shared < path.Count && ReferenceEquals(_open[shared].Node, path[shared]))
        {
            shared++;
        }

        // End what the content is no longer inside of, innermost first
        CloseTo(shared);

        // Begin the missing elements, outermost first, each as a child of the one before
        for (var i = shared; i < path.Count; i++)
        {
            var parent = i == 0 ? _document : _open[i - 1].Element;

            // A cell that was left while its row stayed open is the same cell when its text continues: take its element up again
            if (_parked.Remove(path[i], out var resumed))
            {
                _open.Add((path[i], resumed));
                continue;
            }

            var element = Structure.BeginElement(TypeOf(path[i]), parent);
            Audit(path[i]);

            // A header cell heads its column, and a cell that spans columns says how many
            if (path[i].Kind == StructureKind.TableHeaderCell)
            {
                element.TableScope = PdfStructureTableScope.Column;
            }

            if (path[i].ColumnSpan > 1)
            {
                element.SetCellSpan(1, path[i].ColumnSpan);
            }

            // A figure is described for readers who cannot see it
            if (path[i].Kind == StructureKind.Figure)
            {
                element.AlternateDescription = path[i].Alt;
            }

            // A formula is described by its TeX text (PDF/UA needs an alternate description for it), which is also the text it
            // stands for when its drawing is read as text
            if (path[i].Kind == StructureKind.Formula)
            {
                element.AlternateDescription = path[i].Alt;
                element.ActualText = path[i].Alt;
            }

            // A note has an identifier, unique in the file; the part of a note that continues on another page is another
            // element of the same node and takes the identifier with a counter
            if (path[i].Id is { } identifier)
            {
                var uses = _identifierUses.GetValueOrDefault(path[i]) + 1;
                _identifierUses[path[i]] = uses;
                element.Id = uses == 1 ? identifier : identifier + "-" + uses.ToString(CultureInfo.InvariantCulture);
            }

            _open.Add((path[i], element));
        }

        return _open[^1].Element;
    }

    /// <summary>
    ///     Adds the clickable area of a link to the element of the link, so that assistive technology reaches the link
    ///     through the structure.
    /// </summary>
    /// <param name="page">The page that holds the area. Must not be null.</param>
    /// <param name="link">The link node; its element must be open (the link text was just drawn). Must not be null.</param>
    /// <param name="area">The clickable rectangle in PDF page coordinates.</param>
    /// <param name="uri">The target address, ASCII only.</param>
    /// <param name="description">The description of the link for assistive technology; the text of the link.</param>
    /// <returns><see langword="true"/> when the area was added; <see langword="false"/> when the element is not open.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/>, <paramref name="link"/>, <paramref name="uri"/>, or <paramref name="description"/> is null.</exception>
    public bool AddLinkArea(PdfPage page, StructureNode link, PdfRectangle area, string uri, string description)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentNullException.ThrowIfNull(description);

        // The element is only reachable while it is open; a link whose text was not tagged first has none to attach to
        var entry = _open.FindIndex(open => ReferenceEquals(open.Node, link));
        if (entry < 0)
        {
            return false;
        }

        var annotation = page.AddLinkAnnotation(area, new Uri(uri, UriKind.RelativeOrAbsolute), description);
        _open[entry].Element.AddAnnotation(page, annotation);
        return true;
    }

    /// <summary>
    ///     Adds the clickable area of a link that jumps to a destination inside the document to the element of the link.
    /// </summary>
    /// <param name="page">The page that holds the area. Must not be null.</param>
    /// <param name="link">The link node; its element must be open (the link text was just drawn). Must not be null.</param>
    /// <param name="area">The clickable rectangle in PDF page coordinates.</param>
    /// <param name="destination">The name of the destination. Must not be null.</param>
    /// <param name="description">The description of the link for assistive technology; the text of the link.</param>
    /// <returns><see langword="true"/> when the area was added; <see langword="false"/> when the element is not open.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/>, <paramref name="link"/>, <paramref name="destination"/>, or <paramref name="description"/> is null.</exception>
    public bool AddDestinationArea(PdfPage page, StructureNode link, PdfRectangle area, string destination, string description)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(description);

        var entry = _open.FindIndex(open => ReferenceEquals(open.Node, link));
        if (entry < 0)
        {
            return false;
        }

        var annotation = page.AddLinkAnnotation(area, PdfDestinationTarget.Named(destination), description);
        _open[entry].Element.AddAnnotation(page, annotation);
        return true;
    }

    /// <summary>
    ///     Ends every open element, including the document element, so that the document can be saved.
    /// </summary>
    public void Finish()
    {
        CloseTo(0);
        EndParked(null);
        _document.End();
    }

    /// <summary>
    ///     Ends the open elements below a depth, innermost first.
    /// </summary>
    /// <remarks>
    ///     A table cell is not ended when it is left: its row may go on, and a cell whose text continues on the next page
    ///     must stay the one cell of the row. It is parked until its row is closed, which ends the cells of the row first.
    /// </remarks>
    /// <param name="depth">The number of open elements to keep.</param>
    private void CloseTo(int depth)
    {
        for (var i = _open.Count - 1; i >= depth; i--)
        {
            var (node, element) = _open[i];
            _open.RemoveAt(i);
            if (node.Kind is StructureKind.TableCell or StructureKind.TableHeaderCell)
            {
                _parked[node] = element;
                continue;
            }

            // The cells of a row end with it, in the order they were begun, before the row itself
            if (node.Kind == StructureKind.TableRow)
            {
                EndParked(node);
            }

            element.End();
        }
    }

    /// <summary>
    ///     Ends the parked cell elements of one row, or every parked cell element.
    /// </summary>
    /// <param name="row">The row whose cells end, or <see langword="null"/> for every parked cell.</param>
    private void EndParked(StructureNode? row)
    {
        foreach (var (node, element) in _parked.Where(entry => row is null || ReferenceEquals(entry.Key.Parent, row)).ToList())
        {
            element.End();
            _parked.Remove(node);
        }
    }

    /// <summary>
    ///     Counts what the accessibility checker counts about the tables: the rows of every table element and the columns
    ///     that the cells of every row element span.
    /// </summary>
    /// <param name="node">The node of the element that was just begun.</param>
    private void Audit(StructureNode node)
    {
        switch (node.Kind)
        {
            case StructureKind.Table:
                _tables.Add((node, []));
                break;
            case StructureKind.TableRow when _tables.Count > 0:
                _tables[^1].RowSpans.Add(0);
                break;
            case StructureKind.TableCell or StructureKind.TableHeaderCell when _tables.Count > 0 && _tables[^1].RowSpans.Count > 0:
                _tables[^1].RowSpans[^1] += Math.Max(node.ColumnSpan, 1);
                break;
        }
    }

    /// <summary>
    ///     Chooses the heading type for the outline depth of a heading node.
    /// </summary>
    /// <param name="node">The heading node.</param>
    /// <returns><c>H1</c> through <c>H6</c>.</returns>
    private static PdfStandardStructureType HeadingType(StructureNode node)
    {
        // Prefer the outline depth, which never skips a level; fall back to the written level for a node without one
        var level = node.OutlineLevel > 0 ? node.OutlineLevel : node.HeadingLevel;
        return Math.Clamp(level, 1, 6) switch
        {
            1 => PdfStandardStructureType.H1,
            2 => PdfStandardStructureType.H2,
            3 => PdfStandardStructureType.H3,
            4 => PdfStandardStructureType.H4,
            5 => PdfStandardStructureType.H5,
            _ => PdfStandardStructureType.H6
        };
    }
}

/// <summary>
///     Where a table that the accessibility checker would complain about stands in the source.
/// </summary>
/// <param name="SourceName">The name of the source file of the table, or <see langword="null"/> when it is not known.</param>
/// <param name="Line">The 1-based line of the table in the source file; 0 when it is not known.</param>
internal sealed record TableLocation(string? SourceName, int Line);
