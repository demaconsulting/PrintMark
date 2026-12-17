using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Composition;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Testing;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the DemaConsulting.HelpCards package that the printmark tool relies
///     on: the help command that is answered from help cards, the validator that reports defective cards, and the runner
///     that compares the results of the command examples with the results that the cards state. The tests use the package
///     directly (not through the tool) with a small set of cards that is held in memory.
/// </summary>
public class HelpCardsTests
{
    /// <summary>
    ///     The tool name that the cards and the commands use.
    /// </summary>
    private const string ToolName = "demo";

    /// <summary>
    ///     The ids of the root cards.
    /// </summary>
    private static readonly string[] Roots = ["getting-started"];

    /// <summary>
    ///     The closed tag vocabulary.
    /// </summary>
    private static readonly string[] Tags = ["tutorial", "reference"];

    /// <summary>
    ///     Builds a help source in memory with one root card that has one command example, which states an exit code of 0
    ///     and the output fragment <c>Hello</c>.
    /// </summary>
    /// <param name="tag">The tag of the card.</param>
    /// <returns>The help source.</returns>
    private static HelpSource CreateSource(string tag = "tutorial")
    {
        var files = new Dictionary<string, string>
        {
            ["_source.md"] = "---\nname: demo\nschema: 2\ntitle: Demo\nsummary: Built-in help of the demo tool.\n---\n{{tool}} greets.\n",
            ["getting-started.md"] =
                "---\n" +
                "title: Getting started\n" +
                "summary: Greet the world with the demo tool.\n" +
                "tags:\n" +
                $"  - {tag}\n" +
                "order: 1\n" +
                "examples:\n" +
                "  - name: hello\n" +
                "    kind: command\n" +
                "    language: shell\n" +
                "    description: Greet. Exits 0.\n" +
                "    content: '{{tool}} hello'\n" +
                "    expect: 'Hello'\n" +
                "---\n" +
                "Run `{{tool}} hello` to be greeted.\n"
        };
        return HelpSource.FromFiles(files, null);
    }

