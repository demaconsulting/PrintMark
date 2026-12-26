using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for the theme values of the Markdown extensions: the definition list style (<c>styles.definitions</c>), the
///     boxes of task lists (<c>styles.list</c>), and the size and shift of superscripts and subscripts
///     (<c>typography</c>): the defaults, what the binder reads, what it reports, and how themes compare.
/// </summary>
public class MarkdownStyleTests
{
    /// <summary>
    ///     Binds a theme from YAML text.
    /// </summary>
    /// <param name="yaml">The YAML of the theme without the version line.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The theme.</returns>
    private static Theme Bind(string yaml, out List<Diagnostic> diagnostics) => TableTestSupport.BindTheme(yaml, out diagnostics);

    /// <summary>
    ///     Proves that the built-in theme has the documented defaults: bold terms, a 24 point indent, the ballot boxes, and
    ///     scripts at seven tenths of the size.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Defaults_AreTheDocumentedValues()
    {
        // Act
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert
        Assert.Equal(DefinitionStyle.Default, theme.Markdown.Definitions);
        Assert.Null(theme.Markdown.Definitions.Term);
        Assert.Equal((24.0, 2.0, 8.0, 0.0, 8.0), (DefinitionStyle.Default.Indent, DefinitionStyle.Default.TermGap, DefinitionStyle.Default.ItemSpacing, DefinitionStyle.Default.SpaceBefore, DefinitionStyle.Default.SpaceAfter));
        Assert.Equal(theme.Body.Text with { Weight = 700 }, theme.GetDefinitionTerm());
        Assert.Equal(("\u2610", "\u2611", null), (theme.List.TaskUnchecked, theme.List.TaskChecked, theme.List.TaskColor));
        Assert.Equal((0.7, 0.35, 0.15), (theme.Typography.ScriptScale, theme.Typography.SuperscriptRise, theme.Typography.SubscriptDrop));
    }

    /// <summary>
    ///     Proves that the built-in theme file binds to the new values of the built-in theme.
    /// </summary>
    [Fact]
    public void MarkdownStyle_BuiltInThemeFile_BindsToTheNewValuesOfTheBuiltInTheme()
    {
        // Act
        var bound = Bind(string.Empty, out var diagnostics);
        var builtIn = BuiltInTheme.Create(PageSize.Letter);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(builtIn.Markdown, bound.Markdown);
        Assert.Equal(builtIn.List, bound.List);
        Assert.Equal(builtIn.Typography, bound.Typography);
    }

