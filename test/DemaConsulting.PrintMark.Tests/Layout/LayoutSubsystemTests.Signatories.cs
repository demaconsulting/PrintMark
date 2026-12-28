using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for the signatories: the stacked layout (its rows, lines, anchors and
///     fields, layers, and the table layout it leaves alone), the character styles of the signatory texts, and the empty text
///     of a group. Parts and layers are laid out by <see cref="Paginator"/> with the block layouter and the page layer painter
///     below it.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     The theme text of a stacked layout with one group, written for each test to add its own keys.
    /// </summary>
    private const string StackedKeys = "signatories:\n  layout: stacked\n  groups: [{id: g, key: g, heading: Signers}]\n";

    /// <summary>
    ///     Makes the metadata of a document with signers: each person is a list of <c>name=value</c> pairs.
    /// </summary>
    private static MetaMap SignerMetadata(params string[][] people) =>
        MetaMap.Empty.With("title", new MetaScalar("Sign")).With(
            "g",
            new MetaList(people.Select(person => (MetaValue)new MetaMap(person.Select(pair =>
            {
                var at = pair.IndexOf('=', StringComparison.Ordinal);
                return new KeyValuePair<string, MetaValue>(pair[..at], new MetaScalar(pair[(at + 1)..]));
            })))));

    /// <summary>
    ///     Lays out a signatories part (a heading and the groups of signers).
    /// </summary>
    private static PageLayout LaySigners(Theme theme, MetaMap metadata, bool fields = false) =>
        Paginator.Paginate(
            [new PartInput("sign", 0, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories, SignatureFields = fields }],
            theme,
            FontLibrary.Default,
            metadata);

    /// <summary>
    ///     Gets the lines of text of a layout that are not content (the lines and anchors drawn as decoration).
    /// </summary>
    private static List<PlacedText> DecorationOf(PageLayout layout) =>
        [.. layout.Pages.SelectMany(page => page.Items).OfType<PlacedText>().Where(text => text.Role != ItemRole.Content && text.Role != ItemRole.Header && text.Role != ItemRole.Footer)];

    /// <summary>
    ///     Gets the rules that are signature or date lines (not the running rules of the page).
    /// </summary>
    private static List<PlacedRule> SignRules(PageLayout layout) =>
        [.. layout.Pages.SelectMany(page => page.Items).OfType<PlacedRule>().Where(rule => rule.Bounds.Height < 2 && rule.Bounds.Width < 400)];

    /// <summary>
    ///     Proves that a signer block that is taller than the whole content area cannot be kept whole: the pages break where the
    ///     content stops fitting, no row of any signer is dropped, the order of the rows is kept, every signature line is
    ///     drawn, and the block is reported once as one that cannot be placed (PM0022), while a page that can hold a block
    ///     keeps it whole and reports nothing.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_BlockTallerThanAPage_SplitsWithoutLosingRowsAndReports()
    {
        // Arrange: a content area of 40 points is shorter than the headings with the first block, and than a block
        static string Page(int margin) => $"page-templates:\n  default:\n    size: letter\n    margins: {{top: {margin}, bottom: {margin}, left: 72, right: 72}}\n";
        var rows = "  rows: [\"{name}\", \"{role}\", \"{signature-line:20ch}\"]\n";
        var tall = TemplateTheme(StackedKeys + rows + Page(376));
        var roomy = TemplateTheme(StackedKeys + rows + Page(72));
        var metadata = SignerMetadata(["name=Ann Author", "role=Writer"], ["name=Bob Boss", "role=Editor"]);

        // Act
        var split = LaySigners(tall, metadata);
        var whole = LaySigners(roomy, metadata);

        // Assert: every row is placed in order over several pages, with both lines, and the blocks that cannot be placed
        // whole are reported by their signer (the first with the heading)
        Assert.True(split.PageCount > 2);
        Assert.Equal(["Signatures", "Signers", "Ann Author", "Writer", "Bob Boss", "Editor"], ContentLines(split));
        Assert.Equal(2, SignRules(split).Count);
        Assert.All(split.Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Info), d => Assert.Equal((DiagnosticCodes.TextOverflow, DiagnosticSeverity.Warning), (d.Code, d.Severity)));
        Assert.Contains(split.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow && d.Message.Contains("'Ann Author'", StringComparison.Ordinal));
        Assert.Contains(split.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow && d.Message.Contains("'Bob Boss'", StringComparison.Ordinal));

        // Assert: a page that can hold the blocks keeps them whole
        Assert.Equal(1, whole.PageCount);
        Assert.Equal(ContentLines(split), ContentLines(whole));
        Assert.DoesNotContain(whole.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the row templates of a signer are expanded in order into paragraphs of one division of the structure,
    ///     with the fields of the signer in front of those of the document, that a row of text that is too long wraps like a
    ///     paragraph inside the block, and that the signers do not share a division.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_RowTemplates_ExpandFieldsInOrderAndWrapLikeParagraphs()
    {
        // Arrange
        var theme = TemplateTheme(StackedKeys + "  rows: [\"{name} signs this procedure after the whole review is done by everybody who must see it first\", \"{role}\", \"{company}\"]\n");
        var metadata = SignerMetadata(["name=Ann Author", "role=Writer", "company=Signer Co"], ["name=Bob Boss", "role=Editor"]).With("company", new MetaScalar("Document Co"));

        // Act
        var layout = LaySigners(theme, metadata);

        // Assert: the long row wraps into lines of one paragraph that stay in the content area, then the role and the company
        var content = AllContent(layout);
        var texts = content.Select(text => text.Text).ToList();
        Assert.Equal(["Writer", "Signer Co"], texts.Where(text => text is "Writer" or "Signer Co"));
        Assert.Equal(["Editor", "Document Co"], texts.Where(text => text is "Editor" or "Document Co"));
        var wrapped = content.Where(text => text.Node?.Kind == StructureKind.Paragraph && text.Node == content.First(item => item.Text.StartsWith("Ann", StringComparison.Ordinal)).Node).ToList();
        Assert.True(wrapped.Count > 1);
        Assert.All(content, text => Assert.InRange(text.Bounds.Right, 72, 540.01));

        // Assert: one division for each signer holds the paragraphs of its rows
        var first = content.First(text => text.Text.StartsWith("Ann", StringComparison.Ordinal)).Node!.Parent;
        var second = content.First(text => text.Text.StartsWith("Bob", StringComparison.Ordinal)).Node!.Parent;
        Assert.Equal(StructureKind.Division, first!.Kind);
        Assert.NotSame(first, second);
        Assert.Same(first, content.Single(text => text.Text == "Signer Co").Node!.Parent);
        Assert.Same(second, content.Single(text => text.Text == "Document Co").Node!.Parent);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves when a row is left out of a signer block: rows whose fields all have no value (an empty value or a field that
    ///     is not there, also next to literal text) and rows of white space are left out without a note, while a row of
    ///     literal text, a row with a value, a row with a line, and a row of two braces stay.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_RowOmission_LeavesOutRowsWithoutAValueOrText()
    {
        // Arrange
        var theme = TemplateTheme(StackedKeys
            + "  rows:\n    - \"Fixed text\"\n    - \"Role: {role}\"\n    - \"{ghost}{role}\"\n    - \"{blank}\"\n    - \"{name}{role}\"\n    - \"{signature-line:10ch}\"\n    - \"{{x}}\"\n");
        var metadata = SignerMetadata(["name=Ann Author", "blank= "], ["name=Bob Boss", "role=Writer"]);

        // Act
        var layout = LaySigners(theme, metadata);

        // Assert
        Assert.Equal(
            ["Signatures", "Signers", "Fixed text", "Ann Author", "{x}", "Fixed text", "Role: Writer", "Writer", "Bob BossWriter", "{x}"],
            ContentLines(layout));
        Assert.Equal(2, SignRules(layout).Count);

        // Assert: the only report is the one for the field that nothing defines (issue 60), and the omitted rows add none
        var reported = Assert.Single(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info || d.Code == DiagnosticCodes.MissingField);
        Assert.Equal((DiagnosticSeverity.Info, DiagnosticCodes.MissingField), (reported.Severity, reported.Code));
        Assert.Contains("'{ghost}'", reported.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the rows of the stacked layout have the group heading, the place in the group (starting again in each
    ///     group), and the document-wide number on the row of every signer (issue 60), also with the signers of a group that
    ///     rolls over to a second page, with no report, while a field that nothing defines is reported once.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_RowFields_GroupIndexAndNumber_AreOnEverySignersRow()
    {
        // Arrange: one author and thirty approvers, so that the approvers need two pages
        const string keys = "signatories:\n  layout: stacked\n  groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]\n";
        static MetaList People(string prefix, int count) =>
            new(Enumerable.Range(1, count).Select(i => (MetaValue)new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar(prefix + " " + i))])));
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Sign")).With("author", People("Ann", 1)).With("approver", People("Bob", 30));
        var theme = TemplateTheme(keys + "  rows: [\"{group} {index}/{n}  {signature-line:60pt}\", \"{name}\"]\n");
        var unknown = TemplateTheme(keys + "  rows: [\"{group.heading} {signature-line:60pt}\", \"{name}\"]\n");

        // Act
        var layout = LaySigners(theme, metadata);
        var reported = LaySigners(unknown, metadata);

        // Assert: every signing line starts with its own group, the numbers restart per group and count over the document
        var lines = ContentLines(layout).Select(line => line.Trim()).ToList();
        var signing = lines.Where(line => line.StartsWith("Author ", StringComparison.Ordinal) && line.Contains('/', StringComparison.Ordinal)
            || line.StartsWith("Approver ", StringComparison.Ordinal) && line.Contains('/', StringComparison.Ordinal)).ToList();
        Assert.Equal(31, signing.Count);
        Assert.Equal("Author 1/1", signing[0]);
        Assert.Equal(Enumerable.Range(1, 30).Select(i => $"Approver {i}/{i + 1}"), signing.Skip(1));
        Assert.True(layout.PageCount >= 3);
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: the unknown field is reported once, whatever the number of signers
        var report = Assert.Single(reported.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal(DiagnosticSeverity.Info, report.Severity);
    }

    /// <summary>
    ///     Proves that signature and date lines are drawn at their length (a length in characters being that many underscore
    ///     widths, a length in points that many points), as rules below the baseline or as underscores that are decoration,
    ///     that lines are shortened in proportion when their row is wider than the block, and that a row that is too wide even
    ///     without its lines is reported once.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_Lines_AreDrawnAtTheirLengthAndShortenedToFit()
    {
        // Arrange
        const string row = "  rows: [\"Sign {signature-line:20ch} on {date-line:50pt}\"]\n";
        var rule = TemplateTheme(StackedKeys + row);
        var underscore = TemplateTheme(StackedKeys + row + "  line: {style: underscore}\n");
        var wide = TemplateTheme(StackedKeys + "  rows: [\"Sign {signature-line:400pt} {date-line:200pt}\"]\n");
        var tooWide = TemplateTheme(StackedKeys + "  rows: [\"" + string.Join(' ', Enumerable.Repeat("a very long label", 14)) + " {signature-line:100pt}\"]\n");
        var metadata = SignerMetadata(["name=Ann Author"]);

        // Act
        var ruled = LaySigners(rule, metadata);
        var scored = LaySigners(underscore, metadata);
        var shortened = LaySigners(wide, metadata);
        var reported = LaySigners(tooWide, metadata);

        // Assert: a rule of 20 underscore widths and one of 50 points, below the text of the row
        var sign = AllContent(ruled).Single(text => text.Text == "Sign");
        var underscoreWidth = sign.Runs[0].Face.Measure("_", sign.Runs[0].Size);
        var rules = SignRules(ruled);
        Assert.Equal([20 * underscoreWidth, 50], rules.Select(item => item.Bounds.Width), new DoubleComparer());
        Assert.All(rules, item => Assert.True(item.Bounds.Y > sign.Bounds.Y));

        // Assert: the same lines as underscores are decoration, not content
        Assert.Empty(SignRules(scored));
        var marks = DecorationOf(scored).Where(text => text.Text.Contains('_', StringComparison.Ordinal)).ToList();
        Assert.Equal(20, marks[0].Text.Length);
        Assert.DoesNotContain(AllContent(scored), text => text.Text.Contains('_', StringComparison.Ordinal));

        // Assert: lines of 400 and 200 points are shortened by the same factor to end at the edge of the block, nothing reported
        var shrunk = SignRules(shortened);
        Assert.Equal(2, shrunk[0].Bounds.Width / shrunk[1].Bounds.Width, 6);
        Assert.InRange(shrunk[1].Bounds.Right, 72, 540.01);
        Assert.DoesNotContain(shortened.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: a row that does not fit without its line is reported once
        var report = Assert.Single(reported.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("wider than the block", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the anchors and the lines stay out of the structure (decoration, not content) while the texts are
    ///     content in paragraphs, that the anchors are numbered like the signers and sit on the first line of their kind, that
    ///     the signature field is placed on the first signature line of each signer when the surface asks for fields (and
    ///     only then), and that a theme can switch the anchors off.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_AnchorsAndSignatureFields_SitOnTheFirstLinesAndStayOutOfTheStructure()
    {
        // Arrange
        var theme = TemplateTheme(StackedKeys + "  rows: [\"{signature-line:100pt} {signature-line:50pt} {date-line:50pt}\", \"{name}\"]\n  signature-fields: {height: 30}\n");
        var noAnchors = TemplateTheme(StackedKeys + "  rows: [\"{signature-line:100pt}\"]\n  anchors: {enabled: false}\n");
        var metadata = SignerMetadata(["name=Ann Author"], ["name=Bob Boss"]);

        // Act
        var with = LaySigners(theme, metadata, fields: true);
        var without = LaySigners(theme, metadata);
        var off = LaySigners(noAnchors, metadata);

        // Assert: the anchors of each signer, one for the first line of each kind, are decoration
        var anchors = DecorationOf(with).Select(text => text.Text).ToList();
        Assert.Equal([@"\s1\", @"\d1\", @"\s2\", @"\d2\"], anchors);
        Assert.DoesNotContain(AllContent(with), text => text.Text.Contains('\\', StringComparison.Ordinal));
        Assert.All(AllContent(with).Where(text => text.Text.StartsWith("Ann", StringComparison.Ordinal) || text.Text.StartsWith("Bob", StringComparison.Ordinal)), text => Assert.Equal(StructureKind.Paragraph, text.Node!.Kind));

        // Assert: one field for each signer, 100 points wide and 30 high with its bottom on the first signature line
        var fields = with.Pages.SelectMany(page => page.Items).OfType<PlacedSignatureField>().ToList();
        Assert.Equal(["Signature1", "Signature2"], fields.Select(field => field.Name));
        Assert.All(fields, field => Assert.Equal((100d, 30d), (field.Bounds.Width, field.Bounds.Height)));
        var firstLines = SignRules(with).Where(rule => Math.Abs(rule.Bounds.Width - 100) < 0.01).ToList();
        Assert.Equal(firstLines.Select(rule => rule.Bounds.Y), fields.Select(field => field.Bounds.Bottom), new DoubleComparer());
        Assert.Empty(without.Pages.SelectMany(page => page.Items).OfType<PlacedSignatureField>());

        // Assert: a theme can switch the anchors off
        Assert.Empty(DecorationOf(off));
        Assert.Equal(2, SignRules(off).Count);
    }

    /// <summary>
    ///     Proves that the row style sets the look of the rows (size, weight, alignment) and that a character style in a row
    ///     template styles its piece while the value of a field cannot write one.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_RowStyleAndSpans_StyleAndAlignTheRows()
    {
        // Arrange
        var theme = TemplateTheme(
            StackedKeys + "  rows: [\"[Name:]{.label} {name}\", \"{role}\"]\n  row-style: centered\nstyles:\n  centered: {align: center, size: 14, bold: true}\n  spans:\n    label: {italic: true}\n");
        var metadata = SignerMetadata(["name=Ann [Author]{.label}", "role=Writer"]);

        // Act
        var layout = LaySigners(theme, metadata);

        // Assert: the rows are centered in the block, at the size and weight of the style
        var rows = AllContent(layout).Where(text => text.Node?.Parent?.Kind == StructureKind.Division).ToList();
        Assert.Equal(["Name: Ann [Author]{.label}", "Writer"], rows.Select(text => text.Text));
        Assert.All(rows, text => Assert.Equal(306, text.Bounds.X + (text.Bounds.Width / 2), 3));
        Assert.All(rows.SelectMany(text => text.Runs), run => Assert.Equal((14d, true), (run.Size, run.Face.Bold)));

        // Assert: the piece in the span is italic, and the same words in the value of the field are plain text
        Assert.Equal([true, false], rows[0].Runs.Take(2).Select(run => run.Face.Italic));
        Assert.DoesNotContain(rows[0].Runs.Skip(1), run => run.Face.Italic);
    }

    /// <summary>
    ///     Proves that a signatories layer stacks the signers in its box as the layer asks (its own layout and rows) while the
    ///     part of the same document stays a table, with the same signer numbers, and that a layer whose fixed box cannot hold
    ///     every signer keeps whole signer blocks and continues the rest, whole, on the page that follows, with no report.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_Layer_StacksInItsBoxAndContinuesWholeBlocksOnTheNextPage()
    {
        // Arrange
        static Theme Layered(string box) => TemplateTheme(
            "signatories:\n  groups: [{id: g, key: g, heading: Signers}]\npage-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "    layers:\n      - {id: sign, kind: signatories, layout: stacked, rows: [\"{name}\", \"{role}\", \"{signature-line:20ch}\"], " + box + "}\n");
        var metadata = SignerMetadata(["name=Ann Author", "role=Writer"], ["name=Bob Boss", "role=Editor"], ["name=Cy Close", "role=Reader"]);
        PageLayout Lay(Theme theme) => Paginator.Paginate(
            [new PartInput("a", 0, null, false, Doc(Para("Body text."))), new PartInput("sign", 1, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories, Start = PartStart.Next }],
            theme,
            FontLibrary.Default,
            metadata);
        static List<string> LayerLines(PageLayout layout) => [.. layout.Pages[0].Items.OfType<PlacedText>().Where(text => text.Role == ItemRole.Content && text.Bounds.Y >= 99).Select(text => text.Text)];

        // Act
        var open = Lay(Layered("box: {left: 72, width: 300, top: 100}"));
        var bottom = open.Pages[0].Items.OfType<PlacedText>().Single(text => text.Text == "Editor").Bounds.Bottom;
        var short1 = Lay(Layered($"box: {{left: 72, width: 300, top: 100, height: {(bottom - 100 + 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture)}}}"));

        // Assert: the cover page stacks the three signers, and the part on the next page is the table with the same numbers
        Assert.Equal(["Signers", "Ann Author", "Writer", "Bob Boss", "Editor", "Cy Close", "Reader"], LayerLines(open));
        Assert.Contains(open.Pages[1].Items.OfType<PlacedText>(), text => text.Text == "Name");
        Assert.DoesNotContain(open.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: the box that cannot hold the third signer's block gives whole blocks of the first two signers on its own
        // page, and the page that follows carries the rest under a continued heading, with no report
        Assert.Equal(["Signers", "Ann Author", "Writer"], LayerLines(short1));
        Assert.Equal(["Signers (continued)", "Bob Boss", "Editor", "Cy Close", "Reader"], ContentOf(short1.Pages[1]).Select(text => text.Text));
        Assert.DoesNotContain(short1.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
    }

    /// <summary>
    ///     Proves that a theme that does not choose the stacked layout keeps the table of the signers (a column header, a cell
    ///     for each field, the lines in their cells) whatever stacked keys it states, which change nothing.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_TableLayout_StaysATableWhateverTheStackedKeysSay()
    {
        // Arrange
        var plain = TemplateTheme("signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n");
        var keys = TemplateTheme("signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n  signer-gap: 40\n  rows: [\"{name}\"]\n  line: {style: underscore, length: 20}\n");
        var metadata = SignerMetadata(["name=Ann Author", "role=Writer"]);

        // Act
        var table = LaySigners(plain, metadata);
        var restated = LaySigners(keys, metadata);

        // Assert: the column header and the cell texts of a table, with a cell for each column in the structure
        Assert.Equal(["Signatures", "Signers", "Name", "Role", "Company", "Signature", "Date", "Ann Author", "Writer"], ContentLines(table));
        Assert.NotEmpty(table.Pages.SelectMany(page => page.Items).OfType<PlacedCellAnchor>());
        Assert.Equal(DescribeItems(table), DescribeItems(restated));
    }

    /// <summary>
    ///     Proves that the title, the group heading, and the empty text of the signatories take character styles, that the
    ///     fields of each piece are filled in after the markers are split off (a value that looks like a span stays text), in
    ///     the table layout and in the stacked layout, and that the rows of a stacked block take them too.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CharacterStyles_SignatoryTitleHeadingAndEmptyText_CarryTheirStyles()
    {
        // Arrange
        const string spans = "styles:\n  spans:\n    label: {bold: true}\n    ph: {color: \"#1F5FBF\", italic: true}\n    caps: {text-transform: uppercase}\n";
        const string group = "signatories:\n  groups: [{id: g, key: g, heading: \"[Approvers]{.label}\", empty: \"[N/A]{.ph} for {docnumber}\", show-empty: true}]\n";
        var table = TemplateTheme(spans + group);
        var stacked = TemplateTheme(spans + group + "  layout: stacked\n  rows: [\"[Name:]{.label} {name}\"]\n");
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Sign")).With("docnumber", new MetaScalar("HL [1]{.caps}"));
        var heading = new Heading(1, [new TextRun("Sign-off "), new Span("caps", [new TextRun("now")])], string.Empty, Source, 1);
        PageLayout Lay(Theme theme, MetaMap data) => Paginator.Paginate([new PartInput("sign", 0, null, false, Doc(heading)) { Kind = PartKind.Signatories }], theme, FontLibrary.Default, data);

        // Act
        var layout = Lay(table, metadata);
        var rows = Lay(stacked, metadata.With("g", new MetaList([new MetaMap([new KeyValuePair<string, MetaValue>("name", new MetaScalar("Ann"))])])));

        // Assert: the title has its capitals, the heading its weight, and the empty text its color with a field of the document
        Assert.DoesNotContain(layout.Diagnostics.Concat(rows.Diagnostics), d => d.Severity != DiagnosticSeverity.Info);
        var content = AllContent(layout);
        Assert.Equal(["Sign-off NOW", "Approvers", "N/A for HL [1]{.caps}"], content.Select(text => text.Text));
        Assert.Equal(["Sign-off ", "NOW"], content[0].Runs.Select(run => run.Text));
        Assert.True(content[1].Runs[0].Face.Bold);
        Assert.Equal(["N/A", " for HL [1]{.caps}"], content[2].Runs.Select(run => run.Text));
        Assert.Equal((true, Rgb.FromHex("#1F5FBF")), (content[2].Runs[0].Face.Italic, content[2].Runs[0].Color));
        Assert.False(content[2].Runs[1].Face.Italic);

        // Assert: the rows of a stacked block take the styles of their pieces
        var row = AllContent(rows).Single(text => text.Text == "Name: Ann");
        Assert.Equal(["Name:", " Ann"], row.Runs.Select(run => run.Text));
        Assert.Equal([true, false], row.Runs.Select(run => run.Face.Bold));
    }

    /// <summary>
    ///     Proves that the signers' defaults of the stacked layout are not changed by an empty text: a table with the empty text
    ///     of the theme in the area between two columns (a valid pair of the columns drawn) is placed with no report, while a
    ///     pair that is not drawn is reported once however many groups are empty, with the whole width used, and that the stacked
    ///     layout has no columns, so that the pair is ignored without a report and the block width is used.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoryEmptyText_Columns_ReportedOnceWhenNotDrawnAndIgnoredInTheStackedLayout()
    {
        // Arrange
        const string groups = "signatories:\n  groups: [{id: g, key: g, heading: One, empty: Nobody, show-empty: true}, {id: h, key: h, heading: Two, empty: Nobody, show-empty: true}]\n";
        static Theme Themed(string extra) => TemplateTheme(groups + extra);
        PartInput[] parts = [new PartInput("sign", 0, null, false, Doc()) { Kind = PartKind.Signatories }];
        PageLayout Lay(Theme theme) => Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty);
        static double Left(PageLayout layout) => layout.Pages[0].Items.OfType<PlacedText>().First(text => text.Text == "Nobody").Bounds.X;

        // Act
        var whole = Lay(Themed(string.Empty));
        var valid = Lay(Themed("  empty-text: {columns: [company, date]}\n"));
        var lost = Lay(Themed("  empty-text: {columns: [company, ghost]}\n"));
        var wrongOrder = Lay(Themed("  empty-text: {columns: [date, company]}\n"));
        var stacked = Lay(Themed("  layout: stacked\n  empty-text: {columns: [company, date]}\n"));

        // Assert: a valid pair moves the text into the area between the columns and is not reported
        Assert.DoesNotContain(valid.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(Left(valid) > Left(whole) + 150);

        // Assert: a pair that is not drawn, or is drawn in the other order, is reported once for the document, without a place
        foreach (var layout in new[] { lost, wrongOrder })
        {
            var report = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
            Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
            Assert.Equal((null, null), (report.Source, report.Line));
            Assert.Equal(Left(whole), Left(layout), 3);
        }

        // Assert: the stacked layout has no columns, so nothing is reported and the text is at the left edge of the block
        Assert.DoesNotContain(stacked.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(72, Left(stacked), 3);
    }

    /// <summary>
    ///     Proves that the row gap of the stacked layout moves the rows of a signer apart through the whole layout: the second
    ///     row template is that far below the first, a template that is left out adds none, the first row of the next signer
    ///     keeps the signer gap, a gap of 0 lays out the page as without the key, and the table layout ignores the gap.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_RowGap_SpacesTheRowsOfASignerAndTheTableIgnoresIt()
    {
        // Arrange: the first signer has no company, the second has a role only
        const string rows = "  rows: [\"{name}\", \"{role}\", \"{company}\"]\n";
        var plain = TemplateTheme(StackedKeys + rows);
        var gapped = TemplateTheme(StackedKeys + rows + "  row-gap: 14\n");
        var zero = TemplateTheme(StackedKeys + rows + "  row-gap: 0\n");
        const string tableKeys = "signatories:\n  groups: [{id: g, key: g, heading: Signers}]\n";
        var table = TemplateTheme(tableKeys);
        var tableGapped = TemplateTheme(tableKeys + "  row-gap: 14\n");
        var metadata = SignerMetadata(["name=Ann Author", "role=Writer"], ["role=Editor"]);

        // Act
        var before = LaySigners(plain, metadata);
        var after = LaySigners(gapped, metadata);
        static double Top(PageLayout layout, string text) => AllContent(layout).Single(line => line.Text == text).Bounds.Y;

        // Assert: the role of the first signer is 14 points lower, and so is everything below it, by the same 14 points
        Assert.Equal(["Signatures", "Signers", "Ann Author", "Writer", "Editor"], ContentLines(after));
        Assert.Equal(14, (Top(after, "Writer") - Top(after, "Ann Author")) - (Top(before, "Writer") - Top(before, "Ann Author")), 6);
        Assert.Equal(14, Top(after, "Editor") - Top(before, "Editor"), 6);

        // Assert: the second signer starts with its role (the name template is left out) and gets the signer gap, not the row gap
        Assert.Equal(Top(before, "Editor") - Top(before, "Writer"), Top(after, "Editor") - Top(after, "Writer"), 6);
        Assert.DoesNotContain(after.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);

        // Assert: a gap of 0 and the table layout leave the page as it was
        Assert.Equal(DescribeItems(before), DescribeItems(LaySigners(zero, metadata)));
        Assert.Equal(DescribeItems(LaySigners(table, metadata)), DescribeItems(LaySigners(tableGapped, metadata)));
        Assert.NotEqual(DescribeItems(before), DescribeItems(after));
    }

    /// <summary>
    ///     Proves that small capitals reach the rows of a stacked signer block that have a signature or date line: the text
    ///     is drawn as pieces of capitals at the small size and letters at the full size, the line starts after the pieces,
    ///     and a row without a line is drawn the same way.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_SmallCaps_SplitTheRowsWithLinesAndThoseWithout()
    {
        // Arrange
        var theme = TemplateTheme(StackedKeys + "  rows: [\"Task {signature-line:100pt}\", \"{name}\"]\n  row-style: caps\nstyles:\n  caps: {font-variant: small-caps, small-caps-size: 70%}\n");
        var metadata = SignerMetadata(["name=Ann Bell"]);

        // Act
        var layout = LaySigners(theme, metadata);
        var signed = AllContent(layout).Single(text => text.Text.StartsWith("TASK", StringComparison.Ordinal));
        var name = AllContent(layout).Single(text => text.Text == "ANN BELL");
        var rule = SignRules(layout).Single();

        // Assert: the pieces at the sizes of the style, each as wide as its text at that size
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var size = signed.Runs[0].Size;
        Assert.Equal(["T", "ASK"], signed.Runs.Take(2).Select(run => run.Text));
        Assert.Equal([size, size * 0.7], signed.Runs.Take(2).Select(run => run.Size));
        Assert.Equal(["A", "NN", " B", "ELL"], name.Runs.Select(run => run.Text));
        Assert.Equal([size, size * 0.7, size, size * 0.7], name.Runs.Select(run => run.Size));
        Assert.All(signed.Runs.Concat(name.Runs), run => Assert.Equal(run.Face.Measure(run.Text, run.Size), run.Width, 9));
        Assert.Equal(name.Runs.Sum(run => run.Width), name.Bounds.Width, 6);

        // Assert: the line is drawn after the pieces and has the length that was asked for
        Assert.Equal(100, rule.Bounds.Width, 6);
        Assert.True(rule.Bounds.X >= signed.Bounds.Right - 0.001);
    }

    /// <summary>
    ///     Proves that the Layout subsystem continues the signers of a boxed, padded, bordered signatories layer in its box on
    ///     every page that follows: at the left edge and width of the box less the padding, inside the border of the layer,
    ///     with the title above the box when the theme says so, and every signer once.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoryContinuation_BoxedLayer_RowsStandInTheBoxOnEveryPage()
    {
        // Arrange: a cover whose layer is 40 points in from the frame on the left, padded by 12, and bordered
        var theme = TemplateTheme(
            StackedKeys + "  rows: [\"{name}\", \"{signature-line:20ch}\"]\n"
            + "page-templates:\n  default:\n    size: letter\n    margins: {top: 72, bottom: 72, left: 72, right: 72}\n"
            + "  cover:\n    inherits: default\n    layers:\n      - {id: sign, kind: signatories, title: Approvals, padding: 12, border: {color: \"#336699\"}, continuation-title-position: above, box: {of: content, left: 40, right: 0, bottom: 0, height: auto, max-height: 200}}\n");
        var metadata = SignerMetadata(Enumerable.Range(1, 30).Select(n => new[] { $"name=Signer {n:00}" }).ToArray());
        PartInput[] parts =
        [
            new("cover", 0, "cover", false, new Document([], [])) { Kind = PartKind.Cover },
            new("body", 1, null, false, Doc(Para("Body."))) { Start = PartStart.Next }
        ];

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, metadata);

        // Assert: every signer once and in order, every page that has some at the same left edge (72 + 40 + 12)
        var signers = layout.Pages.SelectMany(ContentOf).Where(text => text.Text.StartsWith("Signer ", StringComparison.Ordinal)).ToList();
        Assert.Equal(Enumerable.Range(1, 30).Select(n => $"Signer {n:00}"), signers.Select(text => text.Text));
        Assert.All(signers, text => Assert.Equal(124, text.Bounds.X, 0.01));
        Assert.True(layout.PageCount >= 4, $"{layout.PageCount} pages");

        // Assert: the border is on every page of the layer, from the left edge of the box, and not on the body page
        var layerPages = Enumerable.Range(0, layout.PageCount - 1).ToList();
        Assert.All(layerPages, page => Assert.Equal(112, layout.Pages[page].Items.OfType<PlacedShape>().Single(shape => shape.Stroke is not null).Bounds.X, 0.01));
        Assert.DoesNotContain(layout.Pages[^1].Items, item => item is PlacedShape { Stroke: not null });

        // Assert: the title above the box stands at the left edge of the box, above the border
        foreach (var page in layerPages.Skip(1))
        {
            var title = layout.Pages[page].Items.OfType<PlacedText>().First(text => text.Text.StartsWith("Approvals", StringComparison.Ordinal));
            Assert.Equal(112, title.Bounds.X, 0.01);
            Assert.True(title.Bounds.Bottom <= layout.Pages[page].Items.OfType<PlacedShape>().Single(shape => shape.Stroke is not null).Bounds.Y + 0.01);
        }

        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that the Layout subsystem lays out a group without signers by the empty rows of the theme through a
    ///     signatories part: its label and text line up with the rows of the signer (the label in the label column, the text at
    ///     the signing line), a theme without the key leaves the page as it was, the table layout ignores the key, and nothing a
    ///     signer is asked for (a line, an anchor) is drawn for the empty group.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_StackedSignatories_EmptyRows_LineUpAnEmptyGroupWithTheSignersAndTheTableIgnoresThem()
    {
        // Arrange
        const string groups = "  groups: [{id: g, key: g, heading: \"Signer:\"}, {id: e, key: e, heading: \"Approver:\", empty: \"N/A: none\"}]\n  group-headings: false\n";
        const string rows = "  rows: [\"{group:99pt:right}{gap:20pt}{signature-line:160pt}\"]\n";
        const string emptyRows = "  empty-rows: [\"{group:99pt:right}{gap:20pt}{empty}\"]\n";
        var plain = TemplateTheme("signatories:\n  layout: stacked\n" + groups + rows);
        var aligned = TemplateTheme("signatories:\n  layout: stacked\n" + groups + rows + emptyRows);
        var tablePlain = TemplateTheme("signatories:\n" + groups);
        var tableRows = TemplateTheme("signatories:\n" + groups + emptyRows);
        var metadata = SignerMetadata(["name=Ann Bell"]);

        // Act
        var before = LaySigners(plain, metadata);
        var after = LaySigners(aligned, metadata);

        // Assert: without the key the text is one paragraph at the left edge; with it the text starts at the signing line
        var rule = SignRules(after).Single();
        var label = AllContent(after).Single(text => text.Text == "Approver:");
        var text = AllContent(after).Single(item => item.Text == "N/A: none");
        Assert.Equal(72, AllContent(before).Single(item => item.Text == "N/A: none").Bounds.X, 0.01);
        Assert.DoesNotContain(AllContent(before), item => item.Text == "Approver:");
        Assert.Single(SignRules(before));
        Assert.Equal(72 + 99, label.Bounds.Right, 0.5);
        Assert.Equal(rule.Bounds.X, text.Bounds.X, 0.5);
        Assert.Equal(label.Bounds.Y, text.Bounds.Y, 0.01);

        // Assert: only the signer has a line and an anchor, and the table layout leaves the page as it was
        Assert.Single(SignRules(after));
        Assert.Single(DecorationOf(after), text => text.Text.StartsWith(@"\s", StringComparison.Ordinal));
        Assert.Equal(DescribeItems(LaySigners(tablePlain, metadata)), DescribeItems(LaySigners(tableRows, metadata)));
        Assert.DoesNotContain(after.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Compares numbers to a thousandth, so that the lengths of lines compare as lists.
    /// </summary>
    private sealed class DoubleComparer : IEqualityComparer<double>
    {
        /// <inheritdoc />
        public bool Equals(double x, double y) => Math.Abs(x - y) < 0.001;

        /// <inheritdoc />
        public int GetHashCode(double obj) => 0;
    }
}
