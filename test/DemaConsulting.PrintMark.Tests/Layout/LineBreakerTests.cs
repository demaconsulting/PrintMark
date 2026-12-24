using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for <see cref="LineBreaker"/>: greedy line breaking, inline styles, forced breaks, long words,
///     justification, and the wrapping of preformatted text. Widths come from the same bundled font the breaker
///     measures with, so the assertions state facts about widths, not magic numbers.
/// </summary>
public class LineBreakerTests
{
    /// <summary>
    ///     Joins the text of lines for readable assertions.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The text of each line.</returns>
    private static string[] Texts(IReadOnlyList<TextLine> lines) => lines.Select(line => line.Text).ToArray();

    /// <summary>
    ///     Proves that text that fits is returned as one line holding all of the text.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortText_ReturnsOneLineWithAllText()
    {
        // Arrange / Act
        var lines = LineBreaker.Break([Run("Hello brave new world")], 500, false);

        // Assert
        Assert.Equal(["Hello brave new world"], Texts(lines));
        Assert.Equal(Width("Hello brave new world"), lines[0].Width, 6);
        Assert.Equal(0, lines[0].ExtraSpace);
    }

    /// <summary>
    ///     Proves that long text is broken at spaces, that no line is wider than the width, that no words are lost or
    ///     reordered, and that no line starts or ends with a space.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LongText_BreaksAtSpacesAndEveryLineFits()
    {
        // Arrange
        var text = Words(60);

        // Act
        var lines = LineBreaker.Break([Run(text)], 200, false);

        // Assert
        Assert.True(lines.Count > 3);
        Assert.All(lines, line => Assert.True(line.Width <= 200.001, line.Text));
        Assert.All(lines, line => Assert.Equal(line.Text.Trim(), line.Text));
        Assert.Equal(text, string.Join(' ', Texts(lines)));
    }

    /// <summary>
    ///     Proves the greedy rule: each line holds as many words as fit, so the first word of the next line would not
    ///     have fitted on the line before it.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LongText_FillsEachLineGreedily()
    {
        // Arrange
        var lines = LineBreaker.Break([Run(Words(60))], 200, false);

        // Act / Assert: adding the next word and a space to any line except the last would exceed the width
        for (var i = 0; i < lines.Count - 1; i++)
        {
            var nextWord = lines[i + 1].Text.Split(' ')[0];
            Assert.True(lines[i].Width + Width(" " + nextWord) > 200.001, $"line {i}");
        }
    }

    /// <summary>
    ///     Proves that runs of white space (spaces, tabs, carriage returns, also across item boundaries) become one space and
    ///     that white space at both ends is dropped.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_WhitespaceRuns_CollapseToOneSpaceAndEndsAreTrimmed()
    {
        // Arrange: white space inside, at both ends, and split across two items (a carriage return folds; a line feed breaks)
        IInlineItem[] items = [Run("  one \t\r two "), Run("  three  ")];

        // Act
        var lines = LineBreaker.Break(items, 500, false);

        // Assert
        Assert.Equal(["one two three"], Texts(lines));
    }

    /// <summary>
    ///     Proves that a non-breaking space keeps two words together: the pair moves to the next line as a unit.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_NonBreakingSpace_KeepsWordsTogether()
    {
        // Arrange: a width that would hold the first word and the start of the pair if the pair could be split
        const string pair = "aaaa\u00A0bbbb";
        var width = Width("zzzzzzzz aaaa") + 1;

        // Act
        var lines = LineBreaker.Break([Run("zzzzzzzz " + pair)], width, false);

        // Assert: the pair is on one line, not split at the non-breaking space
        Assert.Equal(["zzzzzzzz", pair], Texts(lines));
    }

    /// <summary>
    ///     Proves that a zero-width space is a place where a line may break, is not part of the text of the line, and
    ///     does not widen it, so that generated identifiers wrap instead of being cut between characters.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ZeroWidthSpace_AllowsBreakAndIsNotDrawn()
    {
        // Arrange: a width that holds either part but not both
        var width = Width("Layout_") + 1;

        // Act
        var lines = LineBreaker.Break([Run("Block_\u200BLayout_\u200BAlign")], width, false);
        var oneLine = LineBreaker.Break([Run("Block_\u200BLayout")], 500, false);
        var (min, max) = LineBreaker.NaturalWidths([Run("Block_\u200BLayout_\u200BAlign")]);

        // Assert: the parts wrap after the underscores, the marker leaves no trace, and the minimum width is one part
        Assert.Equal(["Block_", "Layout_", "Align"], Texts(lines));
        Assert.Equal(["Block_Layout"], Texts(oneLine));
        Assert.Equal(Width("Block_Layout_Align"), max, 6);
        Assert.Equal(Width("Layout_"), min, 6);
    }

    /// <summary>
    ///     Proves that a line may break after a hyphen that follows a letter inside a token that is longer than the short-token
    ///     limit (20 characters), so that long compound words can wrap.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HyphenInsideLongWord_AllowsBreakAfterHyphen()
    {
        // Arrange: a 25-character compound and a width that holds the first part but not the whole word
        const string compound = "straightforward-wellknown";
        var width = Width("straightforward-") + 1;

        // Act
        var lines = LineBreaker.Break([Run(compound)], width, false);

        // Assert
        Assert.Equal(["straightforward-", "wellknown"], Texts(lines));
    }

    /// <summary>
    ///     Proves that a short hyphenated token (an ID such as <c>REQ-001</c>, a word such as <c>well-known</c>) is never
    ///     broken at its hyphen: it moves whole to the next line, and when it is wider than a whole line it is split between
    ///     characters (the width cannot hold it), not at the hyphen.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortHyphenatedToken_IsNeverBrokenAtTheHyphen()
    {
        // Arrange: a width that holds "REQ-" or "001" but not "REQ-001", and one that holds the ID after a word
        var idWidth = Width("REQ-001");
        var narrow = Width("REQ-") + 1;

        // Act
        var moved = LineBreaker.Break([Run("see REQ-001 now")], idWidth + 1, false);
        var split = LineBreaker.Break([Run("REQ-001")], narrow, false);
        var well = LineBreaker.Break([Run("a well-known b")], Width("well-known") + 1, false);

        // Assert: the ID moves whole to its own line; only when it cannot fit it is split between characters
        Assert.Equal(["see", "REQ-001", "now"], Texts(moved));
        Assert.True(split.Count > 1);
        Assert.Equal("REQ-001", string.Concat(Texts(split)));
        Assert.All(split, line => Assert.True(line.Width <= narrow + 0.001, line.Text));
        Assert.Equal(["a", "well-known", "b"], Texts(well));
    }

