using DemaConsulting.FileScope;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PrintMark.Help;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests that prove the help cards of the library through the public API only: the catalog teaches the
///     projects, the Markdown, and the diagnostics, the cards pass validation, a host composes the cards with its own, the
///     complete examples compile through the public compiler, the codes that the compiler reports are documented, and the
///     numbers that the cards state are the numbers of the code.
/// </summary>
public class PrintMarkLibraryHelpTests
{
    /// <summary>
    ///     Test that a host can learn how to write a project, the Markdown, and the diagnostics from the catalog.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_Catalog_TeachesProjectsMarkdownAndDiagnostics()
    {
        // Arrange: the catalog of the library cards
        var catalog = PrintMarkHelp.Catalog;

        // Act: find the cards that a person would read first
        var project = catalog.Find("project");
        var tables = catalog.Find("markdown/tables");
        var codes = catalog.Find("errors/codes");
        var fields = catalog.Find("metadata/fields");

        // Assert: the cards exist, carry the facts that matter, and the tree is reachable from the roots
        Assert.NotNull(project);
        Assert.Contains("printmark: 1", project.Body, StringComparison.Ordinal);
        Assert.NotNull(tables);
        Assert.Contains("Table:", tables.Body, StringComparison.Ordinal);
        Assert.NotNull(codes);
        Assert.Contains("PM0036", codes.Body, StringComparison.Ordinal);
        Assert.NotNull(fields);
        Assert.Contains("physical-page", fields.Body, StringComparison.Ordinal);
        Assert.Equal(PrintMarkHelp.RootIds, catalog.Roots.Select(card => card.Id));
        Assert.Contains(project.ChildIds, id => id == "project/schema");
        Assert.Contains(HelpTags.Hosting, catalog.Find("errors")!.Tags);
    }

