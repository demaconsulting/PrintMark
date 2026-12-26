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
        var theme = Bind("styles:\n  body: {weights: light}\n", diagnostics);

        // Assert
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey), (warning.Severity, warning.Code));
        Assert.Equal(400, theme.Body.Text.Weight);
    }

    /// <summary>
    ///     Proves that the weight slots of a font family are read: every one of the 18 keys is known, the files of the
    ///     slots other than the four basic ones come in the order of the slots with the weight and slant of their key, and
    ///     the four basic files keep their own members.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_FontWeightSlots_AreReadWithTheirWeightAndSlant()
    {
        // Arrange: a family with all 18 slots
        var keys = FontWeight.FaceSlots.Select(slot => slot.Key).ToList();
        var yaml = "fonts:\n  Brand:\n" + string.Concat(keys.Select(key => $"    {key}: fonts/{key}.ttf\n"));

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Equal(18, keys.Count);
        Assert.Empty(diagnostics);
        var spec = theme.Fonts["Brand"];
        Assert.Equal(("fonts/regular.ttf", "fonts/bold.ttf", "fonts/italic.ttf", "fonts/bold-italic.ttf"), (spec.Regular, spec.Bold!, spec.Italic!, spec.BoldItalic!));
        Assert.Equal(14, spec.OtherFaces.Count);
        Assert.Equal(
            [
                ("fonts/thin.ttf", 100, false), ("fonts/thin-italic.ttf", 100, true),
                ("fonts/extra-light.ttf", 200, false), ("fonts/extra-light-italic.ttf", 200, true),
                ("fonts/light.ttf", 300, false), ("fonts/light-italic.ttf", 300, true),
                ("fonts/medium.ttf", 500, false), ("fonts/medium-italic.ttf", 500, true),
                ("fonts/semi-bold.ttf", 600, false), ("fonts/semi-bold-italic.ttf", 600, true),
                ("fonts/extra-bold.ttf", 800, false), ("fonts/extra-bold-italic.ttf", 800, true),
                ("fonts/black.ttf", 900, false), ("fonts/black-italic.ttf", 900, true)
            ],
            spec.OtherFaces.Select(face => (face.Path, face.Weight, face.Italic)));
    }

    /// <summary>
    ///     Proves that a family with only the four basic files has no other faces, equal to one built by hand, and that a
    ///     family may state a slot of another weight without a basic one except the required regular.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_FontWithoutWeightSlots_HasNoOtherFaces()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("fonts:\n  Plain: {regular: p.ttf, bold: pb.ttf}\n  Light: {regular: r.ttf, light: l.ttf}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new FontSpec("Plain", "p.ttf", "pb.ttf", null, null), theme.Fonts["Plain"]);
        Assert.Empty(theme.Fonts["Plain"].OtherFaces);
        Assert.Equal(new FontSpec("Light", "r.ttf", null, null, null, [new FontFileSpec("l.ttf", 300, false)]), theme.Fonts["Light"]);
    }

    /// <summary>
    ///     Proves that a slot name that does not exist is still an unknown key (PM0013), that a slot with a value that is
    ///     not a file path is a PM0012 error that leaves the slot out, and that the regular face is still required.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_FontWeightSlotProblems_AreReported()
    {
        // Act
        var unknown = new List<Diagnostic>();
        var unknownTheme = Bind("fonts:\n  Brand: {regular: r.ttf, semi-light: s.ttf, light: l.ttf}\n", unknown);
        var notText = new List<Diagnostic>();
        var notTextTheme = Bind("fonts:\n  Brand: {regular: r.ttf, extra-bold: [a.ttf], light: l.ttf}\n", notText);
        var noRegular = new List<Diagnostic>();
        var noRegularTheme = Bind("fonts:\n  Brand: {light: l.ttf}\n", noRegular);

        // Assert
        var warning = Assert.Single(unknown);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey), (warning.Severity, warning.Code));
        Assert.Contains("semi-light", warning.Message, StringComparison.Ordinal);
        Assert.Equal([300], unknownTheme.Fonts["Brand"].OtherFaces.Select(face => face.Weight));
        var error = Assert.Single(notText);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem), (error.Severity, error.Code));
        Assert.Equal([300], notTextTheme.Fonts["Brand"].OtherFaces.Select(face => face.Weight));
        Assert.Contains(noRegular, d => d.Message.Contains("needs a 'regular' face", StringComparison.Ordinal));
        Assert.False(noRegularTheme.Fonts.ContainsKey("Brand"));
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

    /// <summary>
    ///     Proves that the binder notes the face that each style asks for, with the file, the line of the key, the style, and
    ///     the key (the first of weight, bold, italic, and font that the style has), for the report of a face that the
    ///     family lacks; a span class leaves the family open when it names none, a style with none of the keys asks for
    ///     nothing of its own, and the styles of the built-in theme are noted under its own name. The styles are noted in
    ///     the order in which the binder reads them (the table, which follows the body, is read after the other styles).
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_StylesThatAskForAFace_AreNotedWithTheirPlace()
    {
        // Arrange: line 1 is the header that Bind adds
        const string yaml = """
            styles:
              body: {font: Liberation Mono, weight: light}
              h1: {bold: true, italic: true}
              h2: {size: 20}
              table: {font: Noto Sans}
              spans:
                quiet: {weight: 300}
                tilt: {font: Montserrat, italic: true}

            """;
        var origins = new FaceOrigins();
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, Source, diagnostics)!;

        // Act
        ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics, origins);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(
            [
                ("Liberation Mono", 300, false, "style 'body'", "weight", 3),
                ("Liberation Sans", 700, true, "style 'h1'", "bold", 4),
                (null, 300, null, "span class 'quiet'", "weight", 8),
                ("Montserrat", null, true, "span class 'tilt'", "italic", 9),
                ("Noto Sans", 400, false, "style 'table'", "font", 6)
            ],
            origins.Asks.Where(ask => ask.Origin.Source == Source).Select(ask => (ask.Family, ask.Weight, ask.Italic, ask.Origin.Subject, ask.Origin.Key, ask.Origin.Line)));
        Assert.Contains(origins.Asks, ask => ask.Origin.Source == "built-in theme");
    }

    /// <summary>
    ///     Proves that binding without a record of the asks (the default) works as before and keeps nothing.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_WithoutFaceOrigins_BindsTheSameTheme()
    {
        // Act
        var withOrigins = new FaceOrigins();
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText("printmark-theme: 1\nstyles: {body: {weight: light}}\n", Source, diagnostics)!;
        var layered = ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]);
        var plain = ThemeBinder.Bind(layered, diagnostics);
        var recorded = ThemeBinder.Bind(layered, diagnostics, withOrigins);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(plain.Body.Text, recorded.Body.Text);
        Assert.Single(withOrigins.Asks, ask => ask.Origin.Source == Source);
    }

    /// <summary>
    ///     Proves how a face that a family lacks finds the style that asked: an exact ask first, then a span class that
    ///     leaves the family or the weight open, then the strong or emphasized text of a style (reported as derived); the
    ///     first ask in reading order wins, a family is compared as the library resolves it without regard to case, and a
    ///     name that is not a usable family is left out.
    /// </summary>
    [Fact]
    public void FaceOriginIndex_Find_ChoosesTheStyleThatAsked()
    {
        // Arrange
        var first = new FaceOrigin("t.yaml", 3, "style 'body'", "weight");
        var second = new FaceOrigin("t.yaml", 5, "style 'table'", "weight");
        var span = new FaceOrigin("t.yaml", 8, "span class 'quiet'", "weight");
        var lost = new FaceOrigin("t.yaml", 9, "style 'lost'", "font");
        var index = new FaceOriginIndex(
            [
                new FaceAsk("Arial", 300, false, first),
                new FaceAsk("Liberation Sans", 300, false, second),
                new FaceAsk(null, 500, null, span),
                new FaceAsk("Gone", 300, false, lost)
            ],
            name => name switch
            {
                "Arial" or "Liberation Sans" => "Liberation Sans",
                _ => null
            });

        // Act and Assert
        Assert.Equal((first, false), index.Find("liberation sans", 300, false)!.Value);
        Assert.Equal((span, false), index.Find("Noto Sans", 500, true)!.Value);
        Assert.Equal((first, true), index.Find("Liberation Sans", 300, true)!.Value);
        Assert.Equal((first, true), index.Find("Liberation Sans", 700, false)!.Value);
        Assert.Null(index.Find("Liberation Sans", 100, false));
        Assert.Null(index.Find("Gone", 300, false));
    }

    /// <summary>
    ///     Proves how the place of a style is written: the file, the style, and the key, with a note for derived text, and
    ///     the built-in theme named as such.
    /// </summary>
    [Fact]
    public void FaceOrigin_Describe_NamesTheFileTheStyleAndTheKey()
    {
        // Arrange
        var origin = new FaceOrigin("brand.theme.yaml", 12, "style 'heading-1'", "weight");
        var builtIn = new FaceOrigin("built-in theme", 40, "style 'body'", "weight");

        // Assert
        Assert.Equal("theme 'brand.theme.yaml', style 'heading-1', key 'weight'", origin.Describe());
        Assert.Equal("theme 'brand.theme.yaml', style 'heading-1', key 'weight', for its strong or emphasized text", origin.Describe(derived: true));
        Assert.Equal("the built-in theme, style 'body', key 'weight'", builtIn.Describe());
    }
}
