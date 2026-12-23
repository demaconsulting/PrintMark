using DemaConsulting.PrintMark.Layout;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the breaking of long unbroken tokens in <see cref="LineBreaker"/>: the natural break points, the
///     placement of a token that is wider than a line, the fall-back to breaking anywhere, the fragments that tell the
///     renderer to keep the token whole, the hard minimum width for table columns, and the unchanged behavior of text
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
    ///     Proves the widths for table columns: the hard minimum is the widest piece between natural points, never more than
    ///     the narrowest width, and equal to it for text without the flag and for words without points; the other two widths
    ///     are the same as without the flag.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsWithBreaks_Token_HardMinimumIsTheWidestPiece()
    {
        // Arrange
        var widest = new[] { "Configuration", "Manager_", "Load", "Settings_", "From", "File_", "And", "Save", "The", "Result" }.Max(piece => Breaking.Measure(piece));

        // Act
        var (min, max, hard) = LineBreaker.NaturalWidthsWithBreaks([Run(Token, Breaking)]);
        var (offMin, offMax, offHard) = LineBreaker.NaturalWidthsWithBreaks([Run(Token)]);
        var (plainMin, _, plainHard) = LineBreaker.NaturalWidthsWithBreaks([Run("alpha beta", Breaking)]);
        var (twoMin, twoMax) = LineBreaker.NaturalWidths([Run(Token, Breaking)]);

        // Assert
        Assert.Equal(widest, hard, 6);
        Assert.Equal(Breaking.Measure(Token), min, 6);
        Assert.Equal(min, max, 6);
        Assert.Equal((offMin, offMax), (min, max));
        Assert.Equal(offMin, offHard, 6);
        Assert.Equal(plainMin, plainHard, 6);
        Assert.Equal((min, max), (twoMin, twoMax));
        Assert.Equal((0.0, 0.0, 0.0), LineBreaker.NaturalWidthsWithBreaks([]));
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
}
