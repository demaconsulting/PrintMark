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
    ///     Gets the codes that strict mode makes errors in the layout stage, found by giving one warning of every defined code
    ///     to the compiler's strict step, so that the list is the one of the code and not a copy of it.
    /// </summary>
    /// <returns>The codes whose warning becomes an error, in ordinal order.</returns>
    internal static IReadOnlyList<string> LayoutStrictCodes() =>
        [.. DefinedCodes().Where(code =>
            PrintMarkCompiler.ApplyStrictToLayout([new Diagnostic(DiagnosticSeverity.Warning, code, "probe", null, null)], true)[0].Severity
            == DiagnosticSeverity.Error)];

    /// <summary>
    ///     Gets a section of the body of a card: the text from a heading to the next heading of the same level.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="heading">The heading line, such as <c>## What becomes an error</c>.</param>
    /// <returns>The text of the section without its heading.</returns>
    internal static string Section(string body, string heading)
    {
        var start = body.IndexOf(heading + "\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The card has no section '{heading}'.");
        start += heading.Length;
        var end = body.IndexOf("\n## ", start, StringComparison.Ordinal);
        return end < 0 ? body[start..] : body[start..end];
    }

    /// <summary>
    ///     Test that the strict card names every code that strict mode makes an error in the layout stage, as the compiler
    ///     decides it, and that the card of the codes says "Error in strict" for each of them (PM0035, PM0038, PM0044, and
    ///     PM0045 among them).
    /// </summary>
    [Fact]
    public void PrintMarkHelp_StrictCard_NamesEveryCodeThatStrictModeMakesAnError()
    {
        // Arrange: the codes that the compiler escalates, and the two cards that state it
        var escalated = LayoutStrictCodes();
        var section = Section(PrintMarkHelp.Catalog.Find("errors/strict")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal), "## What becomes an error");
        var codes = PrintMarkHelp.Catalog.Find("errors/codes")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        // Act: find what the strict card does not name and the rows of the codes card that do not say it
        var notNamed = escalated.Where(code => !CodeRegex().Matches(section).Any(m => m.Value == code)).ToList();
        var rowsWithout = escalated
            .Where(code => !codes.Any(line => line.StartsWith($"| {code} |", StringComparison.Ordinal) && line.Contains("Error in strict", StringComparison.Ordinal)))
            .ToList();

        // Assert: the codes of the finding are among those that the compiler escalates, and the cards agree with the compiler
        Assert.All(new[] { "PM0035", "PM0038", "PM0044", "PM0045" }, code => Assert.Contains(code, escalated));
        Assert.Empty(notNamed);
        Assert.Empty(rowsWithout);
    }

    /// <summary>
    ///     Test that information stays information in strict mode, as the compiler decides it, and that the cards say so for
    ///     <c>PM0046</c> (an installed font that was used): the strict card lists it among what stays as it is, and the card
    ///     of the codes gives it the severity Info and never "Error in strict".
    /// </summary>
    [Fact]
    public void PrintMarkHelp_StrictCard_InformationStaysInformation()
    {
        // Arrange: the strict step with a note of PM0046, and the two cards that describe it
        var note = new Diagnostic(DiagnosticSeverity.Info, DiagnosticCodes.SystemFontUsed, "probe", null, null);
        var stays = PrintMarkHelp.Catalog.Find("errors/strict")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal);
        var row = PrintMarkHelp.Catalog.Find("errors/codes")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Single(line => line.StartsWith("| PM0046 |", StringComparison.Ordinal));

        // Act: apply the strict step
        var result = Assert.Single(PrintMarkCompiler.ApplyStrictToLayout([note], true));

        // Assert: the note is still information, no strict error comes from the code, and both cards say so
        Assert.Equal(DiagnosticSeverity.Info, result.Severity);
        Assert.DoesNotContain(DiagnosticCodes.SystemFontUsed, LayoutStrictCodes());
        Assert.Contains("PM0046", Section(stays, "## What stays as it is"), StringComparison.Ordinal);
        Assert.StartsWith("| PM0046 | Info |", row, StringComparison.Ordinal);
        Assert.DoesNotContain("Error in strict", row, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the comparison of the cards with the compiler finds a code that a card leaves out (the negative control
    ///     of the strict card test): without its mention, <c>PM0045</c> is reported as not named.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_StrictCard_CheckFindsACodeThatTheCardLeavesOut()
    {
        // Arrange: the real section, once with PM0045 hidden
        var section = Section(PrintMarkHelp.Catalog.Find("errors/strict")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal), "## What becomes an error");
        var hidden = section.Replace("PM0045", "PM----", StringComparison.Ordinal);

        // Act: look for what the compiler escalates
        var notNamed = LayoutStrictCodes().Where(code => !CodeRegex().Matches(hidden).Any(m => m.Value == code)).ToList();

        // Assert: exactly the hidden code is missing
        Assert.Equal(["PM0045"], notNamed);
    }

    /// <summary>
    ///     Gets the cells of the row of a code in the card of the codes.
    /// </summary>
    /// <param name="lines">The lines of the card of the codes.</param>
    /// <param name="code">The code.</param>
    /// <returns>The trimmed cells of the row, without the empty cells at both ends.</returns>
    internal static string[] RowOf(string[] lines, string code)
    {
        var row = lines.Where(line => line.StartsWith($"| {code} |", StringComparison.Ordinal)).ToList();
        Assert.True(row.Count == 1, $"The card of the codes has {row.Count} rows for {code}, not one.");
        return [.. row[0].Split('|', StringSplitOptions.TrimEntries).Skip(1).SkipLast(1)];
    }

    /// <summary>
    ///     Test that the card of the codes agrees with the catalog of the library: one row for each code, the level of the
    ///     row starts with the default severity of the code (a retired code is "Not raised"), and a code whose default
    ///     severity is Warning says "Error in strict" exactly when the catalog says that strict mode escalates it.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ErrorCodes_CardMatchesTheDiagnosticCatalog()
    {
        // Arrange: the lines of the card
        var lines = PrintMarkHelp.Catalog.Find("errors/codes")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var problems = new List<string>();

        // Act: compare each catalog entry with its row
        foreach (var info in DiagnosticCatalog.All)
        {
            var level = RowOf(lines, info.Code)[1];
            var expected = info.IsRetired ? "Not raised" : info.DefaultSeverity.ToString();
            if (!level.StartsWith(expected, StringComparison.Ordinal))
            {
                problems.Add($"{info.Code}: the level '{level}' does not start with '{expected}'");
            }

            if (info.DefaultSeverity == DiagnosticSeverity.Warning && !info.IsRetired
                && level.Contains("Error in strict", StringComparison.Ordinal) != info.EscalatesInStrict)
            {
                problems.Add($"{info.Code}: the level '{level}' disagrees with EscalatesInStrict = {info.EscalatesInStrict}");
            }
        }

        // Assert: the card and the catalog agree, and the card promises that codes are stable
        Assert.Empty(problems);
        Assert.Equal(DiagnosticCatalog.All.Count, lines.Count(line => line.StartsWith("| PM", StringComparison.Ordinal)));
        Assert.Contains("never renumbered or reused", PrintMarkHelp.Catalog.Find("errors/codes")!.Body, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the comparison of the card with the catalog finds a row whose level is wrong (the negative control of
    ///     the test above): with the strict marker removed from the row of <c>PM0006</c>, the row no longer agrees.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ErrorCodes_CatalogCheckFindsARowThatDisagrees()
    {
        // Arrange: the row of PM0006 as the card has it, and the same row without the strict marker
        var lines = PrintMarkHelp.Catalog.Find("errors/codes")!.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var level = RowOf(lines, "PM0006")[1];
        var changed = level.Replace(", Error in strict", string.Empty, StringComparison.Ordinal);

        // Act: read the catalog entry
        var info = DiagnosticCatalog.Find("PM0006")!;

        // Assert: the real row agrees with the entry and the changed row does not
        Assert.Equal(info.EscalatesInStrict, level.Contains("Error in strict", StringComparison.Ordinal));
        Assert.NotEqual(info.EscalatesInStrict, changed.Contains("Error in strict", StringComparison.Ordinal));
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

        // Assert: PM0001 to PM0046 and PM0050 to PM0056 are all defined and all documented, and the card invents none
        Assert.Equal(53, defined.Count);
        Assert.Equal(DiagnosticCatalog.All.Select(info => info.Code), defined);
        Assert.Equal("PM0001", defined[0]);
        Assert.Equal("PM0056", defined[^1]);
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
