using System.Globalization;
using System.Text.Json;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Composition;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PrintMark.Help;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     Unit tests for the PrintMarkHelp unit: the source, the catalog, the roots, the tag vocabulary, the tokens, the
///     structure and the links of the cards, the composition with the cards of a host, and the quality rules that the
///     cards must pass.
/// </summary>
public class PrintMarkHelpTests
{
    /// <summary>
    ///     The cards that have no complete file to show: the tables of codes and limits are explained in the card itself.
    /// </summary>
    private static readonly string[] CardsWithoutSourceExamples = ["errors/codes", "limits"];

    /// <summary>
    ///     Gets the validation options that the shipped cards must pass: limits for the size of cards, summaries, and lines,
    ///     warnings as errors, and the rule that forbids command-line text.
    /// </summary>
    /// <returns>The options.</returns>
    internal static HelpValidationOptions StrictOptions() => new()
    {
        MaxCardChars = 6000,
        MaxRootIndexChars = 3500,
        MaxSummaryChars = 100,
        MaxRootSummaryChars = 80,
        MaxLineLength = 120,
        MaxFenceLineLength = 120,
        WarningsAreErrors = true,
        Rules = [new NoCommandLineTextRule()]
    };

    /// <summary>
    ///     Gets the filters of the view tests: a theory row is the tag to include and the tag to exclude, each possibly
    ///     empty for none.
    /// </summary>
    /// <returns>One row for each filter.</returns>
    public static TheoryData<string, string> Filters() => new()
    {
        { HelpTags.Markdown, string.Empty },
        { string.Empty, HelpTags.Hosting },
        { string.Empty, HelpTags.FileAccess },
        { HelpTags.Project, HelpTags.Diagnostics },
    };

    /// <summary>
    ///     Test that the source loads the embedded cards and carries the name that links from other sources use.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Source_LoadsEmbeddedCardsAndNamesTheSource()
    {
        // Act: build a catalog of the source alone
        var catalog = HelpCatalog.Create(builder => builder.AddSource(PrintMarkHelp.Source));

        // Assert: the cards are there and say which source they come from
        Assert.Equal("printmark-library", PrintMarkHelp.SourceName);
        Assert.NotEmpty(catalog.Cards);
        Assert.All(catalog.Cards, card => Assert.Equal(PrintMarkHelp.SourceName, card.SourceName));
        Assert.NotNull(catalog.Find("project"));
    }

    /// <summary>
    ///     Test that the catalog has exactly the root cards of <see cref="PrintMarkHelp.RootIds"/>, in that order, and that
    ///     the <c>_source.md</c> lists the same roots as its children.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Catalog_HasTheRootsInOrder()
    {
        // Arrange: the children that the source file of the cards lists
        var assembly = typeof(PrintMarkHelp).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n == "DemaConsulting.PrintMark.Help/_source.md");
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        var lines = reader.ReadToEnd().Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var start = lines.IndexOf("children:") + 1;
        var children = lines.Skip(start).TakeWhile(line => line.StartsWith("  - ", StringComparison.Ordinal))
            .Select(line => line[4..]).ToList();

        // Act: read the roots of the catalog
        var roots = PrintMarkHelp.Catalog.Roots.Select(card => card.Id).ToList();

