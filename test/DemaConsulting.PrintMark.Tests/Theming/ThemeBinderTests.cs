using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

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
        Assert.Equal(BuiltInTheme.SansFamily, theme.Headings[0].Text.Family);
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
        Assert.Contains(diagnostics, d => d.Message.Contains("'borders' must be horizontal, grid, box, or none", StringComparison.Ordinal));
        Assert.Equal(TableStyle.For(Baseline.Body.Text), theme.Table);
        Assert.Null(Bind("name: Plain\n", []).Table);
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
    ///     Proves that keys that a later release honors are warnings that are ignored, so that a theme written for a
    ///     later release still loads.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_KeysOfLaterReleases_AreWarningsAndIgnored()
    {
        // Arrange: two style keys that are not supported yet, beside one that is
        const string yaml = """
            styles:
              h1: {size: 20, letter-spacing: 1pt, text-transform: uppercase}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert: two warnings with the later-feature code and no error, and the supported key is applied
        Assert.Equal(2, diagnostics.Count(d => d.Code == DiagnosticCodes.LaterFeature && d.Severity == DiagnosticSeverity.Warning));
        Assert.Equal(2, diagnostics.Count);
        Assert.Equal(20, theme.Headings[0].Text.Size);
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
}
