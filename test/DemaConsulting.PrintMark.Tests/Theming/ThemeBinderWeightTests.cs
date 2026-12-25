using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the weight of text styles in the ThemeBinder unit: the <c>weight</c> key with its keywords and
///     numbers, <c>bold</c> as 700 or 400, the rule that <c>weight</c> wins and a disagreement is a PM0012 warning, an
///     invalid value as a PM0012 error that leaves the inherited weight, and the inheritance of the weight between
///     styles. The theme text is read with the ThemeLayers unit, a documented dependency.
/// </summary>
public class ThemeBinderWeightTests
{
    /// <summary>
    ///     The name that the theme text of the tests is read under.
    /// </summary>
    private const string Source = "weights.yaml";

    /// <summary>
    ///     Binds theme text on top of the built-in theme.
    /// </summary>
    /// <param name="yaml">The keys of the theme, without the header.</param>
    /// <param name="diagnostics">Receives the problems of reading and binding.</param>
    /// <returns>The bound theme.</returns>
    private static Theme Bind(string yaml, List<Diagnostic> diagnostics)
    {
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, Source, diagnostics)
            ?? throw new InvalidOperationException("The theme text of the test is not valid.");
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
    }

    /// <summary>
    ///     Proves that the built-in theme has regular body text and bold headings, as weights.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_NoWeightKey_KeepsTheBuiltInWeights()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("styles: {body: {size: 11}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(400, theme.Body.Text.Weight);
        Assert.All(theme.Headings, heading => Assert.Equal(700, heading.Text.Weight));
    }

    /// <summary>
    ///     Proves that every keyword of the weight key gives its weight, in body text.
    /// </summary>
    [Theory]
    [InlineData("thin", 100)]
    [InlineData("extra-light", 200)]
    [InlineData("light", 300)]
    [InlineData("regular", 400)]
    [InlineData("normal", 400)]
    [InlineData("medium", 500)]
    [InlineData("semi-bold", 600)]
    [InlineData("bold", 700)]
    [InlineData("extra-bold", 800)]
    [InlineData("black", 900)]
    public void ThemeBinder_Bind_WeightKeyword_SetsTheWeight(string keyword, int expected)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles: {{body: {{weight: {keyword}}}}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(expected, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves that a whole number from 100 to 900 is a weight, also between the keywords, and that a quoted keyword
    ///     counts.
    /// </summary>
    [Theory]
    [InlineData("100", 100)]
    [InlineData("350", 350)]
    [InlineData("900", 900)]
    [InlineData("\"light\"", 300)]
    public void ThemeBinder_Bind_WeightNumber_SetsTheWeight(string value, int expected)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles: {{h1: {{weight: {value}}}}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(expected, theme.Headings[0].Text.Weight);
    }

    /// <summary>
    ///     Proves that the weight is read in every kind of text style: headings, custom styles, tables, code, and the
    ///     character styles of spans, and that a style that does not state it keeps what it inherits.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_WeightInEveryKindOfStyle_IsRead()
    {
        // Arrange
        const string yaml = """
            styles:
              h1: {weight: extra-bold}
              h3: {weight: 300}
              furn: {weight: light}
              note: {size: 9, weight: medium}
              table: {weight: light}
              spans:
                soft: {weight: thin}
                firm: {bold: true}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(800, theme.Headings[0].Text.Weight);
        Assert.Equal(700, theme.Headings[1].Text.Weight);
        Assert.Equal(300, theme.Headings[2].Text.Weight);
        Assert.Equal(300, theme.Furniture.Text.Weight);
        Assert.Equal(500, theme.Styles["note"].Text.Weight);
        Assert.Equal(300, theme.Table!.Text.Weight);
        Assert.Equal(100, theme.Spans["soft"].Weight);
        Assert.Equal(700, theme.Spans["firm"].Weight);
        Assert.Equal(400, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves that the weight inherits like the other style properties: a level of the table of contents follows the body,
    ///     a custom style follows the furniture style, and a heading that states no weight keeps the bold of the built-in
    ///     theme.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_WeightNotStated_IsInherited()
    {
        // Arrange: a light body, and a custom style, a heading, and table of contents levels that state no weight
        const string yaml = """
            styles:
              body: {weight: light}
              note: {size: 9}
              toc-2: {size: 10}
              h2: {size: 20}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(theme.Furniture.Text.Weight, theme.Styles["note"].Text.Weight);
        Assert.Equal(300, theme.Styles["toc-2"].Text.Weight);
        Assert.Equal(700, theme.Headings[1].Text.Weight);
    }

    /// <summary>
    ///     Proves that <c>bold</c> is the weight 700 and <c>bold: false</c> is 400, with no diagnostic: it stays a valid way
    ///     to state a weight.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BoldKey_Is700OrFalseIs400()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("styles:\n  body: {bold: true}\n  h2: {bold: false}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(700, theme.Body.Text.Weight);
        Assert.Equal(400, theme.Headings[1].Text.Weight);
    }

    /// <summary>
    ///     Proves that a style that states <c>bold</c> and a <c>weight</c> that agree with it is silent, and that the weight
    ///     is the one of the <c>weight</c> key (800 with <c>bold: true</c>, 300 with <c>bold: false</c>).
    /// </summary>
    [Theory]
    [InlineData("bold: true, weight: extra-bold", 800)]
    [InlineData("bold: true, weight: 600", 600)]
    [InlineData("bold: false, weight: light", 300)]
    [InlineData("bold: false, weight: 599", 599)]
    [InlineData("weight: semi-bold, bold: true", 600)]
    public void ThemeBinder_Bind_BoldAndWeightAgree_WeightIsUsedSilently(string keys, int expected)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles:\n  body: {{{keys}}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(expected, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves the conflict rule: when <c>bold</c> and <c>weight</c> disagree, <c>weight</c> wins and the binder reports
    ///     a PM0012 warning at the weight, naming both keys and the style.
    /// </summary>
    [Theory]
    [InlineData("bold: true, weight: light", 300, "'bold: true' and 'weight: light' of 'body' disagree; 'weight' is used.")]
    [InlineData("bold: true, weight: 350", 350, "'bold: true' and 'weight: 350' of 'body' disagree; 'weight' is used.")]
    [InlineData("bold: false, weight: bold", 700, "'bold: false' and 'weight: bold' of 'body' disagree; 'weight' is used.")]
    [InlineData("weight: black, bold: false", 900, "'bold: false' and 'weight: black' of 'body' disagree; 'weight' is used.")]
    public void ThemeBinder_Bind_BoldAndWeightDisagree_WeightWinsWithAWarning(string keys, int expected, string message)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles:\n  body: {{{keys}}}\n", diagnostics);

        // Assert: one warning, PM0012, with the file and the line of the weight; the weight of the key is used
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, message), (warning.Severity, warning.Code, warning.Message));
        Assert.Equal((Source, 3), (warning.Source, warning.Line ?? 0));
        Assert.Equal(expected, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves that the conflict is found in a span class too, and that it names the class.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BoldAndWeightDisagreeInASpan_WarnsAndNamesTheClass()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("styles:\n  spans:\n    label: {bold: true, weight: thin}\n", diagnostics);

        // Assert
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem), (warning.Severity, warning.Code));
        Assert.Contains("the span class 'label'", warning.Message, StringComparison.Ordinal);
        Assert.Equal(100, theme.Spans["label"].Weight);
    }

    /// <summary>
    ///     Proves that a value that is not a weight is a PM0012 error that names the style and the allowed values, and that
    ///     the inherited weight stays (a body of 400, a heading of 700, a span without a weight).
    /// </summary>
    [Theory]
    [InlineData("heavy")]
    [InlineData("950")]
    [InlineData("99")]
    [InlineData("400.5")]
    [InlineData("-300")]
    [InlineData("\"300\"")]
    [InlineData("[300]")]
    [InlineData("Bold")]
    [InlineData("bolder")]
    public void ThemeBinder_Bind_InvalidWeight_IsAnErrorAndTheInheritedWeightStays(string value)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles:\n  body: {{weight: {value}}}\n  h1: {{weight: {value}}}\n  spans:\n    x: {{weight: {value}}}\n", diagnostics);

        // Assert: one error for each of the three styles, and nothing changed
        Assert.Equal(3, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem), (d.Severity, d.Code)));
        Assert.Contains(diagnostics, d => d.Message.StartsWith("'weight' of 'body' must be a whole number from 100 to 900 or one of thin, extra-light, light, regular, medium, semi-bold, bold, extra-bold, black (or normal).", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("'weight' of 'h1'", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("'weight' of the span class 'x'", StringComparison.Ordinal));
        Assert.Equal(400, theme.Body.Text.Weight);
        Assert.Equal(700, theme.Headings[0].Text.Weight);
        Assert.Null(theme.Spans["x"].Weight);
    }

    /// <summary>
    ///     Proves that an invalid weight with a valid <c>bold</c> leaves the <c>bold</c> in effect, and that an invalid
    ///     weight over an inherited lower layer keeps that layer's weight.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InvalidWeightWithBold_BoldStillCounts()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("styles:\n  body: {weight: heavy, bold: true}\n", diagnostics);

        // Assert: the weight is the one error, and the bold of the same style applies
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal(700, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves that a key that is spelled wrong is still an unknown key (PM0013) and the weight stays.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_MisspelledWeightKey_IsAnUnknownKey()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("styles:\n  body: {wieght: light}\n", diagnostics);

        // Assert
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey), (warning.Severity, warning.Code));
        Assert.Equal(400, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves that the weight key is accepted at every place that accepts the other text keys (a block style, a table,
    ///     code, a table of contents level, and a span), so that no place reports it as unknown.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_WeightKeyAtEveryTextPlace_IsKnown()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {weight: light}
              h1: {weight: light}
              code: {weight: light}
              table: {weight: light}
              caption: {weight: light}
              toc-1: {weight: light}
              toc-title: {weight: light}
              furn: {weight: light}
              spans:
                a: {weight: light}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
    }
}