    /// <summary>
    ///     Proves the boundary of the short-token limit: a token of exactly 20 characters stays whole, a token of 21
    ///     characters is a long token that breaks at its hyphens (for a style that does not break tokens), and a token of 19
    ///     characters stays whole.
    /// </summary>
    [Theory]
    [InlineData(19, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    [InlineData(22, false)]
    public void LineBreaker_Break_TokenLengthBoundary_KeepsShortTokensWholeAndBreaksLongOnes(int length, bool whole)
    {
        // Arrange: "aaaa...a-bbb...b" of the requested length with the hyphen after the first half
        var first = new string('a', (length - 1) / 2);
        var token = first + "-" + new string('b', length - 1 - first.Length);
        Assert.Equal(length, token.Length);
        var width = Width(token) - 1;

        // Act: the width is one point narrower than the token, so a break at the hyphen is the only way to avoid splitting
        // between characters
        var lines = LineBreaker.Break([Run(token)], width, false);

        // Assert
        if (whole)
        {
            Assert.True(lines.Count > 1);
            Assert.NotEqual(first + "-", lines[0].Text);
        }
        else
        {
            Assert.Equal([first + "-", token[(first.Length + 1)..]], Texts(lines));
        }
    }

    /// <summary>
    ///     Proves that for a style that breaks tokens a hyphen is never a break opportunity of a token that fits a line, even
    ///     a long one, while a token wider than a line breaks at its natural points (the hyphens among them).
    /// </summary>
    [Fact]
    public void LineBreaker_Break_BreakTokensTrue_HyphenatedTokenMovesWholeUntilWiderThanALine()
    {
        // Arrange: a 30-character token with hyphens, in a style that breaks tokens
        const string token = "alpha-bravo-charlie-delta-echo";
        var breaking = Style() with { BreakTokens = true };

        // Act: the token fits a line of its own, so it moves whole; when it does not, it breaks after a hyphen
        var whole = LineBreaker.Break([Run("see " + token, breaking)], Width(token) + 1, false);
        var broken = LineBreaker.Break([Run(token, breaking)], Width("alpha-bravo-charlie-") + 1, false);

        // Assert: broken at hyphens, never mid-word; the style that does not break tokens wraps at the hyphens as it did
        Assert.Equal(["see", token], Texts(whole));
        Assert.Equal(["alpha-bravo-charlie-", "delta-echo"], Texts(broken));
        Assert.Equal(["see alpha-bravo-charlie-delta-", "echo"], Texts(LineBreaker.Break([Run("see " + token)], Width("see alpha-bravo-charlie-delta-") + 1, false)));
    }

    /// <summary>
    ///     Proves that a token whose style changes across the hyphen (<c>REQ-</c> plain, <c>001</c> bold) is still one token:
    ///     it stays whole, its pieces are the two styles, and it moves whole to the next line.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortTokenAcrossStyles_StaysWhole()
    {
        // Act
        var fits = LineBreaker.Break([Run("REQ-", Style()), Run("001", Style(bold: true))], 500, false);
        var moved = LineBreaker.Break([Run("x ", Style()), Run("REQ-", Style()), Run("001", Style(bold: true))], Width("REQ-001") * 1.1, false);

        // Assert
        Assert.Equal(["REQ-001"], Texts(fits));
        Assert.Equal(["REQ-", "001"], fits[0].Segments.Select(segment => segment.Text));
        Assert.Equal(["x", "REQ-001"], Texts(moved));
    }

    /// <summary>
    ///     Proves that a hyphen that does not follow a letter or digit (a minus sign, a dash run) is not a break
    ///     opportunity: the text is split only because it is too wide, between characters.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LeadingHyphen_DoesNotCreateBreakOpportunity()
    {
        // Arrange: "-5" fits on a line; the minus must stay with the digit
        var lines = LineBreaker.Break([Run("a -5")], Width("a -5") + 1, false);

        // Assert
        Assert.Equal(["a -5"], Texts(lines));
        Assert.Equal(["a", "-5"], Texts(LineBreaker.Break([Run("a -5")], Width("a -") + 0.5, false)));
    }

    /// <summary>
    ///     Proves that styles are kept per segment, that neighbors with the same style merge into one segment, and that
    ///     the segment widths add up to the line width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_StyledRuns_KeepStylesAndMergeNeighbors()
    {
        // Arrange
        var plain = Style();
        var bold = Style(bold: true);

        // Act: "foo" and "bar" have the same style and merge; the bold word stays separate
        var lines = LineBreaker.Break([Run("foo", plain), Run("bar ", plain), Run("bold", bold), Run(" end", plain)], 500, false);

        // Assert
        var segments = lines.Single().Segments;
        Assert.Equal(["foobar ", "bold", " end"], segments.Select(segment => segment.Text).ToArray());
        Assert.Equal([plain, bold, plain], segments.Select(segment => segment.Style).ToArray());
        Assert.Equal(lines[0].Width, segments.Sum(segment => segment.Width), 6);
    }

    /// <summary>
    ///     Proves that a word made of runs in different styles is not broken between them: it moves as a whole.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_WordAcrossStyles_IsNotSplitBetweenStyles()
    {
        // Arrange: "foo" plain and "bar" bold form one word; the width fits "zzzzzzzz foo" but not the whole word
        var width = Width("zzzzzzzz foo") + 1;

        // Act
        var lines = LineBreaker.Break([Run("zzzzzzzz foo"), Run("bar", Style(bold: true))], width, false);

        // Assert: the word moved to the second line with both of its segments
        Assert.Equal(["zzzzzzzz", "foobar"], Texts(lines));
        Assert.Equal(2, lines[1].Segments.Count);
    }

    /// <summary>
    ///     Proves that runs that belong to different links never merge, even when everything else about them is equal.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_AdjacentDifferentLinks_StaySeparateSegments()
    {
        // Arrange
        var first = new StructureNode(StructureKind.Link, null, 0, "https://a.example");
        var second = new StructureNode(StructureKind.Link, null, 0, "https://b.example");

        // Act
        var lines = LineBreaker.Break([Run("a", Style(link: first)), Run("b", Style(link: second)), Run("c", Style(link: second))], 500, false);

        // Assert: the third run merges with the second (same link), the first stays apart
        var segments = lines.Single().Segments;
        Assert.Equal(["a", "bc"], segments.Select(segment => segment.Text).ToArray());
        Assert.Same(first, segments[0].Style.Link);
        Assert.Same(second, segments[1].Style.Link);
    }

    /// <summary>
    ///     Proves that a forced break ends the line, is never justified, and that the text after it starts a new line.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ForcedBreak_EndsLineAndIsNotJustified()
    {
        // Act: justification is on, but the first line ends at a forced break and the second is the last line
        var lines = LineBreaker.Break([Run("one two"), new ForcedBreak(), Run("three four")], 400, true);

        // Assert
        Assert.Equal(["one two", "three four"], Texts(lines));
        Assert.All(lines, line => Assert.Equal(0, line.ExtraSpace));
    }

    /// <summary>
    ///     Proves that two forced breaks in a row leave a blank line, and that a forced break at the end of the text
    ///     does not leave an empty line behind.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ConsecutiveAndTrailingForcedBreaks_KeepBlankLineButNoTrailingLine()
    {
        // Act
        var blank = LineBreaker.Break([Run("a"), new ForcedBreak(), new ForcedBreak(), Run("b")], 400, false);
        var trailing = LineBreaker.Break([Run("a"), new ForcedBreak()], 400, false);
        var trailingPair = LineBreaker.Break([Run("a"), new ForcedBreak(), new ForcedBreak()], 400, false);
        var trailingTriple = LineBreaker.Break([Run("a"), new ForcedBreak(), new ForcedBreak(), new ForcedBreak()], 400, false);

        // Assert: n consecutive breaks after text leave n - 1 blank lines, whether or not more text follows
        Assert.Equal(["a", string.Empty, "b"], Texts(blank));
        Assert.Empty(blank[1].Segments);
        Assert.Equal(["a"], Texts(trailing));
        Assert.Equal(["a", string.Empty], Texts(trailingPair));
        Assert.Equal(["a", string.Empty, string.Empty], Texts(trailingTriple));
        Assert.All(trailingTriple.Skip(1), line => Assert.Empty(line.Segments));
    }

    /// <summary>
    ///     Proves that a line feed inside a text ends the line like a forced break, that the white space around it is
    ///     dropped (so that <c>A &lt;br&gt; B</c> written in a field gives two clean lines), and that it is never justified.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LineFeedInText_IsForcedBreak()
    {
        // Act
        var lines = LineBreaker.Break([Run("one two \n  three four")], 400, true);

        // Assert
        Assert.Equal(["one two", "three four"], Texts(lines));
        Assert.All(lines, line => Assert.Equal(0, line.ExtraSpace));
    }

    /// <summary>
    ///     Proves that a line feed at the end of a text makes no empty line and that consecutive line feeds leave blank lines,
    ///     as consecutive forced breaks do.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LineFeedAtEndAndConsecutive_NoEmptyLineAtEndBlankLinesBetween()
    {
        // Act
        var trailing = LineBreaker.Break([Run("a\n")], 400, false);
        var blank = LineBreaker.Break([Run("a\n\nb")], 400, false);
        var acrossItems = LineBreaker.Break([Run("a"), Run("\nb", Style(bold: true))], 400, false);

        // Assert
        Assert.Equal(["a"], Texts(trailing));
        Assert.Equal(["a", string.Empty, "b"], Texts(blank));
        Assert.Equal(["a", "b"], Texts(acrossItems));
    }

    /// <summary>
    ///     Proves that an inline picture that hangs below the baseline (an equation) keeps its descent through the line: the
    ///     segment carries the same picture, with the part above and the part below the baseline, and a picture without a
    ///     descent has none.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_InlinePictureWithDescent_KeepsTheDescentOnTheSegment()
    {
        // Arrange
        var style = Style();
        var hanging = new InlinePicture(9, null, null, null, 4);
        var standing = new InlinePicture(9, null, null, null);
        IInlineItem[] items = [Run("alpha "), new InlineImageItem(12, hanging, style), Run(" beta "), new InlineImageItem(8, standing, style)];

        // Act
        var lines = LineBreaker.Break(items, 500, false);

        // Assert
        var pictures = lines.SelectMany(line => line.Segments).Select(segment => segment.Picture).OfType<InlinePicture>().ToList();
        Assert.Equal([4d, 0d], pictures.Select(picture => picture.Descent));
        Assert.Equal([9d, 9d], pictures.Select(picture => picture.Height));
        Assert.Same(hanging, pictures[0]);
    }

    /// <summary>
    ///     Proves that an inline picture is measured by its width, is a word that is never split, sticks to the text next
    ///     to it, goes to the next line when it does not fit, and counts in the natural widths.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_InlineImageItem_IsUnbreakableAndMeasured()
    {
        // Arrange: the picture is as wide as most of a line
        var style = Style();
        var picture = new InlinePicture(10, null, null, null);
        var wide = Width("alpha beta ") + 20;
        IInlineItem[] items = [Run("alpha beta "), new InlineImageItem(wide, picture, style), Run(" gamma")];

        // Act
        var lines = LineBreaker.Break(items, wide + 5, false);
        var natural = LineBreaker.NaturalWidths(items);

        // Assert: the picture does not fit after the words and gets a line of its own, and so does the word after it
        Assert.Equal(["alpha beta", string.Empty, "gamma"], Texts(lines));
        Assert.Null(lines[0].Segments[^1].Picture);
        var pictureLine = Assert.Single(lines[1].Segments);
        Assert.Same(picture, pictureLine.Picture);
        Assert.Equal(wide, pictureLine.Width, 6);
        Assert.Equal(wide, lines[1].Width, 6);
        Assert.Equal(wide, natural.Min, 6);
        Assert.True(natural.Max >= wide + Width("alpha beta "));
    }

    /// <summary>
    ///     Proves that a picture (an equation) in a table cell counts for its whole width in the whole width and for half of
    ///     it in the natural width, because the layout scales a picture that is wider than its column, so a table is only too
    ///     narrow for an equation when even half of it does not fit; the text next to the picture counts as it always did.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_InlinePicture_CanBeScaledDownToHalfInTheNaturalWidth()
    {
        // Arrange
        var style = Style();
        IInlineItem[] items = [Run("alpha "), new InlineImageItem(80, new InlinePicture(10, null, null, null), style), Run(" beta")];

        // Act
        var ladder = LineBreaker.NaturalWidthsLadder(items);

        // Assert
        Assert.Equal(80, ladder.Whole, 6);
        Assert.Equal(40, ladder.Natural, 6);
        Assert.True(ladder.Max >= 80 + Width("alpha "));
    }

    /// <summary>
    ///     Proves that a hyphen at the start of a styled item still follows the letter that ended the previous item, so
    ///     that the break opportunity after it is kept across the style change.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HyphenAtStartOfStyledItem_AllowsBreakAfterHyphen()
    {
        // Arrange: "straightforward" is bold and "-wellknown" is plain; the width holds either part but not the whole word
        var width = Width("straightforward-wellknown") * 0.7;

        // Act
        var lines = LineBreaker.Break([Run("straightforward", Style(bold: true)), Run("-wellknown")], width, false);

        // Assert: every item of the line is merged by style; the line breaks right after the hyphen
        Assert.Equal(["straightforward-", "wellknown"], Texts(lines));
        Assert.Equal(["straightforward", "-"], lines[0].Segments.Select(segment => segment.Text).ToArray());
    }

    /// <summary>
    ///     Proves that a hyphen that follows a space or a forced break (at the start of an item) is not a break
    ///     opportunity: only a hyphen that follows a letter or digit is.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HyphenAfterSpaceOrForcedBreakAcrossItems_DoesNotCreateBreakOpportunity()
    {
        // Arrange: the width holds "-known" but not "well -known"
        var width = Width("-known") + 1;

        // Act: the hyphen follows a space, or a forced break, at the end of the previous item
        var afterSpace = LineBreaker.Break([Run("well ", Style(bold: true)), Run("-known")], width, false);
        var afterBreak = LineBreaker.Break([Run("well", Style(bold: true)), new ForcedBreak(), Run("-known")], width, false);

        // Assert: "-known" stays in one piece on its own line
        Assert.Equal(["well", "-known"], Texts(afterSpace));
        Assert.Equal(["well", "-known"], Texts(afterBreak));
    }

    /// <summary>
    ///     Proves that a word that contains a non-breaking space and is wider than a whole line is still split between
    ///     characters: the width limit takes precedence over keeping the words together.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_NonBreakingSpaceInOversizedWord_SplitsToFitWidth()
    {
        // Arrange: the joined pair is wider than the line
        const string pair = "aaaaaaaa\u00A0bbbbbbbb";
        var width = Width("aaaaaaaa") + 1;

        // Act
        var lines = LineBreaker.Break([Run(pair)], width, false);

        // Assert: nothing is lost, and every line fits
        Assert.True(lines.Count > 1);
        Assert.Equal(pair, string.Concat(Texts(lines)));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves that input without text (nothing, only white space, only forced breaks) gives no lines.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_NoText_ReturnsNoLines()
    {
        // Act / Assert
        Assert.Empty(LineBreaker.Break([], 400, false));
        Assert.Empty(LineBreaker.Break([Run("  \t ")], 400, false));
        Assert.Empty(LineBreaker.Break([new ForcedBreak()], 400, false));
    }

    /// <summary>
    ///     Proves that a word wider than a line is split between characters so that every line fits and no
    ///     characters are lost.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_WordWiderThanLine_SplitsBetweenCharactersAndEveryLineFits()
    {
        // Arrange
        var word = new string('w', 52);

        // Act
        var lines = LineBreaker.Break([Run(word)], 80, false);

        // Assert
        Assert.True(lines.Count > 2);
        Assert.All(lines, line => Assert.True(line.Width <= 80.001, line.Text));
        Assert.Equal(word, string.Concat(Texts(lines)));
    }

    /// <summary>
    ///     Proves that a too-long word after short words starts on its own line instead of being cut off at the end of
    ///     the line that holds the short words.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LongWordAfterShortWord_StartsOnNewLine()
    {
        // Act
        var lines = LineBreaker.Break([Run("hi " + new string('w', 52))], 80, false);

        // Assert
        Assert.Equal("hi", lines[0].Text);
        Assert.StartsWith("www", lines[1].Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that even a width smaller than one character leaves layout progressing: each character gets a line.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_WidthSmallerThanCharacter_PlacesOneCharacterPerLine()
    {
        // Act
        var lines = LineBreaker.Break([Run("abc")], 1, false);

        // Assert
        Assert.Equal(["a", "b", "c"], Texts(lines));
    }

    /// <summary>
    ///     Proves that justification gives every line except the last the extra space that makes it exactly as wide as
    ///     the available width, and leaves the last line alone.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_Justify_FullLinesFillWidthAndLastLineIsNot()
    {
        // Act
        var lines = LineBreaker.Break([Run(Words(60))], 250, true);

        // Assert
        Assert.True(lines.Count > 2);
        for (var i = 0; i < lines.Count - 1; i++)
        {
            Assert.True(lines[i].ExtraSpace > 0, $"line {i}");
            Assert.Equal(250, lines[i].JustifiedWidth, 3);
        }

        Assert.Equal(0, lines[^1].ExtraSpace);
    }

    /// <summary>
    ///     Proves that without the justify option no extra space is added, and that a line without spaces cannot be
    ///     justified.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_NoJustifyOrNoSpaces_AddsNoExtraSpace()
    {
        // Act
        var ragged = LineBreaker.Break([Run(Words(60))], 250, false);
        var noSpaces = LineBreaker.Break([Run(new string('w', 52))], 80, true);

        // Assert
        Assert.All(ragged, line => Assert.Equal(0, line.ExtraSpace));
        Assert.All(noSpaces, line => Assert.Equal(0, line.ExtraSpace));
    }

    /// <summary>
    ///     Proves that a null item list is rejected.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_NullItems_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => LineBreaker.Break(null!, 100, false));
    }

    /// <summary>
    ///     Proves that preformatted text that fits is returned unchanged, including its leading and trailing spaces.
    /// </summary>
    [Fact]
    public void LineBreaker_WrapPreformatted_ShortText_KeepsSpacesExactly()
    {
        // Act
        var lines = LineBreaker.WrapPreformatted("  indented  code  ", Style(), 500);

        // Assert
        Assert.Equal(["  indented  code  "], Texts(lines));
    }

    /// <summary>
    ///     Proves that an empty line of code gives one empty line, so that blank lines of code are kept.
    /// </summary>
    [Fact]
    public void LineBreaker_WrapPreformatted_EmptyText_ReturnsOneEmptyLine()
    {
        // Act
        var lines = LineBreaker.WrapPreformatted(string.Empty, Style(), 500);

        // Assert
        Assert.Single(lines);
        Assert.Empty(lines[0].Segments);
        Assert.Equal(0, lines[0].Width);
    }

    /// <summary>
    ///     Proves that a long line of code is cut between characters into lines that fit, keeping every character
    ///     and every space.
    /// </summary>
    [Fact]
    public void LineBreaker_WrapPreformatted_LongText_CutsBetweenCharactersAndKeepsEverything()
    {
        // Arrange
        var text = string.Concat(Enumerable.Repeat("var x = compute(a, b);  ", 12));

        // Act
        var lines = LineBreaker.WrapPreformatted(text, Style(), 150);

        // Assert
        Assert.True(lines.Count > 3);
        Assert.All(lines, line => Assert.True(line.Width <= 150.001));
        Assert.Equal(text, string.Concat(Texts(lines)));
    }

    /// <summary>
    ///     Proves that null arguments of the preformatted wrapping are rejected.
    /// </summary>
    [Fact]
    public void LineBreaker_WrapPreformatted_NullArguments_ThrowArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => LineBreaker.WrapPreformatted(null!, Style(), 100));
        Assert.Throws<ArgumentNullException>(() => LineBreaker.WrapPreformatted("x", null!, 100));
    }

    /// <summary>
    ///     Proves that the narrowest width of text is its widest unbreakable chunk (a zero-width space ends a chunk) and
    ///     that the widest width is that of the longest line that only forced breaks end.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidths_ChunksAndForcedBreaks_GiveNarrowestAndWidest()
    {
        // Arrange
        IInlineItem[] items = [Run("aa bbbbbb cc"), new ForcedBreak(), Run("dd ee ff gg hh"), new ForcedBreak(), Run("abc" + "\u200B" + "def")];

        // Act
        var (min, max) = LineBreaker.NaturalWidths(items);

        // Assert
        Assert.Equal(Width("bbbbbb"), min, 0.001);
        Assert.Equal(Width("dd ee ff gg hh"), max, 0.001);
        Assert.Equal((0.0, 0.0), LineBreaker.NaturalWidths([]));
    }

    /// <summary>
    ///     Proves that styled preformatted text keeps every character and space, breaks after a space where the line has
    ///     one, makes continuation lines narrower by the hanging indent, and is kept whole when wrapping is off.
    /// </summary>
    [Fact]
    public void LineBreaker_WrapStyled_LongLine_KeepsEveryCharacterAndBreaksAfterSpaces()
    {
        // Arrange
        var text = "alpha beta gamma delta epsilon zeta eta theta";
        var width = Width("alpha beta gamma ") + 1;

        // Act
        var wrapped = LineBreaker.WrapStyled([(text, Style())], width, wrap: true, continuationIndent: 20);
        var whole = LineBreaker.WrapStyled([(text, Style())], width, wrap: false);
        var cut = LineBreaker.WrapStyled([("abcdefghijklmnopqrstuvwxyz", Style())], Width("abcdefghij"), wrap: true);

        // Assert
        Assert.True(wrapped.Count > 1);
        Assert.Equal(text, string.Concat(Texts(wrapped)));
        Assert.All(wrapped.Take(wrapped.Count - 1), line => Assert.EndsWith(" ", line.Text, StringComparison.Ordinal));
        Assert.All(wrapped.Skip(1), line => Assert.True(line.Width <= width - 20 + 0.001, line.Text));
        Assert.Equal([text], Texts(whole));
        Assert.True(cut.Count > 1, "a line without a space is cut between characters");
        Assert.Equal("abcdefghijklmnopqrstuvwxyz", string.Concat(Texts(cut)));
    }

    /// <summary>
    ///     Proves that runs that differ only in their text transform are not merged into one segment, because they are not
    ///     drawn alike, while runs with the same transform are.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_RunsWithDifferentTransform_AreNotMerged()
    {
        // Arrange
        var upper = Style() with { Transform = TextTransform.Uppercase };

        // Act
        var same = LineBreaker.Break([Run("alpha ", upper), Run("beta", upper)], 500, false);
        var mixed = LineBreaker.Break([Run("alpha ", upper), Run("beta", Style())], 500, false);

        // Assert
        Assert.Single(same[0].Segments);
        Assert.Equal(2, mixed[0].Segments.Count);
        Assert.Equal([TextTransform.Uppercase, TextTransform.None], mixed[0].Segments.Select(segment => segment.Style.Transform));
    }

    /// <summary>
    ///     Proves that the letter spacing of a style is added to the width of every character of words and spaces, so that a
    ///     line of spaced text is as wide as the text in the face plus the spacing of each of its characters, wraps earlier
    ///     than the same text without spacing, and never exceeds the width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LetterSpacing_AddsToWordsSpacesAndWrapsEarlier()
    {
        // Arrange
        var spaced = Style() with { LetterSpacing = 0.8 };
        const string text = "alpha bravo charlie";

        // Act
        var line = LineBreaker.Break([Run(text, spaced)], 500, false).Single();
        var plainLines = LineBreaker.Break([Run(Words(40))], 200, false);
        var spacedLines = LineBreaker.Break([Run(Words(40), spaced)], 200, false);

        // Assert: every character of the line, spaces included, is wider by the spacing
        Assert.Equal(Width(text) + (text.Length * 0.8), line.Width, 6);
        Assert.Equal(Width(text) + (text.Length * 0.8), spaced.Measure(text), 6);
        Assert.Equal(Width(text), Style().Measure(text), 6);
        Assert.Equal(Width(text) + (text.Length * 0.8), line.Segments.Sum(segment => segment.Width), 6);

        // Assert: the same words need more lines, and no line is wider than the width
        Assert.True(spacedLines.Count > plainLines.Count);
        Assert.All(spacedLines, wrapped => Assert.True(wrapped.Width <= 200.001, wrapped.Text));
        Assert.Equal(string.Join(' ', Texts(plainLines)), string.Join(' ', Texts(spacedLines)));
    }

    /// <summary>
    ///     Proves that a word wider than a whole line is split between characters with the spacing of each character, that
    ///     negative spacing narrows the text, and that a character counts once however many UTF-16 units it has.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LetterSpacing_LongWordSplitAndNegativeSpacing_UseTheSameWidths()
    {
        // Arrange
        var spaced = Style() with { LetterSpacing = 1.5 };
        var tight = Style() with { LetterSpacing = -0.5 };
        const string word = "abcdefghijklmnopqrstuvwxyz";
        var width = spaced.Measure("abcdefghij");

        // Act
        var split = LineBreaker.Break([Run(word, spaced)], width, false);
        var narrow = LineBreaker.Break([Run("alpha bravo", tight)], 500, false).Single();

        // Assert
        Assert.True(split.Count > 1);
        Assert.Equal(word, string.Concat(Texts(split)));
        Assert.All(split, part => Assert.True(part.Width <= width + 0.001, part.Text));
        Assert.All(split, part => Assert.Equal(spaced.Measure(part.Text), part.Width, 6));
        Assert.Equal(Width("alpha bravo") - (11 * 0.5), narrow.Width, 6);
        Assert.Equal(2, TextMeasure.CountCharacters("a\U0001F600"));
        Assert.Equal(0, TextMeasure.CountCharacters(string.Empty));
        Assert.Equal(Width("abc"), TextMeasure.Width(Style().Face, "abc", 11, 0), 6);
    }

    /// <summary>
    ///     Proves that the natural widths used for table columns include the letter spacing: the narrowest width is the
    ///     widest word with its spacing, the widest is the longest line with its spacing.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidths_LetterSpacing_IncludesTheSpacing()
    {
        // Arrange
        var spaced = Style() with { LetterSpacing = 0.8 };

        // Act
        var (min, max) = LineBreaker.NaturalWidths([Run("alpha bravo charlie", spaced)]);
        var (plainMin, plainMax) = LineBreaker.NaturalWidths([Run("alpha bravo charlie")]);

        // Assert
        Assert.Equal(plainMin + (7 * 0.8), min, 6);
        Assert.Equal(plainMax + (19 * 0.8), max, 6);
    }

    /// <summary>
    ///     Proves that justification works on the width that includes the spacing: a full line still reaches the width, and
    ///     that runs that differ only in their letter spacing are not merged, because they are not drawn alike.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LetterSpacing_JustifiesToTheWidthAndDoesNotMergeDifferentSpacing()
    {
        // Arrange
        var spaced = Style() with { LetterSpacing = 0.8 };

        // Act
        var justified = LineBreaker.Break([Run(Words(40), spaced)], 200, true);
        var same = LineBreaker.Break([Run("alpha ", spaced), Run("beta", spaced)], 500, false);
        var mixed = LineBreaker.Break([Run("alpha ", spaced), Run("beta", Style())], 500, false);

        // Assert: every line but the last fills the width with the extra space on its spaces
        Assert.All(justified.SkipLast(1), line => Assert.Equal(200, line.JustifiedWidth, 3));
        Assert.Single(same[0].Segments);
        Assert.Equal(2, mixed[0].Segments.Count);
        Assert.Equal([0.8, 0], mixed[0].Segments.Select(segment => segment.Style.LetterSpacing));
        Assert.Equal(Width("beta"), mixed[0].Segments[1].Width, 6);
    }

    /// <summary>
    ///     Creates the style of small capitals in the plain test style.
    /// </summary>
    /// <param name="scale">The size of the small capitals as a multiple of the size of the text.</param>
    /// <returns>The style.</returns>
    private static RunStyle Caps(double scale = TextStyle.DefaultSmallCapsSize) => Style() with { SmallCaps = true, SmallCapsSize = scale };

    /// <summary>
    ///     Measures a text as small capitals draw it: the sum of the widths of its pieces, each at its own size.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The style; small capitals of the default size when omitted.</param>
    /// <returns>The width in points.</returns>
    private static double CapsWidth(string text, RunStyle? style = null) =>
        SmallCaps.Split(text, style ?? Caps()).Sum(piece => piece.Style.Measure(piece.Text));

    /// <summary>
    ///     Proves that small capitals are made of lower case letters only: they become capitals at the small size, while
    ///     capitals, digits, spaces, punctuation, and the sharp s keep their text and the full size, neighbors of the same kind
    ///     are one piece, and no piece carries the flag.
    /// </summary>
    [Fact]
    public void LineBreaker_SmallCapsSplit_LowerCaseOnly_BecomesSmallCapitalsAndTheRestKeepsItsSize()
    {
        // Arrange
        var plain = Style();
        var small = plain with { Size = 11 * 0.8 };

        // Act
        var pieces = SmallCaps.Split("Pear tree 42, \u00DF!", Caps());
        var scaled = SmallCaps.Split("ab C", Caps(0.6));
        var capitals = SmallCaps.Split("ABC 12", Caps());

        // Assert: "P" and the punctuation are full size, the lower case letters are capitals at 80% of 11 points
        Assert.Equal([("P", plain), ("EAR", small), (" ", plain), ("TREE", small), (" 42, \u00DF!", plain)], pieces);
        Assert.All(pieces, piece => Assert.False(piece.Style.SmallCaps));
        Assert.Equal(11 * 0.8, pieces[1].Style.Size);
        Assert.Equal(TextStyle.DefaultSmallCapsSize, pieces[1].Style.SmallCapsSize);

        // Assert: the size follows the small capitals size, and a text of capitals and digits is one full size piece
        Assert.Equal([("AB", plain with { Size = 11 * 0.6 }), (" C", plain)], scaled);
        Assert.Equal([("ABC 12", plain)], capitals);
    }

    /// <summary>
    ///     Proves that the style without small capitals gives the text and the style back as they are (one piece, none for no
    ///     text), whatever the small capitals size says, and that no text gives no pieces with small capitals either.
    /// </summary>
    [Fact]
    public void LineBreaker_SmallCapsSplit_FlagOffOrEmptyText_ReturnsTheInput()
    {
        // Arrange
        var off = Style() with { SmallCapsSize = 0.6 };

        // Act
        var same = SmallCaps.Split("Pear tree", off);
        var none = SmallCaps.Split(string.Empty, off);
        var noneOn = SmallCaps.Split(string.Empty, Caps());

        // Assert
        var piece = Assert.Single(same);
        Assert.Equal("Pear tree", piece.Text);
        Assert.Same(off, piece.Style);
        Assert.Empty(none);
        Assert.Empty(noneOn);
        Assert.False(new RunStyle(off.Face, 11, off.Color, false, false, null, null).SmallCaps);
        Assert.Equal(TextStyle.DefaultSmallCapsSize, new RunStyle(off.Face, 11, off.Color, false, false, null, null).SmallCapsSize);
        Assert.Throws<ArgumentNullException>(() => SmallCaps.Split(null!, off));
        Assert.Throws<ArgumentNullException>(() => SmallCaps.Split("a", null!));
    }

    /// <summary>
    ///     Proves that a lower case letter whose capital the face cannot show stays as it is at the full size, that a character
    ///     outside the basic plane (a surrogate pair) is one character that is never cut in two, whether it has a capital
    ///     or not, and that the pieces keep every character of the text.
    /// </summary>
    [Fact]
    public void LineBreaker_SmallCapsSplit_CapitalTheFaceCannotShowAndSurrogatePairs_StayWholeAndFullSize()
    {
        // Arrange: U+0250 has a capital (U+2C6F) that Liberation Sans lacks; U+10428 is a cased letter outside the basic plane whose capital it lacks
        var plain = Style();
        var small = plain with { Size = 11 * 0.8 };
        const string astralLetter = "\U00010428";
        Assert.True(plain.Face.CanShow(0x250));
        Assert.False(plain.Face.CanShow(0x2C6F));

        // Act
        var turned = SmallCaps.Split("\u0250a", Caps());
        var pair = SmallCaps.Split("a" + astralLetter + "b\U0001F600", Caps());

        // Assert: the letter without a showable capital keeps its form and size, its neighbor becomes a capital
        Assert.Equal([("\u0250", plain), ("A", small)], turned);

        // Assert: the pair and the emoji are whole, at the full size, between the small capitals
        Assert.Equal([("A", small), (astralLetter, plain), ("B", small), ("\U0001F600", plain)], pair);
        Assert.Equal("A" + astralLetter + "B\U0001F600", string.Concat(pair.Select(piece => piece.Text)));
    }

    /// <summary>
    ///     Proves that a title case letter (one whose invariant capital differs, like the Latin digraph Dz with a small z) is not a
    ///     lower case letter: it stays as it is at the full size, while the lower case letters beside it become small capitals.
    /// </summary>
    [Fact]
    public void LineBreaker_SmallCapsSplit_TitleCaseLetter_StaysWholeAndFullSize()
    {
        // Arrange: U+01C5 is a title case letter whose invariant upper case, U+01C4, the face can show
        var plain = Style();
        var small = plain with { Size = 11 * 0.8 };
        const string titleCased = "\u01C5";
        Assert.False(System.Text.Rune.IsLower(new System.Text.Rune(0x1C5)));
        Assert.NotEqual(new System.Text.Rune(0x1C5), System.Text.Rune.ToUpperInvariant(new System.Text.Rune(0x1C5)));
        Assert.True(plain.Face.CanShow(0x1C4));

        // Act
        var pieces = SmallCaps.Split("a" + titleCased + "b", Caps());

        // Assert: only the lower case letters become small capitals
        Assert.Equal([("A", small), (titleCased, plain), ("B", small)], pieces);
    }

    /// <summary>
    ///     Proves that a line breaks after a hyphen inside a word of small capitals and nowhere else in the word, even when the
    ///     letters before it are small capitals and the dash begins another item, that the pieces of one word never
    ///     separate, and that a minus sign does not become a break opportunity.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SmallCapsHyphenAndDashState_ArePerCharacterAcrossPieces()
    {
        // Arrange: a 25-character compound and a width that holds either part ("STRAIGHTFORWARD-" and "WELLKNOWN") but not both
        var width = CapsWidth("straightforward-") + 1;

        // Act
        var hyphen = LineBreaker.Break([Run("straightforward-wellknown", Caps())], width, false);
        var across = LineBreaker.Break([Run("straightforward", Caps()), Run("-wellknown", Caps())], width, false);
        var whole = LineBreaker.Break([Run("straightforward-wellknown", Caps())], 500, false);
        var shortWord = LineBreaker.Break([Run("well-known", Caps())], CapsWidth("well-known") + 1, false);
        var minus = LineBreaker.Break([Run("a -5", Caps())], CapsWidth("a -") + 0.5, false);

        // Assert: the break is after the hyphen; the hyphen is a full size piece after the small capitals of its part
        Assert.Equal(["STRAIGHTFORWARD-", "WELLKNOWN"], Texts(hyphen));
        Assert.Equal(["STRAIGHTFORWARD", "-"], hyphen[0].Segments.Select(segment => segment.Text));
        Assert.Equal([11 * 0.8, 11], hyphen[0].Segments.Select(segment => segment.Style.Size));
        Assert.Equal([CapsWidth("straightforward-"), CapsWidth("wellknown")], hyphen.Select(line => line.Width));

        // Assert: the dash that starts the second item still follows the letter that ended the first
        Assert.Equal(["STRAIGHTFORWARD-", "WELLKNOWN"], Texts(across));
        Assert.Equal(["STRAIGHTFORWARD-WELLKNOWN"], Texts(whole));
        Assert.Equal(CapsWidth("straightforward-wellknown"), whole[0].Width, 9);

        // Assert: a short word of small capitals stays whole
        Assert.Equal(["WELL-KNOWN"], Texts(shortWord));

        // Assert: a minus before a digit is no break opportunity, the pair moves to its own line
        Assert.Equal(["A", "-5"], Texts(minus));
    }

    /// <summary>
    ///     Proves that a word of small capitals is one unbreakable chunk: the lines break between words only, no line is wider
    ///     than the width, each line is as wide as its pieces at their own sizes, the spaces are full size, and a word that is
    ///     wider than a line is cut between characters and still fits.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SmallCapsWord_IsOneChunkAndNeverExceedsTheWidth()
    {
        // Arrange
        var text = Words(30);
        const string longWord = "supercalifragilistic";

        // Act
        var lines = LineBreaker.Break([Run(text, Caps())], 150, false);
        var split = LineBreaker.Break([Run(longWord, Caps())], 40, false);
        var single = LineBreaker.Break([Run("alpha bravo", Caps())], 500, false).Single();

        // Assert: whole words, in order, on lines that fit; each line is as wide as its pieces
        Assert.True(lines.Count > 3);
        Assert.Equal(text.ToUpperInvariant(), string.Join(' ', Texts(lines)));
        Assert.All(lines, line => Assert.True(line.Width <= 150.001, line.Text));
        Assert.All(lines, line => Assert.Equal(CapsWidth(line.Text.ToLowerInvariant()), line.Width, 6));

        // Assert: greedy, so the first word of the next line would not have fitted on the line before it
        for (var i = 0; i < lines.Count - 1; i++)
        {
            var next = lines[i + 1].Text.Split(' ')[0];
            Assert.True(lines[i].Width + CapsWidth(" " + next.ToLowerInvariant()) > 150.001, $"line {i}");
        }

        // Assert: the segments of a line are capitals at the small size and spaces at the full size, none with the flag
        Assert.Equal(["ALPHA", " ", "BRAVO"], single.Segments.Select(segment => segment.Text));
        Assert.Equal([11 * 0.8, 11, 11 * 0.8], single.Segments.Select(segment => segment.Style.Size));
        Assert.All(single.Segments, segment => Assert.False(segment.Style.SmallCaps));
        Assert.Equal(Style().Face.Measure("ALPHA", 11 * 0.8) + Width(" ") + Style().Face.Measure("BRAVO", 11 * 0.8), single.Width, 9);

        // Assert: a word wider than the width is cut between characters, and every part fits
        Assert.True(split.Count > 1);
        Assert.Equal(longWord.ToUpperInvariant(), string.Concat(Texts(split)));
        Assert.All(split, part => Assert.True(part.Width <= 40.001, part.Text));
    }

    /// <summary>
    ///     Proves that the narrowest and the widest width of small capitals are those of the line breaker: the widest is the
    ///     width of the line that <c>Break</c> makes, the narrowest the widest chunk (a word, or the part of a word up to a
    ///     hyphen), so that a table column fits exactly what is drawn.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidths_SmallCaps_EqualTheWidthsOfBreak()
    {
        // Arrange
        IInlineItem[] words = [Run("alpha bravo charlie", Caps())];
        IInlineItem[] compound = [Run("straightforward-wellknown", Caps())];
        IInlineItem[] shortCompound = [Run("well-known", Caps())];

        // Act
        var (min, max) = LineBreaker.NaturalWidths(words);
        var (compoundMin, compoundMax) = LineBreaker.NaturalWidths(compound);
        var line = LineBreaker.Break(words, 1000, false).Single();

        // Assert
        Assert.Equal(line.Width, max, 9);
        Assert.Equal(CapsWidth("alpha bravo charlie"), max, 9);
        Assert.Equal(CapsWidth("charlie"), min, 9);
        Assert.True(min > CapsWidth("bravo"));
        Assert.Equal(CapsWidth("straightforward-wellknown"), compoundMax, 9);
        Assert.Equal(CapsWidth("straightforward-"), compoundMin, 9);

        // Assert: a short hyphenated word is one chunk
        Assert.Equal(CapsWidth("well-known"), LineBreaker.NaturalWidths(shortCompound).Min, 9);
    }

    /// <summary>
    ///     Proves that runs that differ in their small capitals are not merged into one segment (the flag, the size of the
    ///     capitals, or the text that they split into differ), that pieces of the same size and style do merge, and that the
    ///     style of a text without the variant gives the lines and widths that it always did.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_RunsThatDifferInSmallCaps_DoNotMergeAndDefaultStyleIsUnchanged()
    {
        // Arrange
        var plain = Style();

        // Act
        var mixed = LineBreaker.Break([Run("alpha ", plain), Run("beta", Caps())], 500, false).Single();
        var sizes = LineBreaker.Break([Run("ab", Caps()), Run("cd", Caps(0.6))], 500, false).Single();
        var merged = LineBreaker.Break([Run("ab", Caps()), Run("cd", Caps())], 500, false).Single();
        var unchanged = LineBreaker.Break([Run("alpha beta", plain)], 500, false).Single();

        // Assert: the plain run and the capitals stay apart, and the capitals are at the small size
        Assert.NotEqual(plain, Caps());
        Assert.NotEqual(Caps(), Caps(0.6));
        Assert.Equal(["alpha ", "BETA"], mixed.Segments.Select(segment => segment.Text));
        Assert.Equal([plain, plain with { Size = 11 * 0.8 }], mixed.Segments.Select(segment => segment.Style));
        Assert.Equal(Width("alpha ") + Style().Face.Measure("BETA", 11 * 0.8), mixed.Width, 9);

        // Assert: capitals of two sizes are two segments, capitals of one size are one
        Assert.Equal(["AB", "CD"], sizes.Segments.Select(segment => segment.Text));
        Assert.Equal([11 * 0.8, 11 * 0.6], sizes.Segments.Select(segment => segment.Style.Size));
        Assert.Equal(["ABCD"], merged.Segments.Select(segment => segment.Text));

        // Assert: the default style is one segment of its own style, as wide as the font says
        Assert.Equal(["alpha beta"], unchanged.Segments.Select(segment => segment.Text));
        Assert.Same(plain, unchanged.Segments[0].Style);
        Assert.Equal(Width("alpha beta"), unchanged.Width, 9);
    }

    /// <summary>
    ///     Proves that a raised or lowered run is a segment of its own, never merged with plain text of the same face, that
    ///     two runs with the same rise merge, and that the rise does not change the width of the text.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_RaisedRun_IsASegmentOfItsOwnAndKeepsItsWidth()
    {
        // Arrange
        var plain = Style();
        var raised = plain with { Rise = 3 };

        // Act
        var mixed = LineBreaker.Break([Run("x", plain), Run("2", raised), Run("3", raised)], 500, false).Single();

        // Assert
        Assert.NotEqual(plain, raised);
        Assert.Equal(["x", "23"], mixed.Segments.Select(segment => segment.Text));
        Assert.Equal([0.0, 3.0], mixed.Segments.Select(segment => segment.Style.Rise));
        Assert.Equal(raised.Measure("23"), plain.Measure("23"), 9);
    }
}
