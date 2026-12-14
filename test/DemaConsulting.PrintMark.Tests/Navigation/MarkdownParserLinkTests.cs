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
        Assert.Equal("a.md#intro", link.Destination);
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
        Assert.Equal("b.md#second-part", Assert.Single(LinksOf(result)).Destination);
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
        Assert.Equal("b.md#title-of-b", Assert.Single(LinksOf(result)).Destination);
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
        Assert.Equal("docs/design/parser.md#error-handling", Assert.Single(LinksOf(result)).Destination);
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
        var result = ParseAll(("a.md", "# My Heading {#custom}\n\n[x](#MY-HEADING) [y](#custom) [z](#my%2Dheading)\n"));

        // Assert
        var links = LinksOf(result);
        Assert.Equal(3, links.Count);
        Assert.All(links, link => Assert.Equal("a.md#custom", link.Destination));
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
        Assert.Equal("a.md#intro", item.Content.OfType<Link>().Single().Destination);
        var table = result.Document.Blocks.OfType<TableBlock>().Single();
        Assert.Contains(table.Body[0].Cells[0].Content.OfType<Link>(), link => link.Destination == "a.md#intro");
        var heading = result.Document.Blocks.OfType<Heading>().Last();
        Assert.Equal("a.md#intro", heading.Content.OfType<Link>().Single().Destination);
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
        Assert.Contains("link-base-url", diagnostic.Message, StringComparison.Ordinal);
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
    ///     Proves that a path that leaves the root folder, and an absolute path, are not turned into addresses.
    /// </summary>
    [Theory]
    [InlineData("../../x.md")]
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
}
