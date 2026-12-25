using System.Text.RegularExpressions;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Theming.SignatoryOptionChecks;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the ThemeBinder unit: typing a merged theme tree into a theme, keeping the built-in value of
///     every key that is missing or wrong, and reporting unknown keys, keys of later releases, and wrong values as
///     diagnostics. The tree is made from theme text with the ThemeLayers unit, a documented dependency; the signatory
///     and revision sections are covered by <see cref="SignatoryThemeTests"/>.
/// </summary>
public class ThemeBinderTests
{
    /// <summary>
    ///     The name that the theme text of the tests is read under; diagnostics name it as their source.
    /// </summary>
    private const string Source = "test.yaml";

    /// <summary>
    ///     The theme that every key that a test does not mention must keep.
    /// </summary>
    private static readonly Theme Baseline = BuiltInTheme.Create(PageSize.Letter);

    /// <summary>
    ///     Binds theme text on top of the built-in theme, the way a project theme file is bound.
    /// </summary>
    /// <param name="yaml">The keys of the theme, without the <c>printmark-theme</c> header (which is added as line 1).</param>
    /// <param name="diagnostics">Receives the problems of reading and binding.</param>
    /// <returns>The bound theme.</returns>
    private static Theme Bind(string yaml, List<Diagnostic> diagnostics)
    {
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, Source, diagnostics)
            ?? throw new InvalidOperationException("The theme text of the test is not valid.");
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
    }

    /// <summary>
    ///     Selects the errors of a list of diagnostics.
    /// </summary>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <returns>The diagnostics of severity error.</returns>
    private static List<Diagnostic> Errors(IEnumerable<Diagnostic> diagnostics) =>
        [.. diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    /// <summary>
    ///     Proves that a tree without any key gives the built-in look and no diagnostic, so that the binder always
    ///     returns a complete theme.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_EmptyTree_ReturnsTheBuiltInLook()
    {
        // Arrange: a tree that says nothing
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = ThemeBinder.Bind(new YamlMap("empty", 1, 1, []), diagnostics);

        // Assert: no problem, and the theme is the built-in theme with no page templates
        Assert.Empty(diagnostics);
        Assert.Equal(Baseline, theme);
        Assert.Empty(theme.Templates);
        Assert.Equal(6, theme.Headings.Count);
    }

    /// <summary>
    ///     Proves that the style keys change only the values they name: text, headings, code, quotations, lists, rules,
    ///     links, and running text.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Styles_OverrideOnlyWhatTheyName()
    {
        // Arrange: styles that name some values of body text, level 2 headings, code, and the others
        const string yaml = """
            styles:
              body: {size: 12, color: "#112233", align: justify, space-after: 6, font: liberation serif}
              h2: {size: 22, bold: false}
              code: {size: 9, background: "#EEEEEE", padding: 4, font: Liberation Serif, number: false, label: "Code {n}"}
              quote: {color: "#223344", bar-width: 5, indent: 10}
              list: {bullets: ["-", "+"], indent: 12, item-spacing: 1, loose-item-spacing: 5}
              rule: {thickness: 2, space-before: 4, space-after: 6}
              link: {underline: false, color: "#0000FF"}
              furn: {size: 8}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: no problem; the body text has the named values, and the family is the bundled name in its own case
        Assert.Empty(diagnostics);
        Assert.Equal((12.0, Rgb.FromHex("#112233"), TextAlignment.Justify, 6.0), (theme.Body.Text.Size, theme.Body.Text.Color, theme.Body.Alignment, theme.Body.SpaceAfter));
        Assert.Equal("Liberation Serif", theme.Body.Text.Family);
        Assert.Equal(Baseline.Body.Text.LineHeight, theme.Body.Text.LineHeight);

        // Assert: only the heading that was named changed
        Assert.Equal((22.0, false), (theme.Headings[1].Text.Size, theme.Headings[1].Text.Bold));
        Assert.Equal(Baseline.Headings[0], theme.Headings[0]);
        Assert.Equal(Baseline.Headings[2], theme.Headings[2]);

        // Assert: code, and inline code that follows the family of code
        Assert.Equal((9.0, Rgb.FromHex("#EEEEEE"), 4.0), (theme.Code.Text.Size, theme.Code.Background, theme.Code.Padding));
        Assert.Equal(("Code {n}", false), (theme.Code.Label, theme.Code.Number));
        Assert.Equal("Liberation Serif", theme.InlineCode.Family);
        Assert.Null(theme.Code.Tokens);

        // Assert: quotation, list, rule, link, and running text
        Assert.Equal((Rgb.FromHex("#223344"), 5.0, 10.0), (theme.Quote.TextColor, theme.Quote.BarWidth, theme.Quote.Indent));
        Assert.Equal(Baseline.Quote.BarColor, theme.Quote.BarColor);
        Assert.Equal(["-", "+"], theme.List.Bullets);
        Assert.Equal((12.0, 1.0, 5.0), (theme.List.Indent, theme.List.TightItemSpacing, theme.List.LooseItemSpacing));
        Assert.Equal((2.0, 4.0, 6.0), (theme.Rule.Thickness, theme.Rule.SpaceBefore, theme.Rule.SpaceAfter));
        Assert.Equal(Baseline.Rule.Color, theme.Rule.Color);
        Assert.Equal((false, Rgb.FromHex("#0000FF")), (theme.Link.Underline, theme.Link.Color));
        Assert.Equal(8, theme.Furniture.Text.Size);
    }

    /// <summary>
    ///     Proves that a style with another name is a custom style, that headings can ask to start a page, a right-hand
    ///     page, or a left-hand page, and that the table of contents styles are read.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_CustomHeadingAndTocStyles_AreBound()
    {
        // Arrange
        const string yaml = """
            styles:
              note: {size: 8, color: "#445566", align: right, keep-with-next: true}
              h1: {start: recto, keep-with-next: false}
              h2: {start: next}
              h3: {start: verso}
              h4: {start: any}
              toc-title: {size: 20}
              toc-2: {space-before: 3}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the custom style has the named values and is found by name
        Assert.Empty(diagnostics);
        var note = Assert.Contains("note", theme.Styles);
        Assert.Equal((8.0, Rgb.FromHex("#445566"), TextAlignment.Right, true), (note.Text.Size, note.Text.Color, note.Alignment, note.KeepWithNext));
        Assert.Equal(8, theme.FindText("note")?.Size);

        // Assert: the start of the headings
        Assert.Equal((true, PageSide.Recto, false), (theme.Headings[0].StartsPage, theme.Headings[0].StartSide, theme.Headings[0].KeepWithNext));
        Assert.Equal((true, (PageSide?)null), (theme.Headings[1].StartsPage, theme.Headings[1].StartSide));
        Assert.Equal((true, PageSide.Verso), (theme.Headings[2].StartsPage, theme.Headings[2].StartSide));
        Assert.Equal((false, (PageSide?)null), (theme.Headings[3].StartsPage, theme.Headings[3].StartSide));

        // Assert: the table of contents title and level 2 entries follow the body and heading styles except where named
        Assert.Equal(20, theme.TocTitleStyle.Text.Size);
        Assert.False(theme.TocTitleStyle.StartsPage);
        Assert.Equal(3, theme.GetTocEntryStyle(2).SpaceBefore);
        Assert.Equal(Baseline.Body.Text.Size, theme.GetTocEntryStyle(2).Text.Size);
    }

    /// <summary>
    ///     Proves that wrong values are errors that name the place, and that the value of the built-in theme stays.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadStyleValues_AreErrorsAndKeepBuiltInValues()
    {
        // Arrange: a missing palette color, a size that is not a number, an unknown family, and wrong choices
        const string yaml = """
            styles:
              body: {color: $nowhere, size: huge, font: Comic Nonsense}
              h1: {start: sideways, align: middle, size: 9999}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: six errors, each with the source and line, one of them for the family
        var errors = Errors(diagnostics);
        Assert.Equal(6, errors.Count);
        Assert.All(errors, error =>
        {
            Assert.Equal(Source, error.Source);
            Assert.NotNull(error.Line);
        });
        Assert.Contains(errors, d => d.Code == DiagnosticCodes.FontProblem && d.Message.Contains("Comic Nonsense", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'start' must be any, next, recto, or verso", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'align' must be left, center, right, or justify", StringComparison.Ordinal));

        // Assert: nothing that was wrong changed the theme
        Assert.Equal(Baseline.Body, theme.Body);
        Assert.Equal(Baseline.Headings[0], theme.Headings[0]);
    }

    /// <summary>
    ///     Proves that keys with the wrong shape (a text where a map is needed, or a list) are errors and are ignored.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_WrongShape_IsErrorAndIgnored()
    {
        // Arrange: a text instead of a map for a section and for a style, and a list instead of a map
        const string yaml = """
            typography: 5
            fonts: [a]
            styles: {body: 12}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: three errors that say a map is needed, and the built-in values
        var errors = Errors(diagnostics);
        Assert.Equal(3, errors.Count);
        Assert.All(errors, error => Assert.Contains("must be a map", error.Message, StringComparison.Ordinal));
        Assert.Equal(Baseline.Body, theme.Body);
        Assert.Equal(Typography.Default, theme.Typography);
    }

    /// <summary>
    ///     Proves that colors can be written as a number sign and six hexadecimal digits or as the name of a palette color,
    ///     and that a bad palette color or an undefined name is an error that keeps the built-in color.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Palette_NamesColorsAndReportsBadOnes()
    {
        // Arrange: a palette with one good and one bad color, used by a link and a rule
        const string yaml = """
            palette: {brand: "#112233", bad: red}
            styles:
              link: {color: $brand}
              rule: {color: $missing}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the good color is used, the undefined name and the bad color are errors, and the rule color stays
        Assert.Equal(Rgb.FromHex("#112233"), theme.Link.Color);
        Assert.Equal(Baseline.Rule.Color, theme.Rule.Color);
        var errors = Errors(diagnostics);
        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, d => d.Message.Contains("'bad'", StringComparison.Ordinal) && d.Message.Contains("#RRGGBB", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'$missing'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a font family that the theme defines can be used by a style, that a family that is neither
    ///     defined nor bundled is a font problem, and that a family without a regular face is an error.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Fonts_DefineFamiliesAndReportUnknownOnes()
    {
        // Arrange: a family with two faces, a family without a regular face, and an unknown family in use
        const string yaml = """
            fonts:
              Custom Sans: {regular: fonts/custom.ttf, bold: fonts/custom-bold.ttf}
              Odd: {bold: odd.ttf}
            styles:
              body: {font: Custom Sans}
              h1: {font: Comic Nonsense}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the defined family is available with its faces and is used by the body text
        Assert.Equal(new FontSpec("Custom Sans", "fonts/custom.ttf", "fonts/custom-bold.ttf", null, null), theme.Fonts["Custom Sans"]);
        Assert.Equal("Custom Sans", theme.Body.Text.Family);
        Assert.DoesNotContain("Odd", theme.Fonts.Keys);

        // Assert: the family without a regular face and the unknown family are errors, and the heading keeps its family
        var errors = Errors(diagnostics);
        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, d => d.Message.Contains("needs a 'regular' face", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Code == DiagnosticCodes.FontProblem);
    }

    /// <summary>
    ///     Proves that a style can name the bundled family Montserrat in any case with no <c>fonts</c> entry: the name is
    ///     bound with the canonical spelling of the family, and nothing is reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Styles_NameMontserratWithoutAFontsEntry_AreBoundAndNotReported()
    {
        // Arrange: Montserrat by two spellings, and no fonts section
        const string yaml = """
            styles:
              body: {font: Montserrat}
              h1: {font: montserrat}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: both styles use the family under its canonical name, no font is defined, and nothing is reported
        Assert.Equal("Montserrat", theme.Body.Text.Family);
        Assert.Equal("Montserrat", theme.Headings[0].Text.Family);
        Assert.Empty(theme.Fonts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the typography switches and the heading numbering are bound, and that justified typography
    ///     justifies the body text.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TypographyAndHeadingNumbers_AreBound()
    {
        // Arrange
        const string yaml = """
            typography: {kerning: false, justify: true, widows: 3, orphans: 4}
            heading-numbers: {enabled: true, format: "{1}.{2}", depth: 3}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new Typography(false, true, 3, 4), theme.Typography);
        Assert.Equal(TextAlignment.Justify, theme.Body.Alignment);
        Assert.Equal(new HeadingNumbering(true, "{1}.{2}", 3), theme.HeadingNumbers);
        Assert.True(theme.NumberHeadings);
    }

    /// <summary>
    ///     Proves that out-of-range or wrong typography and heading number values are errors and keep the defaults.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadTypographyValues_AreErrorsAndDefaultsKept()
    {
        // Arrange: counts outside their range, a switch that is not true or false, and a depth that is too deep
        const string yaml = """
            typography: {widows: 99, orphans: 0, kerning: maybe}
            heading-numbers: {depth: 7}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: four errors and the defaults
        Assert.Equal(4, Errors(diagnostics).Count);
        Assert.Contains(diagnostics, d => d.Message.Contains("'widows' must be a whole number from 1 to 10", StringComparison.Ordinal));
        Assert.Equal(Typography.Default, theme.Typography);
        Assert.Equal(HeadingNumbering.Default, theme.HeadingNumbers);
        Assert.False(theme.NumberHeadings);
    }

    /// <summary>
    ///     Proves that the table and caption styles are bound with every key they have.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TableAndCaptionStyles_AreBound()
    {
        // Arrange
        const string yaml = """
            styles:
              table: {size: 9, header-fill: "#DDDDDD", header-color: "#000000", header-bold: false, header-size: 10, stripe-fill: none, border-color: "#999999", border-width: 1, outer-border-width: 2, header-rule-width: 1.5, header-rule-color: "#111111", borders: grid, padding: 2 4, width: auto, space-before: 5, space-after: 7, repeat-header: false, caption: below, number: false, label: "Tab {n}. "}
              caption: {size: 8, label-bold: false, align: center}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: no problem, and every value of the table style is the one written
        Assert.Empty(diagnostics);
        var table = theme.Table ?? throw new InvalidOperationException("The theme has no table style.");
        Assert.Equal((9.0, BuiltInTheme.SansFamily), (table.Text.Size, table.Text.Family));
        Assert.Equal((Rgb.FromHex("#DDDDDD"), Rgb.FromHex("#000000"), false, 10.0), (table.HeaderFill, table.HeaderColor, table.HeaderBold, table.HeaderSize));
        Assert.Null(table.StripeFill);
        Assert.Equal((Rgb.FromHex("#999999"), 1.0, 2.0), (table.BorderColor, table.BorderWidth, table.OuterBorderWidth));
        Assert.Equal((1.5, Rgb.FromHex("#111111"), TableBorders.Grid), (table.HeaderRuleWidth, table.HeaderRuleColor, table.Borders));
        Assert.Equal((2.0, 4.0, false), (table.PaddingVertical, table.PaddingHorizontal, table.FullWidth));
        Assert.Equal((5.0, 7.0, false), (table.SpaceBefore, table.SpaceAfter, table.RepeatHeader));
        Assert.Equal((CaptionPosition.Below, false, "Tab {n}. "), (table.CaptionPosition, table.Number, table.Label));

        // Assert: the caption style
        var caption = theme.Caption ?? throw new InvalidOperationException("The theme has no caption style.");
        Assert.Equal((8.0, false, true, TextAlignment.Center), (caption.Block.Text.Size, caption.LabelBold, caption.AlignGiven, caption.Block.Alignment));
    }

    /// <summary>
    ///     Proves that wrong table values are errors and leave the default table style that follows the body text.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadTableValues_AreErrorsAndDefaultsKept()
    {
        // Arrange: a border kind, a width, a padding, a caption position, and a color that are wrong
        const string yaml = """
            styles:
              table: {borders: dotted, width: huge, padding: wide, caption: sideways, header-fill: red}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: five errors and the default style
        Assert.Equal(5, Errors(diagnostics).Count);
        Assert.Contains(diagnostics, d => d.Message.Contains("'borders' must be horizontal, grid, box, vertical, or none", StringComparison.Ordinal));
        Assert.Equal(TableStyle.For(Baseline.Body.Text), theme.Table);
        Assert.Null(Bind("name: Plain\n", []).Table);
    }

    /// <summary>
    ///     Proves that the new table keys bind to their values: the vertical border mode, the frame color (also by palette
    ///     name), the vertical alignment, the first striped row, the percentage width, and that <c>full</c> and <c>auto</c>
    ///     clear a percentage again.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TableOptions_ReadValues()
    {
        // Arrange
        const string yaml = """
            palette: {frame: "#2F6B3A"}
            styles:
              table: {borders: vertical, outer-border-color: $frame, valign: bottom, stripe-start: odd, width: 62.5%}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var table = Bind(yaml, diagnostics).Table ?? throw new InvalidOperationException("The theme has no table style.");
        var full = Bind("styles: {table: {width: 50%, borders: box}}\n", []).Table!;
        var cleared = Bind("styles: {table: {width: 100%}}\n", []).Table!;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((TableBorders.Vertical, Rgb.FromHex("#2F6B3A"), ContentValign.Bottom, StripeStart.Odd), (table.Borders, table.OuterColor, table.CellValign, table.StripeStart));
        Assert.Equal((0.625, true), (table.WidthFraction, table.FullWidth));
        Assert.Equal((0.5, TableBorders.Box), (full.WidthFraction, full.Borders));
        Assert.Null(cleared.WidthFraction);
        Assert.True(cleared.FullWidth);

        // The frame color follows the color of the lines between cells until it is stated
        Assert.Equal(table.BorderColor, Baseline.EffectiveTable.OuterColor);
        Assert.Null(Baseline.EffectiveTable.OuterBorderColor);
    }

    /// <summary>
    ///     Proves that a padding of one, two, or four numbers is read per side (as a list or as text), that equal pairs of
    ///     sides are the symmetric padding the table always had, and that other shapes and values are errors that keep the
    ///     default padding.
    /// </summary>
    [Theory]
    [InlineData("4", 4, 4, 4, 4, true)]
    [InlineData("[2, 6]", 2, 6, 2, 6, true)]
    [InlineData("'1 2 3 4'", 1, 2, 3, 4, false)]
    [InlineData("[1, 2, 3, 4]", 1, 2, 3, 4, false)]
    [InlineData("[3, 5, 3, 5]", 3, 5, 3, 5, true)]
    public void ThemeBinder_Bind_TablePadding_OneTwoOrFourValues_ArePerSide(string value, double top, double right, double bottom, double left, bool symmetric)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var table = Bind($"styles: {{table: {{padding: {value}}}}}\n", diagnostics).Table!;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((top, right, bottom, left), (table.PadTop, table.PadRight, table.PadBottom, table.PadLeft));
        Assert.Equal(symmetric, table.CellPadding is null);
    }

    /// <summary>
    ///     Proves that a wrong padding, width, alignment, stripe start, or frame color is an error with the file and line.
    /// </summary>
    [Theory]
    [InlineData("padding: [1, 2, 3]", "'padding' must be one number, two")]
    [InlineData("padding: [1, 2, 3, 4, 5]", "'padding' must be one number, two")]
    [InlineData("padding: [1, 2, 3, 500]", "'padding' must be numbers from 0 to 100")]
    [InlineData("padding: NaN", "'padding' must be numbers from 0 to 100")]
    [InlineData("padding: [NaN, 2]", "'padding' must be numbers from 0 to 100")]
    [InlineData("padding: [1, Infinity]", "'padding' must be numbers from 0 to 100")]
    [InlineData("padding: '1 -Infinity'", "'padding' must be numbers from 0 to 100")]
    [InlineData("padding: {top: 1}", "'padding' must be one number, two")]
    [InlineData("width: 0%", "'width' must be full, auto, or a percentage")]
    [InlineData("width: 101%", "'width' must be full, auto, or a percentage")]
    [InlineData("width: 5em", "'width' must be full, auto, or a percentage")]
    [InlineData("valign: center", "'valign' must be top, middle, or bottom")]
    [InlineData("stripe-start: first", "'stripe-start' must be even or odd")]
    [InlineData("outer-border-color: blue", "'outer-border-color' must be a color")]
    public void ThemeBinder_Bind_TableOptions_InvalidValues_ReportAndKeepDefaults(string setting, string message)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles:\n  table: {{{setting}}}\n", diagnostics);

        // Assert
        var error = Assert.Single(Errors(diagnostics));
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Equal(3, error.Line);
        Assert.Equal(TableStyle.For(Baseline.Body.Text), theme.Table);
    }

    /// <summary>
    ///     Proves that the figure style is bound with every key it has.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_FigureStyle_IsBound()
    {
        // Arrange
        const string yaml = """
            styles:
              figure: {align: right, max-height: 5in, caption: above, number: false, label: "Fig {n}. ", space-before: 4, space-after: 6, dpi: 200, max-pixel-width: 2000}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(
            new FigureStyle(TextAlignment.Right, new Length(5, LengthUnit.Inch), CaptionPosition.Above, false, "Fig {n}. ", 4, 6, 200, 2000),
            theme.Figure);
    }

    /// <summary>
    ///     Proves that wrong figure values are errors and leave the default figure style.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadFigureValues_AreErrorsAndDefaultsKept()
    {
        // Arrange: an alignment that figures do not have, a height over the whole page, a resolution that is too low,
        // and a caption position that does not exist
        const string yaml = """
            styles:
              figure: {align: middle, max-height: 150%, dpi: 5, caption: sideways}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Equal(4, Errors(diagnostics).Count);
        Assert.Contains(diagnostics, d => d.Message.Contains("'max-height' must be a length greater than zero", StringComparison.Ordinal));
        Assert.Equal(FigureStyle.Default, theme.Figure);
    }

    /// <summary>
    ///     Proves that the outline and table of contents styles are bound.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_NavigationSection_IsBound()
    {
        // Arrange
        const string yaml = """
            navigation:
              bookmarks: {enabled: false, depth: 3, open-depth: 2}
              toc: {depth: 2, leader: "-", indent: 10, page-gap: 4, title: Contents}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new BookmarkStyle(false, 3, 2), theme.Navigation.Bookmarks);
        Assert.Equal(new TocStyle(2, "-", 10, 4, "Contents"), theme.Navigation.Toc);
    }

    /// <summary>
    ///     Proves that wrong navigation values are errors, that an unknown key is a warning, and that the defaults stay.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadNavigationValues_AreReportedAndDefaultsKept()
    {
        // Arrange: depths out of range, a switch that is not true or false, a leader of two characters, and an indent
        // that is too large, besides a key that does not exist
        const string yaml = """
            navigation:
              bookmarks: {depth: 9, open-depth: 7, enabled: yes}
              toc: {leader: "..", depth: 0, indent: 500}
              toolbar: {}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: six errors and one warning, and the default style
        Assert.Equal(6, Errors(diagnostics).Count);
        Assert.Contains(diagnostics, d => d.Message.Contains("'leader' must be one printable character", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Warning && d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("toolbar", StringComparison.Ordinal));
        Assert.Equal(NavigationStyle.Default, theme.Navigation);
    }

    /// <summary>
    ///     Proves that admonition styles are changed and added by name, with the colors and title that are written.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Admonitions_ChangeAndAddStylesByName()
    {
        // Arrange: a changed note, a new name written with capitals, and a style with a bad color and an unknown key
        const string yaml = """
            styles:
              admonitions:
                note: {title: Hint, bar: "#112233"}
                Verdict: {fill: "#FFFFFF", title: Final Verdict}
                broken: {fill: nowhere, shade: dark}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the note keeps what was not named, the new name is added in lower case, and the others are unchanged
        var note = theme.Admonitions["note"];
        Assert.Equal(("Hint", Rgb.FromHex("#112233")), (note.Title, note.Bar));
        Assert.Equal(AdmonitionStyle.Defaults["note"].Fill, note.Fill);
        Assert.Equal("Final Verdict", theme.FindAdmonition("verdict", out var verdict));
        Assert.Equal(Rgb.FromHex("#FFFFFF"), verdict.Fill);
        Assert.Equal(AdmonitionStyle.Defaults["note"].Border, verdict.Border);
        Assert.Equal(AdmonitionStyle.Defaults["warning"], theme.Admonitions["warning"]);

        // Assert: the bad color is an error and the unknown key a warning
        Assert.Single(Errors(diagnostics));
        Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("shade", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the colors of code tokens, of highlighted lines, and of line numbers are bound, that colors that
    ///     are not named keep the default palette, and that a misspelled token kind is reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_CodeTokens_OverrideColorsAndKeepTheRest()
    {
        // Arrange: two token colors, a highlight, line numbers, and a key that is not a kind of token
        const string yaml = """
            styles:
              code: {tokens: {keyword: "#AA0000", comment: "#555555", strings: "#00AA00"}, highlight: "#FFEEAA", line-number-color: "#666666"}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the named colors are used and the others are those of the default palette
        var tokens = theme.Code.EffectiveTokens;
        Assert.Equal((Rgb?)Rgb.FromHex("#AA0000"), tokens.Keyword);
        Assert.Equal((Rgb?)Rgb.FromHex("#555555"), tokens.Comment);
        Assert.Equal(TokenColors.Default.String, tokens.String);
        Assert.Null(tokens.Punctuation);
        Assert.Equal(Rgb.FromHex("#FFEEAA"), theme.Code.EffectiveHighlight);
        Assert.Equal(Rgb.FromHex("#666666"), theme.Code.EffectiveLineNumberColor);

        // Assert: the misspelled kind is a warning with a suggestion
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey), (warning.Severity, warning.Code));
        Assert.Contains("Did you mean 'string'?", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown key is reported with the file that holds it when the tree that is bound was layered from
    ///     two files: the key of the first file is not reported as a key of the second.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_UnknownKeyOfAnEarlierLayer_NamesItsOwnFile()
    {
        // Arrange: an unknown section in the first file (line 2), and a valid change of the second
        var diagnostics = new List<Diagnostic>();
        var first = ThemeLayers.FromText("printmark-theme: 1\ntypographic: {kerning: false}\n", "first.theme.yaml", diagnostics)!;
        var second = ThemeLayers.FromText("printmark-theme: 1\ntypography: {widows: 3}\n", "second.theme.yaml", diagnostics)!;

        // Act
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), first, second]), diagnostics);

        // Assert
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.UnknownKey, "first.theme.yaml", 2), (warning.Code, warning.Source, warning.Line ?? 0));
        Assert.Equal(3, theme.Typography.Widows);
    }

    /// <summary>
    ///     Proves that an unknown key is a warning with the place and the closest known key, that a key that starts with
    ///     <c>x-</c> is not reported, and that the known keys of the same theme are still applied.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_UnknownKeys_AreWarningsWithSuggestionAndOthersApply()
    {
        // Arrange: a key that nearly matches a section, a key that nearly matches a style key, a free-form key,
        // and a section that is valid
        const string yaml = """
            typographic: {kerning: false}
            typography: {widows: 3}
            styles:
              body: {sizes: 12}
            x-note: {anything: [1, 2]}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: two warnings, no error, and no warning for the free-form key
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, Source), (d.Severity, d.Code, d.Source)));
        var section = Assert.Single(diagnostics, d => d.Message.Contains("'typographic'", StringComparison.Ordinal));
        Assert.Equal(2, section.Line);
        Assert.Contains("Did you mean 'typography'?", section.Message, StringComparison.Ordinal);
        var key = Assert.Single(diagnostics, d => d.Message.Contains("'sizes'", StringComparison.Ordinal));
        Assert.Equal(5, key.Line);
        Assert.Contains("Did you mean 'size'?", key.Message, StringComparison.Ordinal);

        // Assert: the unknown keys are ignored and the known keys are applied
        Assert.Equal(3, theme.Typography.Widows);
        Assert.True(theme.Typography.Kerning);
        Assert.Equal(Baseline.Body.Text.Size, theme.Body.Text.Size);
    }

    /// <summary>
    ///     Proves that a key that a later release honors is a warning that is ignored, so that a theme written for a
    ///     later release still loads, while <c>letter-spacing</c> is honored.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_KeysOfLaterReleases_AreWarningsAndIgnored()
    {
        // Arrange: one key that is not supported yet (content.columns), beside styles that are
        const string yaml = """
            styles:
              h1: {size: 20, letter-spacing: 1pt, text-transform: uppercase}
            page-templates:
              default:
                content: {columns: 2}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: one warning with the later-feature code and no error, and the supported keys are applied
        var later = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.LaterFeature && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains("content.columns", later.Message, StringComparison.Ordinal);
        Assert.Single(diagnostics);
        Assert.Equal(20, theme.Headings[0].Text.Size);
        Assert.Equal(1, theme.Headings[0].Text.LetterSpacing);
        Assert.Equal(TextTransform.Uppercase, theme.Headings[0].Text.Transform);
    }

    /// <summary>
    ///     Proves that the default templates of parts are bound, and that a theme that names none has the built-in ones.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Defaults_NameTheTemplatesOfParts()
    {
        // Arrange
        const string yaml = """
            defaults: {parts: {content: main, cover: front, toc: contents, back-cover: back}, blank-template: blank}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var named = Bind(yaml, diagnostics);
        var plain = Bind("name: Plain\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new ThemeDefaults("main", "front", "contents", "blank", "back"), named.Defaults);
        Assert.Equal(ThemeDefaults.Default, plain.Defaults);
    }

    /// <summary>
    ///     Proves that the page and the running text distances of the theme come from the default page template.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_DefaultTemplate_SetsThePageAndFurnitureDistances()
    {
        // Arrange: an A4 default template with its own margins and distances
        const string yaml = """
            page-templates:
              default:
                size: a4
                margins: {top: 50, right: 40, bottom: 60, left: 30}
                header-distance: 20
                footer-distance: 25

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the page size and margins, and the distances of the header and footer from the edge
        Assert.Empty(diagnostics);
        Assert.Equal(595.28, theme.Page.Width, 2);
        Assert.Equal(841.89, theme.Page.Height, 2);
        Assert.Equal(50, theme.Page.Margins.Top, 6);
        Assert.Equal(40, theme.Page.Margins.Right, 6);
        Assert.Equal(60, theme.Page.Margins.Bottom, 6);
        Assert.Equal(30, theme.Page.Margins.Left, 6);
        Assert.Equal((20.0, 25.0), (theme.Furniture.HeaderDistance, theme.Furniture.FooterDistance));

        // Assert: the other templates of the theme inherit the page size of the default template
        Assert.Equal(595.28, theme.Templates["default"].Geometry.Width, 2);
        Assert.Equal(595.28, theme.Templates["body"].Geometry.Width, 2);
        Assert.Equal(595.28, theme.Templates["cover"].Geometry.Width, 2);
    }

    /// <summary>
    ///     Proves that a page template inherits the default template and changes only what it names, and that an
    ///     unknown parent is reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Templates_InheritAndReportUnknownParent()
    {
        // Arrange: a template that changes one margin and a template that inherits a template that does not exist
        const string yaml = """
            page-templates:
              wide:
                margins: {left: 0.5in}
              odd-one:
                inherits: nothing

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the changed margin, the inherited margin, and the inherited footer
        Assert.Equal(36, theme.Templates["wide"].Margins.Left.ToPoints(612));
        Assert.Equal(72, theme.Templates["wide"].Margins.Right.ToPoints(612));
        Assert.NotNull(theme.Templates["wide"].Footer);

        // Assert: the unknown parent is an error that names it
        var error = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("nothing", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that templates that inherit each other are reported as a cycle and not bound, and that a template that
    ///     is not a map is an error.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TemplateCycleAndNonMap_AreErrors()
    {
        // Arrange: two templates that inherit each other, and a template that is a number
        const string yaml = """
            page-templates:
              a: {inherits: b}
              b: {inherits: a}
              broken: 5

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: a cycle error and a map error, and neither template of the cycle is bound
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Code == DiagnosticCodes.ThemeCycle);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'broken' must be a map", StringComparison.Ordinal));
        Assert.False(theme.Templates.ContainsKey("a"));
        Assert.False(theme.Templates.ContainsKey("b"));
        Assert.True(theme.Templates.ContainsKey("default"));
    }

    /// <summary>
    ///     Proves that a problem in a template that other templates inherit is reported once and not once per template
    ///     that inherits it.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ProblemInInheritedTemplate_IsReportedOnce()
    {
        // Arrange: a default template with a bad margin, which the built-in templates and two more inherit
        const string yaml = """
            page-templates:
              default:
                margins: {top: wide}
              a: {}
              b: {}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: one error for the margin, and the margin keeps its default
        Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'top' must be a length", StringComparison.Ordinal));
        Assert.Equal(72, theme.Page.Margins.Top, 6);
        Assert.True(theme.Templates.ContainsKey("a"));
    }

    /// <summary>
    ///     Proves that a negative margin, written in points, a unit, or percent, as the single margins value or for one
    ///     side, is an error and is not used: the margin keeps its default, so the content frame cannot grow beyond the page.
    /// </summary>
    [Theory]
    [InlineData("margins: -5")]
    [InlineData("margins: -0.5in")]
    [InlineData("margins: -10%")]
    [InlineData("margins: {top: -5pt}")]
    [InlineData("margins: {top: -2mm}")]
    [InlineData("margins: {top: -10%}")]
    public void ThemeBinder_Bind_NegativeMargin_IsErrorAndKeepsTheDefaultMargin(string margins)
    {
        // Arrange: a default template with a negative margin
        var yaml = "page-templates:\n  default:\n    " + margins + "\n";

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: one error that says the margin must not be negative, and every margin is still one inch
        var error = Assert.Single(Errors(diagnostics));
        Assert.Contains("must not be negative", error.Message, StringComparison.Ordinal);
        Assert.Equal(72, theme.Page.Margins.Top, 6);
        Assert.Equal(72, theme.Page.Margins.Right, 6);
        Assert.Equal(72, theme.Page.Margins.Bottom, 6);
        Assert.Equal(72, theme.Page.Margins.Left, 6);
    }

    /// <summary>
    ///     Proves that a negative margin does not stop the other margins of the same template from being read.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_NegativeMarginAmongOthers_KeepsTheValidOnes()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                margins: {top: -1in, left: 36, gutter: -4}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: two errors, the valid left margin applies, the negative ones keep their defaults
        Assert.Equal(2, Errors(diagnostics).Count);
        Assert.Equal(72, theme.Page.Margins.Top, 6);
        Assert.Equal(36, theme.Page.Margins.Left, 6);
        Assert.Equal(0, theme.Templates["default"].Margins.Gutter.ToPoints(612), 6);
    }

    /// <summary>
    ///     Proves that an <c>inherits</c> value that is not text is reported and does not make the template lose the
    ///     values of the default template: it keeps the baseline it has without <c>inherits</c>.
    /// </summary>
    [Theory]
    [InlineData("inherits: [a, b]")]
    [InlineData("inherits: {x: 1}")]
    public void ThemeBinder_Bind_InheritsOfWrongShape_IsErrorAndKeepsTheDefaultBaseline(string inherits)
    {
        // Arrange: a template with a wrong-shaped inherits value and one own margin
        var yaml = "page-templates:\n  narrow:\n    " + inherits + "\n    margins: {left: 36}\n";

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: one error about inherits; the template has its own margin and the header, footer, and margins of the default
        var error = Assert.Single(Errors(diagnostics));
        Assert.Contains("'inherits' must be text", error.Message, StringComparison.Ordinal);
        var narrow = theme.Templates["narrow"];
        Assert.Equal(36, narrow.Margins.Left.ToPoints(612));
        Assert.Equal(72, narrow.Margins.Right.ToPoints(612));
        Assert.NotNull(narrow.Header);
        Assert.NotNull(narrow.Footer);
        Assert.Equal(theme.Templates["default"].Header!.Odd!.Left!.Lines, narrow.Header.Odd!.Left!.Lines);
        Assert.Equal(theme.Templates["default"].Footer!.Odd!.Center!.Lines, narrow.Footer.Odd!.Center!.Lines);
    }

    /// <summary>
    ///     Proves that <c>content: none</c> marks a template as one without flowing content (a cover-like page) and that
    ///     a template that says nothing, or gives a vertical alignment, has flowing content.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ContentNone_MarksTheTemplateAsWithoutFlowingContent()
    {
        // Arrange
        const string yaml = """
            page-templates:
              plate:
                content: none
              middle:
                content: {valign: middle}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.True(theme.Templates["plate"].Content.None);
        Assert.False(theme.Templates["middle"].Content.None);
        Assert.Equal(ContentValign.Middle, theme.Templates["middle"].Content.Valign);
        Assert.False(theme.Templates["default"].Content.None);
        Assert.False(theme.Templates["body"].Content.None);
    }

    /// <summary>
    ///     Proves that the theme does not change after it was bound: the dictionaries and lists it exposes are private
    ///     copies, so the table of contents styles that the binder adds after it copied the styles are in the result.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocStylesAddedAfterCopy_AreInTheResult()
    {
        // Arrange
        const string yaml = """
            styles:
              toc-1: {size: 15}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(15, theme.GetTocEntryStyle(1).Text.Size);
        Assert.True(theme.Styles.ContainsKey("toc-1"));
    }

    /// <summary>
    ///     Proves that the constants section is typed into the constants of the theme: scalars are text (numbers are kept
    ///     as written), nested maps and lists flatten to dotted names, the word none is a deliberately empty constant,
    ///     and a quoted none is the text none.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Constants_NestedMapsAndListsFlatten()
    {
        // Arrange
        const string yaml = """
            constants:
              template-pn: 10028191
              rev: "1.0"
              template: {pn: X, list: [a, b]}
              empty: none
              quoted-none: "none"

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["template-pn"] = "10028191",
                ["rev"] = "1.0",
                ["template.pn"] = "X",
                ["template.list.0"] = "a",
                ["template.list.1"] = "b",
                ["empty"] = string.Empty,
                ["quoted-none"] = "none"
            },
            theme.Constants);
        Assert.DoesNotContain("template", theme.Constants.Keys);
    }

    /// <summary>
    ///     Proves that a constants section that is not a map and a bad constant name are errors with the file and line of
    ///     the node, that the entry is skipped, and that the other constants are kept.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ConstantsInvalid_ReportPm0012WithFileAndLine()
    {
        // Arrange: line 1 is the header; the names on lines 4, 5, and 6 are bad (a space, a dot, a leading dash)
        const string yaml = """
            constants:
              ok: 1
              "bad name": x
              "has.dot": y
              nested: {"-bad": z, good: w}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);
        var notAMapDiagnostics = new List<Diagnostic>();
        var notAMapTheme = Bind("constants: just text\n", notAMapDiagnostics);
        var listDiagnostics = new List<Diagnostic>();
        Bind("constants: [a, b]\n", listDiagnostics);

        // Assert: the bad names are errors at their lines and are skipped
        var errors = Errors(diagnostics);
        Assert.Equal(3, errors.Count);
        Assert.All(errors, error => Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source), (error.Code, error.Source)));
        Assert.Equal([4, 5, 6], errors.Select(error => error.Line ?? 0));
        Assert.Contains("bad name", errors[0].Message, StringComparison.Ordinal);
        Assert.Equal(["nested.good", "ok"], theme.Constants.Keys.Order(StringComparer.Ordinal));

        // Assert: a section that is not a map is an error that names it, with its line, and leaves no constants
        var notAMap = Assert.Single(Errors(notAMapDiagnostics));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 2), (notAMap.Code, notAMap.Line ?? 0));
        Assert.Contains("constants", notAMap.Message, StringComparison.Ordinal);
        Assert.Empty(notAMapTheme.Constants);
        Assert.Contains("list", Assert.Single(Errors(listDiagnostics)).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that constants none gives no constants, also over the constants of a lower layer.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ConstantsNone_ClearsOrEmpties()
    {
        // Arrange: a lower layer with constants and a higher layer that clears them
        var diagnostics = new List<Diagnostic>();
        var lower = ThemeLayers.FromText("printmark-theme: 1\nconstants: {a: 1, b: 2}\n", "lower.yaml", diagnostics)!;
        var higher = ThemeLayers.FromText("printmark-theme: 1\nconstants: none\n", "higher.yaml", diagnostics)!;

        // Act
        var cleared = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), lower, higher]), diagnostics);
        var kept = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), lower]), diagnostics);
        var onlyNone = Bind("constants: none\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Empty(cleared.Constants);
        Assert.Equal(2, kept.Constants.Count);
        Assert.Empty(onlyNone.Constants);
    }

    /// <summary>
    ///     Proves the vertical alignment of header and footer cells: the cell wins over its row, the row (odd, even, first
    ///     merged over all) over all, all over the alignment written on the footer itself, and a missing alignment
    ///     stays unset so that the painter uses top.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_CellValign_PrecedenceCellRowAllSetLevel()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                footer:
                  valign: middle
                  all:
                    left: L
                    right: {text: R, valign: bottom}
                  odd: {valign: bottom}
                  even:
                    left: {text: L2, valign: top}
                  first: {valign: top}
                header:
                  all:
                    left: H
                    valign: bottom

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var footer = theme.Templates["default"].Footer!;

        // The odd row sets bottom itself; its left cell sets none, its right cell bottom
        Assert.Equal(ContentValign.Bottom, footer.Odd!.Valign);
        Assert.Null(footer.Odd.Left!.Valign);
        Assert.Equal(ContentValign.Bottom, footer.Odd.Right!.Valign);

        // The even row inherits the alignment written on the footer; its left cell overrides it with top
        Assert.Equal(ContentValign.Middle, footer.Even!.Valign);
        Assert.Equal(ContentValign.Top, footer.Even.Left!.Valign);
        Assert.Equal(ContentValign.Bottom, footer.Even.Right!.Valign);
        Assert.Equal(ContentValign.Top, footer.First!.Valign);

        // The alignment of all wins over the one of the footer; a header without any has none
        Assert.Equal(ContentValign.Bottom, theme.Templates["default"].Header!.Odd!.Valign);
        Assert.Null(Bind("page-templates: {default: {footer: {all: {left: x}}}}\n", []).Templates["default"].Footer!.Odd!.Valign);
    }

    /// <summary>
    ///     Proves that a vertical alignment that is not top, middle, or bottom is an error at the cell, the row, and the
    ///     footer, and that the cell is still bound without the alignment.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_BadValign_ReportsPm0012()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                footer:
                  all:
                    left: {text: L, valign: sideways}
                    valign: diagonal

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        var errors = Errors(diagnostics);
        Assert.Equal(2, errors.Count);
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.Contains("valign", error.Message, StringComparison.Ordinal));
        var row = theme.Templates["default"].Footer!.Odd!;
        Assert.Equal(ContentValign.Top, row.Left!.Valign);
    }

    /// <summary>
    ///     Proves that the offset of a header or footer rule and of a cell rule is read in absolute units from 0 to 200
    ///     points, that it is unset when it is not written, and that a layer rule does not know the key.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_RuleOffset_RangeAndUnits()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  rule: {offset: 10pt}
                  all: {left: {text: L, rule: {offset: 0.1in}}}
                footer:
                  rule: {thickness: 1pt}
                  all: {left: {text: L, rule: {offset: 2mm}}}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var template = theme.Templates["default"];
        Assert.Equal(10, template.Header!.Rule!.Offset);
        Assert.Equal(7.2, template.Header.Odd!.Left!.Rule!.Offset!.Value, 0.001);
        Assert.Null(template.Footer!.Rule!.Offset);
        Assert.Equal(2 * 72 / 25.4, template.Footer.Odd!.Left!.Rule!.Offset!.Value, 0.001);
        Assert.Null(new RuleSpec(RuleLineStyle.Single, new Rgb(0, 0, 0), 1, 0).Offset);

        // Act: values outside the range, relative units, and text
        foreach (var bad in new[] { "-1pt", "201pt", "5%", "1em", "wide" })
        {
            var badDiagnostics = new List<Diagnostic>();
            var badTheme = Bind($"page-templates: {{default: {{header: {{rule: {{offset: \"{bad}\"}}, all: {{left: x}}}}}}}}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 2), (error.Code, error.Source, error.Line ?? 0));
            Assert.Contains("offset", error.Message, StringComparison.Ordinal);
            Assert.Null(badTheme.Templates["default"].Header!.Rule!.Offset);
        }

        // Act: a rule layer has no offset
        var layerDiagnostics = new List<Diagnostic>();
        Bind("page-templates:\n  default:\n    layers:\n      - {id: r, kind: rule, offset: 4pt, box: {left: 0, right: 0, top: 10}}\n", layerDiagnostics);
        Assert.Contains(layerDiagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("offset", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the inset of a header or footer is read as one length (both sides) or a map of left and right (a
    ///     missing side is zero), that negative values are accepted, and that a relative unit, a value beyond 200 points,
    ///     and an unknown side are errors with the file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Inset_SingleOrMapAndNegative()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  inset: 12pt
                  all: {left: x}
                footer:
                  inset: {left: -6pt, right: 0.5in}
                  all: {left: x}
              body:
                header: {inset: {right: 4mm}, all: {left: x}}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new SlotInset(12, 12), theme.Templates["default"].Header!.Inset);
        Assert.Equal(new SlotInset(-6, 36), theme.Templates["default"].Footer!.Inset);
        var body = theme.Templates["body"].Header!.Inset!;
        Assert.Equal(0, body.Left);
        Assert.Equal(4 * 72 / 25.4, body.Right, 0.001);
        Assert.Null(Bind("page-templates: {default: {header: {all: {left: x}}}}\n", []).Templates["default"].Header!.Inset);

        // Act: each of these is one error at line 2 and leaves the inset unset or zero on that side
        foreach (var bad in new[] { "5%", "2em", "201pt", "-300pt", "wide" })
        {
            var badDiagnostics = new List<Diagnostic>();
            Bind($"page-templates: {{default: {{header: {{inset: \"{bad}\", all: {{left: x}}}}}}}}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 2), (error.Code, error.Source, error.Line ?? 0));
            Assert.Contains("inset", error.Message, StringComparison.Ordinal);
        }

        var sideDiagnostics = new List<Diagnostic>();
        var sideTheme = Bind("page-templates: {default: {header: {inset: {left: 3pt, right: 5%, top: 2pt}, all: {left: x}}}}\n", sideDiagnostics);
        Assert.Single(Errors(sideDiagnostics));
        Assert.Contains(sideDiagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("top", StringComparison.Ordinal));
        Assert.Equal(new SlotInset(3, 0), sideTheme.Templates["default"].Header!.Inset);
    }

    /// <summary>
    ///     Proves that a header or footer cell reads its alignment (left, center, or right), leaves it unset when none is
    ///     written, and reports justify or any other word as an error with its line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_CellAlign_LeftCenterRightAndInvalid()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  all:
                    left: {text: A, align: right}
                    center: {text: B, align: left}
                    right: {text: C, align: center}
                footer:
                  all:
                    left: {text: A}
                    right: plain

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var header = theme.Templates["default"].Header!.Odd!;
        Assert.Equal(TextAlignment.Right, header.Left!.Align);
        Assert.Equal(TextAlignment.Left, header.Center!.Align);
        Assert.Equal(TextAlignment.Center, header.Right!.Align);
        var footer = theme.Templates["default"].Footer!.Odd!;
        Assert.Null(footer.Left!.Align);
        Assert.Null(footer.Right!.Align);

        // Act: justify and other words
        foreach (var bad in new[] { "justify", "middle" })
        {
            var badDiagnostics = new List<Diagnostic>();
            var badTheme = Bind($"page-templates: {{default: {{header: {{all: {{left: {{text: A, align: {bad}}}}}}}}}}}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 2), (error.Code, error.Source, error.Line ?? 0));
            Assert.Contains("align", error.Message, StringComparison.Ordinal);
            Assert.Null(badTheme.Templates["default"].Header!.Odd!.Left!.Align);
        }
    }

    /// <summary>
    ///     Proves that <c>header: inherit</c> and <c>footer: inherit</c> take the header and footer of the parent template
    ///     in place of the <c>none</c> that the built-in cover and contents templates carry, and that a template that does
    ///     not say it keeps having none.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InheritKeyword_ReplacesBuiltInNone()
    {
        // Arrange: a cover that inherits the body and takes its header only, a contents template that takes both,
        // and a contents-like template that says nothing
        const string yaml = """
            page-templates:
              body:
                header: {all: {left: Orchard}}
                footer: {all: {right: Lane}}
              cover:
                inherits: body
                header: inherit
              toc:
                inherits: body
                header: inherit
                footer: inherit
              plain-cover:
                inherits: body
                header: none

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["Orchard"], theme.Templates["cover"].Header!.Odd!.Left!.Lines);
        Assert.Null(theme.Templates["cover"].Footer);
        Assert.Equal(["Orchard"], theme.Templates["toc"].Header!.Odd!.Left!.Lines);
        Assert.Equal(["Lane"], theme.Templates["toc"].Footer!.Odd!.Right!.Lines);
        Assert.Null(theme.Templates["plain-cover"].Header);
        Assert.Equal(["Lane"], theme.Templates["plain-cover"].Footer!.Odd!.Right!.Lines);

        // Assert: without the word the built-in none stays, as it always did
        var without = Bind("page-templates:\n  body: {header: {all: {left: Orchard}}}\n  cover: {inherits: body}\n", []);
        Assert.Null(without.Templates["cover"].Header);
    }

    /// <summary>
    ///     Proves that <c>inherit</c> is an error with its file and line where no template supplies a header or footer: on
    ///     the default template, or on a template whose parent is not defined.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InheritKeyword_WithoutParent_Reports()
    {
        // Arrange
        const string onDefault = "page-templates:\n  default:\n    header: inherit\n";
        const string unknownParent = "page-templates:\n  cover:\n    inherits: nowhere\n    footer: inherit\n";

        // Act
        var defaultDiagnostics = new List<Diagnostic>();
        var theme = Bind(onDefault, defaultDiagnostics);
        var parentDiagnostics = new List<Diagnostic>();
        Bind(unknownParent, parentDiagnostics);

        // Assert
        var error = Assert.Single(Errors(defaultDiagnostics));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 4), (error.Code, error.Source, error.Line ?? 0));
        Assert.Contains("inherit", error.Message, StringComparison.Ordinal);
        Assert.Null(theme.Templates["default"].Header);
        Assert.Contains(Errors(parentDiagnostics), d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Line == 5 && d.Message.Contains("inherit", StringComparison.Ordinal));
        Assert.Contains(Errors(parentDiagnostics), d => d.Code == DiagnosticCodes.UnknownTemplate);
    }

    /// <summary>
    ///     Proves that <c>inherit</c> is an error with its file and line where the parent has no header or footer to give:
    ///     the parent says <c>none</c>, or the parent's own <c>inherit</c> found nothing, and that the other slot of the same
    ///     template still resolves.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InheritKeyword_ParentWithoutThatSlot_Reports()
    {
        // Arrange: the body has a header and no footer; "quiet" has no header; each child asks for what its parent lacks
        const string yaml = """
            page-templates:
              body:
                header: {all: {left: Orchard}}
                footer: none
              quiet:
                inherits: body
                header: none
              cover:
                inherits: body
                header: inherit
                footer: inherit
              toc:
                inherits: quiet
                header: inherit
            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the footer of the cover (parent says none) and the header of the contents (parent says none) are errors
        var errors = Errors(diagnostics);
        Assert.Equal([12, 15], errors.Select(error => error.Line ?? 0).Order());
        Assert.All(errors, error => Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source), (error.Code, error.Source)));
        Assert.All(errors, error => Assert.Contains("inherit", error.Message, StringComparison.Ordinal));

        // Assert: the slot that the parent can give still resolves, and the others stay without furniture
        Assert.Equal(["Orchard"], theme.Templates["cover"].Header!.Odd!.Left!.Lines);
        Assert.Null(theme.Templates["cover"].Footer);
        Assert.Null(theme.Templates["toc"].Header);
    }

    /// <summary>
    ///     Proves that <c>inherit</c> on a template whose parent has no header or footer key at all (the parent is a
    ///     template of the theme file that the built-in theme knows no slot for) is reported at the entry, not skipped.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InheritKeyword_ParentWithoutKey_Reports()
    {
        // Arrange: the tree has no built-in layer, so the parent has no header key at all
        var tree = ThemeLayers.FromText("printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n  cover:\n    inherits: default\n    header: inherit\n", Source, []);
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = ThemeBinder.Bind(tree!, diagnostics);

        // Assert
        var error = Assert.Single(Errors(diagnostics));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 7), (error.Code, error.Source, error.Line ?? 0));
        Assert.Null(theme.Templates["cover"].Header);
    }

    /// <summary>
    ///     Proves that <c>page-numbers</c> and the connector of the table of contents are read, that <c>levels</c> accepts
    ///     a list, one level, or <c>all</c>, that the color is optional, and that the defaults hold when they are missing.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocPageNumbersAndConnector_ReadValues()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var listed = Bind("navigation:\n  toc:\n    connector: {glyph: \"└\", color: \"#112233\", levels: [4, 2, 4]}\n", diagnostics);
        var single = Bind("navigation: {toc: {page-numbers: true, connector: {glyph: \"-\", levels: 3}}}\n", diagnostics);
        var all = Bind("navigation: {toc: {connector: {glyph: \"-\", levels: all}}}\n", diagnostics);
        var defaults = Bind("navigation: {toc: {connector: {glyph: \"-\"}}}\n", diagnostics);
        var off = Bind("navigation: {toc: {page-numbers: false}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new TocConnector("└", Rgb.FromHex("#112233"), [2, 4]), listed.Navigation.Toc.Connector);
        Assert.True(listed.Navigation.Toc.PageNumbers);
        Assert.Equal([3], single.Navigation.Toc.Connector!.Levels);
        Assert.Null(single.Navigation.Toc.Connector.Color);
        Assert.Equal([1, 2, 3, 4, 5, 6], all.Navigation.Toc.Connector!.Levels);
        Assert.Equal([2, 3, 4, 5, 6], defaults.Navigation.Toc.Connector!.Levels);
        Assert.False(off.Navigation.Toc.PageNumbers);
        Assert.Null(off.Navigation.Toc.Connector);
        Assert.Equal(Baseline.Navigation.Toc, Bind("name: Plain\n", []).Navigation.Toc);
    }

    /// <summary>
    ///     Proves that a wrong value of <c>page-numbers</c> or of the connector is an error with file and line, and that the
    ///     value in effect stays: a glyph that is missing, empty, longer than one character, a space, or a control
    ///     character, and levels outside 1 to 6.
    /// </summary>
    [Theory]
    [InlineData("page-numbers: yes", 4, "'page-numbers'")]
    [InlineData("connector: {color: \"#112233\"}", 4, "'glyph'")]
    [InlineData("connector: {glyph: \"\"}", 4, "'glyph'")]
    [InlineData("connector: {glyph: \"ab\"}", 4, "'glyph'")]
    [InlineData("connector: {glyph: \" \"}", 4, "'glyph'")]
    [InlineData("connector: {glyph: \"\\u200B\"}", 4, "'glyph'")]
    [InlineData("connector: {glyph: \"\\uE000\"}", 4, "'glyph'")]
    [InlineData("connector: {glyph: \"-\", levels: [0]}", 4, "'levels'")]
    [InlineData("connector: {glyph: \"-\", levels: [7]}", 4, "'levels'")]
    [InlineData("connector: {glyph: \"-\", levels: first}", 4, "'levels'")]
    [InlineData("connector: {glyph: \"-\", color: red}", 4, "'color'")]
    [InlineData("connector: dots", 4, "'connector'")]
    public void ThemeBinder_Bind_TocPageNumbersAndConnector_InvalidValues_Report(string line, int expectedLine, string expectedName)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind($"navigation:\n  toc:\n    {line}\n", diagnostics);

        // Assert: one error naming the key, at its line; the built-in look stays
        var error = Assert.Single(Errors(diagnostics));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, expectedLine), (error.Code, error.Source, error.Line ?? 0));
        Assert.Contains(expectedName, error.Message, StringComparison.Ordinal);
        Assert.True(theme.Navigation.Toc.PageNumbers);
        Assert.Null(theme.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that an empty list of connector levels is an error that keeps the connector in effect (a connector that
    ///     applies to no level could never draw), while one level, a list, and <c>all</c> stay valid.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocConnector_EmptyLevels_ReportsAndKeepsConnector()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  toc:\n    connector: {glyph: \"-\", levels: []}\n", diagnostics);
        var oneLevel = Bind("navigation: {toc: {connector: {glyph: \"-\", levels: [1]}}}\n", []);

        // Assert: one error at the line of the levels, no connector (the built-in look is the connector in effect)
        var error = Assert.Single(Errors(diagnostics));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 4), (error.Code, error.Source, error.Line ?? 0));
        Assert.Contains("'levels'", error.Message, StringComparison.Ordinal);
        Assert.Null(theme.Navigation.Toc.Connector);
        Assert.Equal([1], oneLevel.Navigation.Toc.Connector!.Levels);
    }

    /// <summary>
    ///     Proves that a connector with several wrong members reports every one of them (the glyph, the color, and the
    ///     levels), each at its own line, and keeps the connector in effect.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocConnector_SeveralWrongMembers_ReportEachOne()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                connector:
                  glyph: ab
                  color: red
                  levels: [0, 2]
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert: the glyph, the color, and the levels, each at its own line
        var errors = Errors(diagnostics);
        Assert.Equal(3, errors.Count);
        Assert.Equal([5, 6, 7], errors.Select(error => error.Line ?? 0).Order());
        Assert.Contains(errors, error => error.Message.Contains("'glyph'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("'color'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("level", StringComparison.Ordinal));
        Assert.Null(theme.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that the contents indent of a level (<c>toc-1</c> to <c>toc-6</c>) accepts 0 to 400 points and nothing
    ///     beyond, while the step between levels (<c>navigation.toc.indent</c>) accepts 0 to 200 points: the boundary values
    ///     are accepted and the next value is an error with the file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocIndent_Boundaries_LevelAllows400AndStepAllows200()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var accepted = Bind("styles: {toc-1: {indent: 0}, toc-2: {indent: 400}}\nnavigation: {toc: {indent: 200}}\n", diagnostics);
        var tooLevel = new List<Diagnostic>();
        var levelTheme = Bind("styles:\n  toc-3: {indent: 400.5}\n", tooLevel);
        var tooStep = new List<Diagnostic>();
        var stepTheme = Bind("navigation:\n  toc: {indent: 201}\n", tooStep);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((0d, 400d), (accepted.GetTocEntryStyle(1).Indent!.Value, accepted.GetTocEntryStyle(2).Indent!.Value));
        Assert.Equal(200, accepted.Navigation.Toc.Indent);
        var levelError = Assert.Single(Errors(tooLevel));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 3), (levelError.Code, levelError.Line ?? 0));
        Assert.Contains("0 to 400", levelError.Message, StringComparison.Ordinal);
        Assert.Null(levelTheme.GetTocEntryStyle(3).Indent);
        var stepError = Assert.Single(Errors(tooStep));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 3), (stepError.Code, stepError.Line ?? 0));
        Assert.Contains("0 to 200", stepError.Message, StringComparison.Ordinal);
        Assert.Equal(Baseline.Navigation.Toc.Indent, stepTheme.Navigation.Toc.Indent);
    }

    /// <summary>
    ///     Proves that <c>indent</c> of a contents level style is an absolute offset between 0 and 400 points, that it is
    ///     read for each of the six levels, that a value outside the range is an error that keeps the step, and that the
    ///     title style does not take it.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocLevelIndent_ReadsOffsetAndRejectsBadValues()
    {
        // Arrange
        const string yaml = """
            styles:
              toc-1: {indent: 0}
              toc-2: {indent: 12.5}
              toc-3: {indent: 400}
              toc-4: {indent: -1}
              toc-5: {indent: wide}
              toc-6: {size: 9}
              toc-title: {indent: 3}
              h2: {indent: 3}
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert: the three good values, no value where it was wrong or not given
        Assert.Equal(new double?[] { 0, 12.5, 400 }, new[] { 1, 2, 3 }.Select(level => theme.GetTocEntryStyle(level).Indent));
        Assert.All(new[] { 4, 5, 6 }, level => Assert.Null(theme.GetTocEntryStyle(level).Indent));
        Assert.Equal(9, theme.GetTocEntryStyle(6).Text.Size);

        // Assert: the two bad values are errors at their lines; the keys of the title and of a heading are unknown keys
        var errors = Errors(diagnostics);
        Assert.Equal([6, 7], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Contains("'indent'", error.Message, StringComparison.Ordinal));
        var unknown = diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => d.Line ?? 0).Order().ToList();
        Assert.Equal([9, 10], unknown);
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> reads <c>none</c>, <c>uppercase</c>, and <c>lowercase</c> on a body, heading,
    ///     custom, table, and caption style, keeps the inherited value when it is not given, and reports any other value
    ///     with file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TextTransform_ReadsValuesAndReportsInvalid()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {text-transform: uppercase}
              h1: {text-transform: lowercase}
              h2: {size: 20}
              label: {text-transform: uppercase}
              table: {text-transform: lowercase}
              caption: {text-transform: none}
              h3: {text-transform: capitalize}
              h4: {text-transform: 3}
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Equal(TextTransform.Uppercase, theme.Body.Text.Transform);
        Assert.Equal(TextTransform.Lowercase, theme.Headings[0].Text.Transform);
        Assert.Equal(TextTransform.None, theme.Headings[1].Text.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.Styles["label"].Text.Transform);
        Assert.Equal(TextTransform.Lowercase, theme.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.None, theme.EffectiveCaption.Block.Text.Transform);
        Assert.Equal(TextTransform.None, theme.Headings[2].Text.Transform);

        // Assert: both wrong values are errors at their lines, naming the three words; nothing is a later-feature note
        var errors = Errors(diagnostics);
        Assert.Equal([9, 10], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.Contains("none, uppercase, or lowercase", error.Message, StringComparison.Ordinal));
        Assert.DoesNotContain(diagnostics, d => d.Code == DiagnosticCodes.LaterFeature);
    }

    /// <summary>
    ///     Proves that the table and caption styles that a theme does not state follow the body style including its
    ///     <c>text-transform</c>, and that a table style that states only another key keeps the transform of the body.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TextTransform_OnBodyOnly_TableAndCaptionFollowTheBody()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var bodyOnly = Bind("styles:\n  body: {text-transform: uppercase}\n", diagnostics);
        var partial = Bind("styles:\n  body: {text-transform: lowercase}\n  table: {size: 11}\n  caption: {size: 11}\n", diagnostics);
        var overridden = Bind("styles:\n  body: {text-transform: uppercase}\n  table: {text-transform: none}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(TextTransform.Uppercase, bodyOnly.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, bodyOnly.EffectiveCaption.Block.Text.Transform);
        Assert.Equal((TextTransform.Lowercase, 11d), (partial.EffectiveTable.Text.Transform, partial.EffectiveTable.Text.Size));
        Assert.Equal(TextTransform.Lowercase, partial.EffectiveCaption.Block.Text.Transform);
        Assert.Equal(TextTransform.None, overridden.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, overridden.EffectiveCaption.Block.Text.Transform);
    }

    /// <summary>
    ///     Proves that the styles that never change their text (code, quote, list, rule, and link) do not take
    ///     <c>text-transform</c>: the key is an unknown key with its line, as any other unsupported key, and
    ///     <c>letter-spacing</c> on a body style is honored and no longer a key of a later release.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TextTransform_OnStylesThatNeverChangeText_IsUnknownKey()
    {
        // Arrange
        const string yaml = """
            styles:
              code: {text-transform: uppercase}
              quote: {text-transform: uppercase}
              list: {text-transform: uppercase}
              rule: {text-transform: uppercase}
              link: {text-transform: uppercase}
              body: {letter-spacing: 1pt}
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Equal([3, 4, 5, 6, 7], diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => d.Line ?? 0));
        Assert.DoesNotContain(diagnostics, d => d.Code == DiagnosticCodes.LaterFeature);
        Assert.Equal(1, theme.Body.Text.LetterSpacing);
        Assert.Equal(TextTransform.None, theme.Code.Text.Transform);
        Assert.Equal(TextTransform.None, theme.Body.Text.Transform);
    }

    /// <summary>
    ///     Proves that <c>letter-spacing</c> is read as points, as a length in points, millimeters, or inches, and as ems of
    ///     the font size of the style that states it (whatever the order of the keys), that a style that states none keeps the
    ///     spacing of the style it follows, and that nothing is reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_LetterSpacing_UnitsEmAndInheritance()
    {
        // Arrange: spacing on the body, headings, a contents level, furniture, and a custom style
        const string yaml = """
            styles:
              body: {size: 10, letter-spacing: 0.5}
              h1: {letter-spacing: 0.1em, size: 20}
              h2: {letter-spacing: -0.25pt}
              h3: {letter-spacing: 0.2mm}
              h4: {letter-spacing: 0.01in}
              toc-2: {size: 8}
              furn: {letter-spacing: 1pt}
              label: {size: 9, letter-spacing: 0.2em}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(0.5, theme.Body.Text.LetterSpacing);
        Assert.Equal(2, theme.Headings[0].Text.LetterSpacing, 6);
        Assert.Equal(-0.25, theme.Headings[1].Text.LetterSpacing);
        Assert.Equal(0.2 * 72 / 25.4, theme.Headings[2].Text.LetterSpacing, 6);
        Assert.Equal(0.72, theme.Headings[3].Text.LetterSpacing, 6);
        Assert.Equal(0, theme.Headings[4].Text.LetterSpacing);
        Assert.Equal(1, theme.Furniture.Text.LetterSpacing);
        Assert.Equal(1.8, theme.Styles["label"].Text.LetterSpacing, 6);

        // Assert: the contents entries follow the body text, and the table and caption that state nothing follow it too
        Assert.Equal(0.5, theme.GetTocEntryStyle(1).Text.LetterSpacing);
        Assert.Equal(0.5, theme.EffectiveTable.Text.LetterSpacing);
        Assert.Equal(0.5, theme.EffectiveCaption.Block.Text.LetterSpacing);
        Assert.Equal(0, Baseline.Body.Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that a wrong <c>letter-spacing</c> (a percentage, text, a value outside -5pt to 50pt, a list) is one error
    ///     (PM0012) with its file and line, and that the spacing that was in effect stays.
    /// </summary>
    [Theory]
    [InlineData("\"5%\"")]
    [InlineData("wide")]
    [InlineData("51")]
    [InlineData("-5.5pt")]
    [InlineData("[1, 2]")]
    public void ThemeBinder_Bind_LetterSpacing_InvalidValues_ReportPm0012WithFileAndLine(string value)
    {
        // Act: the body states a valid spacing first and the wrong one is on line 3
        var diagnostics = new List<Diagnostic>();
        var theme = Bind($"styles:\n  body: {{letter-spacing: 0.5}}\n  h1: {{letter-spacing: {value}}}\n", diagnostics);

        // Assert
        var error = Assert.Single(Errors(diagnostics));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 4), (error.Code, error.Source, error.Line ?? 0));
        Assert.Contains("letter-spacing", error.Message, StringComparison.Ordinal);
        Assert.Single(diagnostics);
        Assert.Equal(0, theme.Headings[0].Text.LetterSpacing);
        Assert.Equal(0.5, theme.Body.Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that the styles whose text must keep its grid or that have no text of their own (code, quote, list, rule,
    ///     link, inline code) do not take <c>letter-spacing</c>, and that the table and the caption do.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_LetterSpacing_OnCodeQuoteListRuleLinkAndInlineCode_IsUnknownKey()
    {
        // Arrange
        const string yaml = """
            styles:
              code: {letter-spacing: 1pt}
              quote: {letter-spacing: 1pt}
              list: {letter-spacing: 1pt}
              rule: {letter-spacing: 1pt}
              link: {letter-spacing: 1pt}
              inline-code: {letter-spacing: 1pt}
              table: {letter-spacing: 0.3pt}
              caption: {letter-spacing: 0.4pt}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Equal([3, 4, 5, 6, 7, 8], diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => d.Line ?? 0));
        Assert.Equal(6, diagnostics.Count);
        Assert.Equal(0, theme.Code.Text.LetterSpacing);
        Assert.Equal(0.3, theme.EffectiveTable.Text.LetterSpacing);
        Assert.Equal(0.4, theme.EffectiveCaption.Block.Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that <c>heading-numbers.gap</c> is read as one absolute length or as a list of one to six, that it stays
    ///     unset when it is not written, and that every wrong value is one error (PM0012) with its file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_HeadingNumbersGap_ScalarListAndInvalid()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var plain = Bind("heading-numbers: {enabled: true}\n", diagnostics);
        var scalar = Bind("heading-numbers: {gap: 30}\n", diagnostics);
        var list = Bind("heading-numbers: {gap: [28, 36pt, 0.5in, 10mm]}\n", diagnostics);
        var zero = Bind("heading-numbers: {gap: 0}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(plain.HeadingNumbers.Gap);
        Assert.Equal(new LevelGaps([30]), scalar.HeadingNumbers.Gap);
        Assert.Equal(4, list.HeadingNumbers.Gap!.Values.Count);
        Assert.Equal([28d, 36d, 36d], list.HeadingNumbers.Gap.Values.Take(3));
        Assert.Equal(10 * 72 / 25.4, list.HeadingNumbers.Gap.For(4), 6);
        Assert.Equal(10 * 72 / 25.4, list.HeadingNumbers.Gap.For(6), 6);
        Assert.Equal(0, zero.HeadingNumbers.Gap!.For(1));

        // Act: a percentage, an em, a negative length, a length that is too large, text, an empty list, and seven lengths
        foreach (var bad in new[] { "\"50%\"", "2em", "-3", "201", "wide", "[]", "[1, 2, 3, 4, 5, 6, 7]" })
        {
            var badDiagnostics = new List<Diagnostic>();
            var badTheme = Bind($"heading-numbers:\n  gap: {bad}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 3), (error.Code, error.Source, error.Line ?? 0));
            Assert.Contains("gap", error.Message, StringComparison.Ordinal);
            Assert.Null(badTheme.HeadingNumbers.Gap);
        }

        // Act: every wrong member of a list is reported
        var members = new List<Diagnostic>();
        Bind("heading-numbers:\n  gap: [10, 5%, 2em]\n", members);
        Assert.Equal([3, 3], Errors(members).Select(error => error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that <c>navigation.toc.number-gap</c> is read like the heading number gap, that it stays unset when it is
    ///     not written, and that a wrong value is one error (PM0012) with its file and line and keeps the value in effect.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocNumberGap_ScalarListAndInvalid()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var plain = Bind("navigation: {toc: {depth: 2}}\n", diagnostics);
        var scalar = Bind("navigation: {toc: {number-gap: 24}}\n", diagnostics);
        var list = Bind("navigation: {toc: {number-gap: [20, 30pt]}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(plain.Navigation.Toc.NumberGap);
        Assert.Equal(new LevelGaps([24]), scalar.Navigation.Toc.NumberGap);
        Assert.Equal([20d, 30d], list.Navigation.Toc.NumberGap!.Values);
        Assert.Equal(30, list.Navigation.Toc.NumberGap.For(5));

        // Act: wrong values keep the gap that was in effect (none)
        foreach (var bad in new[] { "\"10%\"", "1.5em", "-1", "500", "nope", "[]" })
        {
            var badDiagnostics = new List<Diagnostic>();
            var badTheme = Bind($"navigation:\n  toc:\n    number-gap: {bad}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 4), (error.Code, error.Source, error.Line ?? 0));
            Assert.Contains("number-gap", error.Message, StringComparison.Ordinal);
            Assert.Null(badTheme.Navigation.Toc.NumberGap);
        }
    }

    /// <summary>
    ///     Proves that a connector of <c>style: line</c> reads its width (0.5 points when not written) and length (unset
    ///     when not written) in points, millimeters, or inches including both ends of their ranges, keeps the color and the
    ///     levels, has no glyph, and that <c>style: glyph</c> written out is the connector that a map without a style always was.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocConnectorLine_ReadsStyleWidthLengthAndDefaults()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var line = Bind("navigation:\n  toc:\n    connector: {style: line, color: \"#112233\", width: 1pt, length: 8pt, levels: [3, 2]}\n", diagnostics);
        var defaults = Bind("navigation: {toc: {connector: {style: line}}}\n", diagnostics);
        var units = Bind("navigation: {toc: {connector: {style: line, width: 0.5mm, length: 0.25in}}}\n", diagnostics);
        var lowest = Bind("navigation: {toc: {connector: {style: line, width: 0.1, length: 1}}}\n", diagnostics);
        var highest = Bind("navigation: {toc: {connector: {style: line, width: 5pt, length: 100pt}}}\n", diagnostics);
        var glyphWritten = Bind("navigation: {toc: {connector: {style: glyph, glyph: \"└\", levels: [2]}}}\n", diagnostics);
        var glyphImplied = Bind("navigation: {toc: {connector: {glyph: \"└\", levels: [2]}}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new TocConnector(string.Empty, Rgb.FromHex("#112233"), [2, 3], TocConnectorStyle.Line, 1, 8), line.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector(string.Empty, null, TocConnector.DefaultLevels, TocConnectorStyle.Line, 0.5, null), defaults.Navigation.Toc.Connector);
        Assert.Equal(0.5, defaults.Navigation.Toc.Connector!.Width);
        Assert.Null(defaults.Navigation.Toc.Connector.Length);
        Assert.Equal((0.5 * 72 / 25.4, 18d), (units.Navigation.Toc.Connector!.Width, units.Navigation.Toc.Connector.Length!.Value));
        Assert.Equal((0.1, 1d), (lowest.Navigation.Toc.Connector!.Width, lowest.Navigation.Toc.Connector.Length!.Value));
        Assert.Equal((5d, 100d), (highest.Navigation.Toc.Connector!.Width, highest.Navigation.Toc.Connector.Length!.Value));
        Assert.Equal(glyphImplied.Navigation.Toc.Connector, glyphWritten.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector("└", null, [2]), glyphWritten.Navigation.Toc.Connector);
        Assert.Equal((TocConnectorStyle.Glyph, 0.5, (double?)null), (glyphWritten.Navigation.Toc.Connector!.Style, glyphWritten.Navigation.Toc.Connector.Width, glyphWritten.Navigation.Toc.Connector.Length));
    }

    /// <summary>
    ///     Proves that a wrong style of a connector, a glyph with the line style, a width or length with the glyph style, a
    ///     width outside 0.1pt to 5pt, a length outside 1pt to 100pt, a relative width or length, and a color or level that
    ///     is not valid are each one error (PM0012) with the file and line of the connector, and that the connector in
    ///     effect (none) stays.
    /// </summary>
    [Theory]
    [InlineData("connector: {style: other, glyph: \"-\"}", "'style' of a connector must be glyph or line.")]
    [InlineData("connector: {style: other}", "'style' of a connector must be glyph or line.")]
    [InlineData("connector: {style: [line], glyph: \"-\"}", "'style'")]
    [InlineData("connector: {style: glyph}", "'connector' needs a 'glyph'")]
    [InlineData("connector: {style: line, glyph: \"-\"}", "A drawn connector (style: line) has no 'glyph'")]
    [InlineData("connector: {glyph: \"-\", width: 1}", "'width' is only for a connector with style: line.")]
    [InlineData("connector: {style: glyph, glyph: \"-\", length: 8}", "'length' is only for a connector with style: line.")]
    [InlineData("connector: {style: line, width: 0.09}", "'width'")]
    [InlineData("connector: {style: line, width: 5.1}", "'width'")]
    [InlineData("connector: {style: line, width: \"50%\"}", "'width' must be an absolute length")]
    [InlineData("connector: {style: line, width: 1em}", "'width' must be an absolute length")]
    [InlineData("connector: {style: line, width: thick}", "'width'")]
    [InlineData("connector: {style: line, length: 0.9}", "'length'")]
    [InlineData("connector: {style: line, length: 101}", "'length'")]
    [InlineData("connector: {style: line, length: \"10%\"}", "'length' must be an absolute length")]
    [InlineData("connector: {style: line, length: 1em}", "'length' must be an absolute length")]
    [InlineData("connector: {style: line, color: red}", "'color'")]
    [InlineData("connector: {style: line, levels: [7]}", "'levels'")]
    public void ThemeBinder_Bind_TocConnectorLine_InvalidValues_ReportPm0012WithFileAndLine(string line, string expectedMessage)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind($"navigation:\n  toc:\n    {line}\n", diagnostics);

        // Assert: one error at the line of the connector, and the built-in look (no connector) stays
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Source, 4), (error.Severity, error.Code, error.Source, error.Line ?? 0));
        Assert.Contains(expectedMessage, error.Message, StringComparison.Ordinal);
        Assert.Null(theme.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that a drawn connector with several wrong members (a glyph, a width, and a length) reports every one of
    ///     them at its own line and keeps the connector in effect.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocConnectorLine_SeveralWrongMembers_ReportEachOne()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                connector:
                  style: line
                  glyph: "-"
                  width: 9
                  length: 0
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert
        var errors = Errors(diagnostics);
        Assert.Equal([6, 7, 8], errors.Select(error => error.Line ?? 0));
        Assert.Contains("no 'glyph'", errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("'width'", errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("'length'", errors[2].Message, StringComparison.Ordinal);
        Assert.Null(theme.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that <c>leader</c> of the contents reads one printable character (a space for none) or a map with a glyph
    ///     (a dot when not written) and a spacing (unset when not written) in points, millimeters, or inches from 0 to 50
    ///     points, that a layer that writes only the character replaces the map of a layer below it (the spacing is the
    ///     default again), and that a theme that says nothing has the dot and no spacing.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocLeader_ScalarAndMapForms_ReadGlyphAndSpacing()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var plain = Bind("name: Plain\n", diagnostics);
        var scalar = Bind("navigation: {toc: {leader: \"-\"}}\n", diagnostics);
        var none = Bind("navigation: {toc: {leader: \" \"}}\n", diagnostics);
        var both = Bind("navigation:\n  toc:\n    leader: {glyph: \"-\", spacing: 2pt}\n", diagnostics);
        var spacingOnly = Bind("navigation: {toc: {leader: {spacing: 0}}}\n", diagnostics);
        var glyphOnly = Bind("navigation: {toc: {leader: {glyph: \"·\"}}}\n", diagnostics);
        var largest = Bind("navigation: {toc: {leader: {spacing: 50}}}\n", diagnostics);
        var units = Bind("navigation: {toc: {leader: {spacing: 0.1in}}}\n", diagnostics);
        var millimeters = Bind("navigation: {toc: {leader: {spacing: 3mm}}}\n", diagnostics);
        var over = BindLayers(["navigation:\n  toc:\n    leader: {glyph: \".\", spacing: 2}\n", "navigation:\n  toc:\n    leader: \"-\"\n"], diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((".", (double?)null), (plain.Navigation.Toc.Leader, plain.Navigation.Toc.LeaderSpacing));
        Assert.Equal(("-", (double?)null), (scalar.Navigation.Toc.Leader, scalar.Navigation.Toc.LeaderSpacing));
        Assert.Equal((" ", (double?)null), (none.Navigation.Toc.Leader, none.Navigation.Toc.LeaderSpacing));
        Assert.Equal(("-", (double?)2), (both.Navigation.Toc.Leader, both.Navigation.Toc.LeaderSpacing));
        Assert.Equal((".", (double?)0), (spacingOnly.Navigation.Toc.Leader, spacingOnly.Navigation.Toc.LeaderSpacing));
        Assert.Equal(("·", (double?)null), (glyphOnly.Navigation.Toc.Leader, glyphOnly.Navigation.Toc.LeaderSpacing));
        Assert.Equal(50, largest.Navigation.Toc.LeaderSpacing);
        Assert.Equal(7.2, units.Navigation.Toc.LeaderSpacing!.Value, 6);
        Assert.Equal(3 * 72 / 25.4, millimeters.Navigation.Toc.LeaderSpacing!.Value, 6);
        Assert.Equal(("-", (double?)null), (over.Navigation.Toc.Leader, over.Navigation.Toc.LeaderSpacing));
        Assert.Equal(Baseline.Navigation.Toc, plain.Navigation.Toc);
    }

    /// <summary>
    ///     Proves that a leader with a glyph of more or fewer than one printable character, a spacing outside 0 to 50
    ///     points, a relative or non-numeric spacing, or a value that is neither a character nor a map is one error (PM0012)
    ///     with the file and line of the value, that a wrong spacing does not stop the glyph beside it from being read, and
    ///     that a wrong glyph keeps the glyph in effect.
    /// </summary>
    [Theory]
    [InlineData("leader: ab", "'leader' must be one printable character", ".")]
    [InlineData("leader: {glyph: ab}", "'leader' must be one printable character", ".")]
    [InlineData("leader: {glyph: \"\"}", "'leader'", ".")]
    [InlineData("leader: [a]", "'leader'", ".")]
    [InlineData("leader: {glyph: \"-\", spacing: 51}", "'spacing'", "-")]
    [InlineData("leader: {glyph: \"-\", spacing: -1}", "'spacing'", "-")]
    [InlineData("leader: {glyph: \"-\", spacing: \"50%\"}", "'spacing' must be an absolute length", "-")]
    [InlineData("leader: {glyph: \"-\", spacing: 2em}", "'spacing' must be an absolute length", "-")]
    [InlineData("leader: {glyph: \"-\", spacing: wide}", "'spacing'", "-")]
    [InlineData("leader: {glyph: \"-\", spacing: [1]}", "'spacing'", "-")]
    [InlineData("leader: \"\\u00A0\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\u200B\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\u00AD\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\u2028\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\u0007\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\u0009\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\uE000\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\u0378\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: {glyph: \"\\u3000\"}", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\U0001F600\\U0001F601\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"\\U000E0001\"", "'leader' must be one printable character", ".")]
    [InlineData("leader: \"  \"", "'leader' must be one printable character", ".")]
    public void ThemeBinder_Bind_TocLeader_InvalidValues_ReportPm0012WithFileAndLine(string line, string expectedMessage, string expectedGlyph)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind($"navigation:\n  toc:\n    {line}\n", diagnostics);

        // Assert: one error at the line of the value; the spacing in effect (none) stays
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Source, 4), (error.Severity, error.Code, error.Source, error.Line ?? 0));
        Assert.Contains(expectedMessage, error.Message, StringComparison.Ordinal);
        Assert.Equal((expectedGlyph, (double?)null), (theme.Navigation.Toc.Leader, theme.Navigation.Toc.LeaderSpacing));
    }

    /// <summary>
    ///     Proves that a leader glyph is one Unicode character, not one UTF-16 unit: a character outside the basic plane (a
    ///     surrogate pair, in the scalar and the map form) is read as it is, as are the plain space (no leader) and a letter
    ///     with the accent already in it, and that no value of those leaves a diagnostic behind.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocLeader_SupplementaryCharacter_IsOneCharacterAndAccepted()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var scalar = Bind("navigation: {toc: {leader: \"\U0001F600\"}}\n", diagnostics);
        var map = Bind("navigation: {toc: {leader: {glyph: \"\U00010400\", spacing: 3}}}\n", diagnostics);
        var accented = Bind("navigation: {toc: {leader: \"\u00E9\"}}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(("\U0001F600", (double?)null), (scalar.Navigation.Toc.Leader, scalar.Navigation.Toc.LeaderSpacing));
        Assert.Equal(("\U00010400", (double?)3), (map.Navigation.Toc.Leader, map.Navigation.Toc.LeaderSpacing));
        Assert.Equal("\u00E9", accented.Navigation.Toc.Leader);
    }

    /// <summary>
    ///     Proves that a key that the map form of the leader does not know is a warning (PM0013) with its file and line,
    ///     that the known keys next to it are still read, and that it is not an error.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_TocLeader_UnknownKey_IsWarningPm0013WithFileAndLine()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("navigation:\n  toc:\n    leader: {glyph: \"-\", gap: 3, spacing: 2}\n", diagnostics);

        // Assert
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, Source, 4), (warning.Severity, warning.Code, warning.Source, warning.Line ?? 0));
        Assert.Contains("'gap'", warning.Message, StringComparison.Ordinal);
        Assert.Equal(("-", (double?)2), (theme.Navigation.Toc.Leader, theme.Navigation.Toc.LeaderSpacing));
    }

    /// <summary>
    ///     Proves that <c>font-variant</c> and <c>small-caps-size</c> are read on the body, heading, contents title,
    ///     contents level, custom, furniture, table, and caption styles (a percentage from 50% to 100% or the same in ems,
    ///     80% when not written), that the styles that state nothing follow the style they start from, and that
    ///     <c>normal</c> switches the variant off again.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SmallCaps_ReadsFontVariantAndSizeOnEveryAcceptingStyle()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {font-variant: small-caps, small-caps-size: 70%}
              h1: {font-variant: small-caps, small-caps-size: 0.6em}
              h2: {small-caps-size: 90%}
              h3: {font-variant: small-caps}
              h4: {font-variant: normal}
              toc-title: {font-variant: small-caps, small-caps-size: 100%}
              toc-2: {font-variant: normal}
              label: {font-variant: small-caps, small-caps-size: 50%}
              furn: {font-variant: small-caps}
              table: {font-variant: small-caps, small-caps-size: 85%}
              caption: {font-variant: small-caps, small-caps-size: 0.55em}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((true, 0.7), (theme.Body.Text.SmallCaps, theme.Body.Text.SmallCapsSize));
        Assert.Equal((true, 0.6), (theme.Headings[0].Text.SmallCaps, theme.Headings[0].Text.SmallCapsSize));
        Assert.Equal((false, 0.9), (theme.Headings[1].Text.SmallCaps, theme.Headings[1].Text.SmallCapsSize));
        Assert.Equal((true, TextStyle.DefaultSmallCapsSize), (theme.Headings[2].Text.SmallCaps, theme.Headings[2].Text.SmallCapsSize));
        Assert.Equal((false, TextStyle.DefaultSmallCapsSize), (theme.Headings[3].Text.SmallCaps, theme.Headings[3].Text.SmallCapsSize));
        Assert.Equal((true, 1d), (theme.TocTitleStyle.Text.SmallCaps, theme.TocTitleStyle.Text.SmallCapsSize));
        Assert.Equal((true, 0.7), (theme.GetTocEntryStyle(1).Text.SmallCaps, theme.GetTocEntryStyle(1).Text.SmallCapsSize));
        Assert.Equal((false, 0.7), (theme.GetTocEntryStyle(2).Text.SmallCaps, theme.GetTocEntryStyle(2).Text.SmallCapsSize));
        Assert.Equal((true, 0.5), (theme.Styles["label"].Text.SmallCaps, theme.Styles["label"].Text.SmallCapsSize));
        Assert.Equal((true, TextStyle.DefaultSmallCapsSize), (theme.Furniture.Text.SmallCaps, theme.Furniture.Text.SmallCapsSize));
        Assert.Equal(theme.Furniture.Text, theme.FindText("furn"));
        Assert.Equal((true, 0.85), (theme.EffectiveTable.Text.SmallCaps, theme.EffectiveTable.Text.SmallCapsSize));
        Assert.Equal((true, 0.55), (theme.EffectiveCaption.Block.Text.SmallCaps, theme.EffectiveCaption.Block.Text.SmallCapsSize));
        Assert.False(Baseline.Body.Text.SmallCaps);
    }

    /// <summary>
    ///     Proves that a <c>font-variant</c> that is neither <c>normal</c> nor <c>small-caps</c>, and a
    ///     <c>small-caps-size</c> outside 50% to 100% (also in ems), in an absolute unit, or that is not a length, is one
    ///     error (PM0012) with its file and line, and that the style keeps the variant and size it starts from.
    /// </summary>
    [Theory]
    [InlineData("font-variant: capitals", "'font-variant' must be normal or small-caps.")]
    [InlineData("font-variant: 3", "'font-variant' must be normal or small-caps.")]
    [InlineData("font-variant: [small-caps]", "'font-variant'")]
    [InlineData("small-caps-size: 49%", "must be from 50% to 100%")]
    [InlineData("small-caps-size: 101%", "must be from 50% to 100%")]
    [InlineData("small-caps-size: 0.49em", "must be from 50% to 100%")]
    [InlineData("small-caps-size: 1.01em", "must be from 50% to 100%")]
    [InlineData("small-caps-size: 8pt", "an absolute size has no meaning")]
    [InlineData("small-caps-size: 0.8", "an absolute size has no meaning")]
    [InlineData("small-caps-size: wide", "must be a percentage")]
    [InlineData("small-caps-size: [80%]", "must be a percentage")]
    public void ThemeBinder_Bind_SmallCaps_InvalidValues_ReportPm0012WithFileAndLine(string pair, string expectedMessage)
    {
        // Arrange: the table follows a body with small capitals of 60%, and the heading starts from the built-in look
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind($"styles:\n  body: {{font-variant: small-caps, small-caps-size: 60%}}\n  h1: {{{pair}}}\n  table: {{{pair}}}\n", diagnostics);

        // Assert: one error for each of the two styles, at its own line
        var errors = Errors(diagnostics);
        Assert.Equal([4, 5], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Source), (error.Severity, error.Code, error.Source)));
        Assert.All(errors, error => Assert.Contains(expectedMessage, error.Message, StringComparison.Ordinal));
        Assert.Equal(2, diagnostics.Count);
        Assert.Equal((false, TextStyle.DefaultSmallCapsSize), (theme.Headings[0].Text.SmallCaps, theme.Headings[0].Text.SmallCapsSize));
        Assert.Equal((true, 0.6), (theme.EffectiveTable.Text.SmallCaps, theme.EffectiveTable.Text.SmallCapsSize));
    }

    /// <summary>
    ///     Proves that the styles of a page template take <c>font-variant</c> and <c>small-caps-size</c> like the styles of the
    ///     theme: the template changes the small capitals of its own styles and its character styles, takes the setting of the
    ///     theme for what it does not state, leaves the theme and the other templates as they are, reports a wrong value of the
    ///     keys as an error (PM0012) with its file and line, and reports the keys on a style that never changes its text as an
    ///     unknown key (PM0013).
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SmallCaps_OnPageTemplateStyles_AreReadForTheTemplateOnly()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {font-variant: small-caps, small-caps-size: 75%}
            page-templates:
              wide:
                styles:
                  body: {font-variant: normal}
                  h1: {font-variant: small-caps, small-caps-size: 0.6em}
                  label: {font-variant: small-caps}
                  spans: {caps: {font-variant: small-caps, small-caps-size: 70%}}
              other:
                styles:
                  h2: {small-caps-size: 90%}
            """;
        var diagnostics = new List<Diagnostic>();
        var wrong = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);
        Bind("page-templates:\n  wide:\n    styles:\n      h1: {font-variant: bold-caps}\n      h2: {small-caps-size: 8pt}\n      code: {font-variant: small-caps}\n", wrong);

        // Assert: the template changes its own styles, takes the body of the theme for the rest, and leaves the theme alone
        Assert.Empty(diagnostics);
        var wide = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.Equal((false, 0.75), (wide.Body.Text.SmallCaps, wide.Body.Text.SmallCapsSize));
        Assert.Equal((true, 0.6), (wide.Headings[0].Text.SmallCaps, wide.Headings[0].Text.SmallCapsSize));
        Assert.Equal((true, TextStyle.DefaultSmallCapsSize), (wide.Styles["label"].Text.SmallCaps, wide.Styles["label"].Text.SmallCapsSize));
        Assert.Equal(new SpanStyle(SmallCaps: true, SmallCapsSize: 0.7), wide.Spans["caps"]);
        Assert.Equal((true, 0.75), (theme.Body.Text.SmallCaps, theme.Body.Text.SmallCapsSize));
        Assert.False(theme.Headings[0].Text.SmallCaps);
        Assert.Empty(theme.Spans);
        var other = Assert.IsType<Theme>(theme.Templates["other"].ScopedTheme);
        Assert.Equal((false, TextStyle.DefaultSmallCapsSize), (other.Headings[0].Text.SmallCaps, other.Headings[0].Text.SmallCapsSize));
        Assert.Equal((false, 0.9), (other.Headings[1].Text.SmallCaps, other.Headings[1].Text.SmallCapsSize));
        Assert.Null(theme.Templates["default"].ScopedTheme);

        // Assert: a wrong value of either key is one error at its own line, and a style that never changes its text refuses them
        Assert.Equal([5, 6], Errors(wrong).Select(error => error.Line ?? 0));
        Assert.Equal(7, Assert.Single(wrong, d => d.Code == DiagnosticCodes.UnknownKey).Line);
        Assert.Equal(3, wrong.Count);
    }

    /// <summary>
    ///     Proves that the table and caption styles that a theme does not state follow the small capitals of the body style
    ///     (the variant and the size), that a table that states only another key keeps them, and that one that states its
    ///     own does not change the other.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SmallCaps_OnBodyOnly_TableAndCaptionFollowTheBody()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var bodyOnly = Bind("styles:\n  body: {font-variant: small-caps, small-caps-size: 75%}\n", diagnostics);
        var partial = Bind("styles:\n  body: {font-variant: small-caps}\n  table: {size: 11}\n  caption: {size: 11}\n", diagnostics);
        var overridden = Bind("styles:\n  body: {font-variant: small-caps}\n  table: {font-variant: normal}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((true, 0.75), (bodyOnly.EffectiveTable.Text.SmallCaps, bodyOnly.EffectiveTable.Text.SmallCapsSize));
        Assert.Equal((true, 0.75), (bodyOnly.EffectiveCaption.Block.Text.SmallCaps, bodyOnly.EffectiveCaption.Block.Text.SmallCapsSize));
        Assert.Equal((true, 11d), (partial.EffectiveTable.Text.SmallCaps, partial.EffectiveTable.Text.Size));
        Assert.True(partial.EffectiveCaption.Block.Text.SmallCaps);
        Assert.False(overridden.EffectiveTable.Text.SmallCaps);
        Assert.True(overridden.EffectiveCaption.Block.Text.SmallCaps);
        Assert.False(Baseline.EffectiveTable.Text.SmallCaps);
        Assert.False(Baseline.EffectiveCaption.Block.Text.SmallCaps);
    }

    /// <summary>
    ///     Proves that the styles that never change their text (code, quote, list, rule, link, and inline code) do not take
    ///     <c>font-variant</c> or <c>small-caps-size</c>: each key is an unknown key (PM0013) with its line, and the styles
    ///     keep their look.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SmallCaps_OnCodeQuoteListRuleLinkAndInlineCode_IsUnknownKey()
    {
        // Arrange
        const string yaml = """
            styles:
              code: {font-variant: small-caps, small-caps-size: 70%}
              quote: {font-variant: small-caps, small-caps-size: 70%}
              list: {font-variant: small-caps, small-caps-size: 70%}
              rule: {font-variant: small-caps, small-caps-size: 70%}
              link: {font-variant: small-caps, small-caps-size: 70%}
              inline-code: {font-variant: small-caps, small-caps-size: 70%}
              body: {small-caps-size: 70%}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert: each of the six styles reports both keys at its own line, as warnings and not as keys of a later release
        Assert.Equal([3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8], diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => d.Line ?? 0).Order());
        Assert.Equal(12, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.False(theme.Code.Text.SmallCaps);
        Assert.Equal(TextStyle.DefaultSmallCapsSize, theme.Code.Text.SmallCapsSize);
        Assert.Equal(0.7, theme.Body.Text.SmallCapsSize);
    }

    /// <summary>
    ///     Proves that the styles of a page template take <c>keep-space-at-top</c> like the styles of the theme: the template
    ///     changes the setting of its own styles only, takes the setting of the theme for what it does not state, leaves the
    ///     theme and the other templates as they are, and reports a value that is not a boolean as an error (PM0012) with its
    ///     file and line, and the key on the caption style as an unknown key (PM0013).
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_KeepSpaceAtTop_OnPageTemplateStyles_AreReadForTheTemplateOnly()
    {
        // Arrange
        const string yaml = """
            styles:
              h1: {keep-space-at-top: true}
            page-templates:
              wide:
                styles:
                  body: {keep-space-at-top: true}
                  h1: {keep-space-at-top: false}
                  label: {keep-space-at-top: true}
              other:
                styles:
                  h2: {keep-space-at-top: true}
            """;
        var diagnostics = new List<Diagnostic>();
        var wrong = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);
        Bind("page-templates:\n  wide:\n    styles:\n      h1: {keep-space-at-top: perhaps}\n      caption: {keep-space-at-top: true}\n", wrong);

        // Assert: the template changes its own styles, takes the theme for the rest, and leaves the theme and the others alone
        Assert.Empty(diagnostics);
        var wide = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.True(wide.Body.KeepSpaceAtTop);
        Assert.False(wide.Headings[0].KeepSpaceAtTop);
        Assert.True(wide.Styles["label"].KeepSpaceAtTop);
        Assert.False(theme.Body.KeepSpaceAtTop);
        Assert.True(theme.Headings[0].KeepSpaceAtTop);
        var other = Assert.IsType<Theme>(theme.Templates["other"].ScopedTheme);
        Assert.True(other.Headings[0].KeepSpaceAtTop);
        Assert.True(other.Headings[1].KeepSpaceAtTop);
        Assert.False(other.Body.KeepSpaceAtTop);
        Assert.Null(theme.Templates["default"].ScopedTheme);

        // Assert: the wrong value is one error and the caption key one warning, each at its own line
        Assert.Equal(5, Assert.Single(Errors(wrong)).Line);
        Assert.Equal(6, Assert.Single(wrong, d => d.Code == DiagnosticCodes.UnknownKey).Line);
        Assert.Equal(2, wrong.Count);
    }

    /// <summary>
    ///     Proves that <c>font-variant</c> and <c>small-caps-size</c> are read for the character styles of
    ///     <c>styles.spans</c> as a switch that may be on, off (<c>normal</c> resets), or unset, and as a multiple of the
    ///     size, that a style that states neither leaves both unset, and that a wrong value is one error (PM0012) with its
    ///     file and line that leaves it unset.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SmallCaps_OnSpans_ReadsSwitchAndSize()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                caps: {font-variant: small-caps, small-caps-size: 75%}
                plain: {font-variant: normal}
                bigger: {small-caps-size: 0.9em}
                other: {bold: true}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new SpanStyle(SmallCaps: true, SmallCapsSize: 0.75), theme.Spans["caps"]);
        Assert.Equal(new SpanStyle(SmallCaps: false), theme.Spans["plain"]);
        Assert.Equal(new SpanStyle(SmallCapsSize: 0.9), theme.Spans["bigger"]);
        Assert.Equal(new SpanStyle(Weight: 700), theme.Spans["other"]);
        Assert.Null(theme.Spans["other"].SmallCaps);
        Assert.Null(theme.Spans["other"].SmallCapsSize);

        // Act: wrong values, each on the line of the value
        string[] wrong = ["font-variant: capitals", "small-caps-size: 12pt", "small-caps-size: 40%", "small-caps-size: 1.5em"];
        foreach (var value in wrong)
        {
            var problems = new List<Diagnostic>();
            var broken = Bind($"styles:\n  spans:\n    x:\n      bold: true\n      {value}\n", problems);
            var error = Assert.Single(problems);
            Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, 6), (error.Severity, error.Code, error.Line ?? 0));
            Assert.Equal(new SpanStyle(Weight: 700), broken.Spans["x"]);
        }
    }

    /// <summary>
    ///     Proves that <c>keep-space-at-top</c> is read as a switch (off when not written) on the body, heading, contents
    ///     title, contents level, and custom styles, that the contents title follows <c>h1</c> unless it states its own, and
    ///     that a style that states nothing keeps the setting of the style it starts from.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_KeepSpaceAtTop_ReadsSwitchOnBlockStyles()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {keep-space-at-top: true}
              h1: {space-before: 36, keep-space-at-top: true}
              h2: {keep-space-at-top: false}
              h3: {size: 14}
              toc-2: {keep-space-at-top: true}
              label: {keep-space-at-top: true}
              note: {size: 8}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);
        var titled = Bind("styles:\n  h1: {keep-space-at-top: true}\n  toc-title: {keep-space-at-top: false}\n", diagnostics);
        var titleOn = Bind("styles:\n  toc-title: {keep-space-at-top: true}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.True(theme.Body.KeepSpaceAtTop);
        Assert.True(theme.Headings[0].KeepSpaceAtTop);
        Assert.Equal(36, theme.Headings[0].SpaceBefore);
        Assert.False(theme.Headings[1].KeepSpaceAtTop);
        Assert.False(theme.Headings[2].KeepSpaceAtTop);
        Assert.True(theme.TocTitleStyle.KeepSpaceAtTop);
        Assert.True(theme.GetTocEntryStyle(2).KeepSpaceAtTop);
        Assert.False(theme.GetTocEntryStyle(3).KeepSpaceAtTop);
        Assert.True(theme.Styles["label"].KeepSpaceAtTop);
        Assert.False(theme.Styles["note"].KeepSpaceAtTop);
        Assert.False(titled.TocTitleStyle.KeepSpaceAtTop);
        Assert.True(titled.Headings[0].KeepSpaceAtTop);
        Assert.True(titleOn.TocTitleStyle.KeepSpaceAtTop);
        Assert.False(Baseline.Body.KeepSpaceAtTop);
        Assert.All(Baseline.Headings, heading => Assert.False(heading.KeepSpaceAtTop));
        Assert.False(Baseline.TocTitleStyle.KeepSpaceAtTop);
    }

    /// <summary>
    ///     Proves that a <c>keep-space-at-top</c> that is not a boolean is one error (PM0012) with its file and line that
    ///     keeps the setting of the style, that the caption style does not take the key (an unknown key, PM0013, whose value
    ///     is not applied), and that code, quote, list, rule, and link styles do not take it either.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_KeepSpaceAtTop_InvalidAndUnsupportedPlaces_Report()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {keep-space-at-top: true}
              h1: {keep-space-at-top: maybe}
              h2: {keep-space-at-top: 1}
              caption: {keep-space-at-top: true}
              code: {keep-space-at-top: true}
              quote: {keep-space-at-top: true}
              list: {keep-space-at-top: true}
              rule: {keep-space-at-top: true}
              link: {keep-space-at-top: true}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(yaml, diagnostics);

        // Assert: the two wrong values are errors at their lines and keep the built-in setting
        var errors = Errors(diagnostics);
        Assert.Equal([4, 5], errors.Select(error => error.Line ?? 0));
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.Contains("'keep-space-at-top'", error.Message, StringComparison.Ordinal));
        Assert.False(theme.Headings[0].KeepSpaceAtTop);
        Assert.False(theme.Headings[1].KeepSpaceAtTop);
        Assert.True(theme.Body.KeepSpaceAtTop);

        // Assert: the other places report the key as unknown and do not apply it
        var unknown = diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).OrderBy(d => d.Line ?? 0).ToList();
        Assert.Equal([6, 7, 8, 9, 10, 11], unknown.Select(d => d.Line ?? 0));
        Assert.All(unknown, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.All(unknown, d => Assert.Contains("keep-space-at-top", d.Message, StringComparison.Ordinal));
        Assert.False(theme.EffectiveCaption.Block.KeepSpaceAtTop);
        Assert.Equal(8, diagnostics.Count);
    }

    /// <summary>
    ///     Proves that a theme that restates every default of the fidelity keys (a dot leader written as a map, no
    ///     connector, a row gap of zero, normal variant at 80%, and no kept space) binds to the same styles as a theme that
    ///     does not write them, so that a restated default never changes a document.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_FidelityKeys_RestatedDefaults_EqualTheThemeWithoutThem()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                leader: {glyph: "."}
                connector: none
            signatories:
              row-gap: 0
            styles:
              body: {font-variant: normal, small-caps-size: 80%, keep-space-at-top: false}
              h1: {font-variant: normal, small-caps-size: 0.8em, keep-space-at-top: false}
              h4: {font-variant: normal, small-caps-size: 80%}
              toc-title: {font-variant: normal, keep-space-at-top: false}
              toc-3: {font-variant: normal, small-caps-size: 80%}
              table: {font-variant: normal, small-caps-size: 80%}
              caption: {font-variant: normal, small-caps-size: 80%}
              furn: {font-variant: normal}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var restated = Bind(yaml, diagnostics);
        var plain = Bind("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(plain.Navigation, restated.Navigation);
        Assert.Equal(plain.Signatories, restated.Signatories);
        Assert.Equal(plain.Body, restated.Body);
        Assert.Equal(plain.Headings, restated.Headings);
        Assert.Equal(plain.Furniture, restated.Furniture);
        Assert.Equal(plain.EffectiveTable, restated.EffectiveTable);
        Assert.Equal(plain.EffectiveCaption, restated.EffectiveCaption);
        Assert.Equal(plain.TocTitleStyle, restated.TocTitleStyle);
        Assert.All(Enumerable.Range(1, 6), level => Assert.Equal(plain.GetTocEntryStyle(level), restated.GetTocEntryStyle(level)));
    }

    /// <summary>
    ///     Proves that <c>styles.inline-code</c> sets the family, an absolute size or a scale, a color, and a background,
    ///     that it wins over the family of <c>code</c> whatever the order of the keys, that the built-in look stays for what is
    ///     not stated, and that <c>none</c> removes a background.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InlineCode_FamilySizeScaleColorAndBackground()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var plain = Bind("styles:\n  code: {font: Liberation Serif}\n", diagnostics);
        var absolute = Bind("styles:\n  inline-code: {font: Liberation Sans, size: 9.5, color: \"#112233\", background: \"#EEEEEE\"}\n  code: {font: Liberation Serif}\n", diagnostics);
        var scaled = Bind("styles:\n  inline-code: {scale: 0.8}\n", diagnostics);
        var cleared = Bind("styles:\n  inline-code: {background: none}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(Baseline.InlineCode, Bind("styles:\n  body: {size: 12}\n", diagnostics).InlineCode);
        Assert.Equal(("Liberation Serif", 0.9, (double?)null, (Rgb?)null), (plain.InlineCode.Family, plain.InlineCode.SizeScale, plain.InlineCode.Size, plain.InlineCode.Color));
        Assert.Equal("Liberation Sans", absolute.InlineCode.Family);
        Assert.Equal(9.5, absolute.InlineCode.Size);
        Assert.Equal(Rgb.FromHex("#112233"), absolute.InlineCode.Color);
        Assert.Equal(Rgb.FromHex("#EEEEEE"), absolute.InlineCode.Background);
        Assert.Equal("Liberation Serif", absolute.Code.Text.Family);
        Assert.Equal((0.8, (double?)null), (scaled.InlineCode.SizeScale, scaled.InlineCode.Size));
        Assert.Null(cleared.InlineCode.Background);
        Assert.DoesNotContain("inline-code", absolute.Styles.Keys);
    }

    /// <summary>
    ///     Proves that an inline code style that states both <c>size</c> and <c>scale</c>, a size or scale outside its range,
    ///     and a color that is not one are errors (PM0012) with their file and line, and that an unknown key is reported as
    ///     such.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InlineCode_InvalidValues_ReportErrorsWithFileAndLine()
    {
        // Act: size and scale together (the error is on the scale), a size and a scale out of range, and a wrong color
        var both = new List<Diagnostic>();
        var bothTheme = Bind("styles:\n  inline-code:\n    size: 9\n    scale: 0.8\n", both);
        var sizeRange = new List<Diagnostic>();
        Bind("styles:\n  inline-code:\n    size: 0.5\n", sizeRange);
        var scaleRange = new List<Diagnostic>();
        Bind("styles:\n  inline-code:\n    scale: 5\n", scaleRange);
        var color = new List<Diagnostic>();
        Bind("styles:\n  inline-code:\n    color: reddish\n", color);
        var unknown = new List<Diagnostic>();
        Bind("styles:\n  inline-code:\n    weight: 3\n", unknown);

        // Assert
        var error = Assert.Single(Errors(both));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 5), (error.Code, error.Line ?? 0));
        Assert.Contains("exclude each other", error.Message, StringComparison.Ordinal);
        Assert.Null(bothTheme.InlineCode.Size);
        Assert.Equal(0.9, bothTheme.InlineCode.SizeScale);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 4), (Assert.Single(Errors(sizeRange)).Code, Assert.Single(Errors(sizeRange)).Line ?? 0));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 4), (Assert.Single(Errors(scaleRange)).Code, Assert.Single(Errors(scaleRange)).Line ?? 0));
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 4), (Assert.Single(Errors(color)).Code, Assert.Single(Errors(color)).Line ?? 0));
        Assert.Equal((DiagnosticCodes.UnknownKey, 4), (Assert.Single(unknown).Code, unknown[0].Line ?? 0));
    }

    /// <summary>
    ///     Proves that <c>styles.list.line-height</c> is read from 0.5 to 5, stays unset when it is not written, and that a
    ///     value outside the range or that is not a number is one error (PM0012) with its file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ListLineHeight_RangeAndInvalid()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var plain = Bind("styles:\n  list: {indent: 12}\n", diagnostics);
        var tall = Bind("styles:\n  list: {line-height: 1.15}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(plain.List.LineHeight);
        Assert.Equal(1.15, tall.List.LineHeight);
        Assert.Equal(12, plain.List.Indent);

        // Act: out of range and text
        foreach (var bad in new[] { "0.4", "5.5", "tall", "[1]" })
        {
            var badDiagnostics = new List<Diagnostic>();
            var badTheme = Bind($"styles:\n  list:\n    line-height: {bad}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, 4), (error.Code, error.Line ?? 0));
            Assert.Contains("line-height", error.Message, StringComparison.Ordinal);
            Assert.Null(badTheme.List.LineHeight);
        }
    }

    /// <summary>
    ///     Proves that <c>styles.spans</c> reads a character style for each class: the family, an absolute or relative size,
    ///     the weight and slant, the color, a background (and <c>none</c> to clear it), the text transform, and the letter
    ///     spacing in absolute units or ems, that a value that is not stated stays unset, and that <c>spans</c> is not a
    ///     custom block style.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Spans_ReadKeysSizeAndSpacing()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                label: {bold: true}
                placeholder:
                  color: "#1F5FBF"
                  italic: true
                  background: "#EEF3FB"
                caps: {text-transform: uppercase, letter-spacing: 0.08em, size: 85%, font: Liberation Serif}
                tight: {size: 9pt, letter-spacing: -0.5pt}
                big: {size: 1.2em, letter-spacing: 0.2mm, bold: false}
                off: {background: none, text-transform: none}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(6, theme.Spans.Count);
        Assert.Equal(new SpanStyle(Weight: 700), theme.Spans["label"]);
        Assert.Equal(new SpanStyle(Color: Rgb.FromHex("#1F5FBF"), Italic: true, Background: Rgb.FromHex("#EEF3FB")), theme.Spans["placeholder"]);
        Assert.Equal(new SpanStyle("Liberation Serif", new SizeSpec(0.85, true), Transform: TextTransform.Uppercase, LetterSpacing: new SizeSpec(0.08, true)), theme.Spans["caps"]);
        Assert.Equal(new SpanStyle(Size: new SizeSpec(9, false), LetterSpacing: new SizeSpec(-0.5, false)), theme.Spans["tight"]);
        Assert.Equal(new SpanStyle(Size: new SizeSpec(1.2, true), Weight: 400, LetterSpacing: new SizeSpec(0.2 * 72 / 25.4, false)), theme.Spans["big"]);
        Assert.Equal(new SpanStyle(Transform: TextTransform.None, ClearBackground: true), theme.Spans["off"]);
        Assert.DoesNotContain("spans", theme.Styles.Keys);
        Assert.Empty(Baseline.Spans);
    }

    /// <summary>
    ///     Proves that a wrong value in a character style (a size or spacing out of range or of the wrong kind, a text that is
    ///     not a boolean, a color that is not one, a transform that is not known, and a class that is not a map) is an error
    ///     (PM0012) with its file and line, that the value stays unset, that a font that does not exist is a font problem, and
    ///     that an unknown key is reported as such.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Spans_InvalidValues_ReportPm0012WithFileAndLine()
    {
        // Act / Assert: each wrong value is one error on the line of the value, and the class keeps the other values
        string[] cases =
        [
            "size: 0.5", "size: 20x", "size: 2000%", "size: 0.05em", "size: [1]",
            "letter-spacing: 50%", "letter-spacing: 60", "letter-spacing: abc", "letter-spacing: 6em", "letter-spacing: [1]",
            "bold: maybe", "italic: 1", "color: reddish", "background: [1]", "text-transform: small-caps"
        ];
        foreach (var wrong in cases)
        {
            var diagnostics = new List<Diagnostic>();
            var theme = Bind($"styles:\n  spans:\n    x:\n      font: Liberation Serif\n      {wrong}\n", diagnostics);
            var error = Assert.Single(Errors(diagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, 6), (error.Code, error.Line ?? 0));
            Assert.Equal("Liberation Serif", theme.Spans["x"].Family);
            Assert.Null(theme.Spans["x"].Size);
            Assert.Null(theme.Spans["x"].LetterSpacing);
            Assert.Null(theme.Spans["x"].Transform);
            Assert.Null(theme.Spans["x"].Weight);
            Assert.Null(theme.Spans["x"].Color);
        }

        // Act: a class name that cannot be written in a marker, and a class that is not a map
        var names = new List<Diagnostic>();
        var named = Bind("styles:\n  spans:\n    1bad: {bold: true}\n    has space: {bold: true}\n    fine: 3\n", names);

        // Assert
        Assert.Equal([4, 5, 6], Errors(names).Select(error => error.Line ?? 0));
        Assert.All(Errors(names), error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.Empty(named.Spans);

        // Act: a font that does not exist, and a key that does not exist
        var font = new List<Diagnostic>();
        var fontTheme = Bind("styles:\n  spans:\n    x: {font: Comic Nowhere}\n", font);
        var unknown = new List<Diagnostic>();
        Bind("styles:\n  spans:\n    x:\n      weight: 3\n", unknown);

        // Assert
        Assert.Equal(DiagnosticCodes.FontProblem, Assert.Single(Errors(font)).Code);
        Assert.Null(fontTheme.Spans["x"].Family);
        Assert.Equal((DiagnosticCodes.UnknownKey, 5), (Assert.Single(unknown).Code, unknown[0].Line ?? 0));
    }

    /// <summary>
    ///     Proves that a template that states <c>styles.spans</c> adds to the classes of the theme for its own layers, changes
    ///     a class value by value, can remove a class with <c>none</c>, and leaves the theme and the other templates unchanged.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Spans_InTemplateStyles_MergeWithTheRootClasses()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                label: {bold: true}
                note: {italic: true}
            page-templates:
              default: {}
              wide:
                styles:
                  spans:
                    label: {color: "#102030"}
                    local: {size: 120%}
                    note: none

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["label", "note"], theme.Spans.Keys.Order());
        Assert.Null(theme.Templates["default"].ScopedTheme);
        var scoped = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.Equal(["label", "local"], scoped.Spans.Keys.Order());
        Assert.Equal(new SpanStyle(Weight: 700, Color: Rgb.FromHex("#102030")), scoped.Spans["label"]);
        Assert.Equal(new SpanStyle(Size: new SizeSpec(1.2, true)), scoped.Spans["local"]);
    }

    /// <summary>
    ///     Proves that a class that a header or footer cell, a text layer, or a signatory text names and that no style defines
    ///     is an error (PM0012) on the line of the text, each class once for each text, that a class of the theme is accepted,
    ///     that a header or footer cell and a layer read the classes of their template (the theme's and the template's own),
    ///     and that text without a span is not checked.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SpanClasses_InCellsLayersAndSignatoryText_UnknownIsError()
    {
        // Arrange
        const string yaml = """
            styles:
              spans: {label: {bold: true}}
            signatories:
              title: "[Sign]{.label}"
              groups:
                - {id: a, heading: "[A]{.nope}", empty: "[N/A]{.label}"}
            page-templates:
              default:
                header:
                  all:
                    left: "[Doc: ]{.label}{title}"
                    right: ["[x]{.missing}", "plain [y]"]
                layers:
                  - {kind: text, box: {width: 100pt}, text: ["[ok]{.label}", "[bad]{.gone}", {text: "[bad2]{.gone2}"}]}
              wide:
                styles:
                  spans: {local: {bold: true}}
                header:
                  all:
                    left: "[local in a cell]{.local}"
                layers:
                  - {kind: text, box: {width: 100pt}, text: "[local]{.local}"}

            """;
        static int LineOf(string text) => yaml.Split('\n').ToList().FindIndex(line => line.Contains(text, StringComparison.Ordinal)) + 2;

        // Act
        var diagnostics = new List<Diagnostic>();
        Bind(yaml, diagnostics);

        // Assert
        var errors = Errors(diagnostics);
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.Equal(
            [("nope", LineOf("heading:")), ("missing", LineOf("[x]{.missing}")), ("gone", LineOf("[bad]{.gone}")), ("gone2", LineOf("[bad2]{.gone2}"))],
            errors.Select(error => (Regex.Match(error.Message, "'([^']+)'", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups[1].Value, error.Line ?? 0)).OrderBy(pair => pair.Item2).ToList());
        Assert.All(errors, error => Assert.Contains("styles.spans", error.Message, StringComparison.Ordinal));
        Assert.Equal(4, errors.Count);
    }

    /// <summary>
    ///     Proves that the header and footer cells of a page template are checked against the classes of that template (the
    ///     classes of the theme and those under its own <c>styles.spans</c>), as the pages of the template are drawn: a class
    ///     that only the template defines is accepted, a class that only another template defines is an error (PM0012) with
    ///     the file and line of the text, and a header or footer <c>style</c> that only the template defines is accepted.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SpanClasses_InTemplateSlots_ReadTheClassesOfTheirTemplate()
    {
        // Arrange
        const string yaml = """
            styles:
              spans: {label: {bold: true}}
            page-templates:
              default:
                header:
                  all:
                    left: "[a]{.label}"
                    right: "[b]{.only_wide}"
              wide:
                styles:
                  note: {size: 9}
                  spans: {only_wide: {italic: true}}
                header:
                  style: note
                  all:
                    left: "[c]{.label}"
                    center: "[d]{.only_wide}"
                footer:
                  all:
                    left: "[e]{.only_wide}"
                    right: "[f]{.not_defined}"

            """;
        static int LineOf(string text) => yaml.Split('\n').ToList().FindIndex(line => line.Contains(text, StringComparison.Ordinal)) + 2;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: only the class that the default template does not have and the class that nobody defines
        var errors = Errors(diagnostics);
        Assert.Equal(
            [("only_wide", LineOf("[b]{.only_wide}")), ("not_defined", LineOf("[f]{.not_defined}"))],
            errors.Select(error => (Regex.Match(error.Message, "'([^']+)'", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups[1].Value, error.Line ?? 0)).OrderBy(pair => pair.Item2).ToList());
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.Equal(2, diagnostics.Count);
        Assert.Equal("note", theme.Templates["wide"].Header!.Style);
    }

    /// <summary>
    ///     Proves that the rule of a header or footer reads <c>content-gap</c> as an absolute length from 0 to 200 points
    ///     (zero is a gap), leaves it unset when it is not written, reports a relative unit, a range, or text as an error
    ///     (PM0012) with its file and line, and does not accept the key on the rule of a cell or on a rule layer.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_RuleContentGap_HeaderFooterOnlyAndRange()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  rule: {content-gap: 0}
                  all: {left: A}
                footer:
                  rule: {thickness: 1pt, content-gap: 0.25in}
                  all: {left: B}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);
        var plainDiagnostics = new List<Diagnostic>();
        var plain = Bind("page-templates:\n  default:\n    footer:\n      rule: {thickness: 1pt}\n      all: {left: B}\n", plainDiagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Empty(plainDiagnostics);
        Assert.Equal(0, theme.Templates["default"].Header!.Rule!.ContentGap);
        Assert.Equal(18, theme.Templates["default"].Footer!.Rule!.ContentGap);
        Assert.Null(plain.Templates["default"].Footer!.Rule!.ContentGap);

        // Act: relative units, values outside the range, and text
        foreach (var bad in new[] { "-1pt", "201pt", "\"5%\"", "1em", "wide" })
        {
            var badDiagnostics = new List<Diagnostic>();
            var badTheme = Bind($"page-templates: {{default: {{header: {{rule: {{content-gap: {bad}}}, all: {{left: x}}}}}}}}\n", badDiagnostics);
            var error = Assert.Single(Errors(badDiagnostics));
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, Source, 2), (error.Code, error.Source, error.Line ?? 0));
            Assert.Contains("content-gap", error.Message, StringComparison.Ordinal);
            Assert.Null(badTheme.Templates["default"].Header!.Rule!.ContentGap);
        }

        // Act: the rule of a cell and a rule layer do not know the key
        var cell = new List<Diagnostic>();
        Bind("page-templates:\n  default:\n    header:\n      all: {left: {text: L, rule: {content-gap: 4pt}}}\n", cell);
        var layer = new List<Diagnostic>();
        Bind("page-templates:\n  default:\n    layers:\n      - {id: r, kind: rule, content-gap: 4pt, box: {left: 0, right: 0, top: 10}}\n", layer);
        Assert.Contains(cell, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("content-gap", StringComparison.Ordinal));
        Assert.Contains(layer, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("content-gap", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves how the gap between the rule of a header or footer and the body is recovered when the layers of a theme
    ///     write it: a gap that a layer does not write stays as the lower layer wrote it, a gap of zero is a gap, and an
    ///     invalid gap is one error (PM0012) with the file and line of the layer that wrote it and is not used, so that no
    ///     gap is set and the layout default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_RuleContentGap_LayeredThemes_AbsentZeroAndInvalid()
    {
        // Arrange: the lower layer writes a gap of 8 points on the header and nothing on the footer
        const string lower = "page-templates:\n  default:\n    header:\n      rule: {content-gap: 8pt}\n      all: {left: A}\n    footer:\n      rule: {thickness: 1pt}\n      all: {left: B}\n";

        // Act: a layer that does not write the gap, one that writes zero, and one that writes a wrong gap
        var absentProblems = new List<Diagnostic>();
        var absent = BindLayers([lower, "page-templates:\n  default:\n    header:\n      rule: {thickness: 2pt}\n"], absentProblems);
        var zeroProblems = new List<Diagnostic>();
        var zero = BindLayers([lower, "page-templates:\n  default:\n    header:\n      rule: {content-gap: 0}\n"], zeroProblems);
        var invalidProblems = new List<Diagnostic>();
        var invalid = BindLayers([lower, "page-templates:\n  default:\n    header:\n      rule: {content-gap: 4em}\n"], invalidProblems);

        // Assert: absent keeps the gap of the lower layer, and the footer without a gap has none
        Assert.Empty(absentProblems);
        Assert.Equal(8, absent.Templates["default"].Header!.Rule!.ContentGap);
        Assert.Null(absent.Templates["default"].Footer!.Rule!.ContentGap);

        // Assert: zero is a gap
        Assert.Empty(zeroProblems);
        Assert.Equal(0, zero.Templates["default"].Header!.Rule!.ContentGap);

        // Assert: the wrong gap is reported at the layer that wrote it and is not used
        var error = Assert.Single(invalidProblems);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "layer2.yaml", 5), (error.Code, error.Severity, error.Source, error.Line ?? 0));
        Assert.Contains("content-gap", error.Message, StringComparison.Ordinal);
        Assert.Null(invalid.Templates["default"].Header!.Rule!.ContentGap);
    }

    /// <summary>
    ///     Proves that a template that inherits a template with a gap on its header rule takes that gap when it writes none,
    ///     that its own zero is a gap, and that its own wrong gap is one error with the line of the value and is not used.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_RuleContentGap_InheritedTemplate_AbsentZeroAndInvalid()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  rule: {content-gap: 8pt}
                  all: {left: A}
              plain:
                inherits: default
              flat:
                inherits: default
                header:
                  rule: {content-gap: 0}
              bad:
                inherits: default
                header:
                  rule: {content-gap: wide}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 16), (error.Code, error.Line ?? 0));
        Assert.Equal(8, theme.Templates["default"].Header!.Rule!.ContentGap);
        Assert.Equal(8, theme.Templates["plain"].Header!.Rule!.ContentGap);
        Assert.Equal(0, theme.Templates["flat"].Header!.Rule!.ContentGap);
        Assert.Null(theme.Templates["bad"].Header!.Rule!.ContentGap);
    }

    /// <summary>
    ///     Proves that a class that a footer cell names is checked like the class of a header cell: an undefined class is
    ///     an error (PM0012) with the file and the line of the cell text, a defined class and text without a span are not
    ///     reported, and the cells of a list are each checked.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SpanClasses_InFooterCells_UnknownIsErrorAndDefinedIsAccepted()
    {
        // Arrange
        const string yaml = """
            styles:
              spans: {label: {bold: true}}
            page-templates:
              default:
                footer:
                  all:
                    left: "[ok]{.label}"
                    center: "[bad]{.gone_footer}"
                    right: ["[x]{.label}", "[y]{.gone_cell}", "plain [z]"]

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        Bind(yaml, diagnostics);

        // Assert: the two undefined classes only, each at the line of its text
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Source), (d.Severity, d.Code, d.Source)));
        Assert.Contains(diagnostics, d => d.Line == 9 && d.Message.Contains("'gone_footer'", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Line == 10 && d.Message.Contains("'gone_cell'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a class that the title, the empty text, or a row template of the signatories names and that no style
    ///     defines is an error (PM0012) with the file and the line of the text, that a defined class and text without a span
    ///     are not reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SpanClasses_SignatoryTitleAndEmptyText_UndefinedIsAnError()
    {
        // Arrange
        const string yaml = """
            signatories:
              title: "[Sign]{.gone_title}"
              groups:
                - {id: a, heading: "[A]{.label}", empty: "[N/A]{.gone_empty}"}
                - {id: b, heading: "plain [x]", empty: "none yet"}
              rows: ["[R]{.gone_row} {name}"]
            styles:
              spans: {label: {bold: true}}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        Bind(yaml, diagnostics);

        // Assert
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Source), (d.Severity, d.Code, d.Source)));
        Assert.Equal([("gone_title", 3), ("gone_empty", 5), ("gone_row", 7)], diagnostics.Select(d => (Regex.Match(d.Message, "'([^']+)'", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups[1].Value, d.Line ?? 0)).OrderBy(pair => pair.Item2).ToList());
    }

    /// <summary>
    ///     Proves that the same undefined class named by two texts is reported for each text, also when the two texts are
    ///     on one line of one file, that one text that names the class twice is one error, and that a page template that
    ///     inherits the texts does not report them again.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SpanClasses_SameUndefinedClassInTwoTexts_IsOneErrorForEachText()
    {
        // Arrange: two cells on line 5, a template that inherits them, and one text that names the class twice
        const string yaml = """
            page-templates:
              default:
                header:
                  all: {left: "[a]{.nope}", right: "[b]{.nope}", center: "[c]{.nope} and [d]{.nope}"}
              wide:
                inherits: default

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        Bind(yaml, diagnostics);

        // Assert: three texts, three errors at line 5, and none for the inheriting template
        Assert.Equal(3, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, Source, 5), (d.Severity, d.Code, d.Source, d.Line ?? 0)));
        Assert.All(diagnostics, d => Assert.Contains("'nope'", d.Message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a font family that a character style names and that neither is bundled nor defined is a font
    ///     problem (PM0018) with the file and the line of the value, unlike every other wrong value of a style, which is
    ///     PM0012, and that the style does not take the family.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Spans_UnknownFont_IsPm0018WithFileAndLine()
    {
        // Arrange
        const string yaml = "styles:\n  spans:\n    x:\n      bold: true\n      font: Comic Nowhere\n      size: 0.5\n";

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: the font is PM0018 at its line, the size is PM0012 at its line, and the valid value is kept
        var font = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Equal((DiagnosticSeverity.Error, Source, 6), (font.Severity, font.Source, font.Line ?? 0));
        Assert.Contains("Comic Nowhere", font.Message, StringComparison.Ordinal);
        var size = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.ProjectFileProblem);
        Assert.Equal((Source, 7), (size.Source, size.Line ?? 0));
        Assert.Equal(2, diagnostics.Count);
        Assert.Null(theme.Spans["x"].Family);
        Assert.Equal(700, theme.Spans["x"].Weight);
    }

    /// <summary>
    ///     Proves the three states of <c>background</c> in a character style: <c>none</c> clears the panel of the
    ///     surrounding text (and is not a color), a color is a panel (and ends a clear), and a class that says nothing about
    ///     the background keeps what it started from, in the classes of a template over the classes of the theme and in
    ///     the layers of a theme.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_Spans_BackgroundNone_IsAClearThatALaterColorResetsAndAnAbsentKeyKeeps()
    {
        // Arrange: one class of each state, and a template that restates them
        const string yaml = """
            styles:
              spans:
                clear: {background: none}
                panel: {background: "#102030"}
                silent: {bold: true}
            page-templates:
              default: {}
              wide:
                styles:
                  spans:
                    clear: {bold: true}
                    panel: {background: none}
                    silent: {background: "#405060"}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);
        var scoped = theme.Templates["wide"].ScopedTheme!;
        var layerProblems = new List<Diagnostic>();
        var restated = BindLayers(
            [
                "styles:\n  spans:\n    a: {background: none}\n    b: {background: \"#102030\"}\n",
                "styles:\n  spans:\n    a: {background: \"#708090\"}\n    b: {background: none}\n"
            ],
            layerProblems);
        var kept = BindLayers(["styles:\n  spans:\n    a: {background: none}\n", "styles:\n  spans:\n    a: {italic: true}\n"], layerProblems);

        // Assert: the three states of the classes of the theme
        Assert.Empty(diagnostics);
        Assert.Equal((true, (Rgb?)null), (theme.Spans["clear"].ClearBackground, theme.Spans["clear"].Background));
        Assert.Equal((false, (Rgb?)Rgb.FromHex("#102030")), (theme.Spans["panel"].ClearBackground, theme.Spans["panel"].Background));
        Assert.Equal((false, (Rgb?)null), (theme.Spans["silent"].ClearBackground, theme.Spans["silent"].Background));

        // Assert: a template that restates a class keeps a clear that it does not mention, clears a panel, and ends a clear with a color
        Assert.Equal((true, (Rgb?)null, 700), (scoped.Spans["clear"].ClearBackground, scoped.Spans["clear"].Background, scoped.Spans["clear"].Weight));
        Assert.Equal((true, (Rgb?)null), (scoped.Spans["panel"].ClearBackground, scoped.Spans["panel"].Background));
        Assert.Equal((false, (Rgb?)Rgb.FromHex("#405060"), 700), (scoped.Spans["silent"].ClearBackground, scoped.Spans["silent"].Background, scoped.Spans["silent"].Weight));

        // Assert: in the layers of a theme the upper layer wins, and a layer that says nothing keeps the clear
        Assert.Empty(layerProblems);
        Assert.Equal((false, (Rgb?)Rgb.FromHex("#708090")), (restated.Spans["a"].ClearBackground, restated.Spans["a"].Background));
        Assert.Equal((true, (Rgb?)null), (restated.Spans["b"].ClearBackground, restated.Spans["b"].Background));
        Assert.Equal((true, true), (kept.Spans["a"].ClearBackground, kept.Spans["a"].Italic));
    }

    /// <summary>
    ///     Wraps layers (each a flow-style map on its own line) in a page template, as the binder reads them.
    /// </summary>
    /// <param name="layers">The layers, one per line.</param>
    /// <returns>The theme text.</returns>
    private static string LayerTheme(params string[] layers) =>
        "page-templates:\n  cover:\n    layers:\n" + string.Concat(layers.Select(layer => "      - " + layer + "\n"));

    /// <summary>
    ///     Proves that a layer box reads <c>min-height</c>, <c>max-height</c>, <c>height: auto</c> with both edges, and the
    ///     layer-relative <c>top</c> and <c>bottom</c> with their gaps, and that a plain box has none of them.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_LayerBoxLimitsAndRelativeEdges_AreRead()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(
            LayerTheme(
                "{id: a, kind: text, text: [A], box: {left: 0, right: 0, top: 10, height: 20}}",
                "{id: b, kind: signatories, box: {left: 0, right: 0, bottom: {above: a, gap: 6pt}, min-height: 20pt, max-height: 50%}}",
                "{id: c, kind: signatories, box: {left: 0, right: 0, top: {below: a}, bottom: 66, height: auto}}"),
            diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var layers = theme.Templates["cover"].Layers;
        var plain = Assert.IsType<EdgeBox>(layers.First(layer => layer.Id == "a").Box);
        Assert.Null(plain.MinHeight);
        Assert.Null(plain.BottomEdge);
        Assert.False(plain.FitHeight);
        var above = Assert.IsType<EdgeBox>(layers.First(layer => layer.Id == "b").Box);
        Assert.Equal(new LayerEdge("a", Length.Points(6)), above.BottomEdge);
        Assert.Null(above.Bottom);
        Assert.Equal(Length.Points(20), above.MinHeight);
        Assert.Equal(new Length(50, LengthUnit.Percent), above.MaxHeight);
        var fit = Assert.IsType<EdgeBox>(layers.First(layer => layer.Id == "c").Box);
        Assert.Equal(new LayerEdge("a", Length.Zero), fit.TopEdge);
        Assert.Equal(Length.Points(66), fit.Bottom);
        Assert.True(fit.FitHeight);
        Assert.Null(fit.Height);
    }

    /// <summary>
    ///     Proves that a wrong box is reported as PM0012 with the line of the key: a <c>min-height</c> above the
    ///     <c>max-height</c>, a negative limit, the other direction under <c>top</c> or <c>bottom</c>, a map without its
    ///     target, a bad gap, three vertical values, and an anchor box with an edge map.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="expected">A part of the message.</param>
    [Theory]
    [InlineData("{left: 0, min-height: 50, max-height: 20}", "'min-height' must not be larger")]
    [InlineData("{left: 0, max-height: -5}", "'max-height' must not be negative")]
    [InlineData("{left: 0, top: {above: a}}", "write 'below', not 'above'")]
    [InlineData("{left: 0, bottom: {below: a}}", "write 'above', not 'below'")]
    [InlineData("{left: 0, bottom: {gap: 4}}", "needs 'above'")]
    [InlineData("{left: 0, bottom: {above: a, gap: -3}}", "'gap' must not be negative")]
    [InlineData("{left: 0, top: {below: a}, bottom: 5, height: 20}", "at most two of top, bottom, and height")]
    [InlineData("{anchor: top-left, top: {below: a}}", "either edges")]
    public void ThemeBinder_Bind_BadLayerBox_IsReportedWithTheLine(string box, string expected)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = Bind(LayerTheme("{id: a, kind: text, text: [A], box: {left: 0, top: 0}}", "{id: b, kind: text, text: [B], box: " + box + "}"), diagnostics);

        // Assert
        var error = Assert.Single(Errors(diagnostics), d => d.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Equal(Source, error.Source);
        Assert.NotNull(error.Line);
    }

    /// <summary>
    ///     Proves that a key that the map of an edge does not know is a warning (the same as any unknown key), not an error.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_UnknownKeyInAnEdgeMap_IsAWarning()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = Bind(LayerTheme("{id: a, kind: text, text: [A], box: {left: 0, top: 0}}", "{id: b, kind: text, text: [B], box: {left: 0, bottom: {above: a, space: 3}}}"), diagnostics);

        // Assert
        Assert.Empty(Errors(diagnostics));
        Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("space", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that references that cannot be resolved are errors with the line of the edge and a message that names the
    ///     layers: an unknown id (with the ids that exist), a layer that is disabled, a layer placed against itself, a
    ///     reference to an id that two layers have, and cycles of two and of three layers.
    /// </summary>
    /// <param name="layers">The layers of the template, separated by a vertical bar.</param>
    /// <param name="expected">A part of the message.</param>
    [Theory]
    [InlineData("{id: a, kind: text, text: [A], box: {bottom: {above: zz}}} | {id: b, kind: text, text: [B]}", "'zz'")]
    [InlineData("{id: a, kind: text, text: [A], box: {bottom: {above: b}}} | {id: b, kind: text, enabled: false, text: [B]}", "or it is disabled")]
    [InlineData("{id: a, kind: text, text: [A], box: {bottom: {above: a}}}", "against itself")]
    [InlineData("{id: a, kind: text, text: [A], box: {bottom: {above: b}}} | {id: b, kind: text, text: [B]} | {id: b, kind: text, text: [C]}", "2 layers have that id")]
    [InlineData("{id: a, kind: text, text: [A], box: {bottom: {above: b}}} | {id: b, kind: text, text: [B], box: {top: {below: a}}}", "a -> b -> a")]
    [InlineData("{id: a, kind: text, text: [A], box: {bottom: {above: b}}} | {id: b, kind: text, text: [B], box: {bottom: {above: c}}} | {id: c, kind: text, text: [C], box: {top: {below: a}}}", "a -> b -> c -> a")]
    public void ThemeBinder_Bind_BadLayerReference_IsAnErrorWithTheLine(string layers, string expected)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = Bind(LayerTheme(layers.Split(" | ")), diagnostics);

        // Assert
        var error = Assert.Single(Errors(diagnostics));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.Line);
    }

    /// <summary>
    ///     Proves that the references are checked on the layers that the template ends up with, after inheritance: a template
    ///     that overrides a layer by its id and drops the edge has no cycle, and one that adds the second edge has.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_InheritedLayers_AreCheckedAsMerged()
    {
        // Arrange
        const string parent = "  base:\n    layers:\n      - {id: a, kind: text, text: [A], box: {left: 0, bottom: {above: b}}}\n      - {id: b, kind: text, text: [B], box: {left: 0, top: 100}}\n";
        var fine = new List<Diagnostic>();
        var circle = new List<Diagnostic>();

        // Act
        _ = Bind("page-templates:\n" + parent + "  derived:\n    inherits: base\n    layers:\n      - {id: b, kind: text, text: [B], box: {left: 0, top: 100}}\n", fine);
        _ = Bind("page-templates:\n" + parent + "  derived:\n    inherits: base\n    layers:\n      - {id: b, kind: text, text: [B], box: {left: 0, bottom: {above: a}}}\n", circle);

        // Assert
        Assert.Empty(Errors(fine));
        Assert.Contains("a -> b -> a", Assert.Single(Errors(circle)).Message, StringComparison.Ordinal);
    }
}
