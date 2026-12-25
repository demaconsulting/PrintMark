using DemaConsulting.PrintMark.Layout;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the breaking of long unbroken tokens in <see cref="LineBreaker"/>: the natural break points, the
///     placement of a token that is wider than a line, the fall-back to breaking anywhere, the fragments that tell the
///     renderer to keep the token whole, the narrowest widths of table columns at each rung of the break ladder, and the
///     unchanged behavior of text
///     without the flag.
/// </summary>
public class LineBreakerTokenTests
{
    /// <summary>
    ///     A token with underscores and camelCase boundaries.
    /// </summary>
    private const string Token = "ConfigurationManager_LoadSettings_FromFile_AndSaveTheResult";

    /// <summary>
    ///     Gets the style of text that breaks tokens.
    /// </summary>
    private static RunStyle Breaking => Style() with { BreakTokens = true };

    /// <summary>
    ///     Proves where the natural break points of a word are: after the punctuation of the set (once for a run of it), at
    ///     camelCase boundaries and before the last capital of an acronym, never at the end, and never inside a text element.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The offsets, comma separated; empty for none.</param>
    [Theory]
    [InlineData("a_b", "2")]
    [InlineData("foo.bar", "4")]
    [InlineData("a/b\\c:d", "2,4,6")]
    [InlineData("HTTPServer", "4")]
    [InlineData("ABc", "1")]
    [InlineData("camelCaseWord", "5,9")]
    [InlineData("https://example.com/a", "8,16,20")]
    [InlineData("a__b", "3")]
    [InlineData("a-b", "2")]
    [InlineData("plain", "")]
    [InlineData("x", "")]
    [InlineData("trailing_", "")]
    [InlineData("_leading", "1")]
    [InlineData("e\u0301_x", "3")]
    [InlineData("a_\U0001D538b", "2")]
    [InlineData("ABC", "")]
    public void LineBreaker_FindSoftBreaks_Words_BreakAtNaturalPoints(string word, string expected)
    {
        // Act
        var points = LineBreaker.FindSoftBreaks(word);

        // Assert
        Assert.Equal(expected, string.Join(',', points ?? []));
    }

    /// <summary>
    ///     Proves that a token wider than a line breaks at its natural points: every line fits, no hyphen is added, the
    ///     pieces join to the token, each line takes as many pieces as fit, a line ends where a word ends, and the segments
    ///     of the lines are fragments of the one token that tell where it starts and ends.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_TokenWiderThanALine_BreaksAtNaturalPointsAndKeepsFragments()
    {
        // Arrange: a line that holds the first piece and a little more, but not the next piece
        var width = Width("ConfigurationManager_") + 1;

        // Act
        var lines = LineBreaker.Break([Run(Token, Breaking)], width, false);

        // Assert: it fits, joins to the token, and has no hyphen
        Assert.True(lines.Count >= 3);
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
        Assert.Equal(Token, string.Concat(lines.Select(line => line.Text)));
        Assert.DoesNotContain(lines, line => line.Text.Contains(' '));

        // Assert: greedy and at natural points: a line ends after an underscore or before a capital letter
        Assert.Equal("ConfigurationManager_", lines[0].Text);
        for (var i = 0; i + 1 < lines.Count; i++)
        {
            Assert.True(lines[i].Text.EndsWith('_') || char.IsUpper(lines[i + 1].Text[0]), $"'{lines[i].Text}' then '{lines[i + 1].Text}'");
        }

        // Assert: one merged segment per line, all fragments of the token
        Assert.All(lines, line => Assert.Single(line.Segments));
        var fragments = lines.Select(line => line.Segments[0].Fragment).ToList();
        Assert.All(fragments, fragment => Assert.Equal(Token, fragment!.Whole));
        Assert.Equal([true, false, false], fragments.Take(3).Select(fragment => fragment!.IsFirst));
        Assert.True(fragments[^1]!.IsLast);
        Assert.All(fragments.Take(fragments.Count - 1), fragment => Assert.False(fragment!.IsLast));
    }