    /// <summary>
    ///     Proves that every key of the definition style is read, and that a term map changes the keys it states only.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Binder_DefinitionKeys_AreRead()
    {
        // Act
        var theme = Bind(
            "styles:\n  definitions:\n    term: {font: Liberation Serif, size: 13, color: \"#112233\", line-height: 1.2, bold: false, italic: true, letter-spacing: 1, text-transform: uppercase, font-variant: small-caps, small-caps-size: 70%}\n    indent: 30\n    term-gap: 3\n    item-spacing: 9\n    space-before: 4\n    space-after: 6\n",
            out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var definitions = theme.Markdown.Definitions;
        Assert.Equal((30.0, 3.0, 9.0, 4.0, 6.0), (definitions.Indent, definitions.TermGap, definitions.ItemSpacing, definitions.SpaceBefore, definitions.SpaceAfter));
        var term = definitions.Term!;
        Assert.Equal(("Liberation Serif", 13.0, false, true, Rgb.FromHex("#112233"), 1.2), (term.Family, term.Size, term.Bold, term.Italic, term.Color, term.LineHeight));
        Assert.Equal((TextTransform.Uppercase, 1.0, true, 0.7), (term.Transform, term.LetterSpacing, term.SmallCaps, term.SmallCapsSize));
    }

    /// <summary>
    ///     Proves that the terms follow the body text when the body style comes after the definition style in the file.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Binder_TermsFollowTheBodyWhateverTheOrderOfTheStyles()
    {
        // Act
        var theme = Bind("styles:\n  definitions:\n    term: {italic: true}\n  body: {size: 12, color: \"#223344\"}\n", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var term = theme.GetDefinitionTerm();
        Assert.Equal((12.0, true, true, Rgb.FromHex("#223344")), (term.Size, term.Bold, term.Italic, term.Color));
    }

    /// <summary>
    ///     Proves that a style that states no term keeps the body in bold, also after the body changes.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Binder_NoTermMap_TermsAreTheBoldBody()
    {
        // Act
        var theme = Bind("styles:\n  definitions: {indent: 10}\n  body: {size: 12}\n", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(theme.Markdown.Definitions.Term);
        Assert.Equal((12.0, true), (theme.GetDefinitionTerm().Size, theme.GetDefinitionTerm().Bold));
    }

    /// <summary>
    ///     Proves that the keys of the list style for task boxes and the typography keys are read.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Binder_TaskAndScriptKeys_AreRead()
    {
        // Act
        var theme = Bind(
            "styles:\n  list: {task-unchecked: \"[ ]\", task-checked: \"[x]\", task-color: \"#AA0000\"}\ntypography: {script-scale: 0.6, superscript-rise: 0.4, subscript-drop: 0.2}\n",
            out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(("[ ]", "[x]", Rgb.FromHex("#AA0000")), (theme.List.TaskUnchecked, theme.List.TaskChecked, theme.List.TaskColor));
        Assert.Equal((0.6, 0.4, 0.2), (theme.Typography.ScriptScale, theme.Typography.SuperscriptRise, theme.Typography.SubscriptDrop));
    }

    /// <summary>
    ///     Proves that a wrong value is reported with the problem code and keeps the default, for each new key.
    /// </summary>
    /// <param name="yaml">The theme text with one wrong value.</param>
    [Theory]
    [InlineData("typography: {script-scale: 2}\n")]
    [InlineData("typography: {script-scale: tiny}\n")]
    [InlineData("typography: {superscript-rise: -1}\n")]
    [InlineData("typography: {subscript-drop: 5}\n")]
    [InlineData("styles:\n  list: {task-color: red}\n")]
    [InlineData("styles:\n  list: {task-checked: [a, b]}\n")]
    [InlineData("styles:\n  definitions: {indent: 900}\n")]
    [InlineData("styles:\n  definitions: {term-gap: -1}\n")]
    [InlineData("styles:\n  definitions: {item-spacing: lots}\n")]
    [InlineData("styles:\n  definitions: {space-after: 5000}\n")]
    [InlineData("styles:\n  definitions: {term: 12}\n")]
    [InlineData("styles:\n  definitions:\n    term: {size: 0}\n")]
    [InlineData("styles:\n  definitions:\n    term: {color: nope}\n")]
    public void MarkdownStyle_Binder_WrongValue_IsReportedAndTheDefaultStays(string yaml)
    {
        // Act
        var theme = Bind(yaml, out var diagnostics);

        // Assert
        var problem = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, problem.Code);
        var builtIn = BuiltInTheme.Create(PageSize.Letter);
        Assert.Equal(builtIn.Typography, theme.Typography);
        Assert.Equal(builtIn.GetDefinitionTerm(), theme.GetDefinitionTerm());
        Assert.Equal(builtIn.Markdown.Definitions with { Term = null }, theme.Markdown.Definitions with { Term = null });
        Assert.Equal(builtIn.List, theme.List);
    }

    /// <summary>
    ///     Proves that an unknown key in the definition style, in its term, and a key of the block styles that the style
    ///     lacks are reported as unknown keys.
    /// </summary>
    /// <param name="yaml">The theme text with one unknown key.</param>
    [Theory]
    [InlineData("styles:\n  definitions: {bold: true}\n")]
    [InlineData("styles:\n  definitions: {tem: {bold: true}}\n")]
    [InlineData("styles:\n  definitions:\n    term: {align: left}\n")]
    [InlineData("styles:\n  definitions:\n    term: {indent: 3}\n")]
    public void MarkdownStyle_Binder_UnknownKey_IsReported(string yaml)
    {
        // Act
        _ = Bind(yaml, out var diagnostics);

        // Assert
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
    }

    /// <summary>
    ///     Proves that a template can restyle the definitions for its own pages, and that a key the template leaves out
    ///     keeps the value of the theme.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Binder_TemplateStyles_AcceptDefinitions()
    {
        // Act
        var theme = Bind("page-templates:\n  body:\n    styles:\n      definitions: {indent: 50}\n", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(DefinitionStyle.Default.Indent, theme.Markdown.Definitions.Indent);
    }

    /// <summary>
    ///     Proves that two themes that differ in a new value are not equal and that equal themes have the same hash code.
    /// </summary>
    [Fact]
    public void MarkdownStyle_Equality_DiffersInEveryNewValueAndHashesTheSame()
    {
        // Arrange
        var baseline = BuiltInTheme.Create(PageSize.Letter);
        var same = BuiltInTheme.Create(PageSize.Letter);

        // Act
        var variants = new[]
        {
            baseline with { Markdown = new MarkdownStyle(DefinitionStyle.Default with { Indent = 30 }) },
            baseline with { Markdown = new MarkdownStyle(DefinitionStyle.Default with { Term = baseline.Body.Text }) },
            baseline with { List = baseline.List with { TaskUnchecked = "o" } },
            baseline with { List = baseline.List with { TaskChecked = "x" } },
            baseline with { List = baseline.List with { TaskColor = new Rgb(1, 2, 3) } },
            baseline with { Typography = baseline.Typography with { ScriptScale = 0.5 } },
            baseline with { Typography = baseline.Typography with { SuperscriptRise = 0.5 } },
            baseline with { Typography = baseline.Typography with { SubscriptDrop = 0.5 } }
        };

        // Assert
        Assert.Equal(baseline, same);
        Assert.Equal(baseline.GetHashCode(), same.GetHashCode());
        Assert.All(variants, variant => Assert.NotEqual(baseline, variant));
        Assert.Equal(variants.Length, variants.Distinct().Count());
        Assert.Equal(
            baseline.List with { TaskColor = new Rgb(1, 2, 3) },
            baseline.List with { TaskColor = new Rgb(1, 2, 3) });
        Assert.Equal(
            (baseline.List with { TaskColor = new Rgb(1, 2, 3) }).GetHashCode(),
            (baseline.List with { TaskColor = new Rgb(1, 2, 3) }).GetHashCode());
    }
}
