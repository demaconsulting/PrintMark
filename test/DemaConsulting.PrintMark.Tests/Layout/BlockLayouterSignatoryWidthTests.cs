using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the widths on the text fields of a stacked signatory row and for <c>{gap:W}</c> as
///     <see cref="BlockLayouter"/> lays them out: signing lines that start at the same place in every row, text that
///     wraps inside its width and is never cut, a name row indented to the line, the units, the fields inside a
///     conditional group, and the report of a malformed width.
/// </summary>
public class BlockLayouterSignatoryWidthTests
{
    private const double Width = 468;

    private const string Groups = "  groups: [{id: a, key: a, heading: Author}, {id: b, key: b, heading: Approver}]\n";

    private const string AlignedRows = "  rows: [\"{group:60pt}{signature-line:100pt}  Date {date-line:40pt}\", \"{gap:60pt}{name}{?, {role}}{?, {company}}\"]\n";

    private static MetaMap Person(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, MetaValue>(field.Key, new MetaScalar(field.Value))));

    private static MetaMap People(params (string Key, MetaMap[] Persons)[] lists) =>
        new(lists.Select(list => new KeyValuePair<string, MetaValue>(list.Key, new MetaList([.. list.Persons.Select(person => (MetaValue)person)]))));

    private static readonly MetaMap Metadata = People(
        ("a", [Person(("name", "Jane Doe"), ("role", "Lead Engineer"), ("company", "ACME"))]),
        ("b", [Person(("name", "John Smith")), Person(("name", "Mary Major"), ("role", "Reviewer"))]));

    private static Theme Bind(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static Theme Stacked(string rows = AlignedRows, string groups = Groups, string extra = "", string styles = "") =>
        Bind("signatories:\n  layout: stacked\n  group-headings: false\n" + extra + rows + groups + styles);

    private static SignatoryRequest Request(Theme theme, MetaMap metadata, bool strict = false, double width = Width, bool anchors = false, FieldContext? fields = null)
    {
        var style = theme.Signatories;
        var groups = SignatoryModel.Resolve(style, metadata, []);
        return new SignatoryRequest(groups, style.Columns, width, anchors, false, fields ?? new FieldContext(metadata, null, strict))
        {
            SignatureFields = anchors
        };
    }

    private static List<FlowRow> Lay(Theme theme, MetaMap metadata, out BlockLayouter layouter, bool strict = false, double width = Width, bool anchors = false, FieldContext? fields = null)
    {
        layouter = new BlockLayouter(theme, FontLibrary.Default);
        return [.. layouter.BuildSignatoryLayout(Request(theme, metadata, strict, width, anchors, fields), 0).Rows];
    }

    private static List<FlowRow> Lay(Theme theme, MetaMap metadata) => Lay(theme, metadata, out _);

    private static List<RowText> TextsOf(FlowRow row) =>
        [.. row.Items.OfType<RowText>().Where(text => !text.Decoration)];

    private static List<string> TextOf(IEnumerable<FlowRow> rows) =>
        [.. rows.SelectMany(row => row.Items).OfType<RowText>().Where(text => !text.Decoration).Select(text => text.Line.Text)];

    private static IEnumerable<FlowRow> LineRows(IEnumerable<FlowRow> rows) =>
        rows.Where(row => row.Items.OfType<RowBox>().Any());

    private static double RuleX(FlowRow row) => row.Items.OfType<RowBox>().First().X;

    /// <summary>
    ///     Proves the reproduction of issue 65: with <c>{group:60pt}</c> the signing line of every row starts at 60 points
    ///     whatever the label (Author is shorter than Approver), whatever the size of the row font and whatever the unit,
    ///     and the name row, indented by <c>{gap:60pt}</c>, starts at the same place as the line.
    /// </summary>
    /// <param name="width">The width of the label and the gap.</param>
    /// <param name="size">The size of the row font in points, or null for the body size.</param>
    /// <param name="expected">The expected start of the line in points, or 0 when it depends on the font (<c>ch</c>).</param>
    [Theory]
    [InlineData("60pt", null, 60.0)]
    [InlineData("60pt", "12", 60.0)]
    [InlineData("60pt", "7", 60.0)]
    [InlineData("8ch", null, 0.0)]
    [InlineData("8ch", "16", 0.0)]
    [InlineData("20mm", null, 56.692913385826771)]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_GroupWidth_StartsEverySigningLineAtTheSameX(string width, string? size, double expected)
    {
        // Arrange
        var rows = $"  rows: [\"{{group:{width}}}{{signature-line:100pt}}  Date {{date-line:40pt}}\", \"{{gap:{width}}}{{name}}{{?, {{role}}}}\"]\n  row-style: sign\n";
        var theme = Stacked(rows, styles: "styles:\n  sign: {" + (size is null ? string.Empty : "size: " + size) + "}\n");

        // Act
        var laid = Lay(theme, Metadata);

        // Assert: three signers with two rows each; every line starts at the same x, and the names start there too
        Assert.Equal(6, laid.Count);
        var lines = LineRows(laid).ToList();
        Assert.Equal(3, lines.Count);
        var x = RuleX(lines[0]);
        Assert.All(lines, row => Assert.Equal(x, RuleX(row), 6));
        Assert.True(x > 0);
        if (expected > 0)
        {
            Assert.Equal(expected, x, 6);
        }

        var names = laid.Where(row => !row.Items.OfType<RowBox>().Any()).ToList();
        Assert.Equal(3, names.Count);
        Assert.All(names, row => Assert.Equal(x, TextsOf(row)[0].X, 6));
        Assert.Equal(["Author", "Approver", "Approver"], laid.Where(row => row.Items.OfType<RowBox>().Any()).Select(row => TextsOf(row)[0].Line.Text));
    }

    /// <summary>
    ///     Proves that a width of <c>ch</c> is the width of the digit "0" in the font of the row: the line starts ten times as
    ///     far for 10ch as for 1ch, and that distance grows with the size of the font.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_ChWidth_IsTheWidthOfZeroInTheRowFont()
    {
        // Arrange
        static Theme For(string size) => Stacked("  rows: [\"{group:W}{signature-line:100pt}\"]\n  row-style: sign\n".Replace("W", "1ch", StringComparison.Ordinal), styles: "styles:\n  sign: {size: " + size + "}\n");
        static Theme Ten(string size) => Stacked("  rows: [\"{group:10ch}{signature-line:100pt}\"]\n  row-style: sign\n", styles: "styles:\n  sign: {size: " + size + "}\n");

        // Act
        var one = RuleX(LineRows(Lay(For("10"), Metadata)).First());
        var ten = RuleX(LineRows(Lay(Ten("10"), Metadata)).First());
        var big = RuleX(LineRows(Lay(For("20"), Metadata)).First());

        // Assert
        Assert.InRange(one, 3, 9);
        Assert.Equal(10 * one, ten, 6);
        Assert.Equal(2 * one, big, 1);
    }

    /// <summary>
    ///     Proves that a label that is longer than its width wraps inside it and is never cut: the row grows taller, every
    ///     line of the label is within the width, all its words are there in order, and the line still starts at the same x
    ///     as that of a short label, on the first line of the label.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_LongLabelWrapsWithinWidthAndGrowsTheRow()
    {
        // Arrange
        const string label = "Chief Approving Officer Group";
        var theme = Stacked(
            "  rows: [\"{group:60pt}{signature-line:100pt}\", \"{gap:60pt}{name}\"]\n",
            "  groups: [{id: a, key: a, heading: Author}, {id: b, key: b, heading: " + label + "}]\n");
        var metadata = People(("a", [Person(("name", "Jane Doe"))]), ("b", [Person(("name", "John Smith"))]));

        // Act
        var laid = Lay(theme, metadata);

        // Assert: the long label has several lines inside the width, in the order of the words, none dropped
        var author = laid[0];
        var approver = laid[2];
        var lines = TextsOf(approver);
        Assert.True(lines.Count > 1, "the label wraps");
        Assert.All(lines, text => Assert.InRange(text.Line.Width, 0, 60.01));
        Assert.Equal(label, string.Join(' ', lines.Select(text => text.Line.Text)));
        Assert.All(lines, text => Assert.Equal(0, text.X, 6));
        Assert.Equal(lines.Select(text => text.Top).Order(), lines.Select(text => text.Top));
        Assert.True(lines.Select(text => text.Top).Distinct().Count() == lines.Count);

        // Assert: the row is taller by the extra lines, and the line is at the same x and on the first line of both
        var lineHeight = lines[1].Top - lines[0].Top;
        Assert.Equal(author.Height + ((lines.Count - 1) * lineHeight), approver.Height, 6);
        Assert.Equal(RuleX(author), RuleX(approver), 6);
        Assert.Equal(author.Items.OfType<RowBox>().First().Top, approver.Items.OfType<RowBox>().First().Top, 6);
    }

    /// <summary>
    ///     Proves that a word that is wider than its width is broken between characters and not cut: every character is
    ///     there, and a width that is narrower than any letter still shows every letter, one on each line.
    /// </summary>
    [Theory]
    [InlineData("30pt")]
    [InlineData("0.5pt")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_WordWiderThanWidth_IsBrokenAndNeverCut(string width)
    {
        // Arrange
        const string word = "Extraordinarily";
        var theme = Stacked("  rows: [\"{group:" + width + "}{signature-line:100pt}\"]\n", "  groups: [{id: b, key: b, heading: " + word + "}]\n");
        var metadata = People(("b", [Person(("name", "John Smith"))]));

        // Act
        var laid = Lay(theme, metadata);

        // Assert
        var lines = TextsOf(laid[0]);
        Assert.True(lines.Count > 1);
        Assert.Equal(word, string.Concat(lines.Select(text => text.Line.Text)));
        Assert.Equal(100, laid[0].Items.OfType<RowBox>().First().Width, 6);
    }

    /// <summary>
    ///     Proves that text that is shorter than its width stands at the left edge of the width and that the next piece
    ///     starts at the end of the width, not at the end of the text.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_ShorterTextIsLeftAlignedInItsWidth()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{name:80pt}X{signature-line:50pt}\"]\n");

        // Act
        var row = Lay(theme, Metadata)[0];

        // Assert
        var texts = TextsOf(row);
        Assert.Equal(["Jane Doe", "X"], texts.Select(text => text.Line.Text));
        Assert.Equal(0, texts[0].X, 6);
        Assert.Equal(80, texts[1].X, 6);
        Assert.Equal(80 + texts[1].Line.Width, RuleX(row), 6);
    }

    /// <summary>
    ///     Proves that a row of a gap and fields without a line is laid out in columns (the name starts at the gap), and
    ///     that its rule for leaving a row out is that of a row of fields: a row whose fields are all empty is left out, a gap
    ///     alone is not a field, and a row with a line keeps an empty field's width blank.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_GapOnlyRowsKeepTheLeaveOutRule()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{gap:30pt}{role}\", \"{role:40pt}{signature-line:50pt}\"]\n");

        // Act
        var laid = Lay(theme, Metadata);

        // Assert: the first author has a role, so both rows show; the signer without a role has only the row with the line
        Assert.Equal(5, laid.Count);
        Assert.Equal(["Lead Engineer"], TextOf([laid[0]]));
        Assert.Equal(30, TextsOf(laid[0])[0].X, 6);
        Assert.Equal(40, RuleX(laid[1]), 6);
        Assert.Equal(40, RuleX(laid[2]), 6);
        Assert.Empty(TextsOf(laid[2]));
        Assert.Equal(["Reviewer"], TextOf([laid[3]]));
        Assert.Equal(40, RuleX(laid[4]), 6);
    }

    /// <summary>
    ///     Proves every unit of a width and the edges of the range: points (with and without the unit), millimeters,
    ///     centimeters, inches, a fraction of a point, and the greatest width, with white space around the number.
    /// </summary>
    /// <param name="text">The width as written.</param>
    /// <param name="expected">The width in points.</param>
    [Theory]
    [InlineData("60pt", 60.0)]
    [InlineData("60", 60.0)]
    [InlineData("25.4mm", 72.0)]
    [InlineData("2.54cm", 72.0)]
    [InlineData("1in", 72.0)]
    [InlineData("0.5pt", 0.5)]
    [InlineData(" 12.5pt ", 12.5)]
    [InlineData("2000pt", 2000.0)]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_Units_GiveTheWidthInPoints(string text, double expected)
    {
        // Arrange
        var theme = Stacked("  rows: [\"{gap:" + text + "}X\"]\n");

        // Act
        var laid = Lay(theme, Metadata, out var layouter, width: 3000);

        // Assert
        Assert.Equal(expected, TextsOf(laid[0])[0].X, 6);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the fields that a signer row can use all take a width: the built-in <c>index</c> and <c>n</c>, the
    ///     keys of a signer, a default (<c>{note:30pt|none}</c>), a metadata field, a field of the part, a constant of the
    ///     theme, and a field inside a conditional group, which stays or goes by the field and not by its width.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_WidthOnEveryKindOfField_StartsEachCellAtItsPlace()
    {
        // Arrange
        const string row = "{index:20pt}{n:20pt}{company:50pt}{note:30pt|none}{?{role:40pt}}{?{nick:40pt|}}{title:60pt}{part.p:20pt}{theme.t:20pt}X";
        var theme = Stacked("  rows: [\"" + row + "\"]\n");
        var metadata = People(("a", [Person(("name", "Jane Doe"), ("role", "Lead"), ("company", "ACME"))]));
        var withMetadata = metadata.Merge(new MetaMap([new KeyValuePair<string, MetaValue>("title", new MetaScalar("Title"))]));
        var fields = new FieldContext(withMetadata, new Dictionary<string, string> { ["p"] = "P1" }, true, new Dictionary<string, string> { ["t"] = "T1" });

        // Act
        var laid = Lay(theme, withMetadata, out var layouter, strict: true, fields: fields);

        // Assert: each cell is where the widths before it put it; the group without a value is gone with no room left for it
        var texts = TextsOf(laid[0]);
        Assert.Equal(["1", "1", "ACME", "none", "Lead", "Title", "P1", "T1", "X"], texts.Select(text => text.Line.Text));
        Assert.Equal([0.0, 20, 40, 90, 120, 160, 220, 240, 260], texts.Select(text => text.X));
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves that the last text of a row in columns wraps in the room that is left to the right edge, hanging at the place
    ///     where it starts, so that a long name after a gap runs under the indent and not off the block.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_LastRunWrapsInTheRemainingWidth()
    {
        // Arrange
        var name = string.Join(' ', Enumerable.Repeat("Alexander", 60));
        var theme = Stacked("  rows: [\"{gap:60pt}{name}{?, {role}}\"]\n", "  groups: [{id: a, key: a, heading: Author}]\n");
        var metadata = People(("a", [Person(("name", name), ("role", "Lead"))]));

        // Act
        var laid = Lay(theme, metadata, out var layouter);

        // Assert: one row with several lines, all at the indent and inside the block, no word dropped
        Assert.Single(laid);
        var lines = TextsOf(laid[0]);
        Assert.True(lines.Count > 3);
        Assert.All(lines, text => Assert.Equal(60, text.X, 6));
        Assert.All(lines, text => Assert.InRange(text.X + text.Line.Width, 0, Width + 0.01));
        Assert.Equal(name + ", Lead", string.Join(' ', lines.Select(text => text.Line.Text)));
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    /// <summary>
    ///     Proves that a malformed width is reported with PM0016, as a warning and as an error when the run is strict, once for
    ///     each template, that the field is then written without a width and a malformed gap is left out (the signer is still
    ///     printed), and that nothing is reported as an unknown field.
    /// </summary>
    /// <param name="bad">The malformed width.</param>
    [Theory]
    [InlineData("60xx")]
    [InlineData("0pt")]
    [InlineData("-5pt")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("2em")]
    [InlineData("10%")]
    [InlineData("3000pt")]
    [InlineData("0ch")]
    [InlineData("201ch")]
    [InlineData("1.5ch")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BadWidth_IsWarningOrStrictErrorPM0016ThenWrittenWithoutWidth(string bad)
    {
        // Arrange
        var theme = Stacked("  rows: [\"{group:" + bad + "}{signature-line:100pt}\", \"{gap:" + bad + "}{name}\"]\n");

        // Act
        var warned = Lay(theme, Metadata, out var warning);
        _ = Lay(theme, Metadata, out var strict, strict: true);

        // Assert: one report for the field and one for the gap, whatever the number of signers
        var reports = warning.Diagnostics.Where(d => d.Code == DiagnosticCodes.BadField).ToList();
        Assert.Equal(2, reports.Count);
        Assert.All(reports, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Contains("{group:" + bad + "}", reports[0].Message, StringComparison.Ordinal);
        Assert.Contains("{gap:" + bad + "}", reports[1].Message, StringComparison.Ordinal);
        Assert.All(strict.Diagnostics.Where(d => d.Code == DiagnosticCodes.BadField), d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.Equal(2, strict.Diagnostics.Count(d => d.Code == DiagnosticCodes.BadField));
        Assert.DoesNotContain(warning.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);

        // Assert: nothing is dropped; the label is plain text before its line, and the name row has no indent
        Assert.Equal(6, warned.Count);
        Assert.Equal(["Author", "Approver", "Approver"], LineRows(warned).Select(row => TextsOf(row)[0].Line.Text));
        Assert.Equal(["Jane Doe", "John Smith", "Mary Major"], warned.Where(row => !row.Items.OfType<RowBox>().Any()).Select(row => TextsOf(row)[0].Line.Text.Split(',')[0]));
        Assert.All(warned.Where(row => !row.Items.OfType<RowBox>().Any()), row => Assert.Equal(0, TextsOf(row)[0].X, 6));
    }

    /// <summary>
    ///     Proves that a field with a width is the field and not an unknown name: <c>{group:60pt}</c> and <c>{name:30pt}</c>
    ///     are not reported with PM0015, while a name that nothing defines is, written without the width.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_WidthOnKnownField_IsNotPM0015_ButUnknownFieldIs()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{group:60pt}{name:30pt}{bogus:60pt}\"]\n");

        // Act
        _ = Lay(theme, Metadata, out var layouter);

        // Assert
        var missing = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Single(missing);
        Assert.Contains("'{bogus}'", missing[0].Message, StringComparison.Ordinal);
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
    }

    /// <summary>
    ///     Proves that a row whose widths are wider than the block is laid out in full, reported with the signatory problem
    ///     warning, and drops nothing.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_WidthWiderThanTheBlock_IsReportedAndNothingDropped()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{group:500pt}{signature-line:100pt}\"]\n");

        // Act
        var laid = Lay(theme, Metadata, out var layouter);

        // Assert: the lines shrink to nothing as the labels alone fill the block, and every label is still printed
        Assert.Equal(3, laid.Count);
        Assert.Contains(layouter.Diagnostics, d => d.Code == DiagnosticCodes.SignatoryProblem);
        Assert.Equal(["Author", "Approver", "Approver"], laid.Select(row => TextsOf(row)[0].Line.Text));
    }

    /// <summary>
    ///     Proves that the anchor and the signature field stay on the first signature line of a signer whose label wraps,
    ///     at the same x as the line of a short label, and that the underscore line style starts at the same x too.
    /// </summary>
    [Theory]
    [InlineData("rule")]
    [InlineData("underscore")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_AnchorsAndSignatureFieldStayOnTheFirstLine(string style)
    {
        // Arrange
        var theme = Stacked(
            "  rows: [\"{group:60pt}{signature-line:100pt}\"]\n  line: {style: " + style + "}\n",
            "  groups: [{id: a, key: a, heading: Author}, {id: b, key: b, heading: Chief Approving Officer Group}]\n",
            "  signature-fields: {enabled: true}\n");

        // Act
        var laid = Lay(theme, Metadata, out _, anchors: true);

        // Assert: the field of each signer is at the same x, and the lines too
        var fields = laid.SelectMany(row => row.Items).OfType<RowSignatureField>().ToList();
        Assert.Equal(3, fields.Count);
        Assert.All(fields, field => Assert.Equal(60, field.X, 6));
        var lineX = laid.Select(row => row.Items.OfType<RowBox>().Select(box => box.X).Concat(row.Items.OfType<RowText>().Where(text => text.Decoration && text.Line.Text.StartsWith('_')).Select(text => text.X)).First()).ToList();
        Assert.All(lineX, x => Assert.Equal(60, x, 6));
        Assert.True(laid[1].Height > laid[0].Height);
        Assert.Equal(laid[0].Items.OfType<RowSignatureField>().Single().Top, laid[1].Items.OfType<RowSignatureField>().Single().Top, 6);
    }

    /// <summary>
    ///     Proves that a width on a field does not change a table: the table layout shows the fields of its columns and never
    ///     reads a row template, so a group without signers draws no row and a stacked row without widths is laid out as before
    ///     (a row with a line and no width is one line of its natural width).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_RowsWithoutWidths_AreLaidOutAsBefore()
    {
        // Arrange
        var theme = Stacked("  rows: [\"{group}  {signature-line:100pt}\", \"{name}\"]\n");

        // Act
        var laid = Lay(theme, Metadata);

        // Assert: the line follows the text of its label directly (the label's width, the two spaces)
        var author = laid[0];
        var label = TextsOf(author)[0];
        Assert.Equal(0, label.X, 6);
        Assert.True(RuleX(author) > label.Line.Width);
        Assert.Equal(laid[0].Height, laid[2].Height, 6);
        Assert.Equal(["Author", "Jane Doe", "Approver", "John Smith", "Approver", "Mary Major"], TextOf(laid));
    }

    /// <summary>
    ///     Proves the empty case: a group with no signer prints its empty text as one row and the signers of the other group
    ///     keep their line at the same place.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_NoSignerInAGroup_KeepsTheOtherGroupAligned()
    {
        // Arrange
        var theme = Stacked();
        var metadata = People(("a", []), ("b", [Person(("name", "John Smith"))]));

        // Act
        var laid = Lay(theme, metadata);

        // Assert: the empty text, then the two rows of the one signer
        Assert.Equal(3, laid.Count);
        Assert.Empty(laid[0].Items.OfType<RowBox>());
        Assert.Equal(60, RuleX(laid[1]), 6);
        Assert.Equal(60, TextsOf(laid[2])[0].X, 6);
    }
}
