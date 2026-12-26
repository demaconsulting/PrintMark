using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the styles of the titles of the generated parts as <see cref="BlockLayouter"/> draws them: the
///     reproduction of issue 85, each name on its own part, every fallback chain (rows equal to those of the style that the
///     title fell back to before), and the structure of the titles, which stay level-1 headings.
/// </summary>
public class BlockLayouterTitleStyleTests
{
    private const string Repro =
        "styles:\n  h1: {size: 20, color: \"#0858A8\", align: left}\n  toc-title: {size: 14, bold: true, align: center}\n";

    private static readonly PartSpec Part = new("rev", PartKind.Revisions, null, null, PartStart.Any, ProjectFile.DefaultRun, false, []);

    private static MetaMap Metadata() => new(
    [
        new KeyValuePair<string, MetaValue>(
            "revisions",
            new MetaList([new MetaMap([new KeyValuePair<string, MetaValue>("version", new MetaScalar("A")), new KeyValuePair<string, MetaValue>("description", new MetaScalar("First"))])]))
    ]);

    private static Theme Bind(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static List<FlowRow> LayOut(Theme theme, Document document) =>
        [.. new BlockLayouter(theme, FontLibrary.Default).Layout(document)];

    private static List<FlowRow> RevisionRows(Theme theme) => LayOut(theme, GeneratedParts.Revisions(Part, theme, Metadata()));

    private static List<FlowRow> SignatoryRows(Theme theme) => LayOut(theme, GeneratedParts.Signatories(Part with { Kind = PartKind.Signatories }, theme));

    private static List<FlowRow> HeadingRows(Theme theme, string text) =>
        LayOut(theme, new Document([], [new Heading(1, [new TextRun(text)], "heading", "t.md", 1)]));

    private static List<FlowRow> ListTitleRows(Theme theme, PartKind kind, string title) =>
        [.. new BlockLayouter(theme, FontLibrary.Default).LayoutGenerated(kind, title, 6, [], new Dictionary<string, string>(), theme.Page.ContentWidth).Take(1)];

    private static RowText Title(FlowRow row) => row.Items.OfType<RowText>().First();

    private static LineSegment FirstSegment(FlowRow row) => Title(row).Line.Segments[0];

    private static string Describe(FlowRow row) =>
        $"{row.GapBefore:F3},{row.TopSpace:F3},{row.Height:F3},{row.KeepWithNext},{row.StartsPage}," + string.Join(
            ";",
            row.Items.Select(item => item switch
            {
                RowText text => $"T{text.X:F3},{text.Top:F3},{text.Baseline:F3},{text.Line.Width:F3},{string.Join("+", text.Line.Segments.Select(segment => $"{segment.Text}@{segment.Style.Size:F3}/{segment.Style.Color}/{segment.Style.Face.GetHashCode()}/{segment.Width:F3}"))}",
                _ => item.GetType().Name
            }));

    private static double Center(RowText text) => text.X + (text.Line.Width / 2);

    /// <summary>
    ///     Proves the reproduction of issue 85: with <c>h1</c> left, blue, and 20 points, and <c>toc-title</c> centered, bold, and
    ///     14 points, the title of the revision history follows <c>revisions-title</c> (centered, bold, black) while the
    ///     chapter heading stays left and blue and the contents title stays with <c>toc-title</c>.
    /// </summary>
    [Fact]
    public void BlockLayouter_TitleStyles_Issue85Repro_CentersTheRevisionTitleAndLeavesChapters()
    {
        // Arrange
        var before = Bind(Repro);
        var theme = Bind(Repro + "  revisions-title: {align: center, bold: true, color: \"#000000\"}\n");

        // Act
        var chapter = HeadingRows(theme, "Chapter");
        var revisions = RevisionRows(theme);
        var unchanged = RevisionRows(before);
        var contents = ListTitleRows(theme, PartKind.Toc, "Contents");

        // Assert: before the new key the revision title was left and blue like the chapters
        Assert.Equal(0, Title(unchanged[0]).X, 6);
        Assert.Equal(Rgb.FromHex("#0858A8"), FirstSegment(unchanged[0]).Style.Color);

        // Assert: the chapter is left, blue, 20 points
        Assert.Equal(0, Title(chapter[0]).X, 6);
        Assert.Equal(Rgb.FromHex("#0858A8"), FirstSegment(chapter[0]).Style.Color);
        Assert.Equal(20, FirstSegment(chapter[0]).Style.Size);

        // Assert: the revision title is centered in the content width, black, and still 20 points from h1
        Assert.Equal("Revision History", Title(revisions[0]).Line.Text);
        Assert.Equal(theme.Page.ContentWidth / 2, Center(Title(revisions[0])), 6);
        Assert.Equal(Rgb.FromHex("#000000"), FirstSegment(revisions[0]).Style.Color);
        Assert.Equal(20, FirstSegment(revisions[0]).Style.Size);

        // Assert: the contents title is the toc-title: centered, 14 points
        Assert.Equal(14, FirstSegment(contents[0]).Style.Size);
        Assert.Equal(theme.Page.ContentWidth / 2, Center(Title(contents[0])), 6);
    }

    /// <summary>
    ///     Proves that <c>signatories-title</c> styles the title of the signatories part only, and that
    ///     <c>revisions-title</c> does not reach it (nor the other way round).
    /// </summary>
    [Fact]
    public void BlockLayouter_TitleStyles_SignatoriesTitle_StylesTheSignatoriesTitleOnly()
    {
        // Arrange
        var theme = Bind(Repro + "  signatories-title: {align: right, size: 11}\n");
        var other = Bind(Repro + "  revisions-title: {align: right, size: 11}\n");

        // Act
        var signatories = SignatoryRows(theme);
        var revisions = RevisionRows(theme);
        var otherSignatories = SignatoryRows(other);

        // Assert
        var title = Title(signatories[0]);
        Assert.Equal(theme.Page.ContentWidth, title.X + title.Line.Width, 6);
        Assert.Equal(11, FirstSegment(signatories[0]).Style.Size);
        Assert.Equal(0, Title(revisions[0]).X, 6);
        Assert.Equal(20, FirstSegment(revisions[0]).Style.Size);
        Assert.Equal(Describe(HeadingRows(other, "Signatures")[0]), Describe(otherSignatories[0]));
    }

    /// <summary>
    ///     Proves that a theme that sets neither name draws the titles of the revisions and the signatories exactly like an
    ///     ordinary level-1 heading with the same text, and that restating the style of <c>h1</c> in the title style changes
    ///     no row.
    /// </summary>
    [Fact]
    public void BlockLayouter_TitleStyles_RevisionsAndSignatories_FallBackToH1RowForRow()
    {
        // Arrange
        const string h1 = "  h1: {size: 20, color: \"#0858A8\", align: left, space-before: 9, space-after: 5}\n";
        var theme = Bind("styles:\n" + h1);
        var restated = Bind("styles:\n" + h1 + "  revisions-title: {size: 20, align: left}\n  signatories-title: {color: \"#0858A8\", space-before: 9}\n");
        var plainHeading = HeadingRows(theme, "Revision History");

        // Act
        var revisions = RevisionRows(theme);
        var revisionsRestated = RevisionRows(restated);
        var signatories = SignatoryRows(theme);
        var signatoriesRestated = SignatoryRows(restated);

        // Assert
        Assert.Equal(Describe(plainHeading[0]), Describe(revisions[0]));
        Assert.Equal(Describe(HeadingRows(theme, "Signatures")[0]), Describe(signatories[0]));
        Assert.Equal(revisions.Select(Describe), revisionsRestated.Select(Describe));
        Assert.Equal(signatories.Select(Describe), signatoriesRestated.Select(Describe));
    }

    /// <summary>
    ///     Proves that a theme that sets only <c>toc-title</c> still draws the titles of the lists with it (they have always
    ///     been drawn so), for the default title and a stated one, and that <c>list-title</c> restated as <c>toc-title</c> does
    ///     not change a row.
    /// </summary>
    /// <param name="tables">Whether the list is the list of tables; otherwise the list of figures.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockLayouter_TitleStyles_ListTitles_FallBackToTheContentsTitleStyle(bool tables)
    {
        // Arrange
        var kind = tables ? PartKind.ListOfTables : PartKind.ListOfFigures;
        var theme = Bind(Repro);
        var restated = Bind(Repro + "  list-title: {size: 14, bold: true, align: center}\n  list-of-figures-title: {}\n  list-of-tables-title: {}\n");

        // Act
        var toc = ListTitleRows(theme, PartKind.Toc, "Same Title");
        var list = ListTitleRows(theme, kind, "Same Title");
        var listRestated = ListTitleRows(restated, kind, "Same Title");

        // Assert: the title of the list is the one of the contents with the same text, and centered 14 points
        Assert.Equal(Describe(toc[0]), Describe(list[0]));
        Assert.Equal(14, FirstSegment(list[0]).Style.Size);
        Assert.Equal(theme.Page.ContentWidth / 2, Center(Title(list[0])), 6);
        Assert.Equal(Describe(list[0]), Describe(listRestated[0]));
    }

    /// <summary>
    ///     Proves that <c>list-title</c> styles both lists and not the contents, and that the title of one list wins over it for
    ///     that list only.
    /// </summary>
    [Fact]
    public void BlockLayouter_TitleStyles_ListTitle_StylesBothListsAndPerListWins()
    {
        // Arrange
        var listTitle = Bind(Repro + "  list-title: {size: 12, align: right}\n");
        var perList = Bind(Repro + "  list-title: {size: 12, align: right}\n  list-of-tables-title: {size: 9, align: left}\n");

        // Act
        var contents = ListTitleRows(listTitle, PartKind.Toc, "Title");
        var figures = ListTitleRows(listTitle, PartKind.ListOfFigures, "Title");
        var tables = ListTitleRows(listTitle, PartKind.ListOfTables, "Title");
        var perFigures = ListTitleRows(perList, PartKind.ListOfFigures, "Title");
        var perTables = ListTitleRows(perList, PartKind.ListOfTables, "Title");

        // Assert
        Assert.Equal(14, FirstSegment(contents[0]).Style.Size);
        Assert.Equal([12.0, 12.0], [FirstSegment(figures[0]).Style.Size, FirstSegment(tables[0]).Style.Size]);
        Assert.Equal(listTitle.Page.ContentWidth, Title(figures[0]).X + Title(figures[0]).Line.Width, 6);
        Assert.Equal(Describe(figures[0]), Describe(perFigures[0]));
        Assert.Equal(9, FirstSegment(perTables[0]).Style.Size);
        Assert.Equal(0, Title(perTables[0]).X, 6);
    }

    /// <summary>
    ///     Proves that a title with its own style is still a level-1 heading: the row, its structure element (level and
    ///     outline depth), its marker for the page furniture, and its entry for the contents and the outline are the same as
    ///     with no title style.
    /// </summary>
    [Fact]
    public void BlockLayouter_TitleStyles_StyledTitle_KeepsTheStructureOfALevelOneHeading()
    {
        // Arrange
        var plain = Bind(Repro);
        var styled = Bind(Repro + "  revisions-title: {align: center, size: 9}\n  signatories-title: {align: center, size: 9}\n");

        // Act / Assert
        foreach (var layout in new Func<Theme, List<FlowRow>>[] { RevisionRows, SignatoryRows })
        {
            var expected = layout(plain)[0];
            var actual = layout(styled)[0];
            Assert.NotEqual(Describe(expected), Describe(actual));
            Assert.Equal(expected.Mark, actual.Mark);
            Assert.Equal(1, actual.Mark!.Level);
            Assert.Equal((expected.Nav!.Kind, expected.Nav.Dest, expected.Nav.Label, expected.Nav.Text, expected.Nav.Depth, expected.Nav.Listed), (actual.Nav!.Kind, actual.Nav.Dest, actual.Nav.Label, actual.Nav.Text, actual.Nav.Depth, actual.Nav.Listed));
            Assert.Equal(NavKind.Heading, actual.Nav.Kind);
            Assert.Equal(1, actual.Nav.Depth);
            var node = Title(actual).Node;
            Assert.Equal(StructureKind.Heading, node.Kind);
            Assert.Equal(1, node.HeadingLevel);
            Assert.Equal(1, node.OutlineLevel);
            Assert.Equal(Title(expected).Node.OutlineLevel, node.OutlineLevel);
            Assert.Equal(expected.StartsPage, actual.StartsPage);
        }
    }
}
