using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PrintMark.Help;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     Unit tests for the PrintMarkHelp unit that prove the complete examples of the library cards: every card that shows
///     files compiles as a project (strict mode) without an error or a warning, the examples are complete and
///     deterministic, and the harness itself reports a defective example.
/// </summary>
public class PrintMarkHelpExampleTests
{
    /// <summary>
    ///     The fixed creation date of every compilation of an example, so that the bytes do not depend on the clock.
    /// </summary>
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     The result of building the example files of one card.
    /// </summary>
    /// <param name="Diagnostics">The diagnostics of the load followed by those of the compilation.</param>
    /// <param name="Compiled">Whether the project was compiled (the load had no error).</param>
    /// <param name="PageCount">The number of pages, or 0 when nothing was compiled.</param>
    /// <param name="Pdf">The bytes of the PDF file, or an empty array when nothing was compiled.</param>
    internal sealed record ExampleBuild(IReadOnlyList<Diagnostic> Diagnostics, bool Compiled, int PageCount, byte[] Pdf);

    /// <summary>
    ///     Gets the ids of the library cards that have at least one <c>source</c> example; the data of the theories.
    /// </summary>
    /// <returns>One row for each card id.</returns>
    public static TheoryData<string> CardsWithSourceExamples()
    {
        var data = new TheoryData<string>();
        foreach (var card in PrintMarkHelp.Catalog.Cards.Where(HasSourceExample))
        {
            data.Add(card.Id);
        }

        return data;
    }

    /// <summary>
    ///     Saves the source examples of a card to a scratch folder and compiles them the way a user would: a project file
    ///     (<c>printmark.yaml</c>, or a Pandoc <c>definition.yaml</c>) is loaded as the project, otherwise the Markdown
    ///     files are loaded in the order of the examples. Strict mode is on and the creation date is fixed.
    /// </summary>
    /// <param name="card">The card whose source examples are built.</param>
    /// <returns>The diagnostics and the result of the compilation.</returns>
    internal static ExampleBuild Build(HelpCard card)
    {
        using var scratch = ScratchDirectory.Create("printmark_help_");

        // Save the source examples the way the tool tests save them: LF line endings, one trailing line feed, UTF-8
        // without a byte order mark, and the folders of the file names created
        var files = Save(card, scratch.Path);

        using var scope = Scope.Trusted(scratch.Path);
        var overrides = new ProjectOverrides { Strict = true };
        var entry = files.FirstOrDefault(f => f == "printmark.yaml") ?? files.FirstOrDefault(f => f == "definition.yaml");
        var project = entry is not null
            ? PrintMarkProject.Load(scope, entry, overrides)
            : PrintMarkProject.LoadFiles(scope, [.. files.Where(IsMarkdown)], overrides);
        if (project.HasErrors)
        {
            return new ExampleBuild(project.Diagnostics, false, 0, []);
        }

        var compiler = new PrintMarkCompiler(new CompileOptions { CreationDate = FixedDate });
        var pdf = compiler.Compile(project, out var result);
        return new ExampleBuild(result.Diagnostics, true, result.PageCount, pdf);
    }

    /// <summary>
    ///     Saves the source examples of a card into a folder, in the order of the examples; a later example with the same
    ///     file name replaces an earlier one. The file names are relative paths that HelpCards has already checked (no
    ///     drive, no <c>..</c>), and the test checks again that every path stays inside the folder.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <param name="directory">The folder to write to.</param>
    /// <returns>The file names that were written, in order.</returns>
    private static List<string> Save(HelpCard card, string directory)
    {
        var root = Path.GetFullPath(directory);
        var names = new List<string>();
        foreach (var example in card.Examples.Where(e => e.Kind == HelpExample.SourceKind))
        {
            var path = Path.GetFullPath(Path.Join(root, example.FileName));
            Assert.StartsWith(root, path, StringComparison.Ordinal);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, example.Content + "\n", new UTF8Encoding(false));
            names.Add(example.FileName!);
        }

