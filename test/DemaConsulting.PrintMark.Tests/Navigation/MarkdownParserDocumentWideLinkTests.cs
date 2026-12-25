using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Unit tests of the links <c>#anchor</c> that name a heading of another input file: the Pandoc rule that the
///     identifiers of all the files of the document are one set, the report of an anchor that several files have, and the
///     switch that turns the rule off.
/// </summary>
public class MarkdownParserDocumentWideLinkTests
{
    private static ParseResult ParseAll(bool strict, bool documentWide, params (string Name, string Text)[] files) =>
        ParseAll(strict, documentWide, false, files);

    private static ParseResult ParseAll(bool strict, bool documentWide, bool firstAnchor, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, null, string.Empty, strict, documentWide, firstAnchor));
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
        Assert.Contains("Pandoc would link to the one in b.md", ambiguous.Message, StringComparison.Ordinal);
        Assert.Contains("x-printmark: {anchors: first}", ambiguous.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the message names the file that Pandoc would pick, the first in document order, which is not the
    ///     first by name, and not the file of the link, with three files that have the anchor.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AnchorOfSeveralOtherFiles_NamesTheFirstInDocumentOrder()
    {
        // Act: the link is in the middle file; the three others have the anchor, in the order of the document
        var result = ParseAll(false, true, ("zeta.md", "# Setup\n"), ("mid.md", "# Mid\n\nSee [setup](#setup).\n"), ("alpha.md", "# Setup\n"), ("beta.md", "# Setup\n"));

        // Assert
        var ambiguous = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.AmbiguousLinkTarget);
        Assert.Contains("3 other files (zeta.md, alpha.md, beta.md)", ambiguous.Message, StringComparison.Ordinal);
        Assert.Contains("Pandoc would link to the one in zeta.md.", ambiguous.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that with the first-anchor setting an anchor of several other files resolves to the first in document order
    ///     with no diagnostic at all (not PM0043 and not PM0028), also in strict mode, from every position of the link, and
    ///     that the first in the document wins even when the link comes before it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MarkdownParser_Parse_AnchorOfSeveralOtherFiles_FirstAnchorSetting_ResolvesToTheFirst(bool strict)
    {
        // Act
        var result = ParseAll(strict, true, true, ("a.md", "# Alpha\n\nSee [setup](#setup).\n"), ("z.md", "# Setup\n"), ("b.md", "# Setup\n"));

        // Assert: z.md is the second source and comes before b.md in the document
        Assert.Equal("s2#setup", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the first-anchor setting changes nothing else: a heading of the own file still wins, an anchor of one
    ///     other file resolves as before, an anchor of no file is still PM0028, and turning the document-wide rule off wins
    ///     over it.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FirstAnchorSetting_LeavesTheOtherRulesAlone()
    {
        // Act
        var own = ParseAll(true, true, true, ("a.md", "# Setup\n\n[here](#setup)\n"), ("b.md", "# Setup\n"), ("c.md", "# Setup\n"));
        var one = ParseAll(true, true, true, ("a.md", "# Alpha\n\nSee [x](#only).\n"), ("b.md", "# Only\n"));
        var none = ParseAll(false, true, true, ("a.md", "# Alpha\n\nSee [x](#nothing).\n"), ("b.md", "# Beta\n"));
        var off = ParseAll(false, false, true, ("a.md", "# Alpha\n\nSee [x](#setup).\n"), ("b.md", "# Setup\n"), ("c.md", "# Setup\n"));

        // Assert
        Assert.Equal("s1#setup", Assert.Single(LinksOf(own)).Destination);
        Assert.Empty(own.Diagnostics);
        Assert.Equal("s2#only", Assert.Single(LinksOf(one)).Destination);
        Assert.Empty(one.Diagnostics);
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, Assert.Single(none.Diagnostics).Code);
        Assert.Empty(LinksOf(off));
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, Assert.Single(off.Diagnostics).Code);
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
