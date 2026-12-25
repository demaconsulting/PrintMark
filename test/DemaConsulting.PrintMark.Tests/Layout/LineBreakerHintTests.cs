using DemaConsulting.PrintMark.Layout;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the break hints of the author in <see cref="LineBreaker"/>: the zero-width space (which
///     <c>&lt;wbr&gt;</c> becomes) is an invisible break opportunity and the soft hyphen is an optional hyphen that is drawn,
///     in the font of its run, only when a line breaks there; a hint comes before the natural points of a long token, a
///     broken token keeps its whole text for extraction, and the width of a column accounts for the pieces between hints.
/// </summary>
public class LineBreakerHintTests
{
    /// <summary>
    ///     The zero-width space.
    /// </summary>
    private const string Zws = "\u200B";

    /// <summary>
    ///     The soft hyphen.
    /// </summary>
    private const string Shy = "\u00AD";

    /// <summary>
    ///     Gets the style of text that breaks tokens (a table cell or inline code).
    /// </summary>
    private static RunStyle Breaking => Style() with { BreakTokens = true };

    /// <summary>
    ///     Gets the fragments of every segment of a list of lines.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The segments in order.</returns>
    private static IEnumerable<LineSegment> Segments(IEnumerable<TextLine> lines) => lines.SelectMany(line => line.Segments);

    /// <summary>
    ///     Proves that a zero-width space breaks a line where the next piece does not fit, draws nothing, and gives a line
    ///     that is no wider than the width, in a paragraph style and in a style that breaks tokens.
    /// </summary>
    /// <param name="breakTokens">Whether the style breaks tokens.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LineBreaker_Break_ZeroWidthSpace_BreaksWhereTheNextPieceDoesNotFitAndDrawsNothing(bool breakTokens)
    {
        // Arrange: room for "alpha" but not for both pieces
        var style = Style() with { BreakTokens = breakTokens };
        var width = Width("alpha" + "beta") - 1;

        // Act
        var lines = LineBreaker.Break([Run("alpha" + Zws + "beta", style)], width, false);

        // Assert
        Assert.Equal(["alpha", "beta"], lines.Select(line => line.Text));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001));
    }

    /// <summary>
    ///     Proves that a soft hyphen draws a hyphen at the end of the line that breaks there, in a paragraph style and in a
    ///     style that breaks tokens, and that the line, with the hyphen, fits the width.
    /// </summary>
    /// <param name="breakTokens">Whether the style breaks tokens.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LineBreaker_Break_SoftHyphen_DrawsAHyphenWhereTheLineBreaks(bool breakTokens)
    {
        // Arrange: room for "alpha-" but not for both pieces
        var style = Style() with { BreakTokens = breakTokens };
        var width = Width("alpha-") + 0.5;

        // Act
        var lines = LineBreaker.Break([Run("alpha" + Shy + "beta", style)], width, false);

        // Assert: the hyphen ends the first line, the second line has none, and no line holds the soft hyphen character
        Assert.Equal(["alpha-", "beta"], lines.Select(line => line.Text));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001));
        Assert.DoesNotContain(lines, line => line.Text.Contains(Shy, StringComparison.Ordinal));
        Assert.Equal(Width("alpha-"), lines[0].Width, 0.001);
    }

    /// <summary>
    ///     Proves that a soft hyphen that no line breaks at draws nothing: the token is whole text without the character.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphen_WhenTheWordFitsDrawsNothing()
    {
        // Act
        var lines = LineBreaker.Break([Run("alpha" + Shy + "beta gamma", Breaking)], 500, false);

        // Assert: one line, no hyphen, no fragment (the token is not broken)
        var line = Assert.Single(lines);
        Assert.Equal("alpha" + "beta gamma", line.Text);
        Assert.All(line.Segments, segment => Assert.Null(segment.Fragment));
    }

    /// <summary>
    ///     Proves that the hyphen of a soft hyphen is drawn in the font of the text before it: a bold run gives a bold hyphen
    ///     of the bold width, and a plain run next to a bold one gives a plain hyphen.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphen_UsesTheFontOfTheRun()
    {
        // Arrange
        var bold = Style(bold: true);
        var plain = Style();
        var width = Math.Max(bold.Measure("alpha-"), plain.Measure("alpha-")) + 0.5;

        // Act
        var boldLines = LineBreaker.Break([Run("alpha" + Shy + "beta", bold)], width, false);
        var mixedLines = LineBreaker.Break([new TextItem("alpha" + Shy, plain), new TextItem("beta", bold)], width, false);
        var reversedLines = LineBreaker.Break([new TextItem("alpha" + Shy, bold), new TextItem("beta", plain)], width, false);

        // Assert: the whole first line is bold, with the width of the bold text including its hyphen
        Assert.Equal("alpha-", boldLines[0].Text);
        Assert.Equal(bold.Measure("alpha-"), boldLines[0].Width, 0.001);
        Assert.Equal(bold.Face, Assert.Single(boldLines[0].Segments).Style.Face);

        // Assert: the hyphen follows the style of the text before it, whatever follows
        Assert.Equal("alpha-", mixedLines[0].Text);
        Assert.Equal(plain.Measure("alpha-"), mixedLines[0].Width, 0.001);
        Assert.Equal("alpha-", reversedLines[0].Text);
        Assert.Equal(bold.Measure("alpha-"), reversedLines[0].Width, 0.001);
        Assert.Equal(bold, reversedLines[0].Segments[^1].Style);
    }

    /// <summary>
    ///     Proves that the hyphen is measured at its own size: text of another size at the soft hyphen draws a hyphen of that
    ///     size, so a line is never wider than the width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphen_UsesTheSizeOfTheRun()
    {
        // Arrange
        var big = Style() with { Size = 20 };
        var width = big.Measure("alpha-") + 0.5;

        // Act
        var lines = LineBreaker.Break([Run("alpha" + Shy + "beta", big)], width, false);

        // Assert
        Assert.Equal(["alpha-", "beta"], lines.Select(line => line.Text));
        Assert.Equal(big.Measure("alpha-"), lines[0].Width, 0.001);
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001));
    }

    /// <summary>
    ///     Proves that the hyphen needs room at the end of the line: a piece that fits without its hyphen but not with it goes
    ///     to the next line when the token has to break, and no line is wider than the width at any width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphen_NeverOverflowsAtAnyWidth()
    {
        // Arrange: sweep the width from just above the widest character to the full word
        var text = "alpha" + Shy + "beta" + Shy + "gamma delta";
        var smallest = Width("m") + 0.1;
        var largest = Width("alpha" + "beta" + "gamma delta") + 2;

        // Act / Assert
        for (var width = smallest; width <= largest; width += 0.7)
        {
            var lines = LineBreaker.Break([Run(text)], width, false);
            Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, $"{line.Text} at {width}"));

            // Every letter is there, and a hyphen is only drawn at the end of a line that breaks inside the word
            var letters = string.Concat(lines.Select(line => line.Text)).Replace("-", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal);
            Assert.Equal("alpha" + "beta" + "gamma" + "delta", letters);
            Assert.All(lines.Take(lines.Count - 1), line => Assert.DoesNotContain("-", line.Text[..^1], StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Proves that a break hint is tried before the natural points of a long token in a style that breaks tokens: the
    ///     token breaks at the hint when the pieces fit, and the natural points are used only inside a piece that does not
    ///     fit a line.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HintBeforeNaturalPoint_TokenBreaksAtTheHintFirst()
    {
        // Arrange
        const string Token = "Foo_Bar" + Zws + "Baz_Qux";
        var roomy = Width("Baz_Qux") + 2;
        var narrow = Width("Baz_") + 1;

        // Act
        var atHint = LineBreaker.Break([Run(Token, Breaking)], roomy, false);
        var atNatural = LineBreaker.Break([Run(Token, Breaking)], narrow, false);

        // Assert: both pieces fit, so the break is at the hint and the underscores are not used
        Assert.Equal(["Foo_Bar", "Baz_Qux"], atHint.Select(line => line.Text));

        // Assert: the pieces do not fit, so each goes down to its natural points, and never past the hint
        Assert.Equal(["Foo_", "Bar", "Baz_", "Qux"], atNatural.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that a soft hyphen is a hint of the same rung: it is used before a natural point too, and a piece that does
    ///     not fit even then breaks at its natural points with the hyphen reserved on its last stretch.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphenBeforeNaturalPoint_BreaksAtTheHintFirst()
    {
        // Arrange: room for "Foo_Bar-" and "Baz_Qux" but not for the token
        const string Token = "Foo_Bar" + Shy + "Baz_Qux";
        var width = Width("Foo_Bar-") + 1;

        // Act
        var lines = LineBreaker.Break([Run(Token, Breaking)], width, false);

        // Assert
        Assert.Equal(["Foo_Bar-", "Baz_Qux"], lines.Select(line => line.Text));
        Assert.All(Segments(lines), segment => Assert.Equal("Foo_BarBaz_Qux", segment.Fragment!.Whole));
    }

    /// <summary>
    ///     Proves that a piece between hints that is wider than a line descends the ladder with the hyphen reserved on its last
    ///     stretch, and that no line is wider than the width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphenPieceTooWide_DescendsTheLadderWithTheHyphenReserved()
    {
        // Arrange: the piece before the soft hyphen is wider than a line and has natural points
        const string Piece = "Configuration_Manager_Settings";
        var width = Width("Configuration_") + 2;

        // Act
        var lines = LineBreaker.Break([Run(Piece + Shy + "Value", Breaking)], width, false);

        // Assert: the piece breaks at its underscores, the soft hyphen is a hyphen only where a line ends right after "Settings"
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
        Assert.Equal(Piece + "Value", string.Concat(lines.Select(line => line.Text)).Replace("-", string.Empty, StringComparison.Ordinal).Replace(Piece + "-", Piece, StringComparison.Ordinal));
        Assert.StartsWith("Configuration_", lines[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain(lines, line => line.Text.Contains(Shy, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves the pieces of a token that a hint broke carry the whole token without the hint characters, the first piece
    ///     starts it and the last piece ends it, and the hyphen that was drawn is inside the fragment, so that extraction gives
    ///     the token back without it.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_BrokenTokenAtHints_EverySegmentCarriesTheWholeToken()
    {
        // Arrange: three pieces, a hint and a soft hyphen, one piece per line
        var width = Width("Layouter-") + 0.5;

        // Act
        var lines = LineBreaker.Break([Run("Block" + Zws + "Layouter" + Shy + "Align")], width, false);

        // Assert: one segment per line, all of the same token
        Assert.Equal(["Block", "Layouter-", "Align"], lines.Select(line => line.Text));
        var segments = Segments(lines).ToList();
        Assert.All(segments, segment => Assert.Equal("BlockLayouterAlign", segment.Fragment!.Whole));
        Assert.Equal([true, false, false], segments.Select(segment => segment.Fragment!.IsFirst));
        Assert.Equal([false, false, true], segments.Select(segment => segment.Fragment!.IsLast));

        // Assert: the continuation marks keep the renderer from adding a space between the pieces
        Assert.True(segments[0].WordContinues || !segments[0].Fragment!.IsLast);
    }

    /// <summary>
    ///     Proves that a token that a line holds whole has no fragment even though it holds a hint, and that the text next to it
    ///     is plain text.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HintInATokenThatFits_IsNotBrokenAndHasNoFragment()
    {
        // Act
        var lines = LineBreaker.Break([Run("see Block" + Zws + "Layouter" + Shy + "Align now")], 500, false);

        // Assert
        var line = Assert.Single(lines);
        Assert.Equal("see BlockLayouterAlign now", line.Text);
        Assert.All(line.Segments, segment => Assert.Null(segment.Fragment));
    }

    /// <summary>
    ///     Proves the boundaries: a hint at the start of a token, at its end, before a space, doubled, or next to a space makes
    ///     no opportunity and no empty line, and a soft hyphen at the start or end of a token draws no hyphen even when the
    ///     line breaks at the space next to it.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HintsAtTokenBoundariesAndDoubled_MakeNoOpportunityOrHyphen()
    {
        // Arrange: a line for the words that follow
        // Act
        var start = LineBreaker.Break([Run(Zws + "alpha")], 500, false);
        var end = LineBreaker.Break([Run("alpha" + Zws + " beta")], Width("alpha beta") + 1, false);
        var beforeSpace = LineBreaker.Break([Run("alpha" + Shy + " beta" + Shy)], 500, false);
        var atSpaceBreak = LineBreaker.Break([Run("alpha" + Shy + " " + Shy + "beta" + Shy, Breaking)], Width("alpha") + 1, false);
        var doubled = LineBreaker.Break([Run("alpha" + Zws + Zws + Shy + Zws + "beta")], Width("alpha") + 1, false);
        var doubledSoft = LineBreaker.Break([Run("alpha" + Shy + Shy + "beta")], Width("alpha-") + 1, false);

        // Assert
        Assert.Equal(["alpha"], start.Select(line => line.Text));
        Assert.Equal(["alpha beta"], end.Select(line => line.Text));
        Assert.Equal(["alpha beta"], beforeSpace.Select(line => line.Text));
        Assert.Equal(["alpha", "beta"], atSpaceBreak.Select(line => line.Text));

        // Assert: one opportunity from many hints; the zero-width space wins over the soft hyphen (no hyphen drawn)
        Assert.Equal(["alpha", "beta"], doubled.Select(line => line.Text));
        Assert.Equal(["alpha-", "beta"], doubledSoft.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that a hint at the end of a text item before an item of another style (a link, emphasis) is still a hint, and
    ///     that the break in the middle of such a token keeps one token for extraction.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HintAtTheBoundaryOfStyledItems_BreaksThere()
    {
        // Arrange: the hint starts the second item
        var width = Width("alpha-") + 0.5;

        // Act
        var lines = LineBreaker.Break([new TextItem("alpha", Style()), new TextItem(Shy + "beta", Style(bold: true))], width, false);

        // Assert
        Assert.Equal(["alpha-", "beta"], lines.Select(line => line.Text));
        Assert.All(Segments(lines), segment => Assert.Equal("alpha" + "beta", segment.Fragment!.Whole));
    }

    /// <summary>
    ///     Proves that a hint is honored when tokens do not break (the paragraph style), and that rung 5 still applies there:
    ///     a piece that is wider than a line breaks between characters, with the hyphen reserved at its end.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HintsWithoutTokenBreaking_AreHonoredAndCharactersBreakAsLastResort()
    {
        // Arrange: narrower than the first piece
        var width = Width("alp") + 1;

        // Act
        var lines = LineBreaker.Break([Run("alphabet" + Shy + "gamma")], width, false);

        // Assert: nothing is lost, nothing is wider than the width, and only a hyphen of the soft hyphen is added
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
        var letters = string.Concat(lines.Select(line => line.Text)).Replace("-", string.Empty, StringComparison.Ordinal);
        Assert.Equal("alphabet" + "gamma", letters);
        Assert.All(Segments(lines), segment => Assert.Equal("alphabet" + "gamma", segment.Fragment!.Whole));
    }

    /// <summary>
    ///     Proves that a justified paragraph still fills its lines when a line ends at a soft hyphen: the hyphen is part of the
    ///     natural width, the extra space goes to the spaces only, and the line is exactly as wide as the width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SoftHyphenUnderJustification_FillsTheLineWithTheHyphenIncluded()
    {
        // Arrange
        var width = Width("aa bb cc alpha-") + 12;

        // Act
        var lines = LineBreaker.Break([Run("aa bb cc alpha" + Shy + "beta" + "gamma" + "delta" + "epsilon dd")], width, true);

        // Assert: the first line ends with the hyphen and is justified to the width
        Assert.Equal("aa bb cc alpha-", lines[0].Text);
        Assert.True(lines[0].ExtraSpace > 0);
        Assert.Equal(width, lines[0].JustifiedWidth, 0.001);
        Assert.All(lines, line => Assert.True(line.JustifiedWidth <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves that the width of a column accounts for the hints: the narrowest width at the hint rung is the widest piece
    ///     between hints (plus the hyphen for a soft hyphen), the whole-token width ignores the hints, and no later rung is
    ///     wider than an earlier one.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_HintRung_IsTheWidestPieceBetweenHints()
    {
        // Arrange: the pieces "alpha", then twice "beta" in one piece, then "gam"
        const string Middle = "beta" + "beta";
        const string All = "alpha" + Middle + "gam";

        // Act
        var zeroWidth = LineBreaker.NaturalWidthsLadder([Run("alpha" + Zws + Middle + Zws + "gam")]);
        var soft = LineBreaker.NaturalWidthsLadder([Run("alpha" + Shy + Middle + Shy + "gam")]);
        var plain = LineBreaker.NaturalWidthsLadder([Run(All)]);
        var breaking = LineBreaker.NaturalWidthsLadder([Run("foo_bar_baz" + Shy + "one_two_three", Breaking)]);

        // Assert: the zero-width space: the middle piece is the widest
        Assert.Equal(Width(Middle), zeroWidth.Hint, 0.001);
        Assert.Equal(Width(All), zeroWidth.Whole, 0.001);
        Assert.Equal(Width(All), zeroWidth.Max, 0.001);

        // Assert: the soft hyphen: the middle piece with its hyphen
        Assert.Equal(Width(Middle + "-"), soft.Hint, 0.001);
        Assert.Equal(Width(All), soft.Whole, 0.001);

        // Assert: without hints the token is one piece, whole and hint alike
        Assert.Equal(plain.Whole, plain.Hint);
        Assert.True(zeroWidth.Hint < plain.Hint);

        // Assert: a hint rung of "foo_bar_baz-" and "one_two_three" (a long token); the natural rung splits at the underscores; never wider than before
        Assert.Equal(Math.Max(Width("foo_bar_baz-"), Width("one_two_three")), breaking.Hint, 0.001);
        Assert.Equal(new[] { "foo_", "bar_", "baz-", "one_", "two_", "three" }.Max(piece => Width(piece)), breaking.Natural, 0.001);
        Assert.True(breaking.Whole >= breaking.Hint && breaking.Hint >= breaking.Natural && breaking.Natural >= breaking.Hyphen && breaking.Hyphen >= breaking.Glyph);
        Assert.True(soft.Whole >= soft.Hint && soft.Hint >= soft.Natural && soft.Natural >= soft.Hyphen && soft.Hyphen >= soft.Glyph);

        // Assert: the narrowest width of a single glyph with the hyphen after a soft hyphen's last letter
        Assert.True(breaking.Glyph >= Width("-") + Width("r") - 0.001);
    }

    /// <summary>
    ///     Proves that the narrowest width that a hint token needs is never wider than the token, whatever the width of the
    ///     hyphen: a soft hyphen that makes its piece wider than the whole word does not raise the minimum.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_SoftHyphenWiderThanTheWord_IsNeverAboveTheWholeWidth()
    {
        // Act
        var ladder = LineBreaker.NaturalWidthsLadder([Run("i" + Shy + "l")]);

        // Assert
        Assert.True(ladder.Hint <= ladder.Whole + 0.001);
        Assert.Equal(Width("il"), ladder.Whole, 0.001);
    }

    /// <summary>
    ///     Proves that the layout keeps the two hint characters for the line breaker in text of every bundled family, also
    ///     for a face without a glyph for one (Liberation Mono has none for the zero-width space): the code span breaks at its
    ///     hints and nothing is reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HintCharacters_SurviveInEveryBundledFamily()
    {
        // Arrange: a long code token with a hint between its pieces, in each bundled family
        string[] pieces = ["ConfigurationManager", "RepositoryFactory", "ControllerService", "ProviderBuilder", "ValidationHandler", "SerializationContext"];
        foreach (var family in FontLibrary.BundledFamilies)
        {
            foreach (var hint in new[] { Zws, Shy })
            {
                var markdown = "See `" + string.Join(hint, pieces) + "` now.\n";
                var theme = TableTestSupport.BindTheme($"styles:\n  inline-code: {{font: {family}}}\n", out _);
                var layouter = new BlockLayouter(theme, FontLibrary.Default);

                // Act
                var rows = layouter.Layout(TableTestSupport.Parse(markdown).Document);
                var segments = rows.SelectMany(row => row.Items.OfType<RowText>()).SelectMany(text => text.Line.Segments).ToList();

                // Assert: no report, no hint character left, and the token (wider than a line in every family but Noto Emoji's
                // narrow glyphs) is whole in its fragments whenever a line broke it
                Assert.DoesNotContain(layouter.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
                Assert.DoesNotContain(segments, segment => segment.Text.Contains(Zws, StringComparison.Ordinal) || segment.Text.Contains(Shy, StringComparison.Ordinal));
                Assert.All(segments.Where(segment => segment.Fragment is not null), segment => Assert.Equal(string.Concat(pieces), segment.Fragment!.Whole));
            }
        }

        // Assert: in the monospace code font the pieces break at the hints (a lost hint would break between characters)
        var mono = TableTestSupport.BindTheme("styles:\n  inline-code: {font: Liberation Mono}\n", out _);
        var monoLayouter = new BlockLayouter(mono, FontLibrary.Default);
        var monoRows = monoLayouter.Layout(TableTestSupport.Parse("See `" + string.Join(Zws, pieces) + "` now.\n").Document);
        var monoSegments = monoRows.SelectMany(row => row.Items.OfType<RowText>()).SelectMany(text => text.Line.Segments).Where(segment => segment.Fragment is not null).ToList();
        Assert.NotEmpty(monoSegments);
        Assert.All(monoSegments, segment => Assert.Contains(pieces, piece => segment.Text.StartsWith(piece, StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that equal input gives equal output: the lines of a text with hints are the same every time, and the
    ///     narrowest and widest widths do not change.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_Hints_AreDeterministic()
    {
        // Arrange
        IInlineItem[] items = [Run("Block" + Zws + "Layouter" + Shy + "Align_Table" + Shy + "Cell and more text to wrap around", Breaking)];

        // Act
        var first = LineBreaker.Break(items, Width("Layouter-") + 3, true);
        var second = LineBreaker.Break(items, Width("Layouter-") + 3, true);

        // Assert
        Assert.Equal(first.Select(line => (line.Text, line.Width, line.ExtraSpace)), second.Select(line => (line.Text, line.Width, line.ExtraSpace)));
        Assert.Equal(
            first.SelectMany(line => line.Segments).Select(segment => segment.Fragment),
            second.SelectMany(line => line.Segments).Select(segment => segment.Fragment));
        Assert.Equal(LineBreaker.NaturalWidthsLadder(items), LineBreaker.NaturalWidthsLadder(items));
    }

    /// <summary>
    ///     Proves that the characters that mark hints are removed from a text that names something, and that other text is
    ///     returned as it is.
    /// </summary>
    [Fact]
    public void LineBreaker_RemoveBreakHints_RemovesBothCharacters()
    {
        // Act / Assert
        Assert.Equal("abc", LineBreaker.RemoveBreakHints("a" + Zws + "b" + Shy + "c"));
        const string Plain = "no hints";
        Assert.Same(Plain, LineBreaker.RemoveBreakHints(Plain));
        Assert.Throws<ArgumentNullException>(() => LineBreaker.RemoveBreakHints(null!));
    }
}