        return names;
    }

    /// <summary>
    ///     Builds the source examples of an in-memory card, for the tests of the harness.
    /// </summary>
    /// <param name="files">The files of a help source, with the card under test as <c>card.md</c>.</param>
    /// <returns>The result of building the card.</returns>
    private static ExampleBuild BuildInMemory(Dictionary<string, string> files)
    {
        files["_source.md"] = "---\nname: probe\nschema: 2\n---\n";
        var catalog = HelpCatalog.Create(builder => builder.AddSource(HelpSource.FromFiles(files, "probe")));
        return Build(catalog.Find("card")!);
    }

    /// <summary>
    ///     Gets a value that tells whether a card has an example of the kind <c>source</c>.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns><see langword="true"/> when it has one.</returns>
    private static bool HasSourceExample(HelpCard card) =>
        card.Examples.Any(e => e.Kind == HelpExample.SourceKind);

    /// <summary>
    ///     Gets a value that tells whether a saved file is a Markdown document of an example.
    /// </summary>
    /// <param name="name">The saved file name.</param>
    /// <returns><see langword="true"/> for <c>.md</c>, <c>.markdown</c>, and <c>.txt</c> files.</returns>
    private static bool IsMarkdown(string name) =>
        name.EndsWith(".md", StringComparison.Ordinal)
        || name.EndsWith(".markdown", StringComparison.Ordinal)
        || name.EndsWith(".txt", StringComparison.Ordinal);

    /// <summary>
    ///     Test that the complete examples of a card compile in strict mode with no error and no warning.
    /// </summary>
    /// <param name="cardId">The id of the card.</param>
    [Theory]
    [MemberData(nameof(CardsWithSourceExamples))]
    public void PrintMarkHelp_SourceExamples_CompileWithoutErrorsOrWarnings(string cardId)
    {
        // Arrange: the card and the project that its source examples form
        var card = PrintMarkHelp.Catalog.Find(cardId)!;

        // Act: save the examples and compile them in strict mode
        var build = Build(card);

        // Assert: the project loaded and compiled, made at least one page, and reported nothing above information
        var problems = string.Join("; ", build.Diagnostics
            .Where(d => d.Severity != DiagnosticSeverity.Info)
            .Select(d => $"{d.Severity} {d.Code} {d.Source}:{d.Line}: {d.Message}"));
        Assert.True(build.Compiled, $"Card '{cardId}' did not load: {problems}");
        Assert.True(string.IsNullOrEmpty(problems), $"Card '{cardId}' reports problems: {problems}");
        Assert.True(build.PageCount >= 1, $"Card '{cardId}' made no page.");
        Assert.True(build.Pdf.Length > 0);
        Assert.All(build.Diagnostics, d => Assert.True(DiagnosticCatalog.Contains(d.Code), $"Card '{cardId}' reports {d.Code}, which is not in the catalog."));
    }

    /// <summary>
    ///     Test that every source example is a complete file: it names the file it is saved as, the names are unique in a
    ///     card, and every YAML example is read by the YAML reader of the library without a problem.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_SourceExamples_AreComplete()
    {
        // Arrange: every source example of every library card
        var examples = PrintMarkHelp.Catalog.Cards
            .SelectMany(card => card.Examples.Where(e => e.Kind == HelpExample.SourceKind).Select(e => (card, e)))
            .ToList();

        // Act and assert: each has a file name and content, the names are unique per card, and YAML parses
        Assert.NotEmpty(examples);
        foreach (var (card, example) in examples)
        {
            Assert.False(string.IsNullOrWhiteSpace(example.FileName), $"{card.Id}#{example.Name} has no file name.");
            Assert.False(string.IsNullOrWhiteSpace(example.Content), $"{card.Id}#{example.Name} has no content.");
        }

        foreach (var card in examples.Select(x => x.card).Distinct())
        {
            var names = card.Examples.Where(e => e.Kind == HelpExample.SourceKind).Select(e => e.FileName).ToList();
            Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
        }

        foreach (var (card, example) in examples.Where(x => x.e.FileName!.EndsWith(".yaml", StringComparison.Ordinal)))
        {
            var diagnostics = new List<Diagnostic>();
            var root = YamlReader.Read(example.Content, example.FileName!, diagnostics);
            Assert.NotNull(root);
            Assert.True(
                diagnostics.Count == 0,
                $"{card.Id}#{example.Name} is not valid YAML: {string.Join("; ", diagnostics.Select(d => d.Message))}");
        }
    }

    /// <summary>
    ///     Test that the harness reports a defective example: a project with a wrong version, a document with raw HTML, and
    ///     a document with an unknown span class (the negative controls of the compile theory).
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ExampleHarness_DefectiveExamples_AreReported()
    {
        // Arrange: cards whose examples are wrong in three different ways
        var wrongVersion = new Dictionary<string, string>
        {
            ["card.md"] = Card("printmark.yaml", "printmark: 2", "files: [a.markdown]"),
        };
        var rawHtml = new Dictionary<string, string>
        {
            ["card.md"] = Card("a.markdown", "# T", "", "<div>raw</div>"),
        };
        var unknownSpan = new Dictionary<string, string>
        {
            ["card.md"] = Card("a.markdown", "# T", "", "[x]{.nope} text"),
        };

        // Act: build each defective card
        var versionBuild = BuildInMemory(wrongVersion);
        var htmlBuild = BuildInMemory(rawHtml);
        var spanBuild = BuildInMemory(unknownSpan);

        // Assert: the version is an error that stops the compilation, and the other two are warnings that the theory
        // would reject (it accepts nothing above information)
        Assert.False(versionBuild.Compiled);
        Assert.Contains(versionBuild.Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.ProjectFileProblem);
        Assert.True(htmlBuild.Compiled);
        Assert.Contains(htmlBuild.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning && d.Code == DiagnosticCodes.UnsupportedHtmlBlock);
        Assert.True(spanBuild.Compiled);
        Assert.Contains(spanBuild.Diagnostics, d => d.Severity == DiagnosticSeverity.Warning && d.Code == DiagnosticCodes.SpanClassUnknown);
        Assert.All(
            versionBuild.Diagnostics.Concat(htmlBuild.Diagnostics).Concat(spanBuild.Diagnostics),
            d => Assert.True(DiagnosticCatalog.Contains(d.Code), $"{d.Code} is not in the catalog."));
    }

    /// <summary>
    ///     Test that building the same card twice gives the same bytes.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_SourceExamples_CompileDeterministically()
    {
        // Arrange: a card with a project, a theme, and a document
        var card = PrintMarkHelp.Catalog.Find("metadata/fields")!;

        // Act: build it twice
        var first = Build(card);
        var second = Build(card);

        // Assert: the files are identical
        Assert.True(first.Compiled);
        Assert.Equal(first.Pdf, second.Pdf);
    }

    /// <summary>
    ///     Writes the text of a one-example card for the harness tests.
    /// </summary>
    /// <param name="saveAs">The file name that the example is saved as.</param>
    /// <param name="lines">The lines of the content of the example.</param>
    /// <returns>The card file.</returns>
    private static string Card(string saveAs, params string[] lines) =>
        "---\ntitle: Probe\nsummary: A probe.\nexamples:\n  - name: file\n    kind: source\n    language: text\n"
        + $"    save-as: {saveAs}\n    description: A file.\n    content: |\n"
        + string.Concat(lines.Select(line => $"      {line}\n"))
        + "---\nBody.\n";
}