    /// <summary>
    ///     Test that a host composes the library cards with a source of its own, and that a view by tags hides what the host
    ///     does not offer.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_HostCatalog_ComposesLibraryAndHostCards()
    {
        // Arrange: a host source with one card that links to a library card
        var host = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: editor\nschema: 2\n---\nAn editor.\n",
                ["shortcuts.md"] =
                    "---\ntitle: Shortcuts\nsummary: Keys of the editor.\ntags:\n  - hosting\n---\nSee [[markdown]] for the syntax.\n",
            },
            "editor").Imports(PrintMarkHelp.Source);

        // Act: compose, and take the view of a host that has nothing to do with hosting
        var catalog = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(host));
        var authoring = catalog.Filter([HelpTags.Authoring], [HelpTags.Hosting]);

        // Assert: both sets of cards are in the catalog, and the view leaves out the cards that are tagged for hosting
        Assert.NotNull(catalog.Find("shortcuts"));
        Assert.NotNull(catalog.Find("markdown/spans"));
        Assert.Null(authoring.Find("shortcuts"));
        Assert.Null(authoring.Find("errors"));
        Assert.NotNull(authoring.Find("markdown/spans"));
    }

    /// <summary>
    ///     Test that the project of a card compiles end to end through the public loader and compiler, with no diagnostic
    ///     above information, and that the PDF file has pages and the title of the project.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_Examples_CompileThroughThePublicCompiler()
    {
        // Arrange: save the source examples of the project card, which has a project file and two chapters
        var card = PrintMarkHelp.Catalog.Find("project")!;
        using var scratch = ScratchDirectory.Create("printmark_help_system_");
        foreach (var example in card.Examples.Where(e => e.Kind == HelpExample.SourceKind))
        {
            var path = Path.Join(scratch.Path, example.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, example.Content + "\n");
        }

        // Act: load the project strictly and compile it to bytes
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);
        var pdf = new PrintMarkCompiler().Compile(project, out var result);

        // Assert: nothing but information was reported, and the PDF file is made of at least a contents page and chapters
        Assert.False(project.HasErrors);
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.True(result.PageCount >= 3);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdf, 0, 5), StringComparison.Ordinal);
        Assert.EndsWith("Garden Notes-1.0.pdf", project.ResolvedOutputPath, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the cards of the library pass the validation of HelpCards with warnings as errors, through the public
    ///     builder configuration that a host applies, and that every tag of every card belongs to the closed vocabulary.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_Cards_PassValidationWithTheClosedTagVocabulary()
    {
        // Act: validate the composition that a host creates, and read the tags of every card
        var problems = HelpCardValidator.Validate(
            builder => PrintMarkHelp.Configure(builder).ExpectedRoots(PrintMarkHelp.RootIds),
            new HelpValidationOptions { WarningsAreErrors = true });

        // Assert: no problem of any severity, every card has a scope tag, and no tag is outside the vocabulary
        Assert.Empty(problems);
        Assert.All(PrintMarkHelp.Catalog.Cards, card =>
        {
            Assert.Contains(card.Tags, tag => HelpTags.ScopeTags.Contains(tag));
            Assert.All(card.Tags, tag => Assert.Contains(tag, HelpTags.All));
        });
    }

    /// <summary>
    ///     Test that every card that shows files compiles in strict mode through the public loader and compiler, with no
    ///     diagnostic above information and at least one page.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_Examples_EveryCardCompilesStrictlyThroughThePublicCompiler()
    {
        // Arrange: the cards that have files to show
        var cards = PrintMarkHelp.Catalog.Cards
            .Where(card => card.Examples.Any(e => e.Kind == HelpExample.SourceKind))
            .ToList();
        var failures = new List<string>();

        // Act: save the files of each card, load them as a user would, and compile
        foreach (var card in cards)
        {
            using var scratch = ScratchDirectory.Create("printmark_help_system_");
            var names = new List<string>();
            foreach (var example in card.Examples.Where(e => e.Kind == HelpExample.SourceKind))
            {
                var path = Path.Join(scratch.Path, example.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, example.Content + "\n");
                names.Add(example.FileName!);
            }

            using var scope = Scope.Trusted(scratch.Path);
            var overrides = new ProjectOverrides { Strict = true };
            var entry = names.FirstOrDefault(n => n is "printmark.yaml" or "definition.yaml");
            var project = entry is not null
                ? PrintMarkProject.Load(scope, entry, overrides, TestContext.Current.CancellationToken)
                : PrintMarkProject.LoadFiles(
                    scope,
                    [.. names.Where(n => n.EndsWith(".md", StringComparison.Ordinal) || n.EndsWith(".markdown", StringComparison.Ordinal))],
                    overrides, TestContext.Current.CancellationToken);
            if (project.HasErrors)
            {
                failures.Add($"{card.Id}: {string.Join("; ", project.Diagnostics.Select(d => d.Message))}");
                continue;
            }

            new PrintMarkCompiler().Compile(project, out var result);
            if (result.Diagnostics.Any(d => d.Severity != DiagnosticSeverity.Info) || result.PageCount < 1)
            {
                failures.Add($"{card.Id}: {string.Join("; ", result.Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Info).Select(d => $"{d.Code} {d.Message}"))}");
            }
        }

        // Assert: there are cards to check, and every one compiled cleanly
        Assert.NotEmpty(cards);
        Assert.Empty(failures);
    }

    /// <summary>
    ///     Test that the diagnostic codes that the public loader and compiler report for a project with several kinds of
    ///     problem are all documented in the card of the codes.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_Codes_ReportedDiagnosticsAreDocumented()
    {
        // Arrange: a project with an unknown key and a document with raw HTML, an unknown span class, and a link to a
        // heading that does not exist
        using var scratch = ScratchDirectory.Create("printmark_help_codes_");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), "printmark: 1\nbogus: 1\nfiles: [a.md]\n");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Title\n\n<div>raw</div>\n\n[x]{.nope} text\n\n[go](#nowhere)\n");

        // Act: load and compile without strict mode, and collect the codes that were reported
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        new PrintMarkCompiler().Compile(project, out var result);
        var codes = project.Diagnostics.Concat(result.Diagnostics).Select(d => d.Code).Distinct().Order(StringComparer.Ordinal).ToList();

        // Assert: the problems were reported, and every reported code is named in the card of the codes
        var card = PrintMarkHelp.Catalog.Find("errors/codes")!.Body;
        Assert.True(codes.Count >= 4, $"Only {string.Join(", ", codes)} were reported.");
        Assert.All(codes, code => Assert.Contains(code, card, StringComparison.Ordinal));
    }
    /// <summary>
    ///     Test that the cards of the theme tree document every section of a theme file through the public API: the sections
    ///     that the card <c>theme</c> lists are all used at the root of an example theme of one of the theme cards, and the
    ///     example files of every theme card compile strictly, so that a theme can be written from the help alone.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_ThemeCards_ExampleThemesCompileAndNameEveryRootSection()
    {
        // Arrange: the sections that the card of the themes lists, and the cards that show themes: the theme cards, the cards
        // of the signatories and the revisions, and the one of the navigation
        var catalog = PrintMarkHelp.Catalog;
        var root = catalog.Find("theme")!;
        string[] sections =
        [
            "extends", "name", "palette", "fonts", "constants", "typography", "heading-numbers", "navigation", "signatories",
            "revisions", "styles", "defaults", "page-templates"
        ];
        var cards = new List<HelpCard> { root };
        cards.AddRange(root.ChildIds.Select(id => catalog.Find(id)!));
        cards.AddRange(new[] { "signatures", "revisions", "navigation" }.Select(id => catalog.Find(id)!));

        // Act: read the root keys of every example theme (a source example or a snippet), and compile the files of each card
        var rootKeys = cards
            .SelectMany(card => card.Examples)
            .Where(e => e.Kind is HelpExample.SourceKind or HelpExample.SnippetKind
                && e.Content.StartsWith("printmark-theme:", StringComparison.Ordinal))
            .SelectMany(e => e.Content.Split('\n').Where(line => line.Length > 0 && char.IsLetter(line[0])))
            .Select(line => line[..line.IndexOf(':', StringComparison.Ordinal)])
            .ToHashSet(StringComparer.Ordinal);
        var failures = cards
            .Where(card => card.Examples.Any(e => e.Kind == HelpExample.SourceKind))
            .Select(card => (card.Id, Problems: CompileStrictly(card)))
            .Where(result => result.Problems.Length > 0)
            .Select(result => $"{result.Id}: {result.Problems}")
            .ToList();

        // Assert: the card of the themes names every section, an example theme uses every section, and every card compiles
        Assert.True(root.ChildIds.Count >= 13, "The theme card lists its subtopics.");
        Assert.All(sections, section => Assert.Contains($"`{section}`", root.Body, StringComparison.Ordinal));
        Assert.Empty(sections.Except(rootKeys));
        Assert.Empty(failures);
    }

    /// <summary>
    ///     Compiles the source examples of a card strictly through the public loader and compiler.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns>The problems that the load or the compilation reported, or an empty text when there are none.</returns>
    private static string CompileStrictly(HelpCard card)
    {
        using var scratch = ScratchDirectory.Create("printmark_help_themes_");
        var names = new List<string>();
        foreach (var example in card.Examples.Where(e => e.Kind == HelpExample.SourceKind))
        {
            var path = Path.Join(scratch.Path, example.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, example.Content + "\n");
            names.Add(example.FileName!);
        }

        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
        if (project.HasErrors)
        {
            return string.Join("; ", project.Diagnostics.Select(d => d.Message));
        }

        new PrintMarkCompiler().Compile(project, out var result);
        return string.Join("; ", result.Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Info).Select(d => $"{d.Code} {d.Message}"));
    }

    /// <summary>
    ///     Test that the cards state the values of the code: the version line of a project, the PDF/A levels, the last code
    ///     of the table, and the limits of the YAML reader, which come from the constants through the tokens.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Help_Cards_StateTheCodeValues()
    {
        // Arrange: the cards that state the values
        var catalog = PrintMarkHelp.Catalog;
        var schema = catalog.Find("project/schema")!.Body;
        var limits = catalog.Find("limits")!.Body;

        // Act and assert: the project card states the version line, the schema card the PDF/A levels, and both name the
        // limits of the YAML reader (1 MiB of text, 32 levels, 50000 nodes)
        Assert.Contains("printmark: 1", catalog.Find("project")!.Body, StringComparison.Ordinal);
        Assert.Contains("`a3u`", schema, StringComparison.Ordinal);
        Assert.Contains("PM0036", catalog.Find("errors/codes")!.Body, StringComparison.Ordinal);
        Assert.Contains("1048576 characters", schema, StringComparison.Ordinal);
        Assert.Contains("32 levels", schema, StringComparison.Ordinal);
        Assert.Contains("50000 nodes", schema, StringComparison.Ordinal);
        Assert.Contains("1048576 characters", limits, StringComparison.Ordinal);
    }
}
