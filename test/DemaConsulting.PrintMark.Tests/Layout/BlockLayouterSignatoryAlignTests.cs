using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the alignment word after the width of a text field of a stacked signatory row
///     (<c>{group:80pt:right}</c>) as <see cref="BlockLayouter"/> lays it out: labels that end at the same x, centered and
///     wrapped text aligned line by line, signing lines that still start at the same x, the default that is left, and the
///     report of a bad word.
/// </summary>
public class BlockLayouterSignatoryAlignTests
{
    private const double Width = 468;

    private const string Groups = "  groups: [{id: a, key: a, heading: \"Author:\"}, {id: b, key: b, heading: \"Approver:\"}]\n";

    private static MetaMap Person(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, MetaValue>(field.Key, new MetaScalar(field.Value))));

    private static MetaMap People(params (string Key, MetaMap[] Persons)[] lists) =>
        new(lists.Select(list => new KeyValuePair<string, MetaValue>(list.Key, new MetaList([.. list.Persons.Select(person => (MetaValue)person)]))));

    private static readonly MetaMap Metadata = People(
        ("a", [Person(("name", "A. Writer"), ("role", "Lead"))]),
        ("b", [Person(("name", "B. Boss"))]));

    private static Theme Stacked(string rows, string groups = Groups)
    {
        var theme = TableTestSupport.BindTheme("signatories:\n  layout: stacked\n  group-headings: false\n  rows: [" + rows + "]\n" + groups, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static List<FlowRow> Lay(Theme theme, MetaMap metadata, out BlockLayouter layouter, bool strict = false)
    {
        var style = theme.Signatories;
        var groups = SignatoryModel.Resolve(style, metadata, []);
        var request = new SignatoryRequest(groups, style.Columns, Width, false, false, new FieldContext(metadata, null, strict));
        layouter = new BlockLayouter(theme, FontLibrary.Default);
        return [.. layouter.BuildSignatoryLayout(request, 0).Rows];
    }

    private static List<FlowRow> Lay(Theme theme, MetaMap metadata) => Lay(theme, metadata, out _);

    private static List<RowText> TextsOf(FlowRow row) =>
        [.. row.Items.OfType<RowText>().Where(text => !text.Decoration)];

    private static double RuleX(FlowRow row) => row.Items.OfType<RowBox>().First().X;

    private static double RightEdge(RowText text) => text.X + text.Line.Width;

    /// <summary>
    ///     Proves the reproduction of issue 84: with <c>{group:80pt:right}</c> the labels "Author:" and "Approver:" end at
    ///     the same x, which is the right edge of the 80 points, and the signing lines start at 80 points in every row.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_RightAlign_EndsEveryLabelAtTheSameX()
    {
        // Arrange
        var theme = Stacked("\"{group:80pt:right}{signature-line:160pt}\"");

        // Act
        var laid = Lay(theme, Metadata, out var layouter);

        // Assert: the labels are of different widths, start at different x, and end at 80 points
        Assert.Equal(2, laid.Count);
        var author = TextsOf(laid[0])[0];
        var approver = TextsOf(laid[1])[0];
        Assert.Equal(["Author:", "Approver:"], new[] { author.Line.Text, approver.Line.Text });
        Assert.NotEqual(author.Line.Width, approver.Line.Width);
        Assert.True(author.X > approver.X);
        Assert.Equal(80, RightEdge(author), 6);
        Assert.Equal(80, RightEdge(approver), 6);

        // Assert: the signing lines start at 80 points, as without an alignment
        Assert.All(laid, row => Assert.Equal(80, RuleX(row), 6));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that <c>center</c> puts the middle of the text in the middle of the width.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_CenterAlign_CentersTheTextInItsWidth()
    {
        // Arrange
        var theme = Stacked("\"{group:80pt:center}{signature-line:160pt}\"");

        // Act
        var laid = Lay(theme, Metadata, out var layouter);

        // Assert
        Assert.All(laid, row =>
        {
            var text = TextsOf(row)[0];
            Assert.Equal(40, text.X + (text.Line.Width / 2), 6);
            Assert.Equal(80, RuleX(row), 6);
        });
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that <c>left</c>, the missing word, and the word with white space around it, give the rows that a field
    ///     without an alignment gives (the text at the left edge of the width), so that the default does not change.
    /// </summary>
    /// <param name="align">The alignment suffix of the field.</param>
    [Theory]
    [InlineData("")]
    [InlineData(":left")]
    [InlineData(": left ")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_LeftOrNoAlign_IsTheDefault(string align)
    {
        // Arrange
        var plain = Stacked("\"{group:80pt}{signature-line:160pt}\"");
        var aligned = Stacked("\"{group:80pt" + align + "}{signature-line:160pt}\"");

        // Act
        var before = Lay(plain, Metadata);
        var after = Lay(aligned, Metadata, out var layouter);

        // Assert
        Assert.Equal(before.Count, after.Count);
        Assert.All(after, row => Assert.Equal(0, TextsOf(row)[0].X, 6));
        Assert.Equal(before.SelectMany(TextsOf).Select(text => (text.X, text.Top, text.Line.Text)), after.SelectMany(TextsOf).Select(text => (text.X, text.Top, text.Line.Text)));
        Assert.Equal(before.Select(RuleX), after.Select(RuleX));
        Assert.Equal(before.Select(row => row.Height), after.Select(row => row.Height));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a label that wraps inside its width is aligned line by line: every line ends at the width (right) or
    ///     is centered in it, the row is as tall as for a left aligned label, and the signing line is at the same x.
    /// </summary>
    /// <param name="align">The alignment word.</param>
    [Theory]
    [InlineData("right")]
    [InlineData("center")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_WrappedText_IsAlignedLineByLine(string align)
    {
        // Arrange
        const string label = "Chief Approving Officer Group";
        const string groups = "  groups: [{id: a, key: a, heading: Chief Approving Officer Group}]\n";
        var theme = Stacked("\"{group:60pt:" + align + "}{signature-line:100pt}\"", groups);
        var left = Stacked("\"{group:60pt}{signature-line:100pt}\"", groups);
        var metadata = People(("a", [Person(("name", "Jane Doe"))]));

        // Act
        var laid = Lay(theme, metadata);
        var reference = Lay(left, metadata);

        // Assert: several lines, all words in order, each line placed by its own width
        var lines = TextsOf(laid[0]);
        Assert.True(lines.Count > 1, "the label wraps");
        Assert.Equal(label, string.Join(' ', lines.Select(text => text.Line.Text)));
        Assert.True(lines.Select(text => text.Line.Width).Distinct().Count() > 1, "the lines differ in width");
        Assert.All(lines, text =>
        {
            if (align == "right")
            {
                Assert.Equal(60, RightEdge(text), 6);
            }
            else
            {
                Assert.Equal(30, text.X + (text.Line.Width / 2), 6);
            }
        });

        // Assert: the alignment moves nothing else
        Assert.Equal(reference[0].Height, laid[0].Height, 6);
        Assert.Equal(TextsOf(reference[0]).Select(text => text.Top), lines.Select(text => text.Top));
        Assert.Equal(60, RuleX(laid[0]), 6);
        Assert.Equal(RuleX(reference[0]), RuleX(laid[0]), 6);
    }

    /// <summary>
    ///     Proves that the alignment never moves the signing line: the line of every alignment starts at the end of the
    ///     width, also when the width is in characters and the text is empty, and a field after the line is not moved.
    /// </summary>
    /// <param name="align">The alignment word.</param>
    [Theory]
    [InlineData("left")]
    [InlineData("center")]
    [InlineData("right")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_Align_NeverMovesTheSigningLine(string align)
    {
        // Arrange
        var theme = Stacked("\"{group:10ch:" + align + "}{signature-line:100pt}{role:50pt:" + align + "}{name}\"");

        // Act
        var plain = Lay(Stacked("\"{group:10ch}{signature-line:100pt}{role:50pt}{name}\""), Metadata);
        var laid = Lay(theme, Metadata, out var layouter);

        // Assert
        Assert.Equal(plain.Select(RuleX), laid.Select(RuleX));
        Assert.Equal(plain.Select(row => TextsOf(row)[^1].X), laid.Select(row => TextsOf(row)[^1].X));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the alignment works inside a conditional group (the group stays by the field, not by the alignment)
    ///     and with a default after it (<c>{role:50pt:right|none}</c>).
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_Align_WorksInAGroupAndWithADefault()
    {
        // Arrange
        var theme = Stacked("\"{?{role:50pt:right}}{note:40pt:right|none}|\"");

        // Act
        var laid = Lay(theme, Metadata, out var layouter);

        // Assert: Author has a role, which ends at 50 points; both rows show the default, which ends 40 points later
        var author = TextsOf(laid[0]);
        Assert.Equal(["Lead", "none", "|"], author.Select(text => text.Line.Text));
        Assert.Equal(50, RightEdge(author[0]), 6);
        Assert.Equal(90, RightEdge(author[1]), 6);
        var approver = TextsOf(laid[1]);
        Assert.Equal(["none", "|"], approver.Select(text => text.Line.Text));
        Assert.Equal(40, RightEdge(approver[0]), 6);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a word that is not <c>left</c>, <c>center</c>, or <c>right</c> (including an empty one, a different
    ///     case, and <c>justify</c>) is reported with PM0016 as a warning, and as an error when the run is strict, once for
    ///     the template whatever the number of signers, and that the field is then written aligned left.
    /// </summary>
    /// <param name="bad">The text after the second colon.</param>
    [Theory]
    [InlineData("bogus")]
    [InlineData("")]
    [InlineData("justify")]
    [InlineData("Right")]
    [InlineData("middle")]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BadAlign_IsWarningOrStrictErrorPM0016ThenAlignedLeft(string bad)
    {
        // Arrange
        var theme = Stacked("\"{group:80pt:" + bad + "}{signature-line:160pt}\", \"{name}\"");

        // Act
        var warned = Lay(theme, Metadata, out var warning);
        _ = Lay(theme, Metadata, out var strict, strict: true);

        // Assert: one report, with the alignment named
        var report = Assert.Single(warning.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("{group:80pt:" + bad + "}", report.Message, StringComparison.Ordinal);
        Assert.Contains("left, center, or right", report.Message, StringComparison.Ordinal);
        var strictReport = Assert.Single(strict.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
        Assert.Equal(DiagnosticSeverity.Error, strictReport.Severity);
        Assert.DoesNotContain(warning.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);

        // Assert: nothing is dropped; the label is at the left of its width and the line is where it was
        Assert.Equal(4, warned.Count);
        Assert.Equal(["Author:", "Approver:"], warned.Where(row => row.Items.OfType<RowBox>().Any()).Select(row => TextsOf(row)[0].Line.Text));
        Assert.All(warned.Where(row => row.Items.OfType<RowBox>().Any()), row =>
        {
            Assert.Equal(0, TextsOf(row)[0].X, 6);
            Assert.Equal(80, RuleX(row), 6);
        });
    }

    /// <summary>
    ///     Proves that the same bad word on the same field in two rows is reported once, and that a different word or a
    ///     different width is reported on its own.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_BadAlign_IsReportedOncePerDistinctField()
    {
        // Arrange
        var theme = Stacked("\"{group:80pt:bogus}{signature-line:160pt}\", \"{group:80pt:bogus}\", \"{group:80pt:other}\", \"{group:70pt:bogus}\", \"{group:80pt:right}\"");

        // Act
        _ = Lay(theme, Metadata, out var layouter);

        // Assert
        var reports = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.BadField).ToList();
        Assert.Equal(3, reports.Count);
        Assert.Contains("{group:80pt:bogus}", reports[0].Message, StringComparison.Ordinal);
        Assert.Contains("{group:80pt:other}", reports[1].Message, StringComparison.Ordinal);
        Assert.Contains("{group:70pt:bogus}", reports[2].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an alignment on a gap is a malformed gap width (one PM0016, the gap is left out, the signer is still
    ///     printed) and that an alignment without a width (<c>{group:right}</c>) is a malformed width: the report is that of
    ///     the width, and the label is written without a width.
    /// </summary>
    [Fact]
    public void BlockLayouter_BuildSignatoryLayout_Stacked_AlignOnGapOrWithoutWidth_IsMalformedWidthPM0016()
    {
        // Arrange
        var theme = Stacked("\"{gap:20pt:right}{name}\", \"{group:right}{signature-line:100pt}\"");

        // Act
        var laid = Lay(theme, Metadata, out var layouter);

        // Assert
        var reports = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.BadField).ToList();
        Assert.Equal(2, reports.Count);
        Assert.All(reports, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Contains("{gap:20pt:right}", reports[0].Message, StringComparison.Ordinal);
        Assert.Contains("{group:right}", reports[1].Message, StringComparison.Ordinal);

        // Assert: the name has no indent, and the label stays plain text before its line
        Assert.Equal(["A. Writer", "Author:", "B. Boss", "Approver:"], laid.Select(row => TextsOf(row)[0].Line.Text));
        Assert.Equal(0, TextsOf(laid[0])[0].X, 6);
    }
}