        // Assert: the roots, the constant, and the source file agree
        Assert.Equal(PrintMarkHelp.RootIds, roots);
        Assert.Equal(PrintMarkHelp.RootIds, children);
        Assert.Equal(PrintMarkHelp.RootIds.Count, PrintMarkHelp.RootIds.Distinct().Count());
    }

    /// <summary>
    ///     Test that the catalog is built once, is the same instance on every call, and may be read from several threads.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Catalog_IsThreadSafeAndTheSameInstance()
    {
        // Act: read the property from many threads at once
        var catalogs = new HelpCatalog[16];
        Parallel.For(0, catalogs.Length, i => catalogs[i] = PrintMarkHelp.Catalog);

        // Assert: every thread got the one instance
        Assert.All(catalogs, catalog => Assert.Same(PrintMarkHelp.Catalog, catalog));
    }

    /// <summary>
    ///     Test that <see cref="PrintMarkHelp.Configure"/> closes the tag vocabulary and requires a scope tag, as proven by a
    ///     host card that breaks each rule.
    /// </summary>
    /// <param name="tags">The front matter lines of the tags of the host card.</param>
    /// <param name="rule">The rule that the catalog must report.</param>
    [Theory]
    [InlineData("tags:\n  - authoring\n  - invented\n", "tag-unknown")]
    [InlineData("tags:\n  - markdown\n", "tag-required")]
    public void PrintMarkHelp_Configure_AppliesTheTagVocabulary(string tags, string rule)
    {
        // Arrange: a host source with one card whose tags break the vocabulary
        var host = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: host\nschema: 2\n---\n",
                ["extra.md"] = $"---\ntitle: Extra\nsummary: An extra card.\n{tags}---\nBody.\n",
            },
            "host");

        // Act: compose the library with the host
        var exception = Assert.Throws<HelpCatalogException>(
            () => HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(host)));

        // Assert: the vocabulary rule that the card breaks is reported
        Assert.Contains(exception.Problems, p => p.RuleId == rule && p.SourceName == "host");
    }

    /// <summary>
    ///     Test that <see cref="PrintMarkHelp.Configure"/> rejects a null builder and returns the builder it was given.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Configure_NullBuilder_Throws()
    {
        // Act and assert: a null builder is rejected with the name of the parameter
        var exception = Assert.Throws<ArgumentNullException>(() => PrintMarkHelp.Configure(null!));
        Assert.Equal("builder", exception.ParamName);

        // Act and assert: the builder of a catalog is returned, so a host can go on
        HelpCatalogBuilder? returned = null;
        HelpCatalog.Create(builder => returned = PrintMarkHelp.Configure(builder).ExpectedRoots(PrintMarkHelp.RootIds));
        Assert.NotNull(returned);
    }

    /// <summary>
    ///     Test that the tokens are the live constants of the code, formatted without separators, and that the limits card
    ///     prints them.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Tokens_AreTheCodeConstants()
    {
        // Arrange: the expected value of every token, written from the constants themselves
        var expected = new Dictionary<string, string>
        {
            ["yamlMaxChars"] = YamlReader.MaxTextLength.ToString(CultureInfo.InvariantCulture),
            ["yamlMaxDepth"] = YamlReader.MaxDepth.ToString(CultureInfo.InvariantCulture),
            ["yamlMaxNodes"] = YamlReader.MaxNodes.ToString(CultureInfo.InvariantCulture),
            ["maxExtendsDepth"] = ThemeLayers.MaxExtendsDepth.ToString(CultureInfo.InvariantCulture),
            ["nestingDepth"] = MarkdownParser.MaxNestingDepth.ToString(CultureInfo.InvariantCulture),
            ["codeMinSize"] = BlockLayouter.SmallestShrunkSize.ToString(CultureInfo.InvariantCulture),
            ["maxRasterPixels"] = ImageLibrary.MaxDecodedPixels.ToString(CultureInfo.InvariantCulture),
            ["maxVectorPixels"] = ImageLibrary.MaxVectorPixels.ToString(CultureInfo.InvariantCulture),
            ["maxRoman"] = PageNumbering.MaximumRoman.ToString(CultureInfo.InvariantCulture),
            ["maxSignatoryRows"] = ThemeBinder.MaxSignatoryRows.ToString(CultureInfo.InvariantCulture),
            ["maxTocPasses"] = LayoutOptions.Default.MaxTocPasses.ToString(CultureInfo.InvariantCulture),
        };

        // Act: render the limits card, where the tokens are used
        var body = PrintMarkHelp.Catalog.Find("limits")!.Body;

        // Assert: the tokens are exactly the expected ones, the numbers have no separators, and the card shows each number
        Assert.Equal(expected.OrderBy(p => p.Key, StringComparer.Ordinal), PrintMarkHelp.Tokens.OrderBy(p => p.Key, StringComparer.Ordinal));
        Assert.Equal("1048576", PrintMarkHelp.Tokens["yamlMaxChars"]);
        Assert.Equal("40000000", PrintMarkHelp.Tokens["maxRasterPixels"]);
        Assert.All(expected.Values, value => Assert.Contains(value, body, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that every card can be found by its id and renders as text, Markdown, and JSON.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Catalog_EveryCardResolvesByItsPathAndRendersAsTextAndJson()
    {
        // Act and assert: each card is found by its id, and every format works
        foreach (var card in PrintMarkHelp.Catalog.Cards)
        {
            Assert.Same(card, PrintMarkHelp.Catalog.Find(card.Id));
            var text = PrintMarkHelp.Catalog.Render(card);
            Assert.Contains(card.Title, text, StringComparison.Ordinal);
            var markdown = PrintMarkHelp.Catalog.Render(card, new HelpRenderOptions { Format = HelpFormat.Markdown });
            Assert.Contains(card.Title, markdown, StringComparison.Ordinal);
            var json = PrintMarkHelp.Catalog.Render(card, new HelpRenderOptions { Format = HelpFormat.Json });
            using var document = JsonDocument.Parse(json);
            Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        }
    }

    /// <summary>
    ///     Test the structure of the card tree and its links: parents, children, see-also, the area and scope tags, the
    ///     examples, and the absence of command examples.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_Catalog_StructureAndLinks()
    {
        // Arrange: every card of the library
        var catalog = PrintMarkHelp.Catalog;
        var cards = catalog.Cards;

        // Assert: ids are unique, a card is found, its parent and children exist, and see-also resolves
        Assert.Equal(cards.Count, cards.Select(card => card.Id).Distinct().Count());
        foreach (var card in cards)
        {
            if (card.ParentId is not null)
            {
                Assert.NotNull(catalog.Find(card.ParentId));
                Assert.StartsWith(card.ParentId + "/", card.Id, StringComparison.Ordinal);
            }

            Assert.All(card.ChildIds, child => Assert.NotNull(catalog.Find(child)));
            Assert.Equal(card.SeeAlsoIds.Count, catalog.GetSeeAlso(card).Count);

            // A card with children lists each of them on its own page
            var page = catalog.Render(card);
            Assert.All(card.ChildIds, child => Assert.Contains(child, page, StringComparison.Ordinal));

            // Every card has a scope tag, and every card of a tree has the area tag of its root (a root has its own)
            Assert.Contains(card.Tags, tag => HelpTags.ScopeTags.Contains(tag));
            Assert.All(card.Tags, tag => Assert.Contains(tag, HelpTags.All));
            Assert.DoesNotContain(card.Examples, example => example.Kind == HelpExample.CommandKind);
            if (!CardsWithoutSourceExamples.Contains(card.Id))
            {
                Assert.Contains(card.Examples, example => example.Kind == HelpExample.SourceKind);
            }
        }

        // Assert: the trees of the area roots carry the area tag of their root
        foreach (var area in new[] { "project", "markdown", "theme" })
        {
            Assert.Contains(area, catalog.Find(area)!.Tags);
            Assert.All(
                cards.Where(card => card.Id.StartsWith(area + "/", StringComparison.Ordinal)),
                card => Assert.Contains(area, card.Tags));
        }

        // Assert: every tag of the vocabulary is used
        var used = cards.SelectMany(card => card.Tags).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(HelpTags.All.Except(used));
    }

    /// <summary>
    ///     Test that a view of the catalog never shows a card whose see-also entry or link points at a hidden card.
    /// </summary>
    /// <param name="include">The tag to include, or an empty text.</param>
    /// <param name="exclude">The tag to exclude, or an empty text.</param>
    [Theory]
    [MemberData(nameof(Filters))]
    public void PrintMarkHelp_FilteredView_NeverPointsAtAHiddenCard(string include, string exclude)
    {
        // Arrange: a view by tags
        string[]? included = include.Length == 0 ? null : [include];
        string[]? excluded = exclude.Length == 0 ? null : [exclude];
        var view = PrintMarkHelp.Catalog.Filter(included, excluded);
        var hidden = PrintMarkHelp.Catalog.Cards.Select(card => card.Id)
            .Except(view.Cards.Select(card => card.Id), StringComparer.Ordinal)
            .ToList();

        // Act and assert: the view is smaller, and no see-also entry or body link names a hidden card
        Assert.NotEmpty(view.Cards);
        foreach (var card in view.Cards)
        {
            Assert.All(card.SeeAlsoIds, id => Assert.NotNull(view.Find(id)));
            var body = view.FormatBody(card);
            foreach (var id in hidden)
            {
                Assert.DoesNotContain($"the card `{id}`", body, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    ///     Test that a host source that imports the library layers an overlay and a card of its own on the library cards,
    ///     as the tool does.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_HostSource_OverlayAndOwnCardAreLayeredOnLibraryCards()
    {
        // Arrange: a host that adds a command example to the project card and has a root of its own that links to it
        var host = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: host\nschema: 2\n---\n",
                ["project.md"] = "---\nextends: project\nexamples:\n  - name: build\n    kind: command\n    language: shell\n"
                    + "    description: Build the project.\n    content: '{{tool}} build'\n---\nThe host builds it.\n",
                ["start.md"] = "---\ntitle: Start\nsummary: Start here.\ntags:\n  - hosting\n---\nSee [[project]] and [[errors/codes]].\n",
            },
            "host").Imports(PrintMarkHelp.Source);

        // Act: compose the library first and the host second
        var catalog = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(host).ToolName("host"));

        // Assert: the roots are the library roots and then the host root, the overlay example joined the library
        // examples, and the host card links to the library cards
        Assert.Equal([.. PrintMarkHelp.RootIds, "start"], catalog.Roots.Select(card => card.Id));
        var project = catalog.Find("project")!;
        Assert.Contains(project.Examples, example => example.Name == "build" && example.Kind == HelpExample.CommandKind);
        Assert.Contains(project.Examples, example => example.Name == "project-file" && example.Kind == HelpExample.SourceKind);
        Assert.Contains("The host builds it.", project.Body, StringComparison.Ordinal);
        Assert.Contains("project", catalog.Find("start")!.Body, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a host card with a broken link fails the catalog with the file and the line of the link.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_HostSource_BrokenLink_FailsWithFileAndLine()
    {
        // Arrange: a host card whose third body line links to a card that does not exist
        var host = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: host\nschema: 2\n---\n",
                ["broken.md"] = "---\ntitle: Broken\nsummary: A card with a broken link.\ntags:\n  - hosting\n---\nFirst line.\n\nSee [[no-such-card]].\n",
            },
            "host").Imports(PrintMarkHelp.Source);

        // Act: compose the sources
        var exception = Assert.Throws<HelpCatalogException>(
            () => HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(host)));

        // Assert: the problem names the rule, the file, and the line
        var problem = Assert.Single(exception.Problems, p => p.RuleId == "link-target");
        Assert.Equal("broken.md", problem.File);
        Assert.Equal(9, problem.Line);
    }

    /// <summary>
    ///     Test that the cards of the library pass the strict validation: sizes, line lengths, summaries, links, tokens,
    ///     the tag vocabulary, the expected roots, and the rule that forbids command-line text.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_LibraryCards_PassTheStrictValidation()
    {
        // Act: validate exactly the composition that a host uses, with warnings as errors
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(
            builder => PrintMarkHelp.Configure(builder).ExpectedRoots(PrintMarkHelp.RootIds),
            StrictOptions()));

        // Assert: no defect was found (all problems are named, not only the first)
        var problems = exception is HelpCatalogException catalogException
            ? string.Join("\n", catalogException.Problems.Select(p => $"{p.RuleId} {p.File}:{p.Line}: {p.Message}"))
            : exception?.Message;
        Assert.True(exception is null, problems);
    }
}