    /// <summary>
    ///     Builds a help source in memory whose one root card has the given file text, so that a test can break the card in
    ///     one way.
    /// </summary>
    /// <param name="cardFile">The complete text of the file of the card <c>getting-started</c>.</param>
    /// <returns>The help source.</returns>
    private static HelpSource CreateSourceWithCard(string cardFile) =>
        HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: demo\nschema: 2\ntitle: Demo\nsummary: Built-in help of the demo tool.\n---\n{{tool}} greets.\n",
                ["getting-started.md"] = cardFile
            },
            null);

    /// <summary>
    ///     Configures a catalog builder the way the tool does: the source, the closed tag vocabulary, and the expected root
    ///     cards.
    /// </summary>
    /// <param name="source">The help source.</param>
    /// <returns>An action that configures a builder.</returns>
    private static Action<HelpCatalogBuilder> Configure(HelpSource source) =>
        builder => builder.AddSource(source).TagVocabulary(Tags, Tags).ExpectedRoots(Roots);

    /// <summary>
    ///     Proves that the help command is answered from the cards: the help verb lists the topics with their summaries and
    ///     exits 0, a topic name prints its card, and arguments that do not start with the verb are not a help command.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_HelpVerbAndTopic_AreAnsweredFromTheCards()
    {
        // Arrange: the helper of the tool, writing to strings, over the cards in memory
        var source = CreateSource();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cli = HelpCli.Create(new HelpCliOptions
        {
            ToolName = ToolName,
            Version = "1.0.0",
            ConfigureCatalog = (builder, _) => Configure(source)(builder),
            UsageLines = [$"{ToolName} help [topic]"],
            IndexPreamble = $"Start with '{ToolName} help getting-started'.",
            ExitCodes = new HelpCliExitCodes { Success = 0, UsageError = 1, InternalError = 1 },
            Output = output,
            Error = error
        });

        // Act
        var listed = cli.TryRun(["help"], out var listCode);
        var listText = output.ToString();
        output.GetStringBuilder().Clear();
        var shown = cli.TryRun(["help", "getting-started"], out var topicCode);
        var topicText = output.ToString();
        var other = cli.TryRun(["hello"], out var otherCode);

        // Assert: the index has the header, the topic, and its summary; the topic prints its body with the tool name filled in
        Assert.True(listed);
        Assert.Equal(0, listCode);
        Assert.Contains("Help topics (demo help <topic>):", listText, StringComparison.Ordinal);
        Assert.Contains("getting-started", listText, StringComparison.Ordinal);
        Assert.Contains("Greet the world with the demo tool.", listText, StringComparison.Ordinal);
        Assert.True(shown);
        Assert.Equal(0, topicCode);
        Assert.Contains("Run `demo hello` to be greeted.", topicText, StringComparison.Ordinal);

        // Assert: arguments that do not start with the help verb are not answered, and nothing went to the error writer
        Assert.False(other);
        Assert.Equal(0, otherCode);
        Assert.Equal(string.Empty, error.ToString());
    }

    /// <summary>
    ///     Proves that the validator reports no error for well-formed cards and an error, with a message, for a card whose
    ///     tag is not in the closed vocabulary, so that a test can fail on a defective card.
    /// </summary>
    [Fact]
    public void HelpCards_Validator_DefectiveCard_IsReportedAsAnError()
    {
        // Arrange: a well-formed set of cards and a set whose card has a tag outside the vocabulary
        var valid = CreateSource();
        var defective = CreateSource("not-in-the-vocabulary");

        // Act
        var validProblems = HelpCardValidator.Validate(Configure(valid), null);
        var defectiveProblems = HelpCardValidator.Validate(Configure(defective), null);

        // Assert: nothing is an error for the valid cards, and the defective card is reported with the rule of the unknown
        // tag and a message that names it
        Assert.DoesNotContain(validProblems, problem => problem.Severity == HelpSeverity.Error);
        var failure = Assert.Single(defectiveProblems, problem => problem.RuleId == "tag-unknown");
        Assert.Equal(HelpSeverity.Error, failure.Severity);
        Assert.Contains("not-in-the-vocabulary", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the validator reports each kind of defect that the requirement names with the rule of that defect,
    ///     the error severity, and the file of the card: invalid structure (front matter that is never closed and a card
    ///     without a summary) and a link to a card that does not exist.
    /// </summary>
    /// <param name="cardFile">The complete text of the defective card file.</param>
    /// <param name="ruleId">The rule that the validator must report.</param>
    /// <param name="mention">A text that the message of the problem must contain.</param>
    [Theory]
    [InlineData("---\ntitle: Getting started\nsummary: Greet.\ntags:\n  - tutorial\n\nNo closing marker.\n", "syntax", "")]
    [InlineData("---\ntitle: Getting started\ntags:\n  - tutorial\n---\nBody.\n", "key-missing", "summary")]
    [InlineData("---\ntitle: Getting started\nsummary: Greet.\ntags:\n  - tutorial\n---\nSee [[no-such-card]].\n", "link-target", "no-such-card")]
    public void HelpCards_Validator_StructureAndLinkDefects_AreReportedWithTheirRule(string cardFile, string ruleId, string mention)
    {
        // Arrange: a source whose only card has exactly one defect
        var source = CreateSourceWithCard(cardFile);

        // Act: validate the composition
        var problems = HelpCardValidator.Validate(Configure(source), null);

        // Assert: the defect is reported with its own rule, as an error, and names the card file and the cause
        var failure = Assert.Single(problems, problem => problem.RuleId == ruleId);
        Assert.Equal(HelpSeverity.Error, failure.Severity);
        Assert.Contains("getting-started", failure.File, StringComparison.Ordinal);
        Assert.Contains(mention, failure.Message, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Proves that the example runner runs each command example and reports nothing when the exit code and the output
    ///     are the stated ones, and reports a problem for the exit code and one for the missing output fragment when they
    ///     differ.
    /// </summary>
    [Fact]
    public void HelpCards_ExampleRunner_ResultsDifferFromTheStatedOnes_AreReported()
    {
        // Arrange: the catalog of the cards in memory
        var catalog = HelpCatalog.Create(Configure(CreateSource()));

        // Act: run the example once with the stated result and once with another exit code and other output
        var matching = HelpExampleRunner.Run(catalog, _ => new HelpExampleOutcome(0, "Hello, world"), ToolName);
        var differing = HelpExampleRunner.Run(catalog, _ => new HelpExampleOutcome(1, "Goodbye"), ToolName);

        // Assert: the stated result is a success; the other one is reported for the exit code and for the output
        Assert.Equal(1, matching.CommandsRun);
        Assert.True(matching.Succeeded);
        Assert.Equal(1, differing.CommandsRun);
        Assert.False(differing.Succeeded);
        Assert.Equal(2, differing.Problems.Count);
        Assert.All(differing.Problems, problem => Assert.Equal(HelpSeverity.Error, problem.Severity));
        var exitProblem = Assert.Single(differing.Problems, problem => problem.RuleId == "example-exit-code");
        var outputProblem = Assert.Single(differing.Problems, problem => problem.RuleId == "example-output");
        Assert.StartsWith("The command example 'hello' of 'getting-started' exited with 1 but its 'exit' is 0.", exitProblem.Message, StringComparison.Ordinal);
        Assert.StartsWith("The output of the command example 'hello' of 'getting-started' does not contain 'Hello'.", outputProblem.Message, StringComparison.Ordinal);
        Assert.Contains("Goodbye", outputProblem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the cards of an imported library source and the overlays and cards of a host source are merged into
    ///     one catalog, as the tool merges the cards of the PrintMark library with its own: the roots of the library come
    ///     first, an overlay adds a command example and text to a library card without changing the rest of it, a card of
    ///     the host links to a library card by its bare id, and the library source alone is still valid.
    /// </summary>
    [Fact]
    public void HelpCards_Composition_ImportedLibrarySourceAndOverlay_AreMergedIntoOneCatalog()
    {
        // Arrange: a library source with a source example, a host that imports it and extends its card, and a root of its own
        var library = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: lib\nschema: 2\n---\nA library.\n",
                ["build.md"] =
                    "---\ntitle: Build\nsummary: Build a project.\ntags:\n  - reference\n"
                    + "examples:\n  - name: file\n    kind: source\n    language: yaml\n    save-as: lib.yaml\n"
                    + "    description: A project file.\n    content: 'limit: 10'\n---\nWrite the project file.\n",
            },
            null);
        var host = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: host\nschema: 2\n---\nA host.\n",
                ["build.md"] =
                    "---\nextends: build\nexamples:\n  - name: run\n    kind: command\n    language: shell\n"
                    + "    description: Run the build.\n    content: '{{tool}} build lib.yaml'\n    expect: 'Built'\n---\nThe host runs it.\n",
                ["start.md"] = "---\ntitle: Start\nsummary: Start here.\ntags:\n  - tutorial\n---\nFirst see [[build]].\n",
            },
            null).Imports(library);

        // Act: add the library first and the host second, and run the command of the overlay
        var catalog = HelpCatalog.Create(builder => builder
            .AddSource(library)
            .AddSource(host)
            .TagVocabulary(Tags, Tags)
            .ExpectedRoots(["build", "start"])
            .ToolName(ToolName));
        var report = HelpExampleRunner.Run(
            catalog,
            invocation => new HelpExampleOutcome(0, File.Exists(Path.Join(invocation.WorkingDirectory, "lib.yaml")) ? "Built" : "Missing"),
            ToolName);
        var libraryOnly = Record.Exception(() => HelpCardValidator.AssertValid(library));

        // Assert: the roots keep the order of the sources, the overlay joined the example and the text of the library
        // card, the command found the file that the library example saved, and the library is valid on its own
        Assert.Equal(["build", "start"], catalog.Roots.Select(card => card.Id));
        var build = catalog.Find("build")!;
        Assert.Equal(["file", "run"], build.Examples.Select(example => example.Name));
        Assert.Equal("lib", build.SourceName);
        Assert.StartsWith("Write the project file.", build.Body, StringComparison.Ordinal);
        Assert.Contains("The host runs it.", build.Body, StringComparison.Ordinal);
        var start = catalog.Find("start")!;
        Assert.Equal("host", start.SourceName);
        var resolved = new List<string?>();
        var formatted = catalog.FormatBody(
            start,
            new HelpRenderOptions
            {
                LinkFormatter = link =>
                {
                    resolved.Add(link.CardId);
                    return $"<{link.CardId}>";
                }
            });
        Assert.Equal(["build"], resolved);
        Assert.Contains("First see <build>.", formatted, StringComparison.Ordinal);
        Assert.Equal("lib", catalog.Find("build")!.SourceName);
        Assert.True(report.Succeeded, string.Join("; ", report.Problems.Select(problem => problem.Message)));
        Assert.Equal(1, report.CommandsRun);
        Assert.Null(libraryOnly);

        // Assert: a host card whose link names a card that no source has is a defect of the catalog, with the rule of the
        // link target and the file of the host card
        var broken = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: broken\nschema: 2\n---\nA host.\n",
                ["start.md"] = "---\ntitle: Start\nsummary: Start here.\ntags:\n  - tutorial\n---\nFirst see [[missing-card]].\n",
            },
            null).Imports(library);
        var exception = Assert.Throws<HelpCatalogException>(() => HelpCatalog.Create(builder => builder
            .AddSource(library)
            .AddSource(broken)
            .TagVocabulary(Tags, Tags)));
        var problem = Assert.Single(exception.Problems, p => p.RuleId == "link-target");
        Assert.Equal("broken", problem.SourceName);
        Assert.Contains("missing-card", problem.Message, StringComparison.Ordinal);
    }
}
