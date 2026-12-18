using DemaConsulting.PrintMark.Help;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     Unit tests for the PrintMarkHelp unit that prove the theme cards document every key that a theme file accepts: each
///     key of the binder is shown at its place by an example theme of a card and named in the text of that card, every
///     example theme loads without a problem, and the check itself reports a key that is invented, misplaced, or not
///     explained.
/// </summary>
public class PrintMarkHelpThemeKeyTests
{
    /// <summary>
    ///     Gets the cards of the library in the form that the check reads.
    /// </summary>
    /// <returns>The cards.</returns>
    private static List<ThemeKeyCoverage.CardText> LibraryCards() => ThemeKeyCoverage.FromCatalog(PrintMarkHelp.Catalog);

    /// <summary>
    ///     Makes a card that has one example theme and a text, for the controls.
    /// </summary>
    /// <param name="theme">The text of the example theme.</param>
    /// <param name="body">The text of the card.</param>
    /// <returns>The card.</returns>
    private static ThemeKeyCoverage.CardText Card(string theme, string body) =>
        new("probe", [new ThemeKeyCoverage.ThemeExample("probe", "theme", theme)], body);

    /// <summary>
    ///     Test that every key that the theme binder accepts, at every place, is shown by an example theme of a card at that
    ///     place and is named in an inline code span of the same card.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ThemeKeys_EveryAcceptedKeyIsShownByAnExampleAndExplained()
    {
        // Arrange: the keys that the binder accepts and the cards of the library
        var cards = LibraryCards();

        // Act: compare them
        var problems = ThemeKeyCoverage.Check(ThemeKeys.All, cards);

        // Assert: the check has a real number of keys to look at, and none of them is missing or unexplained
        Assert.True(ThemeKeyCoverage.Requirements(ThemeKeys.All).Count > 350);
        Assert.True(problems.Count == 0, $"{problems.Count} keys are not documented:\n{string.Join("\n", problems)}");
    }

