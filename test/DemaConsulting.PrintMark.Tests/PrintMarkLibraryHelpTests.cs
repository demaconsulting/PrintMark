using DemaConsulting.FileScope;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.PrintMark.Help;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests that prove the help cards of the library through the public API only: the catalog teaches the
///     projects, the Markdown, and the diagnostics, a host composes the cards with its own, the complete examples compile
///     through the public compiler, and the numbers that the cards state are the numbers of the code.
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
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true });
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
