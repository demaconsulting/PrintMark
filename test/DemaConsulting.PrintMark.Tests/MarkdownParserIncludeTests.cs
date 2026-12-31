using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the typed content of the MarkdownParser unit: the listing that a fenced code block with
///     <c>include=</c> makes from a file (path relative to the Markdown file, lines, caption, label, line numbers, no body, no
///     recursion, and the diagnostics at the line of the fence), and the blocks of a source that is a code, text, or picture
///     file of a project.
/// </summary>
public class MarkdownParserIncludeTests
{
    private static readonly string[] ParserLines = ["// header", "namespace X", "{", "    class Parser { }", "}"];

    private static ParseResult Parse(string markdown, string name = "docs/guide.md", bool strict = false, (string Path, string Text) files = default, (string Path, string Text) more = default)
    {
        var resources = new MemoryResources();
        foreach (var (path, text) in new[] { files, more }.Where(file => file.Path is not null))
        {
            resources.Add(path, text);
        }

        var source = new MarkdownSource(name, markdown);
        var links = LinkTargets.ForNames([source], null, string.Empty, strict);
        return MarkdownParser.Parse([source], links, includes: new IncludeReader(resources));
    }

    private static readonly (string Path, string Text) Parser = ("docs/src/Parser.cs", string.Join("\r\n", ParserLines) + "\r\n");

    /// <summary>
    ///     Proves that a fence with <c>include=</c> is a listing of the file with the language of the fence, that the path is
    ///     relative to the folder of the Markdown file, and that line endings are normalized.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFence_IsAListingOfTheFileRelativeToTheMarkdown()
    {
        // Act
        var result = Parse("Before.\n\n```cs {include=\"src/Parser.cs\"}\n```\n\nAfter.\n", files: Parser);

        // Assert
        Assert.Empty(result.Diagnostics);
        var code = Assert.Single(result.Document.Blocks.OfType<CodeBlock>());
        Assert.Equal(string.Join('\n', ParserLines), code.Text);
        Assert.Equal(("cs", "docs/guide.md", 3), (code.Language, code.SourceName, code.Line));
        Assert.Null(code.Options);
        Assert.Equal(3, result.Document.Blocks.Count);
    }

    /// <summary>
    ///     Proves that the listing has what the other attributes ask for: the lines, the caption, the label, the line numbers
    ///     (with <c>start</c>), and the highlighted lines, in the plain and the Pandoc brace form, and that the language comes
    ///     from the extension of the file when the fence names none.
    /// </summary>
    [Theory]
    [InlineData("```cs {include=\"src/Parser.cs\" lines=\"2-4\" caption=\"Parse\" #lst:parse line-numbers highlight=\"2\"}\n```\n", "cs")]
    [InlineData("``` {.cs include=\"src/Parser.cs\" lines=\"2-4\" caption=\"Parse\" #lst:parse line-numbers highlight=\"2\"}\n```\n", "cs")]
    [InlineData("``` {include=\"src/Parser.cs\" lines=\"2-4\" caption=\"Parse\" #lst:parse line-numbers highlight=\"2\"}\n```\n", "csharp")]
    public void MarkdownParser_Parse_IncludeFence_ReadsTheOptionsOfTheFence(string fence, string language)
    {
        // Act
        var result = Parse(fence, files: Parser);

        // Assert
        Assert.Empty(result.Diagnostics);
        var code = Assert.Single(result.Document.Blocks.OfType<CodeBlock>());
        Assert.Equal("namespace X\n{\n    class Parser { }", code.Text);
        Assert.Equal(language, code.Language);
        var options = code.Options!;
        Assert.Equal(((double?)null, true, 1, "Parse", "lst:parse", (bool?)null), (options.FontSize, options.LineNumbers, options.FirstLine, options.Caption, options.Label, options.Wrap));
        Assert.Equal([new LineRange(2, 2)], options.Highlight);
    }

    /// <summary>
    ///     Proves that <c>start</c> numbers the lines from a given number, as it does on any fence.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFence_StartNumbersTheLines()
    {
        // Act
        var result = Parse("```cs {include=\"src/Parser.cs\" lines=\"2-3\" start=2}\n```\n", files: Parser);

        // Assert
        var code = Assert.Single(result.Document.Blocks.OfType<CodeBlock>());
        Assert.Equal(("namespace X\n{", true, 2), (code.Text, code.Options!.LineNumbers, code.Options.FirstLine));
    }

