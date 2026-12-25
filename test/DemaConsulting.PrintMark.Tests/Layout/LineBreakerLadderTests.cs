using DemaConsulting.PrintMark.Layout;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the break ladder of <see cref="LineBreaker"/>: spaces first, then natural points of long tokens (never
///     between a hyphen and a digit), then all natural points of short tokens and the hyphens before digits, and last
///     characters, with each word descending only as far as it needs, and the five widths that table layout reads from the
///     same ladder.
/// </summary>
public class LineBreakerLadderTests
{
    /// <summary>
    ///     A long token (more than 20 characters) with a hyphen before a digit and no other natural point.
    /// </summary>
    private const string LongCode = "ABCDEFGHIJKLMNOPQRSTUVWXYZ-001";

    /// <summary>
    ///     Gets the style of text that breaks tokens.
    /// </summary>
    private static RunStyle Breaking => Style() with { BreakTokens = true };

    /// <summary>
    ///     Proves that no natural point is between a hyphen and a digit (UAX #14, HY x NU), while a hyphen before a letter, an
    ///     underscore before a digit, and an en dash before a digit stay natural points.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The offsets, comma separated; empty for none.</param>
    [Theory]
    [InlineData("a-1", "")]
    [InlineData("-100", "")]
    [InlineData("x-001", "")]
    [InlineData("alpha_-1", "")]
    [InlineData("a_1", "2")]
    [InlineData("a-b", "2")]
    [InlineData("a\u20131", "2")]
    [InlineData("a\u20101", "")]
    public void LineBreaker_FindSoftBreaks_HyphenBeforeDigit_IsNoNaturalPoint(string word, string expected)
    {
        // Act
        var points = LineBreaker.FindSoftBreaks(word);

        // Assert
        Assert.Equal(expected, string.Join(',', points ?? []));
    }

    /// <summary>
    ///     Proves rung 4: a short ID wider than a line breaks at its hyphen (the pieces fit) before any character break, and
    ///     keeps the whole ID for the extraction.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortIdWiderThanLine_BreaksAtHyphenBeforeCharacters()
    {
        // Arrange: a line that holds "REQ-" and "0123" but not the ID
        var width = Math.Max(Width("REQ-"), Width("0123")) + 1;

        // Act
        var lines = LineBreaker.Break([Run("REQ-0123", Breaking)], width, false);

        // Assert
        Assert.Equal(["REQ-", "0123"], lines.Select(line => line.Text));
        Assert.All(lines.SelectMany(line => line.Segments), segment => Assert.Equal("REQ-0123", segment.Fragment!.Whole));
    }

    /// <summary>
    ///     Proves that the hyphen of a short token is a preference that yields before rung 5: when even the pieces at the
    ///     hyphen are too wide, the pieces break between characters, nothing is dropped, and no line is too wide.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortIdPiecesStillTooWide_FallBetweenCharacters()
    {
        // Arrange: narrower than "REQ-" and "0123"
        var width = Width("REQ") + 0.5;

        // Act
        var lines = LineBreaker.Break([Run("REQ-0123", Breaking)], width, false);

        // Assert
        Assert.True(lines.Count >= 3);
        Assert.Equal("REQ-0123", string.Concat(lines.Select(line => line.Text)));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves that a short token (20 characters or fewer) stays whole at every kind of separator when there is room: an
    ///     underscore, a dot, a slash, a backslash, a colon, a camelCase boundary, and an underscore with a hyphen, the whole
    ///     token alone on a line and no fragment, also when it has to move to the next line to stay whole.
    /// </summary>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData("SYS_REQ-001")]
    [InlineData("pump_driver")]
    [InlineData("pump.driver")]
    [InlineData("src/main")]
    [InlineData("dir\\file")]
    [InlineData("key:value")]
    [InlineData("camelCaseId")]
    [InlineData("Configuration_Manage")]
    public void LineBreaker_Break_ShortTokenAtEverySeparator_StaysWholeWithRoom(string token)
    {
        // Arrange: room for the token but not for the word before it as well
        var width = Width(token) + 1;

        // Act
        var alone = LineBreaker.Break([Run(token, Breaking)], width, false);
        var moved = LineBreaker.Break([Run("see " + token, Breaking)], width, false);

        // Assert
        Assert.Equal([token], alone.Select(line => line.Text));
        Assert.Equal(["see", token], moved.Select(line => line.Text));
        Assert.All(alone.Concat(moved).SelectMany(line => line.Segments), segment => Assert.Null(segment.Fragment));
    }

    /// <summary>
    ///     Proves rung 4 for a short token: when the token is wider than a line it breaks at all of its natural points (an
    ///     underscore, a dot, a slash, a backslash, a colon, a camelCase boundary, a hyphen, also before a digit), taking as
    ///     many pieces as fit, before any break between characters, and keeps the whole token for the extraction.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="expected">The lines, separated by a vertical bar.</param>
    [Theory]
    [InlineData("SYS_REQ-001", "SYS_|REQ-|001")]
    [InlineData("pump.driver", "pump.|driver")]
    [InlineData("src/main", "src/|main")]
    [InlineData("dir\\file", "dir\\|file")]
    [InlineData("key:value", "key:|value")]
    [InlineData("camelCaseId", "camel|Case|Id")]
    public void LineBreaker_Break_ShortTokenWiderThanALine_BreaksAtEveryNaturalPointBeforeCharacters(string token, string expected)
    {
        // Arrange: a line that holds the widest piece and a little more, but not two pieces
        var pieces = expected.Split('|');
        var width = pieces.Max(piece => Width(piece)) + 0.5;

        // Act
        var lines = LineBreaker.Break([Run(token, Breaking)], width, false);

        // Assert
        Assert.Equal(pieces, lines.Select(line => line.Text));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
        Assert.All(lines.SelectMany(line => line.Segments), segment => Assert.Equal(token, segment.Fragment!.Whole));
    }

    /// <summary>
    ///     Proves that a short token goes on to a break between characters only when even its pieces at the natural points do
    ///     not fit, and that nothing is dropped or too wide.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortTokenPiecesStillTooWide_FallBetweenCharacters()
    {
        // Arrange: narrower than "SYS_", "REQ-", and "001"
        var width = Width("SYS") + 0.5;

        // Act
        var lines = LineBreaker.Break([Run("SYS_REQ-001", Breaking)], width, false);

        // Assert
        Assert.True(lines.Count >= 4);
        Assert.Equal("SYS_REQ-001", string.Concat(lines.Select(line => line.Text)));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves that the long tokens did not change: a token of 21 characters breaks at its underscore at once (rung 3), as
    ///     it did, while a short token of the same shape stays whole in the same line.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LongTokenWithUnderscore_StillBreaksAtRungThree()
    {
        // Arrange: a line that holds the long token's first piece but neither whole token
        const string Long = "Configuration_Manager";
        const string Short = "Configuration_Manage";
        var width = Width("Configuration_") + 1;

        // Act
        var broken = LineBreaker.Break([Run(Long, Breaking)], width, false);
        var kept = LineBreaker.Break([Run(Short, Breaking)], Width(Short) + 1, false);

        // Assert
        Assert.Equal(["Configuration_", "Manager"], broken.Select(line => line.Text));
        Assert.Equal([Short], kept.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves the column minimums of short tokens: for each kind of separator the whole, hint, and natural widths are the
    ///     whole token (the token is one unit down to rung 3) and only the hyphen rung counts the pieces at all natural
    ///     points, while a long token of the same shape is counted by its pieces at rung 3.
    /// </summary>
    /// <param name="token">The short token.</param>
    /// <param name="longToken">A long token of the same shape.</param>
    /// <param name="pieces">The pieces of the short token at its natural points, separated by a vertical bar.</param>
    [Theory]
    [InlineData("SYS_REQ-001", "SYSTEM_REQUIREMENT_ABC-001", "SYS_|REQ-|001")]
    [InlineData("pump.driver", "pump.driver.controller.main", "pump.|driver")]
    [InlineData("src/main", "src/main/resources/other/x", "src/|main")]
    [InlineData("dir\\file", "dir\\file\\folder\\another\\x", "dir\\|file")]
    [InlineData("key:value", "key:value:another:thing:xy", "key:|value")]
    [InlineData("camelCaseId", "camelCaseIdentifierForTheX", "camel|Case|Id")]
    public void LineBreaker_NaturalWidthsLadder_ShortTokenAtEverySeparator_IsWholeUntilTheHyphenRung(string token, string longToken, string pieces)
    {
        // Act
        var shortLadder = LineBreaker.NaturalWidthsLadder([Run(token, Breaking)]);
        var longLadder = LineBreaker.NaturalWidthsLadder([Run(longToken, Breaking)]);
        var off = LineBreaker.NaturalWidthsLadder([Run(token)]);

        // Assert: whole down to rung 3, the widest piece at rung 4
        Assert.Equal(Width(token), shortLadder.Whole, 6);
        Assert.Equal(shortLadder.Whole, shortLadder.Hint, 6);
        Assert.Equal(shortLadder.Whole, shortLadder.Natural, 6);
        Assert.Equal(pieces.Split('|').Max(piece => Width(piece)), shortLadder.Hyphen, 6);
        Assert.True(shortLadder.Glyph < shortLadder.Hyphen);

        // Assert: a long token is counted by its pieces at rung 3, and nothing lower is gained at rung 4 for it
        Assert.True(longToken.Length > LineBreaker.ShortTokenLength);
        Assert.True(longLadder.Natural < longLadder.Whole);
        Assert.Equal(longLadder.Natural, longLadder.Hyphen, 6);

        // Assert: a style that does not break tokens has no rung 3 and 4 at all
        Assert.Equal(off.Whole, off.Hyphen, 6);
    }

    /// <summary>
    ///     Proves that the natural points of a short token and of a long token in one text follow their own rung: the short
    ///     token keeps its whole width at rung 3 and its pieces at rung 4, the long token is counted by its pieces from rung 3.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_ShortAndLongTokenInOneCell_FollowTheirOwnRung()
    {
        // Act
        var ladder = LineBreaker.NaturalWidthsLadder([Run("SYS_REQ-001 Configuration_Manager_LoadSettings", Breaking)]);

        // Assert
        var longPieces = new[] { "Configuration_", "Manager_", "Load", "Settings" }.Max(piece => Width(piece));
        Assert.Equal(Math.Max(Width("SYS_REQ-001"), longPieces), ladder.Natural, 6);
        Assert.Equal(Math.Max(new[] { "SYS_", "REQ-", "001" }.Max(piece => Width(piece)), longPieces), ladder.Hyphen, 6);
    }

    /// <summary>
    ///     Proves that a hyphen before a digit stays the last place for a short token too, and that it is never the place of
    ///     rung 3: the short token <c>SYS_REQ-001</c> breaks at the underscore and at the hyphen only together at rung 4.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_ShortTokenHyphenBeforeDigit_IsOnlyARungFourPoint()
    {
        // Arrange: a line that holds "SYS_REQ-" but not the token
        var width = Width("SYS_REQ-") + 1;

        // Act
        var lines = LineBreaker.Break([Run("SYS_REQ-001", Breaking)], width, false);

        // Assert: at most the hyphen before the digit, never before the digit alone and never at a character
        Assert.Equal(["SYS_REQ-", "001"], lines.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that the hyphen before a digit in a long token is not a point of rung 3: a natural point further on is used
    ///     first and a stretch that fits keeps its hyphen-and-digit whole.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LongTokenHyphenBeforeDigit_NotARungThreePoint()
    {
        // Arrange: a line that holds "Manager-001_" but not the token; the hyphen before 001 must not be used
        const string Token = "ConfigurationManagerOne_Manager-001_Settings";
        var width = Width("Manager-001_") + 1;

        // Act
        var lines = LineBreaker.Break([Run(Token, Breaking)], width, false);

        // Assert
        Assert.Equal(Token, string.Concat(lines.Select(line => line.Text)));
        Assert.DoesNotContain(lines, line => line.Text.EndsWith("Manager-", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Text.StartsWith("Manager-001_", StringComparison.Ordinal));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves decision D2: the hyphen before a digit in a long token is a point of rung 4, so a stretch that is still
    ///     wider than a line breaks there before any character break.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_LongTokenHyphenBeforeDigit_BreaksAtRungFourBeforeCharacters()
    {
        // Arrange: holds the capitals and their hyphen but not the whole token
        var width = Width("ABCDEFGHIJKLMNOPQRSTUVWXYZ-") + 1;

        // Act
        var lines = LineBreaker.Break([Run(LongCode, Breaking)], width, false);

        // Assert
        Assert.Equal(["ABCDEFGHIJKLMNOPQRSTUVWXYZ-", "001"], lines.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that a word descends the ladder alone: a short ID that fits stays whole, without fragments, in the same cell
    ///     as a long name that breaks at its natural points and as a hash that breaks between characters.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_WordDescendsAlone_NeighborsStayWhole()
    {
        // Arrange
        const string Name = "Configuration_Manager_LoadSettings_FromFile";
        var hash = new string('W', 30);
        var width = Width("Configuration_Manager_") + 1;

        // Act
        var lines = LineBreaker.Break([Run("REQ-001 " + Name + " REQ-002 " + hash, Breaking)], width, false);

        // Assert: the IDs are whole lines without fragments; the name and the hash carry fragments
        Assert.Contains(lines, line => line.Text == "REQ-001" && line.Segments.All(segment => segment.Fragment is null));
        Assert.Contains(lines, line => line.Text == "REQ-002" && line.Segments.All(segment => segment.Fragment is null));
        Assert.Contains("Configuration_Manager_", lines.Select(line => line.Text));
        Assert.True(lines.Where(line => line.Text.Contains('W', StringComparison.Ordinal)).All(line => line.Segments.All(segment => segment.Fragment is not null)));
        Assert.Equal(hash, string.Concat(lines.Where(line => line.Text.Contains('W', StringComparison.Ordinal)).Select(line => line.Text)));
        Assert.All(lines, line => Assert.True(line.Width <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves decision D3: without the flag the old break after a hyphen of a token longer than 20 characters stays (not
    ///     before a digit), a short hyphenated word stays whole, and a word that is still too wide breaks between characters.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_BreakTokensFalse_LegacyLongHyphenWrapKept()
    {
        // Arrange
        const string Long = "alpha-bravo-charlie-delta-echo";
        const string BeforeDigit = "alpha-bravo-charlie-delta-2024";
        var width = Width("alpha-bravo-") + 1;

        // Act
        var wrapped = LineBreaker.Break([Run(Long)], width, false);
        var digit = LineBreaker.Break([Run(BeforeDigit)], width, false);
        var shortWhole = LineBreaker.Break([Run("well-known")], Width("well-known") + 1, false);
        var shortNarrow = LineBreaker.Break([Run("REQ-001")], Width("REQ-0"), false);

        // Assert
        Assert.Equal("alpha-bravo-", wrapped[0].Text);
        Assert.Equal(Long, string.Concat(wrapped.Select(line => line.Text)));
        Assert.DoesNotContain(digit, line => line.Text.EndsWith("delta-", StringComparison.Ordinal));
        Assert.Equal(BeforeDigit, string.Concat(digit.Select(line => line.Text)));
        Assert.Equal(["well-known"], shortWhole.Select(line => line.Text));
        Assert.Equal("REQ-001", string.Concat(shortNarrow.Select(line => line.Text)));
        Assert.All(shortNarrow, line => Assert.True(line.Width <= Width("REQ-0") + 0.001, line.Text));
        // The standard wrap keeps the token for extraction: a token that the line holds a part of carries the whole text
        // (so that no space is added at the break); a short token that breaks only between characters has none
        Assert.All(wrapped.SelectMany(line => line.Segments), segment => Assert.Equal(Long, segment.Fragment!.Whole));
        Assert.All(digit.SelectMany(line => line.Segments), segment => Assert.Equal(BeforeDigit, segment.Fragment!.Whole));
        Assert.Contains(wrapped.SelectMany(line => line.Segments), segment => segment.WordContinues);
        Assert.All(shortNarrow.SelectMany(line => line.Segments), segment => Assert.Null(segment.Fragment));
    }

    /// <summary>
    ///     Proves that a hyphen right before a line feed inside a text does not mark the word as going on: the forced break
    ///     ends the word, so the line adds its separating space to the extracted text, in both kinds of style.
    /// </summary>
    /// <param name="breakTokens">Whether the style breaks tokens.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LineBreaker_Break_HyphenBeforeALineFeed_EndsTheWord(bool breakTokens)
    {
        // Act
        var lines = LineBreaker.Break([Run("alpha-bravo-charlie-delta-\nnext", Style() with { BreakTokens = breakTokens })], Width("alpha-bravo-charlie-delta-next") + 50, false);

        // Assert
        Assert.Equal(["alpha-bravo-charlie-delta-", "next"], lines.Select(line => line.Text));
        Assert.All(lines.SelectMany(line => line.Segments), segment => Assert.False(segment.WordContinues));
    }

    /// <summary>
    ///     Proves the five widths of a column of IDs, of long names, and of a mix: the minimums follow the lowest rung that the
    ///     words need, and each minimum is never above the one before it.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_IdColumnAndLongNameColumn_FollowTheirOwnRung()
    {
        // Act
        var ids = LineBreaker.NaturalWidthsLadder([Run("REQ-001 SYS-1042", Breaking)]);
        var names = LineBreaker.NaturalWidthsLadder([Run("PrintMarkLibrary_UnsupportedConstructs_StaysVisible", Breaking)]);
        var code = LineBreaker.NaturalWidthsLadder([Run(LongCode, Breaking)]);

        // Assert: IDs have no natural point, their hyphen rung is lower
        Assert.Equal(ids.Whole, ids.Natural, 6);
        Assert.True(ids.Hyphen < ids.Natural);
        Assert.True(ids.Glyph < ids.Hyphen);

        // Assert: names have natural points and no hyphen rung of their own
        Assert.True(names.Natural < names.Whole);
        Assert.Equal(names.Natural, names.Hyphen, 6);

        // Assert: a hyphen before a digit is rung 4 even in a long token
        Assert.Equal(code.Whole, code.Natural, 6);
        Assert.Equal(Math.Max(Width("ABCDEFGHIJKLMNOPQRSTUVWXYZ-"), Width("001")), code.Hyphen, 6);
    }

    /// <summary>
    ///     Proves that every width of the ladder is never above the one before it, for many kinds of text and for styles with
    ///     letter spacing and small capitals, and that the floor is the widest single element.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("REQ-001")]
    [InlineData("alpha beta gamma")]
    [InlineData("PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag")]
    [InlineData("https://example.com/a/b/c/d-e-f/g_h_i")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ-001-ABC")]
    [InlineData("x")]
    [InlineData("")]
    public void LineBreaker_NaturalWidthsLadder_AnyText_IsMonotoneAndTheFloorIsTheWidestElement(string text)
    {
        // Arrange
        var spaced = Breaking with { LetterSpacing = 0.5 };
        var caps = Breaking with { SmallCaps = true };

        foreach (var style in new[] { Breaking, spaced, caps, Style() })
        {
            // Act
            var ladder = LineBreaker.NaturalWidthsLadder([Run(text, style)]);

            // Assert
            Assert.True(ladder.Glyph <= ladder.Hyphen + 1e-9 && ladder.Hyphen <= ladder.Natural + 1e-9 && ladder.Natural <= ladder.Hint + 1e-9);
            Assert.True(ladder.Hint <= ladder.Whole + 1e-9 && ladder.Whole <= ladder.Max + 1e-9);
            Assert.True(text.Length == 0 ? ladder.Glyph == 0 : ladder.Glyph > 0);
        }

        // Assert: the floor is the widest single element (here of the plain style)
        var plain = LineBreaker.NaturalWidthsLadder([Run(text, Breaking)]);
        var widest = text.Where(c => c != ' ').Select(c => Breaking.Measure(c.ToString())).DefaultIfEmpty(0).Max();
        Assert.Equal(widest, plain.Glyph, 6);

        // Assert: letter spacing counts in the floor
        var spacedLadder = LineBreaker.NaturalWidthsLadder([Run(text, spaced)]);
        Assert.Equal(text.Where(c => c != ' ').Select(c => spaced.Measure(c.ToString())).DefaultIfEmpty(0).Max(), spacedLadder.Glyph, 6);
    }

    /// <summary>
    ///     Proves that the glyph floor is exactly what the breaker needs: a line of that width holds one character per line,
    ///     nothing is dropped, and no line is wider than the floor.
    /// </summary>
    [Theory]
    [InlineData("REQ-001")]
    [InlineData("PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public void LineBreaker_Break_AtTheGlyphFloor_OneCharacterPerLineAndNothingDropped(string token)
    {
        // Arrange
        var floor = LineBreaker.NaturalWidthsLadder([Run(token, Breaking)]).Glyph;

        // Act
        var lines = LineBreaker.Break([Run(token, Breaking)], floor, false);

        // Assert
        Assert.Equal(token, string.Concat(lines.Select(line => line.Text)));
        Assert.All(lines, line => Assert.True(line.Width <= floor + 0.001, line.Text));
        Assert.All(lines, line => Assert.True(line.Text.Length >= 1));
    }

    /// <summary>
    ///     Proves for every rung boundary that nothing is clipped or dropped and nothing is too wide: tokens of every kind at
    ///     many widths join back to the token, and a line is never wider than the width unless a single glyph is.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_EveryWidth_KeepsEveryCharacterInsideTheWidth()
    {
        // Arrange
        string[] tokens = ["REQ-001", LongCode, "PrintMarkLibrary_Unsupported-Constructs_StaysVisible-001", new string('a', 90) + "-" + new string('b', 40)];
        var widestGlyph = Width("W");

        foreach (var token in tokens)
        {
            for (var width = 6.0; width <= 480; width += 7.3)
            {
                // Act
                var on = LineBreaker.Break([Run(token, Breaking)], width, false);
                var off = LineBreaker.Break([Run(token)], width, false);

                // Assert
                Assert.Equal(token, string.Concat(on.Select(line => line.Text)));
                Assert.Equal(token, string.Concat(off.Select(line => line.Text)));
                Assert.All(on.Concat(off), line => Assert.True(line.Width <= Math.Max(width, widestGlyph) + 0.001, $"{token} at {width}: {line.Text}"));
            }
        }
    }

    /// <summary>
    ///     Proves that the break hints of the author (the zero-width space) are honored without the flag, that the ladder's
    ///     rung 5 still applies so text never overflows, and that a word that is wider than a line breaks between characters.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_BreakTokensFalse_HonorsHintsAndStillBreaksBetweenCharacters()
    {
        // Arrange
        var width = Width("alpha") + 0.5;
        var wideWord = new string('W', 14);

        // Act
        var hinted = LineBreaker.Break([Run("alpha" + "\u200B" + "beta")], width, false);
        var wide = LineBreaker.Break([Run(wideWord)], width, false);

        // Assert
        Assert.Equal(["alpha", "beta"], hinted.Select(line => line.Text));
        Assert.Equal(wideWord, string.Concat(wide.Select(line => line.Text)));
        Assert.All(wide, line => Assert.True(line.Width <= width + 0.001, line.Text));
    }

    /// <summary>
    ///     Proves the whole-token limit of table layout: a token of at most 70 characters counts at its whole width at rung 1,
    ///     a longer token with natural points counts at its widest stretch between them, a token without natural points (a
    ///     hash) is unchanged, and the measure that the signatory block reads never caps.
    /// </summary>
    [Fact]
    public void LineBreaker_NaturalWidthsLadder_TokenOverTheLimit_CountsItsWidestStretchAtRungOne()
    {
        // Arrange: tokens of 70 and 71 characters with an underscore after every 8 letters, and a 200-character hash
        var atLimit = string.Concat(Enumerable.Repeat("abcdefgh_", 8))[..LineBreaker.WholeTokenLimit];
        var overLimit = string.Concat(Enumerable.Repeat("abcdefgh_", 8))[..(LineBreaker.WholeTokenLimit + 1)];
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdef", 13))[..200];

        // Act
        var at = LineBreaker.NaturalWidthsLadder([Run(atLimit, Breaking)]);
        var over = LineBreaker.NaturalWidthsLadder([Run(overLimit, Breaking)]);
        var overUncapped = LineBreaker.NaturalWidthsLadder([Run(overLimit, Breaking)], capWholeTokens: false);
        var hashed = LineBreaker.NaturalWidthsLadder([Run(hash, Breaking)]);
        var (signatoryMin, signatoryMax) = LineBreaker.NaturalWidths([Run(overLimit, Breaking)]);

        // Assert: 70 characters stay whole, 71 need only the widest stretch, which is the rung 3 width
        Assert.Equal(Width(atLimit), at.Whole, 6);
        Assert.Equal(Width(overLimit), over.Max, 6);
        Assert.True(over.Whole < Width(overLimit));
        Assert.Equal(over.Natural, over.Whole, 6);
        Assert.Equal(Width(overLimit), overUncapped.Whole, 6);

        // Assert: nothing to break at, nothing changes; the signatory measure is the uncapped one
        Assert.Equal(Width(hash), hashed.Whole, 6);
        Assert.Equal(Width(hash), LineBreaker.NaturalWidthsLadder([Run(hash, Breaking)], capWholeTokens: false).Whole, 6);
        Assert.Equal(overUncapped.Hint, signatoryMin, 6);
        Assert.Equal(overUncapped.Max, signatoryMax, 6);
        Assert.True(signatoryMin > over.Whole);
    }

    /// <summary>
    ///     Proves that the breaker is deterministic: the same input at the same width gives the same lines and fragments.
    /// </summary>
    [Fact]
    public void LineBreaker_Break_SameInput_GivesTheSameLines()
    {
        // Arrange
        IInlineItem[] items = [Run("REQ-001 " + LongCode + " PrintMark_Lib-Tagged_Pdf " + new string('Q', 50), Breaking)];

        // Act
        var first = LineBreaker.Break(items, 60, false);
        var second = LineBreaker.Break(items, 60, false);

        // Assert
        Assert.Equal(first.Select(line => line.Text), second.Select(line => line.Text));
        Assert.Equal(first.Select(line => line.Width), second.Select(line => line.Width));
        Assert.Equal(
            first.SelectMany(line => line.Segments).Select(segment => segment.Fragment),
            second.SelectMany(line => line.Segments).Select(segment => segment.Fragment));
    }
}
