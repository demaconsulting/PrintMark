using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for the breaking of long unbroken tokens, laid out through
///     <see cref="Paginator"/> with the block layouter, table layouter, and line breaker below it.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Proves that a trace matrix whose long test names cannot fit with whole words is laid out inside the margins with
    ///     the names broken at their natural points and no report of narrow columns, that the pieces of every name are
    ///     fragments of that name, that a table with room is laid out as before (no fragment), and that the layout is the
    ///     same for the same input.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_LongTokens_TraceMatrixFitsWithBrokenNamesAndRoomyTablesAreUnchanged()
    {
        // Arrange
        const string Name = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";
        var matrix = $"| Requirement | Test | Other |\n|---|---|---|\n| PrintMark-Lib-TaggedPdf | {Name} | {Name} |\n";
        const string Roomy = "| Requirement | Test |\n|---|---|\n| PrintMark-Lib-TaggedPdf | PrintMarkLibrary_Tagged |\n";

        // Act
        var layout = PaginateMarkdown(matrix);
        var again = PaginateMarkdown(matrix);
        var roomy = PaginateMarkdown(Roomy);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        Assert.Equal(2, runs.Count(run => run.Fragment is { IsFirst: true } && run.Fragment.Whole == Name));
        Assert.All(runs.Where(run => run.Fragment is not null), run => Assert.Equal(Name, run.Fragment!.Whole));
        Assert.All(roomy.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs), run => Assert.Null(run.Fragment));
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }

    /// <summary>
    ///     Proves that the short IDs of a table whose delimiter row makes the ID column far narrower than its IDs, and of a
    ///     paragraph, are placed whole (one run for each ID, none cut at the hyphen), that every run stays inside the margins,
    ///     that nothing is reported, that a long name in the same table still breaks into fragments, and that the layout is
    ///     the same for the same input.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_ShortIds_StayWholeInATableWithANarrowIdColumn()
    {
        // Arrange: the table of the issue (dashes 3, 3, 66), a long test name in one more row, and a paragraph with an ID
        const string Name = "PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf";
        var markdown = "| ID | Subsystem | Requirement |\n| :--- | :--- | :-------------------------------------------------------------- |\n"
            + "| REQ-001 | pump_driver | The pump driver shall report a stall fault to the supervisor within 100 ms of detecting it. |\n"
            + $"| REQ-002 | pump_driver | {Name} |\n\nSee REQ-001 and SYS-1042 for the details of the pump driver.\n";

        // Act
        var layout = PaginateMarkdown(markdown);
        var again = PaginateMarkdown(markdown);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        Assert.Equal(2, runs.Count(run => run.Text == "REQ-001" || run.Text.Contains("REQ-001", StringComparison.Ordinal)));
        Assert.Contains(runs, run => run.Text == "REQ-002");
        Assert.DoesNotContain(runs, run => run.Text is "REQ-" or "001" or "002" or "1042");
        Assert.Contains(runs, run => run.Fragment is not null && run.Fragment.Whole == Name);
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }

    /// <summary>
    ///     Proves through the paginator that short tokens with any separator (an underscore, a dot, a slash, a colon, a
    ///     camelCase boundary) are placed whole in a table whose delimiter row makes their columns far narrower than the
    ///     tokens, and in a paragraph: one run for each token, none cut at the separator, nothing reported, every run inside
    ///     the margins, and the same layout for the same input.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_ShortTokensWithSeparators_StayWholeInATableWithNarrowColumns()
    {
        // Arrange
        var markdown = "| ID | Name | Path | Key | Id | Notes |\n| :-- | :-- | :-- | :-- | :-- | :---------------------------------------------- |\n"
            + "| SYS_REQ-001 | pump.driver | src/main | key:value | camelCaseId | The pump driver shall report a stall fault to the supervisor. |\n\n"
            + "See SYS_REQ-001 and pump.driver in the notes.\n";

        // Act
        var layout = PaginateMarkdown(markdown);
        var again = PaginateMarkdown(markdown);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        foreach (var token in new[] { "SYS_REQ-001", "pump.driver", "src/main", "key:value", "camelCaseId" })
        {
            Assert.Contains(runs, run => run.Text == token && run.Fragment is null);
        }

        Assert.All(runs, run => Assert.Null(run.Fragment));
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }

    /// <summary>
    ///     Proves through the paginator that a word descends the break ladder alone: in one table, a short ID that fits its
    ///     column is placed whole while a hash in the next column breaks between characters (one report), and the IDs of
    ///     other rows that fit stay whole.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_BreakLadder_WordDescendsAloneAndOtherColumnsStayWhole()
    {
        // Arrange
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdef", 12)) + "01234567";
        var markdown = $"| ID | Hash | Remarks |\n|--|-----|---|\n| REQ-001 | {hash} | The pump shall stop. |\n| REQ-002 | short | Another remark. |\n";

        // Act
        var layout = PaginateMarkdown(markdown);
        var again = PaginateMarkdown(markdown);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert
        Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        Assert.Contains(runs, run => run.Text == "REQ-001" && run.Fragment is null);
        Assert.Contains(runs, run => run.Text == "REQ-002" && run.Fragment is null);
        Assert.Equal(hash, string.Concat(runs.Where(run => run.Fragment?.Whole == hash).Select(run => run.Text)));
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }

    /// <summary>
    ///     Proves through the paginator that a table of forty columns, which cannot hold one character per line at the table
    ///     text size, is laid out with a smaller text size, the floor message, every character, and no run past the margin,
    ///     while a table whose floors fit keeps the size of the theme.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_BreakLadder_FloorScalesTheTableTextAndRoomyTablesKeepTheirSize()
    {
        // Arrange
        var wide = "| " + string.Join(" | ", Enumerable.Range(1, 40).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat("---|", 40))
            + "\n| " + string.Join(" | ", Enumerable.Repeat("WWWWWWWWWW", 40)) + " |\n";
        const string Roomy = "| A | B |\n|---|---|\n| one | two |\n";

        // Act
        var layout = PaginateMarkdown(wide);
        var roomy = PaginateMarkdown(Roomy);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();
        var roomyRuns = roomy.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert
        var report = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.Contains("one character per line in every column; text is scaled", report.Message, StringComparison.Ordinal);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        Assert.All(runs, run => Assert.True(run.Size < roomyRuns.Max(r => r.Size), $"{run.Size}"));
        Assert.Equal(40 * 10, runs.Sum(run => run.Text.Count(c => c == 'W')));
        Assert.True(runs.Sum(run => run.Text.Length) >= (40 * 10) + Enumerable.Range(1, 40).Sum(i => ("C" + i).Length));
        Assert.DoesNotContain(roomy.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
    }

    /// <summary>
    ///     Proves through the paginator that the break hints of the author reach every kind of text block: a paragraph, a table
    ///     cell, and inline code break a long token at the hints (the runs of a broken token are fragments of the token without
    ///     the hint characters), a soft hyphen draws a hyphen only at the end of a line that breaks there, and a token with
    ///     room is plain text; the layout is the same for the same input.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_BreakHints_ParagraphTableCellAndInlineCode_BreakAtHintsAndKeepTheTokenWhole()
    {
        // Arrange: eight pieces together wider than a line
        string[] pieces = ["ConfigurationManager", "RepositoryFactory", "ControllerService", "ProviderBuilder", "ValidationHandler", "SerializationContext", "DispatcherRegistry", "ResolverStrategy"];
        var whole = string.Concat(pieces);
        var markdown = $"One {string.Join("<wbr>", pieces)} two.\n\n| Name |\n|---|\n| {string.Join("&shy;", pieces)} |\n\nCode `{string.Join("\u200B", pieces)}` three.\n\nShort a<wbr>b&shy;c here.\n";

        // Act
        var layout = PaginateMarkdown(markdown);
        var again = PaginateMarkdown(markdown);
        var runs = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).SelectMany(text => text.Runs).ToList();

        // Assert: nothing is reported, nothing is outside the margins, and no run holds a hint character
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));
        Assert.DoesNotContain(runs, run => run.Text.Contains('\u200B', StringComparison.Ordinal) || run.Text.Contains('\u00AD', StringComparison.Ordinal));

        // Assert: three tokens are broken, each with the whole token as the fragment, and only the soft hyphen of the table draws hyphens
        var fragments = runs.Where(run => run.Fragment is not null).ToList();
        Assert.All(fragments, run => Assert.Equal(whole, run.Fragment!.Whole));
        Assert.Equal(3, fragments.Count(run => run.Fragment!.IsFirst));
        Assert.Equal(3, fragments.Count(run => run.Fragment!.IsLast));
        var hyphenated = fragments.Where(run => run.Text.EndsWith('-')).ToList();
        Assert.NotEmpty(hyphenated);
        Assert.All(hyphenated, run => Assert.Contains(pieces, piece => run.Text.TrimEnd('-').EndsWith(piece, StringComparison.Ordinal)));
        Assert.Equal(fragments.Count(run => run.Text.EndsWith('-')), hyphenated.Count);

        // Assert: a short token with hints that fits a line is plain text without a hyphen
        Assert.Contains(runs, run => run.Text.Contains("abc", StringComparison.Ordinal) && run.Fragment is null);
        Assert.Equal(
            layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)),
            again.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Select(text => (text.Text, text.Bounds)));
    }

    /// <summary>
    ///     Proves through the paginator that a heading breaks at its hints like any other text: the lines of the heading are
    ///     fragments of the heading word (one first, one last), a soft hyphen draws a hyphen only at the end of a line, and the
    ///     outline entry of the heading is the word without hint characters and without a hyphen.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_BreakHints_Heading_BreaksAtTheHintsAndTheOutlineHasNone()
    {
        // Arrange: eight pieces together wider than a line, in a heading at its large size
        string[] pieces = ["ConfigurationManager", "RepositoryFactory", "ControllerService", "ProviderBuilder", "ValidationHandler", "SerializationContext", "DispatcherRegistry", "ResolverStrategy"];
        var whole = string.Concat(pieces);
        var markdown = $"# {string.Join("&shy;", pieces)}\n\nText.\n";

        // Act
        var layout = PaginateMarkdown(markdown);
        var heading = layout.Pages.SelectMany(page => page.Items.OfType<PlacedText>()).Where(text => text.Node?.OutlineLevel > 0).ToList();
        var runs = heading.SelectMany(text => text.Runs).ToList();

        // Assert: the heading is broken over several lines, each run a fragment of the whole word
        Assert.DoesNotContain(layout.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(heading.Count >= 2);
        Assert.All(runs, run => Assert.Equal(whole, run.Fragment!.Whole));
        Assert.Single(runs, run => run.Fragment!.IsFirst);
        Assert.Single(runs, run => run.Fragment!.IsLast);
        Assert.All(runs, run => Assert.True(run.X + run.Width <= layout.Setup.Margins.Left + layout.Setup.ContentWidth + 0.5, run.Text));

        // Assert: a line ends with a whole piece and a drawn hyphen (never the last line), and no hint character is in a run
        Assert.All(heading.Take(heading.Count - 1), text => Assert.True(text.Text.EndsWith('-') && pieces.Any(piece => text.Text.TrimEnd('-').EndsWith(piece, StringComparison.Ordinal)), text.Text));
        Assert.DoesNotContain(runs, run => run.Text.Contains('\u200B', StringComparison.Ordinal) || run.Text.Contains('\u00AD', StringComparison.Ordinal));
        Assert.False(heading[^1].Text.EndsWith('-'));

        // Assert: the outline entry is the plain word
        Assert.Equal([whole], layout.Outline.Select(entry => entry.Title));
    }
}
