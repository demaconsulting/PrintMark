using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Unit tests for the link resolution of the MarkdownParser unit: anchors in a file, links between the files of
///     the document, files outside the document, and the diagnostics for targets that cannot be followed.
/// </summary>
public class MarkdownParserLinkTests
{
    /// <summary>
    ///     Parses sources given as name and text pairs, with the targets made from their names.
    /// </summary>
    private static ParseResult ParseAll(string? baseUrl, bool strict, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, baseUrl, string.Empty, strict));
    }

    private static ParseResult ParseAll(params (string Name, string Text)[] files) => ParseAll(null, false, files);

    /// <summary>
    ///     Parses sources given as name and text pairs for a project in the folder <c>proj</c>: the links of its files are
    ///     relative to that folder, which is what the base address names.
    /// </summary>
    private static ParseResult ParseAllUnder(string? baseUrl, bool strict, params (string Name, string Text)[] files)
    {
        var sources = files.Select(file => new MarkdownSource(file.Name, file.Text)).ToList();
        return MarkdownParser.Parse(sources, LinkTargets.ForNames(sources, baseUrl, "proj", strict));
    }

    /// <summary>
    ///     Finds the links of every paragraph of a parse result, in order.
    /// </summary>
    private static List<Link> LinksOf(ParseResult result) =>
        result.Document.Blocks.OfType<Paragraph>().SelectMany(paragraph => paragraph.Content).OfType<Link>().ToList();

    /// <summary>
    ///     Proves that a link to an anchor of the same file points to the destination of the heading.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AnchorInSameFile_LinksToHeadingDestination()
    {
        // Act
        var result = ParseAll(("a.md", "# Intro\n\nSee [the start](#intro)."));

        // Assert
        var link = Assert.Single(LinksOf(result));
        Assert.Equal("s1#intro", link.Destination);
        Assert.Equal(string.Empty, link.Uri);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("intro", Assert.IsType<Heading>(result.Document.Blocks[0]).Anchor);
    }

    /// <summary>
    ///     Proves that a link may point forward to a file that comes later in the document.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LinkToLaterFile_ResolvesAnchor()
    {
        // Act
        var result = ParseAll(("a.md", "Go to [B](b.md#second-part)."), ("b.md", "# First\n\n## Second part\n"));

        // Assert
        Assert.Equal("s2#second-part", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a link to a file without anchor goes to the first heading of that file, also with a leading
    ///     <c>./</c>, a query, and percent escapes.
    /// </summary>
    [Theory]
    [InlineData("b.md")]
    [InlineData("./b.md")]
    [InlineData("b.md?plain=1")]
    [InlineData("%62.md")]
    public void MarkdownParser_Parse_LinkToFile_GoesToFirstHeading(string target)
    {
        // Act
        var result = ParseAll(("a.md", $"See [B]({target})."), ("b.md", "Intro text\n\n# Title of B\n\n# Second\n"));

        // Assert
        Assert.Equal("s2#title-of-b", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a relative path with parent folders is resolved against the folder of the linking file.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ParentFolderPath_ResolvesAgainstLinkingFile()
    {
        // Act
        var result = ParseAll(
            ("docs/guide/a.md", "See [errors](../design/parser.md#error-handling)."),
            ("docs/design/parser.md", "# Parser\n\n## Error handling\n"));

        // Assert
        Assert.Equal("s2#error-handling", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an anchor typed in another case, with percent escapes, or through the automatic slug of a heading
    ///     with a custom identifier still finds the heading.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_AnchorVariants_StillResolve()
    {
        // Act
        var result = ParseAll(("a.md", "# My Heading {#custom}\n\n[x](#MY-HEADING) [y](#custom) [z](#m%79-heading)\n"));

        // Assert
        var links = LinksOf(result);
        Assert.Equal(3, links.Count);
        Assert.All(links, link => Assert.Equal("s1#custom", link.Destination));
        Assert.Empty(result.Diagnostics);
        var heading = Assert.IsType<Heading>(result.Document.Blocks[0]);
        Assert.Equal("custom", heading.Anchor);
        Assert.Equal("My Heading", InlineText.ToPlainText(heading.Content));
    }

    /// <summary>
    ///     Proves that links inside a list item, a table cell, and a heading are resolved like links in a paragraph.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LinksInContainers_AreResolved()
    {
        // Arrange
        var text = "# Intro\n\n- item [a](#intro)\n\n| h |\n|---|\n| [c](#intro) |\n\n## Back to [intro](#intro)\n";

        // Act
        var result = ParseAll(("a.md", text));

        // Assert: nothing is reported and every kind of block holds a link with the destination
        Assert.Empty(result.Diagnostics);
        var list = result.Document.Blocks.OfType<ListBlock>().Single();
        var item = Assert.IsType<Paragraph>(list.Items[0].Blocks[0]);
        Assert.Equal("s1#intro", item.Content.OfType<Link>().Single().Destination);
        var table = result.Document.Blocks.OfType<TableBlock>().Single();
        Assert.Contains(table.Body[0].Cells[0].Content.OfType<Link>(), link => link.Destination == "s1#intro");
        var heading = result.Document.Blocks.OfType<Heading>().Last();
        Assert.Equal("s1#intro", heading.Content.OfType<Link>().Single().Destination);
    }

    /// <summary>
    ///     Proves that an anchor that does not exist is reported with the source and line, and the text is kept.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnknownAnchor_WarnsAndKeepsText()
    {
        // Act
        var result = ParseAll(("a.md", "# Intro\n\nSee [there](#nowhere)."));

        // Assert
        Assert.Empty(LinksOf(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("a.md", diagnostic.Source);
        Assert.Equal(3, diagnostic.Line);
        Assert.Equal("See there.", InlineText.ToPlainText(Assert.IsType<Paragraph>(result.Document.Blocks[1]).Content));
    }

    /// <summary>
    ///     Proves that a broken anchor is an error in strict mode.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_UnknownAnchorStrict_IsError()
    {
        // Act
        var result = ParseAll(null, true, ("a.md", "# Intro\n\n[x](b.md#nope) [y](#nope)"), ("b.md", "# B\n"));

        // Assert
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.All(result.Diagnostics, d =>
        {
            Assert.Equal(DiagnosticCodes.LinkTargetNotFound, d.Code);
            Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        });
    }

    /// <summary>
    ///     Proves that a link to a file of the document that has no heading is reported.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_LinkToFileWithoutHeading_Warns()
    {
        // Act
        var result = ParseAll(("a.md", "[b](b.md)"), ("b.md", "Just text.\n"));

        // Assert
        Assert.Empty(LinksOf(result));
        Assert.Equal(DiagnosticCodes.LinkTargetNotFound, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a file outside the document is reported as an unsupported target without a base address.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FileOutsideDocument_WithoutBaseUrl_Warns()
    {
        // Act
        var result = ParseAll(("a.md", "[x](other/file.md#frag)"));

        // Assert
        Assert.Empty(LinksOf(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, diagnostic.Code);
        Assert.Contains("set 'link-base-url'", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves case A of issue 79: a file in the folder above the project folder, which need not be a file of the
    ///     document, resolves as a relative reference against the base address, so that <c>../</c> steps up from it.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ParentFolderFileOutsideProject_WithBaseUrl_ResolvesAgainstBase()
    {
        // Act
        var result = ParseAllUnder("https://example.com/repo/docs/proj/", true, ("proj/intro.md", "# Intro\n\n[A](../other/README.md)"));

        // Assert
        var link = Assert.Single(LinksOf(result));
        Assert.Equal("https://example.com/repo/docs/other/README.md", link.Uri);
        Assert.Null(link.Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves case B of issue 79: a target outside the project folder gets an address whether or not the file
    ///     exists.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_MissingFileOutsideProject_WithBaseUrl_ResolvesAgainstBase()
    {
        // Act
        var result = ParseAllUnder("https://example.com/repo/docs/proj/", true, ("proj/intro.md", "# Intro\n\n[B](../missing/NOPE.md)"));

        // Assert
        Assert.Equal("https://example.com/repo/docs/missing/NOPE.md", Assert.Single(LinksOf(result)).Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves case F of issue 79: a file in a folder below the project folder reaches the folder next to the
    ///     project folder with two steps up.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_TwoLevelsUpFromSubfolder_WithBaseUrl_ResolvesAgainstBase()
    {
        // Act
        var result = ParseAllUnder("https://example.com/repo/docs/proj/", true, ("proj/chap/chapter.md", "## Chapter\n\n[F](../../other/README.md)"));

        // Assert
        Assert.Equal("https://example.com/repo/docs/other/README.md", Assert.Single(LinksOf(result)).Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the heading of the link to a file outside the project folder is kept as the fragment.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_OutsideProjectWithFragment_KeepsFragment()
    {
        // Act
        var result = ParseAllUnder("https://example.com/repo/docs/proj/", true, ("proj/intro.md", "# Intro\n\n[A](../other/README.md#install)"));

        // Assert
        Assert.Equal("https://example.com/repo/docs/other/README.md#install", Assert.Single(LinksOf(result)).Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that an empty, rooted, drive-letter, or other-scheme target stays unsupported with a base address,
    ///     with the generic message that does not ask to set the base address.
    /// </summary>
    [Theory]
    [InlineData("<>")]
    [InlineData("/etc/x.md")]
    [InlineData("\\\\server\\x")]
    [InlineData("C:/x.md")]
    [InlineData("ftp://example.com/y")]
    public void MarkdownParser_Parse_TargetsWithoutAddress_WithBaseUrl_StayUnsupported(string target)
    {
        // Act
        var result = ParseAllUnder("https://example.com/repo/docs/proj/", false, ("proj/intro.md", $"# Intro\n\n[x]({target})"));

        // Assert
        Assert.Empty(LinksOf(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, diagnostic.Code);
        Assert.DoesNotContain("link-base-url", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a percent-encoded rooted, UNC, drive-letter, or other-scheme target (also with a malformed escape
    ///     or a leading encoded space) is PM0006 with a base address exactly as its decoded form is: an error in strict
    ///     mode, a warning otherwise, and never a link under the base address.
    /// </summary>
    [Theory]
    [InlineData("%2Fx/y.md")]
    [InlineData("%2F%2Fab/x")]
    [InlineData("%5C%5Cab%5Cx")]
    [InlineData("%43%3A/x.md")]
    [InlineData("C%3A%5Cx.md")]
    [InlineData("ftp%3A%2F%2Fab.cd/x")]
    [InlineData("javascript%3A1")]
    [InlineData("%2F%ZZ/x.md")]
    [InlineData("%20%2Fx/y.md")]
    public void MarkdownParser_Parse_PercentEncodedTargetsWithoutAddress_StayUnsupported(string target)
    {
        // Act: the encoded target with a base address, in strict and in lax mode
        var strict = ParseAllUnder("https://example.com/repo/docs/proj/", true, ("proj/intro.md", $"# Intro\n\n[x]({target})"));
        var lax = ParseAllUnder("https://example.com/repo/docs/proj/", false, ("proj/intro.md", $"# Intro\n\n[x]({target})"));

        // Assert: no link in either mode, and PM0006 with the severity of the mode and the generic message
        Assert.Empty(LinksOf(strict));
        Assert.Empty(LinksOf(lax));
        var error = Assert.Single(strict.Diagnostics);
        Assert.Equal((DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Error), (error.Code, error.Severity));
        Assert.DoesNotContain("link-base-url", error.Message, StringComparison.Ordinal);
        var warning = Assert.Single(lax.Diagnostics);
        Assert.Equal((DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Warning), (warning.Code, warning.Severity));
    }

    /// <summary>
    ///     Proves that a percent-encoded slash or space inside a relative path does not make the target unsupported: only
    ///     a decoded path that starts rooted, with a drive letter, or with a scheme is refused, and this one is still
    ///     resolved against the base address.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_PercentEscapesInsideRelativePath_ResolveAgainstBase()
    {
        // Act
        var result = ParseAllUnder("https://example.com/repo/docs/proj/", true, ("proj/intro.md", "# Intro\n\n[x](../other%2Fa%20b.md)"));

        // Assert
        Assert.Equal("https://example.com/repo/docs/other/a%20b.md", Assert.Single(LinksOf(result)).Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that a rooted or drive-letter path is not turned into an address with a base address.
    /// </summary>
    [Theory]
    [InlineData("/etc/x.md")]
    [InlineData("C:/x.md")]
    public void MarkdownParser_Parse_PathOutsideRoot_StaysUnsupported(string target)
    {
        // Act
        var result = ParseAll("https://example.com/repo/", false, ("docs/a.md", $"[x]({target})"));

        // Assert
        Assert.Empty(LinksOf(result));
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a file outside the document becomes an absolute address under the base address, relative to the
    ///     folder of the linking file.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FileOutsideDocument_WithBaseUrl_BecomesAbsoluteLink()
    {
        // Act
        var result = ParseAll("https://example.com/repo/", false, ("docs/a.md", "[x](../src/code%20file.cs#L10)"));

        // Assert
        var link = Assert.Single(LinksOf(result));
        Assert.Equal("https://example.com/repo/src/code%20file.cs#L10", link.Uri);
        Assert.Null(link.Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that web and mail links are unchanged and an unsafe scheme is still refused.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ExternalAndUnsafeSchemes_AreAsBefore()
    {
        // Act
        var result = ParseAll(("a.md", "[w](https://example.com/x) [m](mailto:a@example.com) [j](javascript:alert(1))"));

        // Assert
        Assert.Equal(["https://example.com/x", "mailto:a@example.com"], LinksOf(result).Select(link => link.Uri));
        Assert.Equal(DiagnosticCodes.UnsupportedLinkTarget, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves bug B2 for the library: in strict mode every unresolved link is an error, also the targets that are not a
    ///     heading problem (PM0006): a file outside the document without a base address, an unsafe scheme, and an
    ///     absolute path; the same links are warnings in lax mode.
    /// </summary>
    [Theory]
    [InlineData("other/file.md#frag")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/etc/x.md")]
    public void MarkdownParser_Parse_UnresolvedLinkTargetStrict_IsErrorAndLaxIsWarning(string target)
    {
        // Act
        var strict = ParseAll(null, true, ("a.md", $"[x]({target})"));
        var lax = ParseAll(null, false, ("a.md", $"[x]({target})"));

        // Assert: the same code, the severity follows the mode, and the text stays without a link
        var error = Assert.Single(strict.Diagnostics);
        Assert.Equal((DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Error), (error.Code, error.Severity));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lax.Diagnostics).Severity);
        Assert.Empty(LinksOf(strict));
    }

    /// <summary>
    ///     Proves that strict mode does not report a link that resolves: a file outside the document under a base address
    ///     and a web address.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_ResolvedLinksStrict_ReportNothing()
    {
        // Act
        var result = ParseAll("https://example.com/repo/", true, ("docs/a.md", "[x](../src/code.cs) [w](https://example.com/y)"));

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, LinksOf(result).Count);
    }

    /// <summary>
    ///     Proves that the identifier of a heading and the anchor that links use come from one algorithm: a run of spaces
    ///     and hyphens is kept as hyphens, so a link written for a repository viewer finds the heading.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_HeadingIdAndAnchor_UseTheSameSlugAlgorithm()
    {
        // Act: a heading with a hyphen run, and a link to its GitHub anchor
        var result = ParseAll(("a.md", "# A  --  B\n\n[x](#a------b)\n"));

        // Assert
        var heading = Assert.IsType<Heading>(result.Document.Blocks[0]);
        Assert.Equal("a------b", heading.Id);
        Assert.Equal(heading.Id, heading.Anchor);
        Assert.Equal("s1#a------b", Assert.Single(LinksOf(result)).Destination);
        Assert.Empty(result.Diagnostics);
    }
}
