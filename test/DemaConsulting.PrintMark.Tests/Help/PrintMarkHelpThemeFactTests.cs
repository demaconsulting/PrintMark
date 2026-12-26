using System.Globalization;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Help;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     Unit tests for the PrintMarkHelp unit that check the facts the theme cards state, not only that a key is named: the
///     range and the default of a number, and which setting controls what. The coverage check proves that every key is
///     shown and explained, but a card that states a false range or default would still pass it, so each test here reads
///     the statement from the text of the card and compares it with what the real theme binder and the built-in theme
///     do, and a false statement fails the test.
/// </summary>
public partial class PrintMarkHelpThemeFactTests
{
    /// <summary>
    ///     The name that the theme text of the tests is read under.
    /// </summary>
    private const string Source = "fact.yaml";

    /// <summary>
    ///     A number that a card states for a key of a theme, with the theme text that sets the key.
    /// </summary>
    /// <param name="CardId">The id of the card that states it.</param>
    /// <param name="Section">The title of the section of the card that has the key.</param>
    /// <param name="Key">The key, as the first word of a bullet of the section.</param>
    /// <param name="Template">The theme text without the header line, with <c>{0}</c> where the value goes.</param>
    /// <param name="Baseline">The theme text without the header line that gives the default, or an empty text.</param>
    /// <param name="ReadValue">Reads the value of the key from a bound theme; not a number when the key is not set.</param>
    private sealed record Fact(string CardId, string Section, string Key, string Template, string Baseline, Func<Theme, double> ReadValue);

