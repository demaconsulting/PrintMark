using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the appendix numbering of <see cref="BlockLayouter"/>: the letters of the headings of an appendix part
///     or of the part after a heading with the class <c>appendix</c>, the sub-levels, the prefix and the style of the theme, the
///     navigation mark that the table of contents and the bookmarks read, and the list of numbered headings that a registry of
///     cross-reference labels reads.
/// </summary>
public class BlockLayouterAppendixTests
{
    /// <summary>
    ///     The theme with heading numbers on.
    /// </summary>
    private static Theme Numbered() => LayoutTestSupport.DefaultTheme() with { NumberHeadings = true };

    /// <summary>
    ///     Lays out one Markdown text as a part.
    /// </summary>
    /// <param name="layouter">The layouter, which keeps its counters from part to part.</param>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="appendix">Whether the whole part is appendices.</param>
    /// <returns>The rows of the part.</returns>
    private static List<FlowRow> Part(BlockLayouter layouter, string markdown, bool appendix = false) =>
        [.. layouter.Continue(TableTestSupport.Parse(markdown).Document, 400, true, null, appendix)];

    /// <summary>
    ///     Gets the text of the lines of the rows.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The lines in reading order.</returns>
    private static List<string> Lines(IEnumerable<FlowRow> rows) =>
        [.. rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text)];

    /// <summary>
    ///     Proves that a level-1 heading with the class <c>appendix</c> starts the appendices for the rest of its part: the
    ///     heading shows the prefix and a letter, the sub-levels are lettered A.1 and A.1.1, the next level-1 heading is the next
    ///     letter, and the mark is not part of the text.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_HeadingClass_LettersTheRestOfThePart()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# One\n\n## Sub\n\n# Annex {.appendix}\n\n## Part\n\n### Deep\n\n# Second\n\n## Again\n");

        // Assert
        Assert.Equal(["1 One", "1.1 Sub", "Appendix A Annex", "A.1 Part", "A.1.1 Deep", "Appendix B Second", "B.1 Again"], Lines(rows));
    }

    /// <summary>
    ///     Proves that the appendices end with the part that holds them: the part after an appendix part is numbered as the body
    ///     again, and the letters of one part go on in the next appendix part.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_PartFlag_LettersWholePartsAndContinuesAcrossParts()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);

        // Act
        var body = Part(layouter, "# One\n");
        var first = Part(layouter, "# Alpha\n\n## Sub\n", appendix: true);
        var second = Part(layouter, "# Beta\n", appendix: true);
        var after = Part(layouter, "# Two\n\n## Sub\n");

        // Assert
        Assert.Equal(["1 One"], Lines(body));
        Assert.Equal(["Appendix A Alpha", "A.1 Sub"], Lines(first));
        Assert.Equal(["Appendix B Beta"], Lines(second));
        Assert.Equal(["2 Two", "2.1 Sub"], Lines(after));
    }

    /// <summary>
    ///     Proves that a part that is lettered but starts below the top of its outline (a file that begins with a level-2
    ///     heading) still has the first letter, and that after Z the letters go on as AA.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_FirstHeadingBelowTop_AndMoreThanTwentySix_UseTheFirstLetterThenAa()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var other = new BlockLayouter(Numbered(), FontLibrary.Default);
        var many = string.Concat(Enumerable.Range(0, 27).Select(i => $"# Annex {i}\n\n"));

        // Act: after a chapter, a part that begins with a level-2 heading belongs to the first appendix
        Part(layouter, "# One\n");
        var below = Part(layouter, "## Lead\n", appendix: true);
        var rows = Part(other, many, appendix: true);

        // Assert
        Assert.Equal(["A.1 Lead"], Lines(below));
        var lines = Lines(rows);
        Assert.Equal("Appendix A Annex 0", lines[0]);
        Assert.Equal("Appendix Z Annex 25", lines[25]);
        Assert.Equal("Appendix AA Annex 26", lines[26]);
    }

    /// <summary>
    ///     Proves that the theme sets the prefix, the style of the letters, and the format of the sub-levels, and that the
    ///     depth of the numbers limits the appendix numbers like the others.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_Theme_SetsPrefixStyleFormatAndDepth()
    {
        // Arrange
        var numbering = HeadingNumbering.Default with
        {
            Format = "{1}-{2}-{3}",
            Depth = 2,
            Appendix = new AppendixNumbering("Annex ", AppendixNumberStyle.LowerAlpha)
        };
        var layouter = new BlockLayouter(Numbered() with { HeadingNumbers = numbering }, FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# Alpha\n\n## Sub\n\n### Deep\n\n# Beta\n", appendix: true);

        // Assert: the sub-level follows the format with the letter first; a level below the depth has no number
        Assert.Equal(["Annex a Alpha", "a-1 Sub", "Deep", "Annex b Beta"], Lines(rows));
    }

    /// <summary>
    ///     Proves that an empty prefix gives the letter alone and that the decimal style numbers the appendices on a series of
    ///     their own.
    /// </summary>
    [Theory]
    [InlineData("", "UpperAlpha", "A Alpha", "A.1 Sub")]
    [InlineData("Appendix ", "Decimal", "Appendix 1 Alpha", "1.1 Sub")]
    public void BlockLayouter_Appendix_PrefixAndStyle_ChangeTheFirstLevel(string prefix, string style, string expectedFirst, string expectedSub)
    {
        // Arrange
        var numbering = HeadingNumbering.Default with { Appendix = new AppendixNumbering(prefix, Enum.Parse<AppendixNumberStyle>(style)) };
        var layouter = new BlockLayouter(Numbered() with { HeadingNumbers = numbering }, FontLibrary.Default);

        // Act
        var lines = Lines(Part(layouter, "# Alpha\n\n## Sub\n", appendix: true));

        // Assert
        Assert.Equal([expectedFirst, expectedSub], lines);
    }

    /// <summary>
    ///     Proves that the navigation mark of an appendix heading carries the label with the prefix and the appendix flag, which
    ///     the table of contents, the bookmarks, and the lists read, and that the destination and the anchor are those of the
    ///     title alone.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_NavigationMark_CarriesTheLabelAndTheFlag()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# Body\n\n# Pinned toolchain {#sec:tools .appendix}\n\n## Compiler\n");

        // Assert
        var marks = rows.Select(row => row.Nav).OfType<NavMark>().ToList();
        Assert.Equal(["1", "Appendix A", "A.1"], marks.Select(mark => mark.Label));
        Assert.Equal([false, true, true], marks.Select(mark => mark.IsAppendix));
        Assert.Equal(["Body", "Pinned toolchain", "Compiler"], marks.Select(mark => mark.Text));
        Assert.Equal("s1#sec:tools", marks[1].Dest);
    }

    /// <summary>
    ///     Proves that the layouter lists the numbered headings with the plain number ("A", "A.1"), the printed number, the
    ///     appendix flag, the anchor, and the destination, in the order of the document: what a registry of cross-reference labels
    ///     reads.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_NumberedHeadings_ExposeThePlainNumberAndTheFlag()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);

        // Act
        Part(layouter, "# Body\n");
        Part(layouter, "# Limits {#sec:limits}\n\n## Channel\n", appendix: true);

        // Assert
        var headings = layouter.NumberedHeadings;
        Assert.Equal(["1", "A", "A.1"], headings.Select(h => h.Number.Plain));
        Assert.Equal(["1", "Appendix A", "A.1"], headings.Select(h => h.Number.Text));
        Assert.Equal([false, true, true], headings.Select(h => h.Number.IsAppendix));
        Assert.Equal(["body", "sec:limits", "channel"], headings.Select(h => h.Anchor));
        Assert.Equal([1, 1, 2], headings.Select(h => h.Depth));
        Assert.All(headings, h => Assert.StartsWith("s1#", h.Destination, StringComparison.Ordinal));

        // A reset forgets them
        layouter.Reset();
        Assert.Empty(layouter.NumberedHeadings);
    }

    /// <summary>
    ///     Proves that the letters stop at the end of a reset, so a second run on the same layouter starts at A again, and that a
    ///     heading without the class in an ordinary part is not an appendix.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_Reset_StartsOverAtTheFirstLetter()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        Part(layouter, "# One\n", appendix: true);

        // Act
        layouter.Reset();
        var rows = Part(layouter, "# Two\n", appendix: true);
        var plain = Part(layouter, "# Three\n");

        // Assert
        Assert.Equal(["Appendix A Two"], Lines(rows));
        Assert.Equal(["1 Three"], Lines(plain));
    }

    /// <summary>
    ///     Proves that an appendix marker has no effect while heading numbers are off, that it is reported once for the part
    ///     (PM0042), and that no number is printed.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_NumberingOff_ReportsOnceAndPrintsNoNumber()
    {
        // Arrange
        var layouter = new BlockLayouter(LayoutTestSupport.DefaultTheme(), FontLibrary.Default);

        // Act
        var partRows = Part(layouter, "# One\n\n# Two\n", appendix: true);
        var markRows = Part(layouter, "# Three {.appendix}\n\n# Four\n");

        // Assert
        Assert.Equal(["One", "Two"], Lines(partRows));
        Assert.Equal(["Three", "Four"], Lines(markRows));
        var findings = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.AppendixMarkerIgnored).ToList();
        Assert.Equal(2, findings.Count);
        Assert.All(findings, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Empty(layouter.NumberedHeadings);
    }

    /// <summary>
    ///     Proves that a part with <c>numbered: false</c> stays unnumbered even when it is an appendix part, and that the
    ///     appendix letters go on in the next part.
    /// </summary>
    [Fact]
    public void BlockLayouter_Appendix_UnnumberedPart_IsReportedAndTheLettersGoOn()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);

        // Act
        var first = layouter.Continue(TableTestSupport.Parse("# Plain\n").Document, 400, false, null, true);
        var second = Part(layouter, "# Real\n", appendix: true);

        // Assert
        Assert.Equal(["Plain"], Lines(first));
        Assert.Equal(["Appendix A Real"], Lines(second));
        Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.AppendixMarkerIgnored);
    }
}