    /// <summary>
    ///     Proves that a token that fits on a line of its own moves to the next line whole, as before, with no fragment and
    ///     no break inside it, so that text that does not overflow is laid out as it always was.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_TokenThatFitsALine_MovesWholeToTheNextLine()
    {
        // Arrange
        var width = Width("AlphaBeta_Gamma") + 1;

        // Act
        var lines = LineBreaker.Break([Run("see AlphaBeta_Gamma", Breaking)], width, false);

        // Assert
        Assert.Equal(["see", "AlphaBeta_Gamma"], lines.Select(line => line.Text));
        Assert.All(lines.SelectMany(line => line.Segments), segment => Assert.Null(segment.Fragment));
    }

    /// <summary>
    ///     Proves that a token without any natural point, or a piece between two points that is wider than a line, falls
    ///     back to breaking anywhere, and that no line is wider than the width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_PieceWiderThanALine_BreaksAnywhere()
    {
        // Arrange: forty capitals without any natural point, and a token whose first piece is too wide
        var plain = new string('W', 40);
        var width = Width(new string('W', 12)) + 1;

        // Act
        var lines = LineBreaker.Break([Run(plain, Breaking)], width, false);
        var mixed = LineBreaker.Break([Run("a_" + plain, Breaking)], width, false);

        // Assert
        Assert.True(lines.Count >= 4);
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001));
        Assert.Equal(plain, string.Concat(lines.Select(line => line.Text)));
        Assert.All(lines.SelectMany(line => line.Segments), segment => Assert.Equal(plain, segment.Fragment!.Whole));
        Assert.Equal("a_" + plain, string.Concat(mixed.Select(line => line.Text)));
        Assert.All(mixed, line => Assert.True(line.Width <= width + 0.001));
        Assert.StartsWith("a_", mixed[0].Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text without the flag is laid out as before: the token is filled line by line between characters,
    ///     with no fragments.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_FlagOff_BreaksBetweenCharactersAsBefore()
    {
        // Arrange: room for the first piece and two more letters
        var width = Width("ConfigurationManager_Lo") + 0.5;

        // Act
        var off = LineBreaker.Break([Run(Token)], width, false);
        var on = LineBreaker.Break([Run(Token, Breaking)], width, false);

        // Assert
        Assert.Equal("ConfigurationManager_Lo", off[0].Text);
        Assert.Equal("ConfigurationManager_", on[0].Text);
        Assert.Equal(Token, string.Concat(off.Select(line => line.Text)));
        Assert.All(off.SelectMany(line => line.Segments), segment => Assert.Null(segment.Fragment));
        Assert.NotEqual(Style(), Breaking);
    }

    /// <summary>
    ///     Proves that pieces of a token in different styles stay separate segments and that the token is still one whole
    ///     for the fragments: only the first piece starts it and only the last ends it.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_TokenInTwoStyles_KeepsOneTokenAcrossSegments()
    {
        // Arrange
        var bold = Breaking with { Face = Style(bold: true).Face };
        var width = Width("ConfigurationManager_") + 1;

        // Act
        var lines = LineBreaker.Break([Run("ConfigurationManager_", Breaking), Run("LoadSettings_FromFile", bold)], width, false);

        // Assert
        var fragments = lines.SelectMany(line => line.Segments).Select(segment => segment.Fragment!).ToList();
        Assert.Equal("ConfigurationManager_LoadSettings_FromFile", string.Concat(lines.Select(line => line.Text)));
        Assert.All(fragments, fragment => Assert.Equal("ConfigurationManager_LoadSettings_FromFile", fragment.Whole));
        Assert.Single(fragments, fragment => fragment.IsFirst);
        Assert.Single(fragments, fragment => fragment.IsLast);
        Assert.True(fragments[0].IsFirst);
        Assert.True(fragments[^1].IsLast);
    }

    /// <summary>
    ///     Proves the widths for table columns: the natural minimum is the widest piece between natural points, never more
    ///     than the whole-word width, and equal to it for text without the flag and for words without points; the whole and
    ///     the widest widths are the same as without the flag.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_Token_NaturalIsTheWidestPiece()
    {
        // Arrange
        var widest = new[] { "Configuration", "Manager_", "Load", "Settings_", "From", "File_", "And", "Save", "The", "Result" }.Max(piece => Breaking.Measure(piece));

        // Act
        var ladder = LineBreaker.NaturalWidthsLadder([Run(Token, Breaking)]);
        var off = LineBreaker.NaturalWidthsLadder([Run(Token)]);
        var plain = LineBreaker.NaturalWidthsLadder([Run("alpha beta", Breaking)]);
        var (twoMin, twoMax) = LineBreaker.NaturalWidths([Run(Token, Breaking)]);

        // Assert
        Assert.Equal(widest, ladder.Natural, 6);
        Assert.Equal(widest, ladder.Hyphen, 6);
        Assert.Equal(Breaking.Measure(Token), ladder.Whole, 6);
        Assert.Equal(ladder.Whole, ladder.Max, 6);
        Assert.Equal((off.Whole, off.Max), (ladder.Whole, ladder.Max));
        Assert.Equal(off.Whole, off.Natural, 6);
        Assert.Equal(plain.Whole, plain.Natural, 6);
        Assert.Equal((ladder.Whole, ladder.Max), (twoMin, twoMax));
        Assert.Equal(default, LineBreaker.NaturalWidthsLadder([]));
    }

    /// <summary>
    ///     Proves that a line that breaks at a hyphen inside a word of text that breaks tokens says that the word goes on,
    ///     so that the renderer adds no space, while a hyphen followed by a space, and text without the flag, do not.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_HyphenInsideAWord_MarksThatTheWordContinues()
    {
        // Arrange
        var width = Width("alpha-") + 0.5;

        // Act
        var inside = LineBreaker.Break([Run("alpha-beta", Breaking)], width, false);
        var spaced = LineBreaker.Break([Run("alpha- beta", Breaking)], width, false);
        var off = LineBreaker.Break([Run("alpha-beta")], width, false);
        var forced = LineBreaker.Break([Run("alpha-", Breaking), new ForcedBreak(), Run("beta", Breaking)], width, false);

        // Assert
        Assert.Equal(["alpha-", "beta"], inside.Select(line => line.Text));
        Assert.True(inside[0].Segments[^1].WordContinues);
        Assert.False(inside[1].Segments[^1].WordContinues);
        Assert.False(spaced[0].Segments[^1].WordContinues);
        Assert.False(off[0].Segments[^1].WordContinues);
        Assert.False(forced[0].Segments[^1].WordContinues);
    }

    /// <summary>
    ///     Proves the widths of a short ID at the rungs of the ladder: it is one unbreakable chunk, so the whole, hint, and
    ///     natural widths are the whole ID, and only the hyphen rung counts it by its parts at the hyphen; the floor is one
    ///     glyph.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_ShortHyphenatedId_StaysWholeUntilTheHyphenRung()
    {
        // Act
        var ladder = LineBreaker.NaturalWidthsLadder([Run("REQ-001", Breaking)]);
        var plain = LineBreaker.NaturalWidthsLadder([Run("REQ-001")]);

        // Assert
        Assert.Equal(Width("REQ-001"), ladder.Whole, 6);
        Assert.Equal(ladder.Whole, ladder.Max, 6);
        Assert.Equal(ladder.Whole, ladder.Hint, 6);
        Assert.Equal(ladder.Whole, ladder.Natural, 6);
        Assert.Equal(Math.Max(Width("REQ-"), Width("001")), ladder.Hyphen, 6);
        Assert.Equal("REQ-001".Max(c => Width(c.ToString())), ladder.Glyph, 6);

        // Assert: a style that does not break tokens has no rungs 3 and 4, so the widths down to the hyphen rung are the whole ID
        Assert.Equal((ladder.Whole, ladder.Max), (plain.Whole, plain.Max));
        Assert.Equal(plain.Whole, plain.Hint, 6);
        Assert.Equal(plain.Whole, plain.Natural, 6);
        Assert.Equal(plain.Whole, plain.Hyphen, 6);
        Assert.Equal(ladder.Glyph, plain.Glyph, 6);
    }

    /// <summary>
    ///     Proves the widths of a long token and of a cell that holds both kinds: the long token is whole in the whole width
    ///     and counted by its natural points in the natural width, the short ID in the same cell stays whole until the hyphen
    ///     rung, so a column follows the lowest rung that its words need.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_LongTokenAndShortId_ShrinkInTiers()
    {
        // Arrange
        var widest = new[] { "Configuration", "Manager_", "Load", "Settings_", "From", "File_", "And", "Save", "The", "Result" }.Max(piece => Breaking.Measure(piece));

        // Act
        var longToken = LineBreaker.NaturalWidthsLadder([Run(Token, Breaking)]);
        var mixed = LineBreaker.NaturalWidthsLadder([Run("REQ-001 " + Token, Breaking)]);

        // Assert: a long token is whole in the whole width, by its pieces at the natural and hyphen rungs
        Assert.Equal(Breaking.Measure(Token), longToken.Whole, 6);
        Assert.Equal(widest, longToken.Natural, 6);
        Assert.Equal(widest, longToken.Hyphen, 6);

        // Assert: the ID of the same cell is whole at the natural rung and breaks at its hyphen at the hyphen rung
        Assert.Equal(longToken.Whole, mixed.Whole, 6);
        Assert.Equal(Math.Max(widest, Width("REQ-001")), mixed.Natural, 6);
        Assert.Equal(Math.Max(widest, Math.Max(Width("REQ-"), Width("001"))), mixed.Hyphen, 6);
        Assert.True(mixed.Glyph <= mixed.Hyphen && mixed.Hyphen <= mixed.Natural && mixed.Natural <= mixed.Hint && mixed.Hint <= mixed.Whole);
    }

    /// <summary>
    ///     Proves the boundary of the short-token limit in the widths: a token of 20 characters is whole at the natural rung and
    ///     counted by all its natural points (a hyphen or an underscore alike) only at the hyphen rung, a token of 21 characters
    ///     is counted by its natural points already at the natural rung.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_TokenLengthBoundary_IsTwentyCharacters()
    {
        // Arrange
        const string twenty = "Configuration_Manage";
        const string twentyOne = "Configuration_Manager";
        const string hyphenTwenty = "Configuration-Manage";
        const string hyphenTwentyOne = "Configuration-Manager";
        Assert.Equal(20, twenty.Length);

        // Act
        var short20 = LineBreaker.NaturalWidthsLadder([Run(twenty, Breaking)]);
        var long21 = LineBreaker.NaturalWidthsLadder([Run(twentyOne, Breaking)]);
        var hyphenShort = LineBreaker.NaturalWidthsLadder([Run(hyphenTwenty, Breaking)]);
        var hyphenLong = LineBreaker.NaturalWidthsLadder([Run(hyphenTwentyOne, Breaking)]);

        // Assert: the underscore of a short token is a rung 4 point too, that of a token of 21 characters a rung 3 point
        Assert.Equal(short20.Whole, short20.Natural, 6);
        Assert.True(short20.Hyphen < short20.Natural);
        Assert.True(long21.Natural < long21.Whole);
        Assert.Equal(long21.Natural, long21.Hyphen, 6);

        // Assert: the hyphen of a short token is a rung 4 point, the hyphen of a long token a rung 3 point
        Assert.Equal(hyphenShort.Whole, hyphenShort.Natural, 6);
        Assert.True(hyphenShort.Hyphen < hyphenShort.Natural);
        Assert.True(hyphenLong.Natural < hyphenLong.Whole);
        Assert.Equal(hyphenLong.Natural, hyphenLong.Hyphen, 6);
    }

    /// <summary>
    ///     Proves the widths of empty input and of a picture: nothing gives zeros, a picture counts as a long token (half
    ///     its width at every rung below the whole width, because the layout scales it down).
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_EmptyInputAndPicture_AreZeroAndScalable()
    {
        // Arrange
        IInlineItem[] items = [Run("a-", Breaking), new InlineImageItem(80, new InlinePicture(10, null, null, null), Breaking)];

        // Act
        var empty = LineBreaker.NaturalWidthsLadder([]);
        var picture = LineBreaker.NaturalWidthsLadder(items);

        // Assert
        Assert.Equal(default, empty);
        Assert.Equal(Width("a-") + 80, picture.Whole, 6);
        Assert.True(picture.Natural < picture.Whole);
        Assert.Equal(picture.Natural, picture.Hyphen, 6);
        Assert.Equal(40, picture.Glyph, 6);
    }

    /// <summary>
    ///     Proves that a short hyphenated token of a style that breaks tokens, which is wider than a line, breaks at its
    ///     natural points (the hyphen among them) and keeps the token whole for the extraction, while a style that does not
    ///     break tokens splits it between characters.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortTokenWiderThanALine_BreaksAtTheHyphenWhenTokensBreak()
    {
        // Arrange: a width that holds "REQ-" or "001" but not the whole ID
        var width = Width("REQ-") + 1;

        // Act
        var lines = LineBreaker.Break([Run("REQ-001", Breaking)], width, false);

        // Assert
        Assert.Equal(["REQ-", "001"], lines.Select(line => line.Text));
        Assert.All(lines.SelectMany(line => line.Segments), segment => Assert.Equal("REQ-001", segment.Fragment!.Whole));
    }

    /// <summary>
    ///     Proves that a hyphen at the end of a token (before a space) and a hyphen after a space stay what they were: the
    ///     trailing hyphen belongs to its word and the line may break after the space.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_TrailingHyphenBeforeSpace_KeepsTheWordAndTheSpaceBreak()
    {
        // Act
        var lines = LineBreaker.Break([Run("pre- and post-war", Breaking)], Math.Max(Width("pre- and"), Width("post-war")) + 1, false);

        // Assert
        Assert.Equal(["pre- and", "post-war"], lines.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves the boundary of the line width for a short ID: a width exactly the ID's keeps it whole on one line, a width one
    ///     character narrower breaks it at the hyphen for a style that breaks tokens (the pieces fit) and between characters
    ///     for a style that does not, and no line is ever wider than the width.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortIdExactlyTheWidthOrOneCharacterWider_StaysWholeOrBreaks()
    {
        // Arrange
        var exact = Width("REQ-001");
        var oneNarrower = Width("REQ-00");

        // Act
        var whole = LineBreaker.Break([Run("REQ-001", Breaking)], exact, false);
        var wholeOff = LineBreaker.Break([Run("REQ-001")], exact, false);
        var broken = LineBreaker.Break([Run("REQ-001", Breaking)], oneNarrower, false);
        var brokenOff = LineBreaker.Break([Run("REQ-001")], oneNarrower, false);

        // Assert
        Assert.Equal(["REQ-001"], whole.Select(line => line.Text));
        Assert.Equal(["REQ-001"], wholeOff.Select(line => line.Text));
        Assert.Equal(["REQ-", "001"], broken.Select(line => line.Text));
        Assert.True(brokenOff.Count > 1);
        Assert.Equal("REQ-001", string.Concat(brokenOff.Select(line => line.Text)));
        Assert.All(broken.Concat(brokenOff), line => Assert.True(line.Width <= oneNarrower + 0.001, line.Text));
    }
}
