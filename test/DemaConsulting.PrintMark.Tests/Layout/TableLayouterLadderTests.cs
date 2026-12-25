using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the break ladder in table layout: how <see cref="TableLayouter"/> shrinks the columns rung by rung (the
///     widest column first at the character rung) and how <see cref="BlockLayouter"/> lays out and reports tables at each rung,
///     including the glyph floor and the scale of the text when even one character per line does not fit.
/// </summary>
public class TableLayouterLadderTests
{
    /// <summary>
    ///     Lays out Markdown text with the built-in theme or one given as YAML.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="themeYaml">The theme YAML, or <see langword="null"/>.</param>
    /// <param name="layouter">Receives the layouter, for its diagnostics.</param>
    /// <returns>The rows.</returns>
    private static List<FlowRow> LayOut(string markdown, string? themeYaml, out BlockLayouter layouter)
    {
        var theme = themeYaml is null ? LayoutTestSupport.DefaultTheme() : TableTestSupport.BindTheme(themeYaml, out _);
        layouter = new BlockLayouter(theme, FontLibrary.Default);
        return [.. layouter.Layout(TableTestSupport.Parse(markdown).Document)];
    }

    /// <summary>
    ///     Gets the text items of rows.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The text items in order.</returns>
    private static List<RowText> Texts(IEnumerable<FlowRow> rows) => [.. rows.SelectMany(row => row.Items.OfType<RowText>())];

    /// <summary>
    ///     Gets the text segments of rows.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The segments in order.</returns>
    private static List<LineSegment> Segments(IEnumerable<FlowRow> rows) => [.. Texts(rows).SelectMany(text => text.Line.Segments)];

    /// <summary>
    ///     Builds a table of identical rows.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="cell">The text of every body cell.</param>
    /// <param name="headerPrefix">The prefix of the header texts.</param>
    /// <returns>The Markdown table.</returns>
    private static string Table(int columns, string cell, string headerPrefix = "C") =>
        "| " + string.Join(" | ", Enumerable.Range(1, columns).Select(i => headerPrefix + i)) + " |\n"
        + "|" + string.Concat(Enumerable.Repeat("---|", columns)) + "\n"
        + "| " + string.Join(" | ", Enumerable.Repeat(cell, columns)) + " |\n";

    /// <summary>
    ///     Proves that a fenced code block does not interpret the hints (decision D4): its text is made showable as before,
    ///     is not broken at a hint (it fits one line), and nothing is reported.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CodeBlock_DoesNotInterpretHints()
    {
        // Arrange
        var markdown = "```\nab" + "\u200B" + "cd" + "\u00AD" + "ef\n```\n";

        // Act
        var rows = LayOut(markdown, null, out var layouter);
        var lines = Texts(rows).Select(text => text.Line).ToList();

        // Assert: one line, whole (no fragment, no hyphen added), and the hint is no break opportunity
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var line = Assert.Single(lines);
        Assert.All(line.Segments, segment => Assert.Null(segment.Fragment));
        Assert.DoesNotContain("-", line.Text, StringComparison.Ordinal);
        Assert.StartsWith("ab", line.Text, StringComparison.Ordinal);
        Assert.EndsWith("ef", line.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the author's hints set the minimum of a column: a table whose cells hold camelCase tokens with a
    ///     hint between the pieces breaks every token at its hints before any natural point (the camelCase points come at a
    ///     lower rung), and with a soft hyphen the column also holds the width of the hyphen, so no report is made and no line is
    ///     wider than its cell.
    /// </summary>
    /// <param name="hint">The hint between the pieces.</param>
    [Theory]
    [InlineData("<wbr>")]
    [InlineData("\u200B")]
    [InlineData("&shy;")]
    public void BlockLayouter_Layout_HintPieces_SetTheColumnMinimumBeforeNaturalPoints(string hint)
    {
        // Arrange: four columns; the whole token does not fit a column, a piece does
        string[] pieces = ["AlphaServiceXray", "BravoServiceYankee", "CharlieServiceZulu"];
        var token = string.Join(hint, pieces);

        // Act
        var rows = LayOut(Table(4, token), null, out var layouter);

        // Assert: no report; every piece of a broken token is a whole piece (with the hyphen of a soft hyphen at its end)
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var segments = Segments(rows).Where(segment => segment.Fragment is not null).ToList();
        Assert.NotEmpty(segments);
        Assert.All(segments, segment => Assert.Equal(string.Concat(pieces), segment.Fragment!.Whole));
        Assert.All(segments, segment => Assert.Contains(segment.Text.TrimEnd('-'), pieces));
        Assert.Equal(hint == "&shy;", segments.Any(segment => segment.Text.EndsWith('-')));
        Assert.DoesNotContain(Segments(rows), segment => segment.Text.Contains('\u200B', StringComparison.Ordinal) || segment.Text.Contains('\u00AD', StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the step to the floors shrinks the widest column first from the whole words: a column whose words fit
    ///     keeps its whole width (even above its hyphen rung) while a column that holds a word far wider than the table takes
    ///     the loss, so a word descends only as far as it needs.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_CharacterRung_ShrinksTheWidestColumnFirst()
    {
        // Arrange: an ID column (whole 100, hyphen rung 54) and a hash column (nothing to give above one glyph per line)
        var tiers = new TableLayouter.ColumnTiers([100, 1100], [100, 1100], [100, 1100], [100, 1100], [54, 1100], [15, 10]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 468, false);
        var tight = TableLayouter.Fit(tiers, null, 100, false);

        // Assert
        Assert.Equal(5, fit.Rung);
        Assert.True(fit.BreaksCharacters);
        Assert.Equal([100.0, 368.0], fit.Widths);

        // Assert: when the table is narrower, the common level goes below the ID column's width, never below a floor
        Assert.Equal(100, tight.Widths.Sum(), 6);
        Assert.Equal(5, tight.Rung);
        Assert.True(tight.Widths[0] >= 15 && tight.Widths[1] >= 10);
        Assert.Equal(tight.Widths[0], tight.Widths[1], 6);
    }

    /// <summary>
    ///     Proves that a table of short IDs that does not fit whole, and has no natural points, breaks the IDs at their hyphens
    ///     (rung 4) before any character break, that it is not reported, and that the same IDs stay whole in a table that
    ///     fits.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CrowdedTable_ShortIdsBreakAtTheirHyphenBeforeAnyCharacterBreak()
    {
        // Arrange: six columns of 15-character IDs do not fit whole in the text area but fit at their hyphens
        const string Id = "SYS-REQ-0001234";
        Assert.Equal(15, Id.Length);

        // Act
        var crowded = LayOut(Table(6, Id), null, out var crowdedLayouter);
        var roomy = LayOut(Table(3, Id), null, out var roomyLayouter);

        // Assert: no report; the IDs are cut only after a hyphen, so every piece is one of the three parts
        Assert.DoesNotContain(crowdedLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var pieces = Segments(crowded).Where(segment => segment.Fragment is not null).ToList();
        Assert.NotEmpty(pieces);
        Assert.All(pieces, segment => Assert.Contains(segment.Text, new[] { "SYS-", "REQ-", "0001234", "SYS-REQ-" }));
        Assert.All(pieces, segment => Assert.Equal(Id, segment.Fragment!.Whole));

        // Assert: with room the IDs are whole
        Assert.DoesNotContain(roomyLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(3, Segments(roomy).Count(segment => segment.Text == Id));
        Assert.DoesNotContain(Segments(roomy), segment => segment.Fragment is not null);
    }

    /// <summary>
    ///     Proves that a crowded table of long test names breaks them at their natural points and never between a hyphen and a
    ///     digit, and does not report.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LongTestNames_BreakAtNaturalPointsNeverBeforeADigit()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_TableLayout_LongTestNameLadder-001_StaysReadable";

        // Act
        var rows = LayOut(Table(4, Name), null, out var layouter);

        // Assert
        Assert.DoesNotContain(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var pieces = Segments(rows).Where(segment => segment.Fragment is not null).ToList();
        Assert.NotEmpty(pieces);
        Assert.All(pieces, segment => Assert.False(segment.Text.EndsWith('-'), segment.Text));
        var joined = string.Join("|", pieces.Select(segment => segment.Text));
        Assert.Contains("Ladder-001", joined, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a 200-character hash that cannot fit any column breaks between characters, with exactly one report of
    ///     the warning, while the short ID and the prose of the same table descend no further than they need: the ID is whole
    ///     and no prose word is broken (the explicit ratio of the separator row keeps room for the ID).
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TwoHundredCharacterHash_CharacterBreaksWithPm0027AndOthersStayWhole()
    {
        // Arrange
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdef", 12)) + "01234567";
        Assert.Equal(200, hash.Length);
        var markdown = $"| ID | Hash | Remarks |\n|--|-----|---|\n| REQ-001 | {hash} | The pump shall stop quickly. |\n";

        // Act
        var rows = LayOut(markdown, null, out var layouter);

        // Assert: one warning that names the character breaks
        var report = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.DoesNotContain("one character per line", report.Message, StringComparison.Ordinal);
        Assert.Contains("between characters", report.Message, StringComparison.Ordinal);

        // Assert: the hash is broken into pieces that join back, the others are whole
        var segments = Segments(rows);
        var hashPieces = segments.Where(segment => segment.Fragment?.Whole == hash).ToList();
        Assert.True(hashPieces.Count > 3);
        Assert.Equal(hash, string.Concat(hashPieces.Select(segment => segment.Text)));
        Assert.Contains(segments, segment => segment.Text == "REQ-001" && segment.Fragment is null);
        Assert.Contains(segments, segment => segment.Text.Contains("pump", StringComparison.Ordinal) && segment.Fragment is null);
        Assert.Equal(1, segments.Count(segment => segment.Fragment is { IsFirst: true } && segment.Fragment.Whole == hash));
    }

    /// <summary>
    ///     Proves that the same table with a separator row without a ratio (equal dashes) is laid out by its content: the hash
    ///     breaks between characters in the room that the short columns leave (one report, pieces that join back, fewer and
    ///     longer pieces than with a ratio), no prose word is broken, and the short ID stays whole (it is never cut at its
    ///     hyphen before a digit while any room is left).
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TwoHundredCharacterHashWithoutRatio_ContentGivesTheHashTheRoom()
    {
        // Arrange
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdef", 12)) + "01234567";
        var markdown = $"| ID | Hash | Remarks |\n|---|---|---|\n| REQ-001 | {hash} | The pump shall stop quickly. |\n";

        // Act
        var rows = LayOut(markdown, null, out var layouter);

        // Assert
        Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        var segments = Segments(rows);
        var hashPieces = segments.Where(segment => segment.Fragment?.Whole == hash).ToList();
        Assert.InRange(hashPieces.Count, 2, 3);
        Assert.Equal(hash, string.Concat(hashPieces.Select(segment => segment.Text)));
        Assert.Contains(segments, segment => segment.Text.Contains("pump", StringComparison.Ordinal) && segment.Fragment is null);
        Assert.DoesNotContain(segments, segment => segment.Fragment?.Whole == "REQ-001");
        Assert.Contains(segments, segment => segment.Text == "REQ-001");
    }

    /// <summary>
    ///     Proves that whole words are kept when breaking saves no line: the table wraps, but a lower rung would not make the
    ///     tallest cell a line shorter, so the identifier column keeps its whole width.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_BreakingSavesNoLine_KeepsWholeWords()
    {
        // Arrange: an ID column (whole 200, 80 at its hyphens) and a text column that wraps once either way
        var tiers = new TableLayouter.ColumnTiers([200, 300], [200, 40], [200, 40], [80, 40], [80, 40], [10, 10]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 468, false);

        // Assert
        Assert.Equal(1, fit.Rung);
        Assert.Equal(200, fit.Widths[0], 6);
        Assert.Equal(468, fit.Widths.Sum(), 6);
    }

    /// <summary>
    ///     Proves that an estimated saving of less than a line is a tie, because real lines are whole numbers, and that a tie
    ///     keeps the whole words: whole words leave the text column 2.63 lines and the natural rung 1.93.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_BreakingSavesLessThanALine_IsATieAndKeepsWholeWords()
    {
        // Arrange: an ID column (whole 240, 80 at its hyphens) and a text column of 600 points widest
        var tiers = new TableLayouter.ColumnTiers([240, 600], [240, 40], [240, 40], [80, 40], [80, 40], [10, 10]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 468, false);

        // Assert: rung 1, the ID column whole, the rest to the text column
        Assert.Equal(1, fit.Rung);
        Assert.Equal(240, fit.Widths[0], 6);
        Assert.Equal(228, fit.Widths[1], 6);
    }

    /// <summary>
    ///     Proves that a lower rung is taken when it saves lines: whole identifiers would leave the text column about four
    ///     lines, breaking them at their hyphens leaves it about three, and the identifiers are never cut between characters.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_BreakingSavesLines_TakesTheLowerRung()
    {
        // Arrange: an ID column (whole 240, 80 at its hyphens) and a long text column
        var tiers = new TableLayouter.ColumnTiers([240, 1000], [240, 40], [240, 40], [80, 40], [80, 40], [10, 10]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 468, false);

        // Assert: the natural rung, not the character rung, and the text column gets the room that the IDs gave up
        Assert.Equal(3, fit.Rung);
        Assert.False(fit.BreaksCharacters);
        Assert.InRange(fit.Widths[0], 80, 239);
        Assert.True(fit.Widths[1] > 468 - 240);
        Assert.Equal(468, fit.Widths.Sum(), 6);
    }

    /// <summary>
    ///     Proves the issue of a generated trace matrix (an identifier of more than 70 characters, whose whole width counts
    ///     only as its widest piece, next to numeric columns, with the separator ratio 2:12:3:3:3): the ratio would leave the
    ///     identifier column at its piece and the identifiers on about eight lines, so the content layout, which saves lines,
    ///     is taken and the identifiers need about three lines.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_RatioThatForcesBreaksBelowTheWholeWords_YieldsToTheContentWhenItSavesLines()
    {
        // Arrange: the measured columns of the generic repro (an 83-character identifier, three narrow numeric columns)
        var tiers = new TableLayouter.ColumnTiers(
            [460.8, 67.4, 43.3, 37.5, 70.7], [59.1, 40.6, 43.3, 37.5, 52.2], [59.1, 40.6, 43.3, 37.5, 52.2], [59.1, 40.6, 43.3, 37.5, 52.2], [59.1, 40.6, 43.3, 37.5, 52.2], [19, 15.8, 16.3, 15.8, 16.9]);
        double?[] ratio = [2.0 / 23, 12.0 / 23, 3.0 / 23, 3.0 / 23, 3.0 / 23];

        // Act
        var fit = TableLayouter.Fit(tiers, ratio, 468, false);

        // Assert: the identifier column gets the room (about 3 lines for the identifier, not 8), nothing breaks between characters
        Assert.False(fit.BreaksCharacters);
        Assert.True(460.8 / fit.Widths[0] <= 3, $"ID column {fit.Widths[0]}");
        Assert.True(fit.Widths[0] >= tiers.Whole[0]);
        Assert.Equal(468, fit.Widths.Sum(), 6);
    }

    /// <summary>
    ///     Proves that a ratio that costs no line is kept: the first column is lifted to its whole words, but the content
    ///     layout would not make the tallest cell a line shorter, so the author's shares stay.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_RatioLiftedToTheWholeWordsThatCostsNoLine_IsKept()
    {
        // Arrange: an ID column (100 whole and widest) and a text column that fits one line in the rest
        var tiers = new TableLayouter.ColumnTiers([100, 300], [100, 40], [100, 40], [60, 40], [60, 40], [10, 10]);
        double?[] ratio = [0.1, 0.9];

        // Act
        var fit = TableLayouter.Fit(tiers, ratio, 380, false);

        // Assert: the ID column is lifted from its 38 points to its 100, the text column gets the rest (280 of its 300
        // is about one line, as the content layout gives), and the ratio path is kept (rung 1)
        Assert.Equal(1, fit.Rung);
        Assert.Equal(100, fit.Widths[0], 6);
        Assert.Equal(280, fit.Widths[1], 6);
    }

    /// <summary>
    ///     Proves that a table that needs the natural rung is balanced by the fewest lines too, not only a table that fits at
    ///     the whole words: the interpolation between whole words and natural points (an ID column of 394 points widest and a
    ///     title column of 1236) would leave the title eight lines, the natural rung with the shared rest about five.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_NaturalRungSavesLines_IsBalancedByTheFewestLines()
    {
        // Arrange: an ID column and a long title column of a generated review plan, and two narrow columns
        var tiers = new TableLayouter.ColumnTiers(
            [394.3, 1236.4, 31.7, 60.1], [341.5, 184.8, 31.7, 60.1], [341.5, 184.8, 31.7, 60.1], [101.9, 114.0, 31.7, 60.1], [72.8, 79.1, 31.7, 60.1], [19, 19, 15.8, 15.8]);

        // Act
        var fit = TableLayouter.Fit(tiers, null, 468, false);

        // Assert: the natural rung, with the title column wider than the interpolation gave it (150.6), no character break
        Assert.Equal(3, fit.Rung);
        Assert.False(fit.BreaksCharacters);
        Assert.True(fit.Widths[1] > 200, $"Title column {fit.Widths[1]}");
        Assert.True(1236.4 / fit.Widths[1] < 6, $"Title lines {1236.4 / fit.Widths[1]}");
        Assert.Equal(468, fit.Widths.Sum(), 6);
    }

    /// <summary>
    ///     Proves that with <c>break-tokens: false</c> the natural and hyphen rungs are skipped (a crowded table of short IDs
    ///     goes straight to character breaks and is reported), a hyphenated word that is short stays whole where it fits, and
    ///     no text runs past its cell.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_BreakTokensFalse_SkipsNaturalAndHyphenRungsButNeverOverflows()
    {
        // Arrange: the same crowded table that breaks at the hyphens when tokens break
        const string Id = "SYS-REQ-0001234";
        const string Theme = "styles:\n  table: {break-tokens: false}\n";

        // Act
        var on = LayOut(Table(6, Id), null, out var onLayouter);
        var off = LayOut(Table(6, Id), Theme, out var offLayouter);

        // Assert: on breaks at the hyphens without a report; off has no fragments (a plain character break) and is reported
        Assert.DoesNotContain(onLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Single(offLayouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.DoesNotContain(Segments(off), segment => segment.Fragment is not null);
        Assert.Contains(Segments(on), segment => segment.Fragment is not null);

        // Assert: every cell of the off table still holds the whole ID in pieces, none clipped
        var chars = Segments(off).Where(segment => segment.Text.All(c => c is not ' ')).Sum(segment => segment.Text.Length);
        Assert.Equal((6 * Id.Length) + Enumerable.Range(1, 6).Sum(i => ("C" + i).Length), chars);
    }

    /// <summary>
    ///     Proves the glyph floor: forty columns that cannot hold even one character per line in the text area scale the text
    ///     of the table down until they can, report the distinct warning, keep every character, and never let a glyph overflow
    ///     into the cell next to it.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FortyColumns_ScalesTheTextAndReportsTheFloorMessage()
    {
        // Arrange
        const string Word = "WWWWWWWWWW";
        var theme = LayoutTestSupport.DefaultTheme();
        var sizeBefore = theme.EffectiveTable.Text.Size;
        var markdown = Table(40, Word);

        // Act
        var rows = LayOut(markdown, null, out var layouter);

        // Assert: one warning with the floor message and the advice
        var report = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Equal(DiagnosticSeverity.Warning, report.Severity);
        Assert.Contains("the table cannot fit one character per line in every column; text is scaled", report.Message, StringComparison.Ordinal);
        Assert.Contains("landscape", report.Message, StringComparison.Ordinal);
        Assert.Contains("fewer columns", report.Message, StringComparison.Ordinal);

        // Assert: the text is smaller than the theme's table text, and every character is still there
        var texts = Texts(rows);
        Assert.All(texts.SelectMany(text => text.Line.Segments), segment => Assert.True(segment.Style.Size < sizeBefore, $"{segment.Style.Size} >= {sizeBefore}"));
        var total = texts.SelectMany(text => text.Line.Segments).Sum(segment => segment.Text.Length);
        Assert.Equal(40 * Word.Length + Enumerable.Range(1, 40).Sum(i => ("C" + i).Length), total);

        // Assert: in every line of cells, a glyph run ends before the run of the next cell starts, and the last one inside the frame
        var frameRight = theme.Page.Width - theme.Page.Margins.Right;
        foreach (var slice in rows.Select(row => Texts([row]).OrderBy(text => text.X).ToList()).Where(list => list.Count > 1))
        {
            for (var i = 0; i + 1 < slice.Count; i++)
            {
                Assert.True(slice[i].X + slice[i].Line.Width <= slice[i + 1].X + 0.001, $"{slice[i].X} + {slice[i].Line.Width} > {slice[i + 1].X}");
            }

            Assert.True(slice[^1].X + slice[^1].Line.Width <= frameRight + 0.001);
        }
    }

    /// <summary>
    ///     Proves that a table whose floors fit is not scaled: its text keeps the size of the theme, with or without character
    ///     breaks.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_TableWhoseFloorsFit_KeepsTheThemeTextSize()
    {
        // Arrange
        var size = LayoutTestSupport.DefaultTheme().EffectiveTable.Text.Size;
        var hash = new string('a', 200);

        // Act
        var rows = LayOut($"| ID | Hash |\n|---|---|\n| REQ-001 | {hash} |\n", null, out var layouter);

        // Assert
        Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.All(Segments(rows), segment => Assert.Equal(size, segment.Style.Size, 6));
    }

    /// <summary>
    ///     Proves the table width and the text scale are deterministic: the same table gives the same rows twice.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FortyColumns_IsDeterministic()
    {
        // Act
        var first = Texts(LayOut(Table(40, "WWWWWWWWWW"), null, out _));
        var second = Texts(LayOut(Table(40, "WWWWWWWWWW"), null, out _));

        // Assert
        Assert.Equal(first.Select(text => (text.X, text.Line.Text, text.Line.Width)), second.Select(text => (text.X, text.Line.Text, text.Line.Width)));
    }
}
