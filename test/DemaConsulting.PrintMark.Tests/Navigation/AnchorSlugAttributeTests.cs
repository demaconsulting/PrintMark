using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Tests of the attribute block at the end of a heading (<c>{#id .class}</c>) and of what the parser makes of the class
///     <c>appendix</c>: the text without the block, the unchanged anchor, the classes of the heading, and the report of a mark
///     that has no effect.
/// </summary>
public class AnchorSlugAttributeTests
{
    /// <summary>
    ///     Proves that the attribute block is split from the text in any order of identifier and classes, that other attributes
    ///     are dropped with it, and that braces that name neither an identifier nor a class stay in the text.
    /// </summary>
    [Theory]
    [InlineData("Title {.appendix}", "Title", null, "appendix")]
    [InlineData("Title {#sec:x .appendix}", "Title", "sec:x", "appendix")]
    [InlineData("Title {.appendix #sec:x}", "Title", "sec:x", "appendix")]
    [InlineData("Title {#x .a .b key=value}", "Title", "x", "a,b")]
    [InlineData("Title {#custom-id}", "Title", "custom-id", "")]
    [InlineData("Title {.appendix}  ", "Title", null, "appendix")]
    [InlineData("Title {width=50%}", "Title", null, "")]
    [InlineData("Title {#}", "Title {#}", null, "")]
    [InlineData("Title {note}", "Title {note}", null, "")]
    [InlineData("Use {braces} inside", "Use {braces} inside", null, "")]
    [InlineData("Plain", "Plain", null, "")]
    public void AnchorSlug_SplitAttributes_TrailingBlock_GivesTextIdentifierAndClasses(string text, string expectedText, string? expectedId, string expectedClasses)
    {
        // Act
        var (rest, attributes) = AnchorSlug.SplitAttributes(text);

        // Assert
        Assert.Equal(expectedText, rest);
        Assert.Equal(expectedId, attributes?.Id);
        Assert.Equal(expectedClasses.Length == 0 ? [] : expectedClasses.Split(','), attributes?.Classes ?? []);
    }

    /// <summary>
    ///     Proves that a null text is rejected.
    /// </summary>
    [Fact]
    public void AnchorSlug_SplitAttributes_NullText_ThrowsArgumentNullException() =>
        Assert.Throws<ArgumentNullException>(() => AnchorSlug.SplitAttributes(null!));

    /// <summary>
    ///     Proves that a class does not change the anchor: the heading has the slug of its text alone, repeats are numbered
    ///     as before, and the classes are reported.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_HeadingWithClass_HasTheSlugOfItsTextAndReportsTheClasses()
    {
        // Arrange
        var table = new AnchorTable("s1");

        // Act
        var first = table.Add("Limits {.appendix}", out var firstAttributes);
        var again = table.Add("Limits", out var againAttributes);
        var named = table.Add("Limits {#sec:limits .appendix}", out var namedAttributes);

        // Assert
        Assert.Equal(("limits", "s1#limits", "Limits"), first);
        Assert.Equal(["appendix"], firstAttributes!.Classes);
        Assert.Equal(("limits-1", "s1#limits-1", "Limits"), again);
        Assert.Null(againAttributes);
        Assert.Equal(("sec:limits", "s1#sec:limits", "Limits"), named);
        Assert.Equal(["appendix"], namedAttributes!.Classes);
    }

    /// <summary>
    ///     Proves that the parser removes the attribute block from the heading text, keeps the anchor of the text, and gives the
    ///     heading its classes.
    /// </summary>
    [Fact]
    public void MarkdownParser_Heading_AppendixClass_IsStrippedAndKept()
    {
        // Act
        var result = MarkdownParser.Parse([new MarkdownSource("a.md", "# Limits {.appendix}\n\n# Plain\n\n# Named {#sec:n .appendix}\n\nSee [limits](#limits).\n")], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var headings = result.Document.Blocks.OfType<Heading>().ToList();
        Assert.Equal(["Limits", "Plain", "Named"], headings.Select(h => Assert.IsType<TextRun>(Assert.Single(h.Content)).Text));
        Assert.Equal(["limits", "plain", "sec:n"], headings.Select(h => h.Anchor));
        Assert.Equal([true, false, true], headings.Select(h => h.StartsAppendices));
        Assert.Equal(["appendix"], headings[0].Classes);
        Assert.Empty(headings[1].Classes);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.AppendixMarkerIgnored);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
    }

    /// <summary>
    ///     Proves that the class on a heading below level 1 is reported (PM0042) with the line, does not start the appendices,
    ///     and that the text still loses the block.
    /// </summary>
    [Fact]
    public void MarkdownParser_Heading_AppendixClassBelowLevelOne_IsReportedAndIgnored()
    {
        // Act
        var result = MarkdownParser.Parse([new MarkdownSource("a.md", "# One\n\n## Deep {.appendix}\n")], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var deep = result.Document.Blocks.OfType<Heading>().Last();
        Assert.False(deep.StartsAppendices);
        Assert.Equal("Deep", Assert.IsType<TextRun>(Assert.Single(deep.Content)).Text);
        var finding = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AppendixMarkerIgnored);
        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Equal(3, finding.Line);
        Assert.Equal("a.md", finding.Source);
    }

    /// <summary>
    ///     Proves that the classes of a heading that was not made by the parser are empty and that a copy of the list that was
    ///     given is kept.
    /// </summary>
    [Fact]
    public void Heading_Classes_AreCopiedAndEmptyByDefault()
    {
        // Arrange
        var written = new List<string> { "appendix" };

        // Act
        var plain = new Heading(1, [new TextRun("A")], "a", "a.md", 1);
        var marked = plain with { Classes = written };
        written.Clear();

        // Assert
        Assert.Empty(plain.Classes);
        Assert.False(plain.StartsAppendices);
        Assert.Equal(["appendix"], marked.Classes);
        Assert.True(marked.StartsAppendices);
        Assert.False((marked with { Level = 2 }).StartsAppendices);
    }
}
