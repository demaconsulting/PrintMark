using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the text after the number of a heading (<c>heading-numbers.suffix</c>) in <see cref="BlockLayouter"/>:
///     the repro of the issue (<c>1.</c>, <c>1.1</c>, <c>1.1.1</c>), a suffix at a deeper level that is not put before the
///     next number, the number gap column, the navigation mark that the table of contents and the bookmarks read, the bare
///     number of the cross-reference label, the appendices, a level below the depth, and the output of a theme without a
///     suffix, which does not change.
/// </summary>
public class BlockLayouterHeadingSuffixTests
{
    private const string Repro = "heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\".\", \"\", \"\"]}\n";

    private const string Headings = "# One\n\n## Two\n\n### Three\n";

    private static Theme ThemeOf(string yaml)
    {
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    private static List<FlowRow> Part(BlockLayouter layouter, string markdown, bool appendix = false) =>
        [.. layouter.Continue(TableTestSupport.Parse(markdown).Document, 400, true, null, appendix)];

    private static List<string> Lines(IEnumerable<FlowRow> rows) =>
        [.. rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text)];

    private static List<NavMark> Marks(IEnumerable<FlowRow> rows) =>
        [.. rows.Select(row => row.Nav).OfType<NavMark>()];

    /// <summary>
    ///     Proves the repro of the issue: with a suffix on level 1 the chapter reads "1." and the next levels read "1.1" and
    ///     "1.1.1", so the suffix is not put before the number of the next level.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_Issue87Repro_PrintsTheSuffixOnlyAfterItsOwnLevel()
    {
        // Arrange
        var layouter = new BlockLayouter(ThemeOf(Repro), FontLibrary.Default);

        // Act
        var rows = Part(layouter, Headings);

        // Assert
        Assert.Equal(["1. One", "1.1 Two", "1.1.1 Three"], Lines(rows));
    }

    /// <summary>
    ///     Proves that a suffix at a deeper level is printed after the number of that level only, that the numbers of the
    ///     other levels have none, and that the counters keep counting.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_DeeperLevel_IsPrintedAfterThatLevelOnly()
    {
        // Arrange
        var theme = ThemeOf("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\"\", \"\", \")\"]}\n");
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# One\n\n## Two\n\n### Three\n\n### Four\n\n# Five\n");

        // Assert
        Assert.Equal(["1 One", "1.1 Two", "1.1.1) Three", "1.1.2) Four", "2 Five"], Lines(rows));
    }

    /// <summary>
    ///     Proves that a list shorter than the depth gives no suffix for the missing levels, and that a level below the depth
    ///     has no number and therefore no suffix.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_ShortListAndLevelBelowDepth_HaveNoSuffix()
    {
        // Arrange
        var theme = ThemeOf("heading-numbers: {enabled: true, depth: 2, format: \"{1}.{2}.{3}\", suffix: [\".\"]}\n");
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = Part(layouter, Headings + "\n## Again\n");

        // Assert
        Assert.Equal(["1. One", "1.1 Two", "Three", "1.2 Again"], Lines(rows));
    }

    /// <summary>
    ///     Proves that the number gap column holds the number with its suffix and that the column is at least as wide as the
    ///     number with the suffix and a space.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_NumberGap_HoldsTheSuffixInTheNumberColumn()
    {
        // Arrange
        var theme = ThemeOf("heading-numbers: {enabled: true, depth: 2, format: \"{1}.{2}\", gap: [36, 44], suffix: [\".\", \"\"]}\n");
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var texts = Part(layouter, "# Alpha\n\n## Beta\n").SelectMany(row => row.Items).OfType<RowText>().ToList();

        // Assert
        Assert.Equal(["1.", "Alpha", "1.1", "Beta"], texts.Select(text => text.Line.Text));
        Assert.Equal([0d, 36d, 0d, 44d], texts.Select(text => text.X));
    }

    /// <summary>
    ///     Proves that the navigation mark carries the number with its suffix as the label, which the table of contents and
    ///     the bookmarks print, and the title alone as the text.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_NavigationMark_CarriesTheNumberWithTheSuffix()
    {
        // Arrange
        var layouter = new BlockLayouter(ThemeOf(Repro), FontLibrary.Default);

        // Act
        var marks = Marks(Part(layouter, Headings));

        // Assert
        Assert.Equal(["1.", "1.1", "1.1.1"], marks.Select(mark => mark.Label));
        Assert.Equal(["One", "Two", "Three"], marks.Select(mark => mark.Text));
    }

    /// <summary>
    ///     Proves that the cross-reference label and the list of numbered headings keep the bare number ("Section 1"), so no
    ///     doubled punctuation appears in running text, while the heading prints the suffix.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_CrossReference_ShowsTheBareNumber()
    {
        // Arrange
        var layouter = new BlockLayouter(ThemeOf(Repro), FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# One {#sec:one}\n\nSee @sec:one.\n\n## Two {#sec:two}\n\nAnd @sec:two.\n");

        // Assert
        var lines = Lines(rows);
        Assert.Contains("1. One", lines);
        Assert.Contains("See Section 1.", lines);
        Assert.Contains("And Section 1.1.", lines);
        Assert.Equal(["1", "1.1"], layouter.NumberedHeadings.Select(h => h.Number.Plain));
        Assert.Equal(["1.", "1.1"], layouter.NumberedHeadings.Select(h => h.Number.Text));
    }

    /// <summary>
    ///     Proves that the suffix follows the appendix number of its level, after the prefix and the letter, and that the
    ///     bare number of the reference stays the letter.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_Appendix_IsPrintedAfterTheNumberOfItsLevel()
    {
        // Arrange
        var theme = ThemeOf("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\".\", \"\", \"\"]}\n");
        var layouter = new BlockLayouter(theme, FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# Alpha {#sec:alpha}\n\n## Sub\n\n### Deep\n\n# Beta\n", appendix: true);

        // Assert
        Assert.Equal(["Appendix A. Alpha", "A.1 Sub", "A.1.1 Deep", "Appendix B. Beta"], Lines(rows));
        Assert.Equal(["A", "A.1", "A.1.1", "B"], layouter.NumberedHeadings.Select(h => h.Number.Plain));
        Assert.Equal(["Appendix A.", "A.1", "A.1.1", "Appendix B."], Marks(rows).Select(mark => mark.Label));
    }

    /// <summary>
    ///     Proves that a theme without a suffix, and a theme with an empty list or a list of empty texts, lay out the same
    ///     rows as before: the same text and the same positions.
    /// </summary>
    [Fact]
    public void BlockLayouter_HeadingSuffix_NoSuffix_LaysOutLikeATextWithoutTheKey()
    {
        // Arrange
        const string Plain = "heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\"}\n";
        string[] variants = [Plain, "heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: []}\n", "heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\"\", \"\"]}\n"];
        var expected = Part(new BlockLayouter(ThemeOf(Plain), FontLibrary.Default), Headings + "\nText.\n");

        // Act / Assert
        Assert.Equal(["1 One", "1.1 Two", "1.1.1 Three", "Text."], Lines(expected));
        foreach (var variant in variants)
        {
            var rows = Part(new BlockLayouter(ThemeOf(variant), FontLibrary.Default), Headings + "\nText.\n");
            Assert.Equal(Lines(expected), Lines(rows));
            Assert.Equal(
                expected.SelectMany(row => row.Items).OfType<RowText>().Select(text => (text.X, text.Baseline)),
                rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => (text.X, text.Baseline)));
        }
    }
}