    /// <summary>
    ///     Matches the range of a number in a bullet of a card: the least, then <c>to</c>, then the largest.
    /// </summary>
    [GeneratedRegex(@"(?<min>-?\d+(?:\.\d+)?) to (?<max>\d+(?:\.\d+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex RangeText();

    /// <summary>
    ///     Matches the default of a key in a bullet of a card: the word <c>default</c> and then the value.
    /// </summary>
    [GeneratedRegex(@"default `?(?<value>[#A-Za-z0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex DefaultText();

    /// <summary>
    ///     Gets the numbers that the cards state, each with the theme text that exercises it.
    /// </summary>
    /// <returns>The facts.</returns>
    private static List<Fact> Facts() =>
    [
        new("theme/inline", "Inline code", "size", "styles:\n  inline-code: {size: {0}}\n", string.Empty, t => t.InlineCode.Size ?? double.NaN),
        new("theme/inline", "Inline code", "scale", "styles:\n  inline-code: {scale: {0}}\n", string.Empty, t => t.InlineCode.SizeScale),
        new("theme/signatories", "Stacked layout", "signer-gap", "signatories: {signer-gap: {0}}\n", string.Empty, t => t.Signatories.SignerGap),
        new("theme/signatories", "Stacked layout", "row-gap", "signatories: {row-gap: {0}}\n", string.Empty, t => t.Signatories.RowGap),
        new("theme/signatories-details", "Columns", "width", "signatories:\n  columns:\n    - {field: name, width: {0}}\n", "signatories:\n  columns:\n    - {field: name}\n", t => t.Signatories.Columns[0].Weight),
        new("theme/signatories-details", "Columns", "row-height", "signatories: {row-height: {0}}\n", string.Empty, t => t.Signatories.RowHeight),
        new("theme/signatories-details", "Empty text", "inset", "signatories:\n  empty-text: {inset: {0}}\n", string.Empty, t => t.Signatories.EmptyText.InsetLeft),
        new("theme/signatories-details", "Signing line", "width", "signatories:\n  line: {width: {0}}\n", string.Empty, t => t.Signatories.Line.Width),
        new("theme/signatories-details", "Signing line", "inset", "signatories:\n  line: {inset: {0}}\n", string.Empty, t => t.Signatories.Line.Inset),
        new("theme/signatories-details", "Signing line", "bottom-gap", "signatories:\n  line: {bottom-gap: {0}}\n", string.Empty, t => t.Signatories.Line.BottomGap),
        new("theme/signatories-details", "Signing line", "length", "signatories:\n  line: {length: {0}}\n", string.Empty, t => t.Signatories.Line.Length),
        new("theme/signatories-details", "Signing line", "drop", "signatories:\n  line: {drop: {0}}\n", string.Empty, t => t.Signatories.Line.Drop)
    ];

    /// <summary>
    ///     Test that the range and the default that a card states for a number are the range and the default of the binder:
    ///     the least and the largest value are accepted and set, a value a little outside either end is one error (PM0012)
    ///     that leaves the default in effect, and the default that the card names is the value of an empty theme.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_Numbers_RangesAndDefaultsOfTheCardsAreThoseOfTheBinder()
    {
        // Arrange: the numbers that the cards state
        var facts = Facts();
        var failures = new List<string>();

        // Act: compare each statement of a card with the binder
        foreach (var fact in facts)
        {
            failures.AddRange(Check(fact));
        }

        // Assert: every statement is true; the number of facts shows that none was skipped
        Assert.Equal(12, facts.Count);
        Assert.Empty(failures);
    }

    /// <summary>
    ///     Test that the check of the numbers is not blind (the negative controls): a card that states a range or a default
    ///     that the binder does not have is reported.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_Numbers_AFalseRangeOrDefaultIsReported()
    {
        // Arrange: the fact for the width of the signing line, with the statement of the card replaced
        var fact = Facts().Single(f => f.CardId == "theme/signatories-details" && f.Section == "Signing line" && f.Key == "width");

        // Act: a range that is too wide, a range that is too narrow, and a default that is not the default
        var wide = Check(fact, "- `width`: 0.1 to 30 points, default 0.75.");
        var narrow = Check(fact, "- `width`: 0.1 to 10 points, default 0.75.");
        var wrongDefault = Check(fact, "- `width`: 0.1 to 20 points, default 1.");

        // Assert: each false statement is named, and the statement of the card has no failure
        Assert.Contains(wide, p => p.Contains("30", StringComparison.Ordinal));
        Assert.Contains(narrow, p => p.Contains("10", StringComparison.Ordinal));
        Assert.Contains(wrongDefault, p => p.Contains("default", StringComparison.Ordinal));
        Assert.Empty(Check(fact));
    }

    /// <summary>
    ///     Test the inline code style as the card states it: the built-in default has the scale 0.9, no size, no color, no
    ///     panel, and the family of the code style, and a map that gives both a size and a scale is one error that applies
    ///     neither.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_InlineCode_DefaultsAndTheExclusionOfSizeAndScale()
    {
        // Arrange: the card, the built-in theme, and a theme that gives a size and a scale together
        var body = Flat("theme/inline");
        var builtIn = BuiltInTheme.Create(PageSize.Letter);

        // Act
        var both = Bind("styles:\n  inline-code: {size: 9, scale: 1.2}\n", out var diagnostics);
        var followsCode = Bind("styles:\n  code: {font: Liberation Serif}\n", out _);

        // Assert: the defaults that the card states are those of the built-in theme
        Assert.Contains("default `0.9`", body, StringComparison.Ordinal);
        Assert.Equal(0.9, builtIn.InlineCode.SizeScale);
        Assert.Null(builtIn.InlineCode.Size);
        Assert.Null(builtIn.InlineCode.Color);
        Assert.Null(builtIn.InlineCode.Background);
        Assert.Contains("Liberation Mono", body, StringComparison.Ordinal);
        Assert.Equal(builtIn.Code.Text.Family, builtIn.InlineCode.Family);
        Assert.Equal("Liberation Mono", builtIn.InlineCode.Family);

        // Assert: the family follows the code style, as the card says
        Assert.Equal(followsCode.Code.Text.Family, followsCode.InlineCode.Family);

        // Assert: a size with a scale is one PM0012 error, and neither value is applied, as the card says
        Assert.Contains("both in one map is a `PM0012` error", body, StringComparison.Ordinal);
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Null(both.InlineCode.Size);
        Assert.Equal(0.9, both.InlineCode.SizeScale);
    }

    /// <summary>
    ///     Test the number of a code block as the card states it: <c>number</c> numbers the caption of a block and not its
    ///     lines (the lines are numbered by the fence option <c>line-numbers</c>), the built-in values are the ones that the
    ///     card names, and a theme with <c>number: false</c> drops the caption number but still shows the line numbers
    ///     that the fence asks for.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_CodeNumber_NumbersTheCaptionAndNotTheLines()
    {
        // Arrange: the card, the built-in values, and one fence with a caption, with and without line numbers
        var body = Flat("theme/code");
        var code = BuiltInTheme.Create(PageSize.Letter).Code;
        const string Numbered = "```csharp {caption=\"Count trees\" line-numbers}\nvar a = 1;\nreturn a;\n```\n";
        const string Plain = "```csharp {caption=\"Count trees\"}\nvar a = 1;\nreturn a;\n```\n";

        // Act: compile with the caption number on and off, and with and without the fence option
        var on = Compile("styles:\n  code: {number: true}\n", Numbered);
        var off = Compile("styles:\n  code: {number: false}\n", Numbered);
        var offPlain = Compile("styles:\n  code: {number: false}\n", Plain);

        // Assert: the card states the defaults of the built-in theme
        Assert.True(code.Number);
        Assert.Contains("default `true`", body, StringComparison.Ordinal);
        Assert.Equal(CodeStyle.DefaultLabel, code.Label);
        Assert.Contains("default `Listing {n}: `", body, StringComparison.Ordinal);
        Assert.Equal(Rgb.FromHex("#5F6672"), code.EffectiveLineNumberColor);
        Assert.Contains("default `#5F6672`", body, StringComparison.Ordinal);

        // Assert: the card says that the lines are numbered by the fence, and the theme only numbers the caption
        Assert.Contains("`line-numbers`", body, StringComparison.Ordinal);
        Assert.Contains("It does not number the lines", body, StringComparison.Ordinal);
        Assert.Contains("Listing 1: Count trees", on.AllText, StringComparison.Ordinal);
        Assert.Contains("Count trees", off.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Listing 1:", off.AllText, StringComparison.Ordinal);

        // Assert: the fence option still adds the numbers when the theme does not number the caption, so the two differ
        Assert.NotEqual(off.Bytes, offPlain.Bytes);
    }

    /// <summary>
    ///     Test <c>show-empty</c> as the cards state it: it leaves an empty group out only when the groups are chosen by
    ///     the theme, and a part that names its groups prints the empty group anyway.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_ShowEmpty_AppliesToThemeGroupsAndNotToNamedGroups()
    {
        // Arrange: the cards, and the built-in group that has show-empty off and a project whose metadata has no reviewer
        var signatories = Flat("theme/signatories");
        var signatures = Flat("signatures");
        var reviewers = new SignatoryStyle().Groups.Single(group => group.Id == "reviewers");

        // Act: a signatory part without groups, and one that names the reviewers
        var chosenByTheme = CompileProject("  - {id: sign, kind: signatories, start: next}\n");
        var named = CompileProject("  - {id: sign, kind: signatories, groups: [reviewers], start: next}\n");

        // Assert: the group is empty with show-empty off
        Assert.False(reviewers.ShowEmpty);

        // Assert: the theme leaves the empty group out, and the part that names it prints it
        Assert.DoesNotContain("Reviewers", chosenByTheme.AllText, StringComparison.Ordinal);
        Assert.Contains("Authors", chosenByTheme.AllText, StringComparison.Ordinal);
        Assert.Contains("Reviewers", named.AllText, StringComparison.Ordinal);

        // Assert: the cards say so
        Assert.Contains("only when the groups are chosen by the theme", signatories, StringComparison.Ordinal);
        Assert.Contains("even an empty one", signatories, StringComparison.Ordinal);
        Assert.Contains("is printed even when it has no signer", signatures, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test the sets of keys that the card of the typography states: the text keys and the block keys are not accepted
    ///     by every style, so the styles that the card names as having their own key sets report the keys of the other set
    ///     as unknown, while the styles that the card gives the two sets accept them.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_TypographyKeys_AreNotSharedByEveryStyle()
    {
        // Arrange: the card, the styles that it says share the sets, and the styles that it says have their own
        var body = Flat("theme/typography");
        string[] sharing = ["body", "h1", "h6", "toc-title", "toc-1", "toc-6", "callout"];
        string[] own = ["code", "quote", "list", "rule", "link", "inline-code", "figure", "table", "caption"];
        string[] withTextKeys = ["code", "table", "caption"];
        string[] withoutTextKeys = ["quote", "list", "rule", "link", "figure"];

        // Act: write a key at a style, and read the unknown-key warnings
        static string Unknown(string style, string key)
        {
            Bind($"styles:\n  {style}: {{{key}: 1}}\n", out var diagnostics);
            return string.Join(',', diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => d.Message));
        }

        // Assert: the card names every style with its own sets, and says that the sets are not shared by them
        Assert.All(own, style => Assert.Contains($"`{style}`", body, StringComparison.Ordinal));
        Assert.Contains("have key sets of their own", body, StringComparison.Ordinal);

        // Assert: the styles that share the sets accept a text key and a block key
        Assert.All(sharing, style => Assert.Equal(string.Empty, Unknown(style, "size") + Unknown(style, "keep-with-next")));

        // Assert: none of the styles with their own sets takes the block keys of the shared set
        Assert.All(own, style => Assert.Contains("'keep-with-next'", Unknown(style, "keep-with-next"), StringComparison.Ordinal));

        // Assert: some of them take the text keys, as the card says, and the others do not
        Assert.All(withTextKeys, style => Assert.Equal(string.Empty, Unknown(style, "font")));
        Assert.All(withoutTextKeys, style => Assert.Contains("'font'", Unknown(style, "font"), StringComparison.Ordinal));

        // Assert: the styles of the contents levels have an indent that the body lacks
        Assert.Equal(string.Empty, Unknown("toc-3", "indent"));
        Assert.Contains("'indent'", Unknown("body", "indent"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test <c>typography.break-tokens</c> as the card states it: it is off by default, and it is <c>true</c> (not
    ///     <c>false</c>) that lets a word wider than a line break at its natural points, while <c>false</c> keeps the
    ///     standard wrap after the hyphens of a long word.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_TypographyBreakTokens_TrueBreaksAndFalseIsTheDefault()
    {
        // Arrange: the card, the built-in theme, and themes that set the key both ways
        var body = Flat("theme/typography");
        var builtIn = BuiltInTheme.Create(PageSize.Letter);

        // Act
        var on = Bind("typography: {break-tokens: true}\n", out var onDiagnostics);
        var off = Bind("typography: {break-tokens: false}\n", out var offDiagnostics);

        // Assert: the default of the card is the default of the theme, and the key is read both ways
        Assert.Contains("`break-tokens: true` lets a word wider than a line break", body, StringComparison.Ordinal);
        Assert.Contains("`false` (the default) skips them", body, StringComparison.Ordinal);
        Assert.DoesNotContain("`break-tokens` (`false`) lets", body, StringComparison.Ordinal);
        Assert.False(builtIn.Typography.BreakTokens);
        Assert.True(on.Typography.BreakTokens);
        Assert.False(off.Typography.BreakTokens);
        Assert.Empty(onDiagnostics);
        Assert.Empty(offDiagnostics);
    }

    /// <summary>
    ///     Test the alignment after the width of a row field as the signatory cards state it: the details card shows
    ///     <c>{group:80pt:right}</c>, names the three words, says that the text is aligned line by line, and names
    ///     <c>PM0016</c> for another word; every valid alignment compiles in strict mode without a diagnostic, and a word that
    ///     is not valid is one <c>PM0016</c>, a warning that becomes an error with <c>strict</c>, while the signer is still
    ///     printed.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_SignatoryRowAlign_ValidWordsCompileAndBadOnesArePM0016()
    {
        // Arrange
        var body = Flat("theme/signatories-details");
        string[] valid = ["{group:50pt:right}", "{group:50pt:center}", "{name:10ch:left}", "{role:1in:right|n/a}"];
        string[] malformed = ["{group:80pt:middle}", "{group:80pt:justify}", "{group:80pt:}"];

        // Act
        var good = CompileRows(string.Concat(valid), strict: true);
        var bad = malformed.Select(word => (Word: word, Lax: CompileRows(word, strict: false), Strict: CompileRows(word, strict: true))).ToList();

        // Assert: the cards state the syntax, the words, the line by line rule, and the diagnostic
        Assert.Contains("`{group:80pt:right}`", body, StringComparison.Ordinal);
        Assert.Contains("`{group:80pt:middle}`", body, StringComparison.Ordinal);
        Assert.Contains("`left`, `center`, or `right`", body, StringComparison.Ordinal);
        Assert.Contains("`center` centers it, and `left` is the default", body, StringComparison.Ordinal);
        Assert.Contains("aligned line by line", body, StringComparison.Ordinal);
        Assert.Contains("an alignment word that is not `left`, `center`, or `right`", body, StringComparison.Ordinal);

        // Assert: the valid alignments are accepted, so the strict build reports nothing and prints the signer
        Assert.DoesNotContain(good.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Ada Quill", good.Text, StringComparison.Ordinal);

        // Assert: each malformed word is one PM0016, a warning that is an error with strict, and no signer is lost
        Assert.All(bad, build =>
        {
            var warning = Assert.Single(build.Lax.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            var error = Assert.Single(build.Strict.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
            Assert.Equal(DiagnosticSeverity.Error, error.Severity);
            Assert.Contains("Ada Quill", build.Lax.Text, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Test the styles of the titles of the generated parts as the headings card states them: the card names the five
    ///     styles and the chains (<c>revisions-title</c> and <c>signatories-title</c> start from <c>h1</c>; the titles of the
    ///     lists from <c>list-title</c>, which starts from <c>toc-title</c>), the theme binder reads every name without a
    ///     diagnostic, a style starts from the one it falls back to, and a theme that sets only <c>toc-title</c> styles the
    ///     titles of the lists with it.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_TitleStyles_ChainsAreAsTheCardsState()
    {
        // Arrange
        var body = Flat("theme/headings");
        var theme = Bind(
            "styles:\n  h1: {size: 22}\n  toc-title: {size: 15}\n  revisions-title: {align: center}\n  signatories-title: {align: right}\n"
            + "  list-title: {align: right}\n  list-of-tables-title: {italic: true}\n",
            out var diagnostics);
        var onlyToc = Bind("styles:\n  toc-title: {size: 15}\n", out var onlyTocDiagnostics);

        // Assert: the card names the styles and the chains
        foreach (var name in new[] { "revisions-title", "signatories-title", "list-title", "list-of-figures-title", "list-of-tables-title" })
        {
            Assert.Contains($"`{name}`", body, StringComparison.Ordinal);
        }

        Assert.Contains("`revisions-title` and `signatories-title`: start from `h1`", body, StringComparison.Ordinal);
        Assert.Contains("starts from `toc-title`", body, StringComparison.Ordinal);
        Assert.Contains("`list-of-figures-title` and `list-of-tables-title`: one list; start from `list-title`", body, StringComparison.Ordinal);
        Assert.Contains("a theme that sets only `toc-title` styles them too", body, StringComparison.Ordinal);
        Assert.Contains("The title stays a level-1 heading", body, StringComparison.Ordinal);

        // Assert: every name is accepted, and each starts from the style it falls back to
        Assert.Empty(diagnostics);
        Assert.Equal((22.0, TextAlignment.Center), (theme.GetTitleStyle("revisions-title").Text.Size, theme.GetTitleStyle("revisions-title").Alignment));
        Assert.Equal((22.0, TextAlignment.Right), (theme.GetTitleStyle("signatories-title").Text.Size, theme.GetTitleStyle("signatories-title").Alignment));
        Assert.Equal((15.0, TextAlignment.Right), (theme.GetTitleStyle("list-title").Text.Size, theme.GetTitleStyle("list-title").Alignment));
        Assert.Equal((15.0, TextAlignment.Right, false), (theme.GetTitleStyle("list-of-figures-title").Text.Size, theme.GetTitleStyle("list-of-figures-title").Alignment, theme.GetTitleStyle("list-of-figures-title").Text.Italic));
        Assert.Equal((15.0, TextAlignment.Right, true), (theme.GetTitleStyle("list-of-tables-title").Text.Size, theme.GetTitleStyle("list-of-tables-title").Alignment, theme.GetTitleStyle("list-of-tables-title").Text.Italic));

        // Assert: a theme that sets only toc-title styles the lists with it
        Assert.Empty(onlyTocDiagnostics);
        Assert.Equal(onlyToc.TocTitleStyle, onlyToc.GetTitleStyle("list-of-figures-title"));
        Assert.Equal(onlyToc.TocTitleStyle, onlyToc.GetTitleStyle("list-of-tables-title"));
    }

    /// <summary>
    ///     Test the suffix of the heading numbers as the headings card states it: the card names <c>suffix</c>, one entry for
    ///     each level, where it is printed and where it is not (a reference shows the bare number), and the shorter list;
    ///     the theme binder reads the list without a diagnostic, leaves it unset by default, and reports a text instead of a
    ///     list as <c>PM0012</c>.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_HeadingSuffix_KeyAndReachAreAsTheCardStates()
    {
        // Arrange
        var body = Flat("theme/headings");
        var plain = Bind("heading-numbers: {enabled: true}\n", out var plainDiagnostics);
        var set = Bind("heading-numbers: {enabled: true, depth: 3, format: \"{1}.{2}.{3}\", suffix: [\".\", \"\", \"\"]}\n", out var setDiagnostics);
        _ = Bind("heading-numbers: {enabled: true, suffix: \".\"}\n", out var badDiagnostics);

        // Assert: the card states the key, the shape, and the reach
        Assert.Contains("`suffix`: a list of text, one entry for each level, printed after the number of that level", body, StringComparison.Ordinal);
        Assert.Contains("`[\".\", \"\", \"\"]`", body, StringComparison.Ordinal);
        Assert.Contains("It is never put before the next number", body, StringComparison.Ordinal);
        Assert.Contains("A shorter list gives no text to the missing levels", body, StringComparison.Ordinal);
        Assert.Contains("It shows in the heading, the contents entry, and the bookmark", body, StringComparison.Ordinal);
        Assert.Contains("\"Section 1\" shows the bare number", body, StringComparison.Ordinal);
        Assert.Contains("Appendix numbers take it too", body, StringComparison.Ordinal);

        // Assert: unset by default, the list binds, a text instead of a list is PM0012
        Assert.Empty(plainDiagnostics);
        Assert.Null(plain.HeadingNumbers.Suffix);
        Assert.Empty(setDiagnostics);
        Assert.Equal([".", string.Empty, string.Empty], set.HeadingNumbers.Suffix!.Values);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, Assert.Single(badDiagnostics).Code);
    }

    /// <summary>
    ///     Test the alignment keys of the table style as the tables card states them: the card names <c>header-align</c> and
    ///     <c>align</c>, the three words, the order of the Markdown alignment, <c>align</c>, and left, the reach of
    ///     <c>header-align</c>, and the generated tables; the theme binder reads the words without a diagnostic, leaves both
    ///     keys unset by default, and reports another word as <c>PM0012</c>.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_TableAlignment_KeysAndPrecedenceAreAsTheCardStates()
    {
        // Arrange
        var body = Flat("theme/tables");
        var plain = Bind("styles:\n  table: {header-bold: true}\n", out var plainDiagnostics);
        var set = Bind("styles:\n  table: {header-align: center, align: right}\n", out var setDiagnostics);
        _ = Bind("styles:\n  table: {align: justify}\n", out var badDiagnostics);

        // Assert: the card states the keys, the words, and the precedence
        Assert.Contains("`header-align`, `align` | `left`, `center`, or `right`; neither is set by default", body, StringComparison.Ordinal);
        Assert.Contains("keeps that alignment in its data cells", body, StringComparison.Ordinal);
        Assert.Contains("`align` aligns the data cells of the other columns; without it they are left", body, StringComparison.Ordinal);
        Assert.Contains("`header-align` aligns every header cell, also in a column the Markdown aligns", body, StringComparison.Ordinal);
        Assert.Contains("a header cell without it follows the cells of its column", body, StringComparison.Ordinal);
        Assert.Contains("The revision history and the signer table take both keys", body, StringComparison.Ordinal);
        Assert.Contains("`align: justify`", body, StringComparison.Ordinal);

        // Assert: neither key is set by default, and the words bind
        Assert.Empty(plainDiagnostics);
        Assert.Null(plain.EffectiveTable.HeaderAlign);
        Assert.Null(plain.EffectiveTable.Align);
        Assert.Empty(setDiagnostics);
        Assert.Equal((TextAlignment.Center, TextAlignment.Right), (set.EffectiveTable.HeaderAlign, set.EffectiveTable.Align));

        // Assert: another word is PM0012
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, Assert.Single(badDiagnostics).Code);
    }

    /// <summary>
    ///     Test the widths of the rows of the stacked layout as the signatory cards state them: the details card names the
    ///     units, the limits of the width parser, the wrapping, and <c>PM0016</c>, and the signatories card points to it;
    ///     every width the card shows as valid compiles in strict mode without a diagnostic, and every width it shows as not
    ///     valid is one <c>PM0016</c>, a warning that becomes an error with <c>strict</c>, while the signer is still printed.
    /// </summary>
    [Fact]
    public void PrintMarkHelpThemeFacts_SignatoryRowWidths_ValidWidthsCompileAndBadOnesArePM0016()
    {
        // Arrange: the cards and the widths that the details card shows as valid and as not valid
        var body = Flat("theme/signatories-details");
        var overview = Flat("theme/signatories");
        string[] valid = ["{group:60pt}", "{name:30ch}", "{role:2in|n/a}", "{gap:60pt}"];
        string[] malformed = ["{group:60xx}", "{gap:0pt}", "{group:2em}", "{group:10%}", "{name:3000pt}", "{name:1.5ch}"];

        // Act: one strict build with every valid width, and a lax and a strict build for each malformed one
        var good = CompileRows(string.Concat(valid), strict: true);
        var bad = malformed.Select(width => (Width: width, Lax: CompileRows(width, strict: false), Strict: CompileRows(width, strict: true))).ToList();

        // Assert: the card states the units, the limits of the parser, the wrapping, and the diagnostic
        Assert.All(valid.Concat(malformed), width => Assert.Contains($"`{width}`", body, StringComparison.Ordinal));
        Assert.Contains("`pt` or no unit, `mm`, `cm`, `in`, or `ch`", body, StringComparison.Ordinal);
        Assert.Contains($"a whole number from 1 to {SignatoryRowWidth.MaxCharacters}", body, StringComparison.Ordinal);
        Assert.Contains($"more than 0 and at most {SignatoryRowWidth.MaxPoints.ToString(CultureInfo.InvariantCulture)} points", body, StringComparison.Ordinal);
        Assert.Contains("is never cut", body, StringComparison.Ordinal);
        Assert.Contains("is `PM0016`", body, StringComparison.Ordinal);
        Assert.Contains("`PM0016` (an error with `strict`)", body, StringComparison.Ordinal);
        Assert.Contains("`{gap:60pt}` is empty space; see", overview, StringComparison.Ordinal);
        Assert.Contains("theme/signatories-details", overview, StringComparison.Ordinal);

        // Assert: the valid widths are accepted, so the strict build reports nothing and prints the signer
        Assert.DoesNotContain(good.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Contains("Ada Quill", good.Text, StringComparison.Ordinal);

        // Assert: each malformed width is one PM0016, a warning that is an error with strict, and no signer is lost
        Assert.All(bad, build =>
        {
            var warning = Assert.Single(build.Lax.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            var error = Assert.Single(build.Strict.Diagnostics, d => d.Code == DiagnosticCodes.BadField);
            Assert.Equal(DiagnosticSeverity.Error, error.Severity);
            Assert.Contains("Ada Quill", build.Lax.Text, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Gets the text of a card.
    /// </summary>
    /// <param name="id">The id of the card.</param>
    /// <returns>The body of the card.</returns>
    private static string Card(string id) => PrintMarkHelp.Catalog.Find(id)!.Body;

    /// <summary>
    ///     Gets the text of a card with every run of white space (a line break included) as one space, so that a phrase
    ///     that wraps over two lines of the card is found.
    /// </summary>
    /// <param name="id">The id of the card.</param>
    /// <returns>The text of the card on one line.</returns>
    private static string Flat(string id) => Whitespace().Replace(Card(id), " ");

    /// <summary>
    ///     Matches a run of white space.
    /// </summary>
    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    /// <summary>
    ///     Binds a theme text over nothing (as the binder tests do) and returns the theme.
    /// </summary>
    /// <param name="body">The theme text without the header line.</param>
    /// <param name="diagnostics">Receives every diagnostic of reading and binding.</param>
    /// <returns>The bound theme.</returns>
    private static Theme Bind(string body, out List<Diagnostic> diagnostics)
    {
        diagnostics = [];
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + body, Source, diagnostics)
            ?? throw new InvalidOperationException($"Not a valid theme: {string.Join("; ", diagnostics.Select(d => d.Message))}");
        return ThemeBinder.Bind(tree, diagnostics);
    }

    /// <summary>
    ///     Compiles a Markdown document with a theme given as text.
    /// </summary>
    /// <param name="theme">The theme text without the header line.</param>
    /// <param name="markdown">The Markdown of the document.</param>
    /// <returns>The PDF file, read back.</returns>
    private static PdfReadback Compile(string theme, string markdown)
    {
        var options = new CompileOptions { Themes = [new ThemeSource("fact-theme", "printmark-theme: 1\n" + theme)] };
        var bytes = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", markdown)], out _);
        return PdfReadback.Open(bytes);
    }

    /// <summary>
    ///     Compiles a project that has a chapter, one author, and the given signatory part.
    /// </summary>
    /// <param name="part">The line of the signatory part, as the entry of a list.</param>
    /// <returns>The PDF file, read back.</returns>
    private static PdfReadback CompileProject(string part)
    {
        using var scratch = ScratchDirectory.Create("printmark_help_facts_");
        File.WriteAllText(Path.Join(scratch.Path, "a.markdown"), "# Sheet\n\nText.\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\nmetadata:\n  title: Sheet\n  author: [{name: Ada Quill, role: Author}]\nparts:\n  - {id: body, files: [a.markdown]}\n" + part);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler().Compile(project, out _));
    }

    /// <summary>
    ///     The diagnostics and the text of a compiled project.
    /// </summary>
    /// <param name="Diagnostics">The diagnostics of the load followed by those of the compilation.</param>
    /// <param name="Text">The text of the PDF file, or an empty text when the load failed.</param>
    private sealed record RowBuild(IReadOnlyList<Diagnostic> Diagnostics, string Text);

    /// <summary>
    ///     Compiles a project with one author, a chapter, and a stacked signatory part whose first row is the given
    ///     template followed by a signing line and whose second row is the name, so that the signer stays visible.
    /// </summary>
    /// <param name="row">The text of the first row template, before its signing line.</param>
    /// <param name="strict">Whether the project is compiled in strict mode.</param>
    /// <returns>The diagnostics and the text of the PDF file.</returns>
    private static RowBuild CompileRows(string row, bool strict)
    {
        using var scratch = ScratchDirectory.Create("printmark_help_rows_");
        File.WriteAllText(Path.Join(scratch.Path, "a.markdown"), "# Sheet\n\nText.\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "rows.theme.yaml"),
            $"printmark-theme: 1\nsignatories:\n  layout: stacked\n  rows: [\"{row} {{signature-line:100pt}}\", \"{{name}}\"]\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            "printmark: 1\ntheme: [rows.theme.yaml]\nmetadata:\n  title: Sheet\n  author: [{name: Ada Quill, role: Author}]\n"
            + "parts:\n  - {id: body, files: [a.markdown]}\n  - {id: sign, kind: signatories, groups: [authors], start: next}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = strict });
        if (project.HasErrors)
        {
            return new RowBuild(project.Diagnostics, string.Empty);
        }

        var bytes = new PrintMarkCompiler().Compile(project, out var result);
        return new RowBuild(result.Diagnostics, PdfReadback.Open(bytes).AllText);
    }

    /// <summary>
    ///     Finds the bullet of a key in a section of a card: the line that starts with the key in backticks and the lines
    ///     that continue it.
    /// </summary>
    /// <param name="body">The text of the card.</param>
    /// <param name="section">The title of the section.</param>
    /// <param name="key">The key.</param>
    /// <returns>The text of the bullet on one line, or <see langword="null"/> when the section has no such bullet.</returns>
    private static string? Bullet(string body, string section, string key)
    {
        var lines = body.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var start = lines.IndexOf("## " + section);
        if (start < 0)
        {
            return null;
        }

        var end = lines.FindIndex(start + 1, line => line.StartsWith("## ", StringComparison.Ordinal));
        end = end < 0 ? lines.Count : end;
        var first = lines.FindIndex(start + 1, end - start - 1, line => line.StartsWith($"- `{key}`:", StringComparison.Ordinal));
        if (first < 0)
        {
            return null;
        }

        var text = lines[first];
        for (var i = first + 1; i < end && lines[i].StartsWith("  ", StringComparison.Ordinal); i++)
        {
            text += " " + lines[i].Trim();
        }

        return text;
    }

    /// <summary>
    ///     Compares what a card states for a number with what the binder does.
    /// </summary>
    /// <param name="fact">The number.</param>
    /// <param name="statement">The text to read instead of the bullet of the card (for the negative controls), or <see langword="null"/>.</param>
    /// <returns>The problems; empty when the statement is true.</returns>
    private static List<string> Check(Fact fact, string? statement = null)
    {
        var problems = new List<string>();
        var label = $"{fact.CardId} {fact.Section} '{fact.Key}'";
        var bullet = statement ?? Bullet(Card(fact.CardId), fact.Section, fact.Key);
        var range = bullet is null ? null : RangeText().Match(bullet);
        if (range is not { Success: true })
        {
            problems.Add($"{label}: the card states no range");
            return problems;
        }

        var least = double.Parse(range.Groups["min"].Value, CultureInfo.InvariantCulture);
        var largest = double.Parse(range.Groups["max"].Value, CultureInfo.InvariantCulture);

        // The default of the empty theme, and the default that the card names
        var baseline = Read(fact, fact.Baseline, out _);
        var named = DefaultText().Match(bullet!);
        if (named.Success && !Same(double.Parse(named.Groups["value"].Value, CultureInfo.InvariantCulture), baseline))
        {
            problems.Add($"{label}: the card gives the default {named.Groups["value"].Value} but the binder uses {baseline.ToString(CultureInfo.InvariantCulture)}");
        }

        // The two ends of the range are accepted and set
        foreach (var edge in new[] { least, largest })
        {
            var value = Read(fact, fact.Template.Replace("{0}", edge.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal), out var diagnostics);
            if (diagnostics.Count != 0 || !Same(value, edge))
            {
                problems.Add($"{label}: the card gives the range {least} to {largest} but {edge.ToString(CultureInfo.InvariantCulture)} is not accepted ({diagnostics.Count} diagnostics, value {value.ToString(CultureInfo.InvariantCulture)})");
            }
        }

        // A value a little outside either end is one error and leaves the default in effect
        foreach (var outside in new[] { least - 0.01, largest + 0.01 })
        {
            var value = Read(fact, fact.Template.Replace("{0}", outside.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal), out var diagnostics);
            var error = diagnostics.Count == 1 && diagnostics[0].Code == DiagnosticCodes.ProjectFileProblem;
            if (!error || !Same(value, baseline))
            {
                problems.Add($"{label}: the card gives the range {least} to {largest} but {outside.ToString(CultureInfo.InvariantCulture)} is not one error that keeps the default");
            }
        }

        return problems;
    }

    /// <summary>
    ///     Binds a theme text and reads one value from the theme.
    /// </summary>
    /// <param name="fact">The number.</param>
    /// <param name="body">The theme text without the header line.</param>
    /// <param name="diagnostics">Receives the diagnostics.</param>
    /// <returns>The value; not a number when the key is not set.</returns>
    private static double Read(Fact fact, string body, out List<Diagnostic> diagnostics) =>
        fact.ReadValue(Bind(body, out diagnostics));

    /// <summary>
    ///     Compares two numbers, two values that are not numbers being the same.
    /// </summary>
    /// <param name="a">The first number.</param>
    /// <param name="b">The second number.</param>
    /// <returns><see langword="true"/> when both are not numbers or differ by less than a millionth.</returns>
    private static bool Same(double a, double b) =>
        (double.IsNaN(a) && double.IsNaN(b)) || Math.Abs(a - b) < 1e-6;
}
