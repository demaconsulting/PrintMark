using System.Reflection;
using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PrintMark.Help;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     Unit tests for the PrintMarkHelp unit that concern what the cards say about diagnostics: every diagnostic code of
///     the compiler is documented in the card of the codes, no card names a code that does not exist, and the library cards
///     contain no command-line text.
/// </summary>
public partial class PrintMarkHelpDiagnosticsTests
{
    /// <summary>
    ///     Finds a diagnostic code: the letters PM and four digits as a whole word.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"\bPM\d{4}\b")]
    private static partial Regex CodeRegex();

    /// <summary>
    ///     Gets every diagnostic code that the compiler defines, read by reflection from <see cref="DiagnosticCodes"/>.
    /// </summary>
    /// <returns>The codes, in ordinal order.</returns>
    internal static IReadOnlyList<string> DefinedCodes() =>
        [.. typeof(DiagnosticCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Finds the codes that a text names and the codes that it leaves out.
    /// </summary>
    /// <param name="text">The text of a card.</param>
    /// <param name="defined">The codes that the compiler defines.</param>
    /// <returns>The codes that are defined and missing from the text, and the codes in the text that are not defined.</returns>
    internal static (IReadOnlyList<string> Missing, IReadOnlyList<string> Unknown) CompareCodes(
        string text,
        IReadOnlyList<string> defined)
    {
        var named = CodeRegex().Matches(text).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        return ([.. defined.Where(code => !named.Contains(code))], [.. named.Where(code => !defined.Contains(code)).Order(StringComparer.Ordinal)]);
    }

    /// <summary>
    ///     Test that the card of the codes names every diagnostic code of the compiler, and only those.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ErrorCodes_EveryDiagnosticCodeIsDocumented()
    {
        // Arrange: the codes that the compiler defines and the card that documents them
        var defined = DefinedCodes();
        var card = PrintMarkHelp.Catalog.Find("errors/codes")!;

        // Act: compare both directions
        var (missing, unknown) = CompareCodes(card.Body, defined);

        // Assert: PM0001 to PM0044, PM0050 and PM0051 are all defined and all documented, and the card invents none
        Assert.Equal(46, defined.Count);
        Assert.Equal("PM0001", defined[0]);
        Assert.Equal("PM0051", defined[^1]);
        Assert.Empty(missing);
        Assert.Empty(unknown);
    }

    /// <summary>
    ///     Test that the comparison finds a missing code and an invented code (the negative controls).
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ErrorCodes_CheckFindsAMissingCode()
    {
        // Arrange: the real text, once without PM0007 and once with a code that does not exist
        var defined = DefinedCodes();
        var body = PrintMarkHelp.Catalog.Find("errors/codes")!.Body;
        var withoutSeven = body.Replace("PM0007", "PM----", StringComparison.Ordinal);
        var withInvented = body + "\nPM0099 is an invented code.\n";

        // Act: compare each variant
        var (missing, _) = CompareCodes(withoutSeven, defined);
        var (_, unknown) = CompareCodes(withInvented, defined);

        // Assert: the missing and the invented code are reported
        Assert.Equal(["PM0007"], missing);
        Assert.Equal(["PM0099"], unknown);
    }

    /// <summary>
    ///     Gets the text that a reader of a card can see: the title, the summary, the aliases, the body, and, for each
    ///     example, the name, the file name, the description, the content, and the expected output fragments.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns>The text of every user-visible field, one field to a line group.</returns>
    internal static string VisibleText(HelpCard card) =>
        string.Join(
            "\n",
            [
                card.Title,
                card.Summary,
                .. card.Aliases,
                card.Body,
                .. card.Examples.SelectMany(e => (string[])
                [
                    e.Name,
                    e.FileName ?? string.Empty,
                    e.Description,
                    e.Content,
                    .. e.Expect
                ])
            ]);

    /// <summary>
    ///     Test that no card, in any field that a reader can see, names a code that the compiler does not define.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ErrorCodes_NoCardNamesAnUnknownCode()
    {
        // Arrange: the codes that exist
        var defined = DefinedCodes();

        // Act and assert: every code that any card names, in any visible field, exists
        foreach (var card in PrintMarkHelp.Catalog.Cards)
        {
            var (_, unknown) = CompareCodes(VisibleText(card), defined);
            Assert.True(unknown.Count == 0, $"Card '{card.Id}' names unknown codes: {string.Join(", ", unknown)}");
        }
    }

    /// <summary>
    ///     Test that the scan of the visible text finds an invented code in each field that can carry one: the title, the
    ///     summary, the body, and the description and content of an example (the negative controls of the scan).
    /// </summary>
    /// <param name="field">The field that holds the invented code.</param>
    [Theory]
    [InlineData("title")]
    [InlineData("summary")]
    [InlineData("body")]
    [InlineData("example-description")]
    [InlineData("example-content")]
    public void PrintMarkHelp_ErrorCodes_ScanFindsAnInventedCodeInEveryField(string field)
    {
        // Arrange: a card that has an invented code in exactly one field
        const string Invented = "PM0099";
        string Pick(string name, string fallback) => name == field ? $"{fallback} {Invented}" : fallback;
        var content = new Dictionary<string, string>
        {
            ["_source.md"] = "---\nname: probe\nschema: 2\n---\n",
            ["card.md"] = $"---\ntitle: {Pick("title", "Probe")}\nsummary: {Pick("summary", "A probe.")}\n"
                + "examples:\n  - name: ex\n    kind: snippet\n    language: text\n    save-as: a.txt\n"
                + $"    description: {Pick("example-description", "A file.")}\n    content: {Pick("example-content", "text")}\n"
                + $"---\n{Pick("body", "Body.")}\n",
        };
        var card = HelpCatalog.Create(builder => builder.AddSource(HelpSource.FromFiles(content, "probe"))).Find("card")!;
        var text = VisibleText(card);

        // Act: scan the visible text
        var (_, unknown) = CompareCodes(text, DefinedCodes());

        // Assert: the invented code is found, wherever it sits
        Assert.Equal([Invented], unknown);
    }

    /// <summary>
    ///     Test that the library cards have no command-line text, through the rule of the strict validation.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_LibraryCards_HaveNoCommandLineText()
    {
        // Arrange: only the rule that forbids command-line text, with every other check switched off by default
        var options = new HelpValidationOptions { Rules = [new NoCommandLineTextRule()], WarningsAreErrors = true };

        // Act: apply the rule to every card of the library
        var problems = HelpCardValidator.Validate(PrintMarkHelp.Source, options)
            .Where(p => p.RuleId == NoCommandLineTextRule.RuleId)
            .ToList();

        // Assert: no card has a command word, an option, or a command example
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Test that the scan finds what it looks for and leaves file names, keys, and rules alone (the controls of the
    ///     command-line rule).
    /// </summary>
    /// <param name="text">The text to scan.</param>
    /// <param name="expectedFindings">The number of findings that the text must give.</param>
    [Theory]
    [InlineData("Run printmark guide.md to compile.", 1)]
    [InlineData("Use --strict to fail on warnings.", 1)]
    [InlineData("Use --x to fail on warnings.", 1)]
    [InlineData("Use printmark --pdfa a3u now.", 2)]
    [InlineData("The project file printmark.yaml starts with printmark: 1.", 0)]
    [InlineData("The theme starts with printmark-theme: 1.", 0)]
    [InlineData("A rule --- and an arrow a --> b and a dash - here.", 0)]
    [InlineData("PrintMark compiles Markdown.", 0)]
    public void PrintMarkHelp_CommandLineTextScan_FindsWhatItLooksFor(string text, int expectedFindings)
    {
        // Act: scan the text
        var findings = NoCommandLineTextRule.Find(text);

        // Assert: the number of distinct findings
        Assert.Equal(expectedFindings, findings.Count);
    }

    /// <summary>
    ///     Test that the rule reports a card that has a command example, a command word in its body, and an option in an
    ///     example (the positive control of the rule on whole cards).
    /// </summary>
    [Fact]
    public void PrintMarkHelp_CommandLineTextRule_CardWithCommandText_ReportsEveryFinding()
    {
        // Arrange: a card with a command example, a command word, and an option in a source example
        var source = HelpSource.FromFiles(
            new Dictionary<string, string>
            {
                ["_source.md"] = "---\nname: probe\nschema: 2\n---\n",
                ["card.md"] = "---\ntitle: Probe\nsummary: A probe.\nexamples:\n"
                    + "  - name: run\n    kind: command\n    language: shell\n    description: Run it.\n    content: '{{tool}} guide.md'\n"
                    + "  - name: file\n    kind: snippet\n    language: text\n    save-as: a.txt\n    description: A file.\n"
                    + "    content: use --strict\n---\nCall printmark to compile.\n",
            },
            "probe");
        var card = HelpCatalog.Create(builder => builder.AddSource(source).ToolName("probe")).Find("card")!;

        // Act: apply the rule
        var problems = new NoCommandLineTextRule().Check(card).ToList();

        // Assert: one error for the command example, the command word, and the option
        Assert.Equal(3, problems.Count);
        Assert.All(problems, p => Assert.Equal(HelpSeverity.Error, p.Severity));
        Assert.Contains(problems, p => p.Message.Contains("command example 'run'", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Message.Contains("tool name 'printmark'", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Message.Contains("option '--strict' in the example 'file'", StringComparison.Ordinal));
    }
}