    /// <summary>
    ///     Test the control for an invented key: a key that the table lists but no card shows is reported.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ThemeKeys_CheckFindsAKeyThatNoExampleShows()
    {
        // Arrange: the table with one more key at the place of the table style
        var invented = ThemeKeys.Table with { Keys = [.. ThemeKeys.Table.Keys, "zz-invented"] };
        var sets = ThemeKeys.All.Select(set => set == ThemeKeys.Table ? invented : set).ToList();

        // Act: check the real cards
        var problems = ThemeKeyCoverage.Check(sets, LibraryCards());

        // Assert: exactly the invented key is reported, as shown by no example
        var problem = Assert.Single(problems);
        Assert.Contains("zz-invented", problem, StringComparison.Ordinal);
        Assert.Contains("no example theme shows", problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test the control for a key at the wrong place: a card that has the key under another style does not document the
    ///     key of the table style, while the same card with the key at the right place does.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ThemeKeys_CheckFindsAKeyAtTheWrongPlace()
    {
        // Arrange: one key at one place, and two cards: the key sits under the quote style, or under the table style
        var set = new ThemeKeySet("styles.table", ["header-fill"]);
        var wrong = Card("printmark-theme: 1\nstyles:\n  quote: {header-fill: \"#EEEEEE\"}\n", "The `header-fill` key.");
        var right = Card("printmark-theme: 1\nstyles:\n  table: {header-fill: \"#EEEEEE\"}\n", "The `header-fill` key.");

        // Act
        var wrongProblems = ThemeKeyCoverage.Check([set], [wrong]);
        var rightProblems = ThemeKeyCoverage.Check([set], [right]);

        // Assert: only the card with the key at the wrong place is reported
        var problem = Assert.Single(wrongProblems);
        Assert.Contains("styles.table.header-fill", problem, StringComparison.Ordinal);
        Assert.Empty(rightProblems);
    }

    /// <summary>
    ///     Test the control for a key that no text explains: the card that shows a key without naming it in backticks is
    ///     reported, and a card that names the key in a list of keys explains it.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ThemeKeys_CheckFindsAKeyThatNoProseExplains()
    {
        // Arrange: the real cards, and the same cards with the backticks of one key removed in the card that shows it
        var cards = LibraryCards();
        const string Key = "max-pixel-width";
        var doctored = cards
            .Select(card => card with { Body = ThemeKeyCoverage.RemoveExplanations(card.Body, Key) })
            .ToList();
        var listed = Card("printmark-theme: 1\nstyles:\n  figure: {dpi: 96, max-height: 200}\n", "Keys: `{dpi, max-height: 1}`.");
        var figure = new ThemeKeySet("styles.figure", ["dpi", "max-height"]);

        // Act
        var before = ThemeKeyCoverage.Check(ThemeKeys.All, cards);
        var after = ThemeKeyCoverage.Check(ThemeKeys.All, doctored);

        // Assert: the real cards explain the key, the doctored ones report only that key as not explained, and a map
        // of keys in one span explains each of them
        Assert.Empty(before);
        var problem = Assert.Single(after);
        Assert.Contains(Key, problem, StringComparison.Ordinal);
        Assert.Contains("not named in an inline code span", problem, StringComparison.Ordinal);
        Assert.Empty(ThemeKeyCoverage.Check([figure], [listed]));
    }

    /// <summary>
    ///     Test the control for a doctored set of keys: a set whose key is misspelled, as when the table drifts from the
    ///     cards, is reported by the key, and a set whose place is misspelled is reported for every one of its keys.
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ThemeKeys_CheckFindsADoctoredKeySet()
    {
        // Arrange: the typography set with a misspelled key, and the same set at a place that does not exist
        var misspelled = ThemeKeys.Typography with { Keys = ["zz-kerning", .. ThemeKeys.Typography.Keys.Skip(1)] };
        var misplaced = ThemeKeys.Typography with { Path = "zz-typography" };
        var cards = LibraryCards();

        // Act: check each doctored table against the real cards
        var keyProblems = ThemeKeyCoverage.Check(ThemeKeys.All.Select(set => set == ThemeKeys.Typography ? misspelled : set).ToList(), cards);
        var placeProblems = ThemeKeyCoverage.Check([misplaced], cards);

        // Assert: the misspelled key is the only problem of the first table, and every key of the second is a problem
        var keyProblem = Assert.Single(keyProblems);
        Assert.Contains("typography.zz-kerning", keyProblem, StringComparison.Ordinal);
        Assert.Equal(misplaced.Keys.Count, placeProblems.Count);
        Assert.All(placeProblems, p => Assert.Contains("zz-typography", p, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that every example theme of a card (a source example or a snippet) is valid YAML, binds with no diagnostic
    ///     above information, and so is a theme that works; this also holds for the snippets that cannot be compiled with
    ///     the card (fonts that need files, and the line connector that cannot be used with a glyph connector).
    /// </summary>
    [Fact]
    public void PrintMarkHelp_ThemeKeys_EveryThemeExampleBindsWithoutProblems()
    {
        // Arrange: every example theme of every card
        var examples = LibraryCards().SelectMany(card => card.Examples).ToList();
        var failures = new List<string>();

        // Act: read and bind each one on its own
        foreach (var example in examples)
        {
            var diagnostics = new List<Diagnostic>();
            var tree = ThemeLayers.FromText(example.Content, $"{example.CardId}#{example.Name}", diagnostics);
            if (tree is not null)
            {
                // Bind the theme the way the loader does, on top of the built-in theme that supplies the standard templates
                ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
            }

            failures.AddRange(diagnostics
                .Where(d => d.Severity != DiagnosticSeverity.Info)
                .Select(d => $"{example.CardId}#{example.Name}: {d.Code} {d.Message}"));
        }

        // Assert: there are themes to check, and none has a problem
        Assert.True(examples.Count >= 15);
        Assert.Empty(failures);
    }
}