    /// <summary>
    ///     Proves that a path with <c>..</c> is relative to the folder of the including file, like the path of an image, and
    ///     that a Markdown file at the root looks in the root.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFence_PathStartsAtTheFolderOfTheMarkdown()
    {
        // Act
        var nested = Parse("```text {include=\"../shared/a.txt\"}\n```\n", "docs/deep/guide.md", files: ("docs/shared/a.txt", "from docs"));
        var root = Parse("```text {include=\"a.txt\"}\n```\n", "guide.md", files: ("a.txt", "from root"));

        // Assert
        Assert.Equal("from docs", Assert.Single(nested.Document.Blocks.OfType<CodeBlock>()).Text);
        Assert.Equal("from root", Assert.Single(root.Document.Blocks.OfType<CodeBlock>()).Text);
    }

    /// <summary>
    ///     Proves that the included file is only shown: a Markdown file that is included is a listing of its text (its
    ///     headings are not headings and its own fence with <c>include=</c> is not followed), so there is no recursion.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFence_NeverParsesTheFileAndNeverRecurses()
    {
        // Arrange
        var other = "# Not a heading\n\n```cs {include=\"Parser.cs\"}\n```\n";

        // Act
        var result = Parse("```md {include=\"other.md\"}\n```\n", "docs/guide.md", files: ("docs/other.md", other), more: ("docs/Parser.cs", "class P {}"));

        // Assert
        Assert.Empty(result.Diagnostics);
        var code = Assert.Single(result.Document.Blocks);
        Assert.Equal(other.TrimEnd('\n'), Assert.IsType<CodeBlock>(code).Text);
        Assert.Empty(result.Document.Blocks.OfType<Heading>());
    }

