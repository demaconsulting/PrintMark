using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Unit tests of the links <c>#anchor</c> that name a heading of another input file: the Pandoc rule that the
///     identifiers of all the files of the document are one set, the report of an anchor that several files have, and the
///     switch that turns the rule off.
/// </summary>
public class MarkdownParserDocumentWideLinkTests
{
    private static ParseResult ParseAll(bool strict, bool documentWide, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, null, string.Empty, strict, documentWide));
    }

    private static List<Link> LinksOf(ParseResult result) =>
        result.Document.Blocks.OfType<Paragraph>().SelectMany(paragraph => paragraph.Content).OfType<Link>().ToList();

    /// <summary>
    ///     Proves that an anchor that only one other file has resolves to that heading, whether the file comes before or
    ///     after the link, and that nothing is reported.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MarkdownParser_Parse_AnchorOfOneOtherFile_ResolvesToThatHeading(bool headingComesFirst)
    {
        // Arrange
        var linking = ("a.md", "# Alpha\n\nSee [the setup](#setup-steps).\n");
        var target = ("b.md", "# Setup steps\n\nText.\n");

        // Act
        var result = headingComesFirst ? ParseAll(true, true, target, linking) : ParseAll(true, true, linking, target);

        // Assert
        var link = Assert.Single(LinksOf(result));
        Assert.Equal(headingComesFirst ? "s1#setup-steps" : "s2#setup-steps", link.Destination);
        Assert.Equal(string.Empty, link.Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the custom identifier of a heading and its automatic anchor are found in another file too.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CustomIdOfOtherFile_Resolves()
    {
        // Act
        var result = ParseAll(true, true, ("a.md", "# Alpha\n\n[one](#chap-b) and [two](#setup-steps).\n"), ("b.md", "# Setup steps {#chap-b}\n"));

        // Assert
        Assert.Equal(["s2#chap-b", "s2#chap-b"], LinksOf(result).Select(link => link.Destination));
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a heading of the file itself wins over the headings of other files with the same anchor.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AnchorInOwnFile_WinsOverOtherFiles()
    {
        // Act
        var result = ParseAll(true, true, ("a.md", "# Setup\n\n[here](#setup)\n"), ("b.md", "# Setup\n"), ("c.md", "# Setup\n"));

        // Assert
        Assert.Equal("s1#setup", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an anchor that several other files have is not resolved: the text keeps no link (PM0028 as before),
    ///     and a second diagnostic (PM0043) names the candidate files, as a warning, or as an error in strict mode.
    /// </summary>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Warning)]
    [InlineData(true, DiagnosticSeverity.Error)]
    public void MarkdownParser_Parse_AnchorOfSeveralOtherFiles_IsReportedWithTheCandidates(bool strict, DiagnosticSeverity severity)
    {
        // Act
        var result = ParseAll(strict, true, ("a.md", "# Alpha\n\nSee [setup](#setup).\n"), ("b.md", "# Setup\n"), ("c.md", "# Setup\n"));

        // Assert: no link, the old report, and the new one with the files
        Assert.Empty(LinksOf(result));
        var notFound = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
        Assert.Equal(severity, notFound.Severity);
        var ambiguous = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AmbiguousLinkTarget);
        Assert.Equal(severity, ambiguous.Severity);
        Assert.Equal("a.md", ambiguous.Source);
        Assert.Equal(3, ambiguous.Line);
        Assert.Contains("b.md, c.md", ambiguous.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an anchor that no file has is reported as before, with no second diagnostic.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AnchorOfNoFile_IsOnlyPM0028()
    {
        // Act
        var result = ParseAll(false, true, ("a.md", "# Alpha\n\nSee [x](#nothing).\n"), ("b.md", "# Beta\n"));

        // Assert
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, problem.Code);
    }

    /// <summary>
    ///     Proves that with the rule turned off an anchor of another file is not found, as before.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_DocumentWideOff_AnchorOfOtherFileIsPM0028()
    {
        // Act
        var result = ParseAll(true, false, ("a.md", "# Alpha\n\nSee [setup](#setup-steps).\n"), ("b.md", "# Setup steps\n"));

        // Assert
        Assert.Empty(LinksOf(result));
        var problem = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, problem.Code);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
    }

    /// <summary>
    ///     Proves that a link with a file name keeps its meaning: a heading that the named file does not have is not looked
    ///     for in the other files.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LinkWithFileName_IsNotResolvedDocumentWide()
    {
        // Act
        var result = ParseAll(false, true, ("a.md", "# Alpha\n\nSee [x](b.md#gamma).\n"), ("b.md", "# Beta\n"), ("c.md", "# Gamma\n"));

        // Assert
        Assert.Empty(LinksOf(result));
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, Assert.Single(result.Diagnostics).Code);
    }
}