    /// <summary>
    ///     Proves that an include fence has no body: a body is reported at the line of the fence and ignored, and the file is
    ///     still shown.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFenceWithBody_IsReportedAndTheBodyIsIgnored()
    {
        // Act
        var result = Parse("Text.\n\n```cs {include=\"src/Parser.cs\" lines=\"1\"}\nint ignored;\n```\n", files: Parser);

        // Assert
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.IncludeProblem, "docs/guide.md", 3), (warning.Severity, warning.Code, warning.Source, warning.Line ?? 0));
        Assert.Contains("has a body; a fence with include= has none, so the body was ignored", warning.Message, StringComparison.Ordinal);
        Assert.Equal("// header", Assert.Single(result.Document.Blocks.OfType<CodeBlock>()).Text);
    }

    /// <summary>
    ///     Proves that a file that is missing or may not be read leaves the block out with a warning at the line of the fence
    ///     (an error in a strict project), an empty include is reported, and a reader with no resolver says that there are no
    ///     files.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFenceThatCannotBeRead_IsReportedAndLeftOut()
    {
        // Act
        var missing = Parse("a\n\n```cs {include=\"nope.cs\"}\n```\n");
        var strict = Parse("```cs {include=\"nope.cs\"}\n```\n", strict: true);
        var empty = Parse("```cs {include=\"\"}\n```\n");
        var source = new MarkdownSource("guide.md", "```cs {include=\"x.cs\"}\n```\n");
        var noFiles = MarkdownParser.Parse([source], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var warning = Assert.Single(missing.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.IncludeProblem, 3), (warning.Severity, warning.Code, warning.Line ?? 0));
        Assert.Equal("The file 'nope.cs' was not found (looked next to the Markdown file). The block was left out.", warning.Message);
        Assert.Empty(missing.Document.Blocks.OfType<CodeBlock>());
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict.Diagnostics).Severity);
        Assert.Contains("The fence has an empty include=; the block was left out.", Assert.Single(empty.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("there is no file scope or resource resolver", Assert.Single(noFiles.Diagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a bad <c>lines</c> shows the whole file, one that runs past the end is cut and one that chooses nothing
    ///     shows the whole file, and each is reported at the line of the fence with the range or the file named.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFenceWithBadLines_IsReportedAndShowsWhatExists()
    {
        // Act
        var bad = Parse("```cs {include=\"src/Parser.cs\" lines=\"4-2\"}\n```\n", files: Parser);
        var cut = Parse("```cs {include=\"src/Parser.cs\" lines=\"4-9\"}\n```\n", files: Parser);
        var none = Parse("```cs {include=\"src/Parser.cs\" lines=\"9\"}\n```\n", files: Parser);

        // Assert
        Assert.Equal(string.Join('\n', ParserLines), Assert.Single(bad.Document.Blocks.OfType<CodeBlock>()).Text);
        Assert.Contains("'4-2' is not a list of line numbers and ranges such as 10-40,55", Assert.Single(bad.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("The whole file is shown.", Assert.Single(bad.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Equal("    class Parser { }\n}", Assert.Single(cut.Document.Blocks.OfType<CodeBlock>()).Text);
        Assert.Contains("lines 4-9 (cut at the end of the file); the file has 5 lines.", Assert.Single(cut.Diagnostics).Message, StringComparison.Ordinal);
        Assert.Equal(string.Join('\n', ParserLines), Assert.Single(none.Document.Blocks.OfType<CodeBlock>()).Text);
        Assert.Contains("no line was chosen, so the whole file is shown.", Assert.Single(none.Diagnostics).Message, StringComparison.Ordinal);
        Assert.All(new[] { bad, cut, none }.SelectMany(r => r.Diagnostics), d => Assert.Equal(1, d.Line ?? 0));
    }

    /// <summary>
    ///     Proves that a language that the highlighter does not know is reported and the lines are shown as plain text, that a
    ///     plain-text name is known, and that a fence of that language with no <c>include=</c> is left as it always was.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFenceWithUnknownLanguage_IsReportedAndPlainFencesAreUnchanged()
    {
        // Act
        var unknown = Parse("```klingon {include=\"src/Parser.cs\"}\n```\n", files: Parser);
        var text = Parse("```text {include=\"src/Parser.cs\"}\n```\n", files: Parser);
        var plain = Parse("```klingon\nqapla\n```\n", files: Parser);

        // Assert
        var warning = Assert.Single(unknown.Diagnostics);
        Assert.Equal(DiagnosticCodes.IncludeProblem, warning.Code);
        Assert.Contains("The language 'klingon' of the fence that includes 'src/Parser.cs' is not one that PrintMark highlights", warning.Message, StringComparison.Ordinal);
        Assert.Equal("klingon", Assert.Single(unknown.Document.Blocks.OfType<CodeBlock>()).Language);
        Assert.Empty(text.Diagnostics);
        Assert.Empty(plain.Diagnostics);
        Assert.Equal("qapla", Assert.Single(plain.Document.Blocks.OfType<CodeBlock>()).Text);
    }

    /// <summary>
    ///     Proves that an include fence inside a list item and a block quotation is handled like one at the top level, and that
    ///     a diagram fence with <c>include=</c> is a listing, never a picture.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_IncludeFence_InsideContainersAndOnDiagramFences_IsAListing()
    {
        // Act
        var result = Parse("- item\n\n  ```cs {include=\"src/Parser.cs\" lines=\"1\"}\n  ```\n\n```mermaid {include=\"src/Parser.cs\" lines=\"2\"}\n```\n", files: Parser);

        // Assert
        Assert.Empty(result.Document.Blocks.OfType<FigureBlock>());
        var list = Assert.IsType<ListBlock>(result.Document.Blocks[0]);
        Assert.Equal("// header", Assert.Single(list.Items[0].Blocks.OfType<CodeBlock>()).Text);
        Assert.Equal("namespace X", Assert.IsType<CodeBlock>(result.Document.Blocks[1]).Text);
    }

    /// <summary>
    ///     Proves that a source with listing content makes one code block (and none of its text is parsed as Markdown: no
    ///     heading, no front matter), and that a source with figure content makes one figure with the caption and label.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_TypedSources_AreOneBlockAndNothingIsParsedAsMarkdown()
    {
        // Arrange
        var picture = new PictureRef("flow.mmd", null, ".mmd", null, null, null);
        var sources = new[]
        {
            new MarkdownSource("intro.md", "# Intro\n"),
            new MarkdownSource("conf.yaml", "---\ntitle: Not front matter\n---\n# not a heading\n") { Content = new ListingContent("---\ntitle: Not front matter\n---\n# not a heading", "yaml", 1, new CodeOptions(null, false, 1, [], null, "Conf", "lst:conf")) },
            new MarkdownSource("diagrams/flow.mmd", string.Empty) { Content = new FigureContent(picture, "The flow", "Flow", "fig:flow") }
        };

        // Act
        var result = MarkdownParser.Parse(sources, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(result.Diagnostics);
        Assert.Equal(["intro.md", "conf.yaml", "diagrams/flow.mmd"], result.Document.SourceNames);
        Assert.Empty(result.FrontMatter);
        Assert.Single(result.Document.Blocks.OfType<Heading>());
        var code = Assert.Single(result.Document.Blocks.OfType<CodeBlock>());
        Assert.Equal(("conf.yaml", "yaml", "Conf", "lst:conf"), (code.SourceName, code.Language, code.Options!.Caption, code.Options.Label));
        var figure = Assert.Single(result.Document.Blocks.OfType<FigureBlock>());
        Assert.Equal(("diagrams/flow.mmd", "The flow", "Flow", "fig:flow"), (figure.SourceName, figure.Alt, InlineText.ToPlainText(figure.Caption), figure.Label));
        Assert.Same(picture, figure.Picture);
        Assert.Null(figure.Fallback);
    }
}
