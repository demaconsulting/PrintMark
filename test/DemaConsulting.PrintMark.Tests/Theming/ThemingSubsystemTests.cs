using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests for Theming: the typed theme values and the built-in theme working together, as layout
///     and rendering consume them.
/// </summary>
public class ThemingSubsystemTests
{
    /// <summary>
    ///     The two supported paper sizes, so that each scenario covers both.
    /// </summary>
    private static readonly PageSize[] PageSizes = [PageSize.Letter, PageSize.A4];

    /// <summary>
    ///     Proves that the built-in theme for each supported page size is complete: a style for every kind of block that
    ///     a document can contain, each heading level, and the running header and footer, all with usable values.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_EachPageSize_ProvidesCompleteTheme()
    {
        foreach (var size in PageSizes)
        {
            // Arrange
            var theme = BuiltInTheme.Create(size);

            // Act: read what a document needs from the theme: the text styles and the headings by level
            var textStyles = new[] { theme.Body.Text, theme.Code.Text };
            var headings = Enumerable.Range(1, 6).Select(theme.GetHeading).ToList();

            // Assert: body text and code have a family, a positive size, and a line height
            foreach (var text in textStyles)
            {
                Assert.False(string.IsNullOrWhiteSpace(text.Family));
                Assert.True(text.Size > 0);
                Assert.True(text.LineHeight > 0);
            }

            // Assert: all six heading levels have a style that can be read by level
            Assert.Equal(6, theme.Headings.Count);
            foreach (var heading in headings)
            {
                Assert.False(string.IsNullOrWhiteSpace(heading.Text.Family));
                Assert.True(heading.Text.Size > 0);
                Assert.True(heading.SpaceBefore >= 0);
                Assert.True(heading.SpaceAfter >= 0);
            }

            // Assert: inline code, links, quotations, lists, and rules have usable values
            Assert.False(string.IsNullOrWhiteSpace(theme.InlineCode.Family));
            Assert.True(theme.InlineCode.SizeScale > 0);
            Assert.True(theme.Link.Underline);
            Assert.True(theme.Quote.BarWidth > 0);
            Assert.True(theme.Quote.Indent > 0);
            Assert.True(theme.List.Indent > 0);
            Assert.NotEmpty(theme.List.Bullets);
            Assert.True(theme.Rule.Thickness > 0);

            // Assert: the running header and footer exist and are styled
            Assert.False(string.IsNullOrWhiteSpace(theme.Furniture.Header?.Template));
            Assert.False(string.IsNullOrWhiteSpace(theme.Furniture.Footer?.Template));
            Assert.False(string.IsNullOrWhiteSpace(theme.Furniture.Text.Family));
            Assert.True(theme.Furniture.Text.Size > 0);
        }
    }

    /// <summary>
    ///     Proves the page geometry for each supported page size: the paper dimensions, the one-inch margins, and the
    ///     content area that they leave.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_EachPageSize_HasPaperDimensionsMarginsAndContentArea()
    {
        // Arrange: the expected paper dimensions in points
        (PageSize Size, double Width, double Height)[] papers = [(PageSize.Letter, 612.0, 792.0), (PageSize.A4, 595.28, 841.89)];

        foreach (var (size, width, height) in papers)
        {
            // Act
            var page = BuiltInTheme.Create(size).Page;

            // Assert: dimensions, margins of 72 points on every side, and the content area they leave
            Assert.Equal(width, page.Width, 2);
            Assert.Equal(height, page.Height, 2);
            Assert.Equal(new Insets(72, 72, 72, 72), page.Margins);
            Assert.Equal(width - 144, page.ContentWidth, 2);
            Assert.Equal(height - 144, page.ContentHeight, 2);
        }
    }

    /// <summary>
    ///     Proves that every text color of the built-in theme has enough contrast against the background it is drawn on:
    ///     the white paper for text, and the panel color for code.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_TextColors_HaveAccessibleContrastAgainstTheirBackground()
    {
        foreach (var size in PageSizes)
        {
            // Arrange: the text colors drawn on the paper, with a name for the failure message
            var theme = BuiltInTheme.Create(size);
            var onPaper = new List<(string Name, Rgb Color)>
            {
                ("body", theme.Body.Text.Color),
                ("link", theme.Link.Color),
                ("quote", theme.Quote.TextColor),
                ("running text", theme.Furniture.Text.Color)
            };
            onPaper.AddRange(theme.Headings.Select((heading, i) => ($"heading {i + 1}", heading.Text.Color)));

            // Act / Assert: text on white paper reaches 4.5 to 1
            foreach (var (name, color) in onPaper)
            {
                Assert.True(Rgb.ContrastRatio(color, Rgb.White) >= 4.5, $"{name} contrast");
            }

            // Assert: code text on the code panel does too
            Assert.True(Rgb.ContrastRatio(theme.Code.Text.Color, theme.Code.Background) >= 4.5, "code contrast");
        }
    }

    /// <summary>
    ///     Proves that every style of the built-in theme names a family that the library bundles, so the default
    ///     appearance never depends on installed fonts.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_AllStyles_NameBundledFamilies()
    {
        // Arrange: the families the library bundles
        string[] bundled = ["Liberation Sans", "Liberation Serif", "Liberation Mono"];

        foreach (var size in PageSizes)
        {
            // Act: collect every family named by the theme
            var theme = BuiltInTheme.Create(size);
            var families = theme.Headings.Select(h => h.Text.Family)
                .Append(theme.Body.Text.Family)
                .Append(theme.Code.Text.Family)
                .Append(theme.InlineCode.Family)
                .Append(theme.Furniture.Text.Family);

            // Assert: all are bundled
            Assert.All(families, family => Assert.Contains(family, bundled));
        }
    }

    /// <summary>
    ///     Proves that the paper size changes only the page, so a document laid out for either size uses the same type
    ///     and spacing: every value other than the page is equal.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_PageSizes_DifferOnlyInPage()
    {
        // Arrange / Act
        var letter = BuiltInTheme.Create(PageSize.Letter);
        var a4 = BuiltInTheme.Create(PageSize.A4);

        // Assert: Letter is wider and shorter than A4
        Assert.True(letter.Page.Width > a4.Page.Width);
        Assert.True(letter.Page.Height < a4.Page.Height);

        // Assert: every other field is equal, one by one so that a failure names the field
        Assert.Equal(letter.Body, a4.Body);
        Assert.Equal(letter.Headings, a4.Headings);
        Assert.Equal(letter.Code, a4.Code);
        Assert.Equal(letter.InlineCode, a4.InlineCode);
        Assert.Equal(letter.Link, a4.Link);
        Assert.Equal(letter.Quote, a4.Quote);
        Assert.Equal(letter.List, a4.List);
        Assert.Equal(letter.Rule, a4.Rule);
        Assert.Equal(letter.Furniture, a4.Furniture);
        Assert.Equal(letter.NumberHeadings, a4.NumberHeadings);

        // Assert: nothing is missed, so the A4 theme with the Letter page is the Letter theme
        Assert.Equal(letter, a4 with { Page = letter.Page });
    }

    /// <summary>
    ///     Proves that an option such as justification or heading numbers can be applied to the built-in theme
    ///     as a variant without altering the default for later compilations.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_VariantWithOptions_DoesNotAffectDefault()
    {
        // Arrange: a default theme and its snapshot of values for comparison
        var optioned = BuiltInTheme.Create(PageSize.Letter);
        var untouched = BuiltInTheme.Create(PageSize.Letter);

        // Act: derive a variant with options, then create the default again
        var variant = optioned with
        {
            Body = optioned.Body with { Alignment = TextAlignment.Justify },
            NumberHeadings = true
        };
        var fresh = BuiltInTheme.Create(PageSize.Letter);

        // Assert: the variant has the options and everything else of the default
        Assert.Equal(TextAlignment.Justify, variant.Body.Alignment);
        Assert.True(variant.NumberHeadings);
        Assert.Equal(optioned.Headings, variant.Headings);
        Assert.Equal(optioned.Page, variant.Page);

        // Assert: the theme it came from and a freshly created default are unchanged
        Assert.Equal(untouched, optioned);
        Assert.Equal(untouched, fresh);
        Assert.Equal(TextAlignment.Left, fresh.Body.Alignment);
        Assert.False(fresh.NumberHeadings);
    }

    /// <summary>
    ///     Reads theme text that has the header of a theme file and binds it over the built-in look, the way the
    ///     compiler combines a project theme with the default.
    /// </summary>
    /// <param name="yaml">The keys of the project theme.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The bound theme.</returns>
    private static Theme BindOverBuiltIn(string yaml, List<Diagnostic> diagnostics)
    {
        var layer = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "project.theme.yaml", diagnostics)
            ?? throw new InvalidOperationException("The theme text of the test is not valid.");
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), layer]), diagnostics);
    }

    /// <summary>
    ///     Proves that a project theme and a command-line option change only what they name: the rest of the built-in
    ///     look stays, and the option wins over the theme file.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_ProjectThemeAndOptions_ChangeOnlyWhatTheyName()
    {
        // Arrange: a project theme that changes the body size and the justification
        const string yaml = "styles:\n  body: {size: 13}\ntypography: {justify: true}\n";
        var diagnostics = new List<Diagnostic>();
        var plain = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);
        var projectTheme = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "project.theme.yaml", diagnostics)!;

        // Act: layer the theme over the built-in look, with and without a command-line option that turns justification off
        var themed = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), projectTheme]), diagnostics);
        var overridden = ThemeBinder.Bind(
            ThemeLayers.Layer([ThemeLayers.BuiltIn(), projectTheme, ThemeLayers.CommandLine(null, false, null)]),
            diagnostics);

        // Assert: the theme changes the two values and nothing else, and the option wins over the theme file
        Assert.Empty(diagnostics);
        Assert.Equal(13, themed.Body.Text.Size);
        Assert.True(themed.Typography.Justify);
        Assert.Equal(plain.Headings, themed.Headings);
        Assert.Equal(plain.Code, themed.Code);
        Assert.False(overridden.Typography.Justify);
        Assert.Equal(13, overridden.Body.Text.Size);
    }

    /// <summary>
    ///     Proves that a theme with an unknown key and a wrong value is reported with the problems named and still gives
    ///     a usable theme in which the good keys apply and the built-in values stay in place of the bad ones.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Binder_UnknownKeyAndBadValue_AreReportedAndThemeStillBinds()
    {
        // Arrange: a good change, an unknown key, and a size that is not a number
        const string yaml = "styles:\n  link: {underline: false}\n  body: {size: huge}\nglitter: true\n";
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert: the unknown key is a warning and the bad size an error, both from the project theme
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);

        // Assert: the good key applies and the bad value keeps the built-in size
        Assert.False(theme.Link.Underline);
        Assert.Equal(builtIn.Body.Text.Size, theme.Body.Text.Size);
    }

    /// <summary>
    ///     Proves that the built-in look comes with styles for every kind of content that a document can have beyond
    ///     text: tables, figures, navigation, code tokens, admonitions, signatories, and revision history.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInLook_ContentStyles_AreAllProvided()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = ThemeBinder.Bind(ThemeLayers.BuiltIn(), diagnostics);

        // Assert: nothing is reported and each kind of content has a style with the default values
        Assert.Empty(diagnostics);
        Assert.Equal(FigureStyle.Default, theme.Figure);
        Assert.True(theme.Navigation.Bookmarks.Enabled);
        Assert.Equal("Signatures", theme.Signatories.Title);
        Assert.Equal("Revision History", theme.Revisions.Title);
        foreach (var kind in new[] { "note", "tip", "important", "warning", "caution" })
        {
            Assert.True(theme.Admonitions.ContainsKey(kind), kind);
        }
    }

    /// <summary>
    ///     Proves that a page template written in a theme sets the running header with fields, that the field text
    ///     expands from the metadata of a document, and that the template for the first page can differ.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_HeaderWithFields_ExpandsFromMetadata()
    {
        // Arrange: a default template whose header names two document fields, and no header on the first page
        const string yaml = """
            page-templates:
              default:
                header:
                  all: {left: "{title}", right: "{docnumber}"}
                  first: none

            """;
        var diagnostics = new List<Diagnostic>();
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var header = theme.Templates["default"].Header!;
        var context = new FieldContext(MetaMap.Empty
            .With("title", new MetaScalar("Field Manual"))
            .With("docnumber", new MetaScalar("FM-7")));

        // Act: choose the rows for a body page and the first page, and expand the cells of the body row
        var bodyRow = header.RowFor(PageSide.Recto, PageRole.Body)!;
        var firstRow = header.RowFor(PageSide.Recto, PageRole.First);
        var left = FieldTemplate.Expand(bodyRow.Left!.Lines[0], context, diagnostics);
        var right = FieldTemplate.Expand(bodyRow.Right!.Lines[0], context, diagnostics);

        // Assert: both fields expand from the metadata and the first page has no header
        Assert.Empty(diagnostics);
        Assert.Equal("Field Manual", left);
        Assert.Equal("FM-7", right);
        Assert.Null(firstRow);
    }

    /// <summary>
    ///     Proves that a theme can switch heading numbers on with its own format and depth.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_HeadingNumbersInTheme_GiveTheFormatAndDepth()
    {
        // Arrange / Act: a theme with numbered headings written as "1.2" down to two levels
        var diagnostics = new List<Diagnostic>();
        var theme = BindOverBuiltIn("heading-numbers: {enabled: true, format: \"{1}.{2}\", depth: 2}\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.True(theme.NumberHeadings);
        Assert.Equal("4.2", theme.HeadingNumbers.FormatNumber([4, 2, 0, 0, 0, 0], 2));
        Assert.Null(theme.HeadingNumbers.FormatNumber([4, 2, 1, 0, 0, 0], 3));
    }

    /// <summary>
    ///     Proves that the command-line option for heading numbers switches them on over a theme that leaves them off,
    ///     and that without the option the theme decides.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_HeadingNumbersOption_SwitchesNumbersOn()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var themeFile = ThemeLayers.FromText("printmark-theme: 1\nname: plain\n", "plain.yaml", diagnostics)!;

        // Act
        var without = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), themeFile]), diagnostics);
        var with = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), themeFile, ThemeLayers.CommandLine(null, null, true)]), diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.False(without.NumberHeadings);
        Assert.True(with.NumberHeadings);
        Assert.True(with.HeadingNumbers.Enabled);
        Assert.Equal("2.1", with.HeadingNumbers.FormatNumber([2, 1, 0, 0, 0, 0], 2));
    }

    /// <summary>
    ///     Proves that a command-line page size replaces the page size of a theme in both directions, for the page of
    ///     the theme and for the templates that inherit it, and that without the option the theme keeps its size.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_CommandLinePageSize_ReplacesThePageSizeOfTheTheme()
    {
        // Arrange: a theme whose default template is A4, and one whose default template is Letter
        var diagnostics = new List<Diagnostic>();
        var a4Theme = ThemeLayers.FromText("printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n", "a4.yaml", diagnostics)!;
        var letterTheme = ThemeLayers.FromText("printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n", "letter.yaml", diagnostics)!;

        // Act
        var kept = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), a4Theme, ThemeLayers.CommandLine(null, null, null)]), diagnostics);
        var toLetter = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), a4Theme, ThemeLayers.CommandLine(PageSize.Letter, null, null)]), diagnostics);
        var toA4 = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), letterTheme, ThemeLayers.CommandLine(PageSize.A4, null, null)]), diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(595.28, kept.Page.Width, 2);
        Assert.Equal(612, toLetter.Page.Width, 2);
        Assert.Equal(792, toLetter.Page.Height, 2);
        Assert.Equal(612, toLetter.Templates["body"].Geometry.Width, 2);
        Assert.Equal(595.28, toA4.Page.Width, 2);
        Assert.Equal(841.89, toA4.Page.Height, 2);
        Assert.Equal(595.28, toA4.Templates["cover"].Geometry.Width, 2);
    }

    /// <summary>
    ///     Proves that every text-bearing style of the built-in theme has enough contrast against the background it is
    ///     drawn on: body, headings, running text, links, quotations, table cells and headers, captions, table of
    ///     contents entries, admonition titles, and code and its tokens.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltInTheme_EveryTextBearingStyle_HasContrastOnItsBackground()
    {
        foreach (var size in PageSizes)
        {
            // Arrange: the pairs of text color and background that the theme draws, with a name for failure messages
            var theme = BuiltInTheme.Create(size);
            var table = theme.EffectiveTable;
            var pairs = new List<(string Name, Rgb Text, Rgb Background)>
            {
                ("table cells", table.Text.Color, Rgb.White),
                ("table header", table.HeaderColor, table.HeaderFill ?? Rgb.White),
                ("table stripe", table.Text.Color, table.StripeFill ?? Rgb.White),
                ("caption", theme.EffectiveCaption.Block.Text.Color, Rgb.White),
                ("toc title", theme.TocTitleStyle.Text.Color, Rgb.White),
                ("code text", theme.Code.Text.Color, theme.Code.Background),
                ("line numbers", theme.Code.EffectiveLineNumberColor, theme.Code.Background)
            };
            pairs.AddRange(Enumerable.Range(1, 6).Select(level => ($"toc entry {level}", theme.GetTocEntryStyle(level).Text.Color, Rgb.White)));
            pairs.AddRange(theme.Admonitions.Select(pair => ($"admonition {pair.Key}", pair.Value.TitleColor, pair.Value.Fill)));
            pairs.AddRange(Enum.GetValues<DemaConsulting.PrintMark.Highlighting.TokenKind>()
                .Select(kind => theme.Code.EffectiveTokens.Get(kind))
                .OfType<Rgb>()
                .Select(color => ("code token", color, theme.Code.Background)));

            // Act / Assert: each pair reaches 4.5 to 1
            Assert.All(pairs, pair => Assert.True(Rgb.ContrastRatio(pair.Text, pair.Background) >= 4.5, $"{pair.Name} contrast"));
        }
    }

    /// <summary>
    ///     Proves that a theme can define a font family it supplies itself, that a style can use it, and that the
    ///     built-in look keeps naming only bundled families when the theme defines none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Binder_ThemeFontFamily_IsDefinedAndUsedByAStyle()
    {
        // Arrange: a family with two faces that the body and the headings use
        const string yaml = "fonts:\n  Brand Sans: {regular: fonts/brand.ttf, bold: fonts/brand-bold.ttf}\nstyles:\n  body: {font: Brand Sans}\n  h1: {font: Brand Sans}\n";
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new FontSpec("Brand Sans", "fonts/brand.ttf", "fonts/brand-bold.ttf", null, null), theme.Fonts["Brand Sans"]);
        Assert.Equal("Brand Sans", theme.Body.Text.Family);
        Assert.Equal("Brand Sans", theme.Headings[0].Text.Family);
        Assert.Empty(builtIn.Fonts);
    }

    /// <summary>
    ///     Proves that a project theme, the overrides of a document, and a command-line option are layered over the
    ///     built-in look, that the higher layer wins over the lower one, and that every value that no layer mentions
    ///     keeps the built-in value (the complete theme is compared section by section).
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_FourLayers_HigherWinsAndUnmentionedValuesAreUntouched()
    {
        // Arrange: a theme file and the overrides both set the body size and a heading color; only the overrides set
        // the link color; the command line sets justification
        var diagnostics = new List<Diagnostic>();
        var plain = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);
        var themeFile = ThemeLayers.FromText("printmark-theme: 1\nstyles:\n  body: {size: 13}\n  h1: {color: \"#112233\"}\n", "theme.yaml", diagnostics)!;
        var overrides = ThemeLayers.FromText("printmark-theme: 1\nstyles:\n  body: {size: 14}\n  link: {color: \"#0000AA\"}\n", "overrides.yaml", diagnostics)!;

        // Act
        var theme = ThemeBinder.Bind(
            ThemeLayers.Layer([ThemeLayers.BuiltIn(), themeFile, overrides, ThemeLayers.CommandLine(null, true, null)]),
            diagnostics);

        // Assert: the higher layer wins, the lower layers still apply where not overridden
        Assert.Empty(diagnostics);
        Assert.Equal(14, theme.Body.Text.Size);
        Assert.Equal(Rgb.FromHex("#112233"), theme.Headings[0].Text.Color);
        Assert.Equal(Rgb.FromHex("#0000AA"), theme.Link.Color);
        Assert.True(theme.Typography.Justify);

        // Assert: every section that no layer mentions is the built-in value, in full
        Assert.Equal(plain.Headings.Skip(1), theme.Headings.Skip(1));
        Assert.Equal(plain.Headings[0] with { Text = plain.Headings[0].Text with { Color = Rgb.FromHex("#112233") } }, theme.Headings[0]);
        Assert.Equal(plain.Code, theme.Code);
        Assert.Equal(plain.InlineCode, theme.InlineCode);
        Assert.Equal(plain.Quote, theme.Quote);
        Assert.Equal(plain.List, theme.List);
        Assert.Equal(plain.Rule, theme.Rule);
        Assert.Equal(plain.Furniture, theme.Furniture);
        Assert.Equal(plain.Page, theme.Page);
        Assert.Equal(plain.Figure, theme.Figure);
        Assert.Equal(plain.Navigation, theme.Navigation);
        Assert.Equal(plain.Signatories, theme.Signatories);
        Assert.Equal(plain.Revisions, theme.Revisions);
        Assert.Equal(plain.Admonitions, theme.Admonitions);
        Assert.Equal(plain.Table, theme.Table);
        Assert.Equal(plain.Caption, theme.Caption);
        Assert.Equal(plain.HeadingNumbers, theme.HeadingNumbers);
        Assert.Equal(plain.Defaults, theme.Defaults);
        Assert.Equal(plain.Fonts, theme.Fonts);
        Assert.Equal(plain.Templates.Keys.Order(), theme.Templates.Keys.Order());
    }

    /// <summary>
    ///     Proves that the diagnostics of a theme name the source and the line, give the closest known key as a hint,
    ///     treat a key of a later release as a warning of its own code, report a wrong value as an error, and report a
    ///     problem in an inherited template once.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Binder_Diagnostics_NameSourceLineHintSeverityAndCountOfEachProblem()
    {
        // Arrange: a misspelled section, a key of a later release, a wrong value, and a bad margin that two templates inherit
        const string yaml = """
            typographic: {kerning: false}
            styles:
              h1: {size: 20}
              body: {size: huge}
            page-templates:
              default:
                margins: {top: wide}
                content: {columns: 2}
              a: {}
              b: {}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        BindOverBuiltIn(yaml, diagnostics);

        // Assert: the misspelled section is a warning at its line with a hint
        var unknown = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal((DiagnosticSeverity.Warning, "project.theme.yaml", 2), (unknown.Severity, unknown.Source, unknown.Line));
        Assert.Contains("Did you mean 'typography'?", unknown.Message, StringComparison.Ordinal);

        // Assert: the key of a later release is a warning of its own code
        var later = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.LaterFeature);
        Assert.Equal((DiagnosticSeverity.Warning, "project.theme.yaml", 9), (later.Severity, later.Source, later.Line));

        // Assert: each wrong value is one error with its place, also the margin that two templates inherit
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(2, errors.Count);
        Assert.Equal(5, Assert.Single(errors, d => d.Message.Contains("'size'", StringComparison.Ordinal)).Line);
        Assert.Equal(8, Assert.Single(errors, d => d.Message.Contains("'top'", StringComparison.Ordinal)).Line);
        Assert.All(diagnostics, d => Assert.Equal("project.theme.yaml", d.Source));
    }

    /// <summary>
    ///     Proves that with several layered themes each problem names the file that holds it and the line in that file: an
    ///     unknown key of the first theme, also inside a section that the second theme changes too, is not attributed to the
    ///     last theme.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Binder_LayeredThemes_UnknownKeysNameTheFileThatHoldsTheKey()
    {
        // Arrange: the first theme has an unknown top-level key (line 2) and one inside 'styles.body' (line 5); the second changes
        // the same section and has an unknown key of its own (line 4)
        var diagnostics = new List<Diagnostic>();
        var first = ThemeLayers.FromText("printmark-theme: 1\ntypographic: {kerning: false}\nstyles:\n  body:\n    bogus-size: 12\n", "u1.theme.yaml", diagnostics)!;
        var second = ThemeLayers.FromText("printmark-theme: 1\nstyles:\n  body:\n    bogus-color: \"#112233\"\n    size: 13\n", "u2.theme.yaml", diagnostics)!;

        // Act
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), first, second]), diagnostics);

        // Assert: every warning is at the line of its key in the file of its key, and the valid value of the second theme applies
        var places = diagnostics
            .Where(d => d.Code == DiagnosticCodes.UnknownKey)
            .Select(d => (d.Source, d.Line, Key: d.Message.Split('\'')[1]))
            .Order()
            .ToList();
        Assert.Equal(
            [("u1.theme.yaml", 2, "typographic"), ("u1.theme.yaml", 5, "bogus-size"), ("u2.theme.yaml", 4, "bogus-color")],
            places.Select(place => (place.Source, place.Line ?? 0, place.Key)));
        Assert.Equal(13, theme.Body.Text.Size);
    }

    /// <summary>
    ///     Proves that the tables and captions have a default style and that a theme restyles every part of it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_TablesAndCaptions_HaveDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "styles:\n  table: {header-fill: \"#DDDDDD\", header-bold: false, borders: grid, caption: below, number: false, label: \"Tab {n}. \", repeat-header: false}\n  caption: {size: 8, label-bold: false}\n";
        var diagnostics = new List<Diagnostic>();
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert: the default table has a shaded bold header, horizontal rules, a repeated header, and a numbered caption above
        var table = builtIn.EffectiveTable;
        Assert.True(table.HeaderBold);
        Assert.NotNull(table.HeaderFill);
        Assert.NotNull(table.StripeFill);
        Assert.Equal(TableBorders.Horizontal, table.Borders);
        Assert.True(table.RepeatHeader);
        Assert.Equal((CaptionPosition.Above, true, TableStyle.DefaultLabel), (table.CaptionPosition, table.Number, table.Label));
        Assert.True(builtIn.EffectiveCaption.LabelBold);

        // Assert: the theme changed the named values, and the table text still follows the body family
        Assert.Empty(diagnostics);
        var restyled = themed.EffectiveTable;
        Assert.Equal((Rgb?)Rgb.FromHex("#DDDDDD"), restyled.HeaderFill);
        Assert.Equal((false, TableBorders.Grid, false), (restyled.HeaderBold, restyled.Borders, restyled.RepeatHeader));
        Assert.Equal((CaptionPosition.Below, false, "Tab {n}. "), (restyled.CaptionPosition, restyled.Number, restyled.Label));
        Assert.Equal(themed.Body.Text.Family, restyled.Text.Family);
        Assert.Equal((8.0, false), (themed.EffectiveCaption.Block.Text.Size, themed.EffectiveCaption.LabelBold));
    }

    /// <summary>
    ///     Proves that figures have a default style (centered, caption below, numbered) and that a theme restyles it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_Figures_HaveDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "styles:\n  figure: {align: right, max-height: 5in, caption: above, number: false, label: \"Fig {n}. \", dpi: 200}\n";
        var diagnostics = new List<Diagnostic>();

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal((TextAlignment.Center, CaptionPosition.Below, true, FigureStyle.DefaultLabel), (FigureStyle.Default.Align, FigureStyle.Default.CaptionPosition, FigureStyle.Default.Number, FigureStyle.Default.Label));
        Assert.Empty(diagnostics);
        Assert.Equal((TextAlignment.Right, CaptionPosition.Above, false, "Fig {n}. "), (themed.Figure.Align, themed.Figure.CaptionPosition, themed.Figure.Number, themed.Figure.Label));
        Assert.Equal(200, themed.Figure.Dpi);
        Assert.Equal(new Length(5, LengthUnit.Inch), themed.Figure.MaxHeight);
    }

    /// <summary>
    ///     Proves that bookmarks and the table of contents have default styles and that a theme restyles them.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_Navigation_HasDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "navigation:\n  bookmarks: {enabled: false, depth: 3, open-depth: 2}\n  toc: {depth: 2, leader: \"-\", indent: 10, page-gap: 4, title: Contents}\n";
        var diagnostics = new List<Diagnostic>();
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal(new BookmarkStyle(true, 6, 1), builtIn.Navigation.Bookmarks);
        Assert.Equal(new TocStyle(3, ".", 14, 6, null), builtIn.Navigation.Toc);
        Assert.Empty(diagnostics);
        Assert.Equal(new BookmarkStyle(false, 3, 2), themed.Navigation.Bookmarks);
        Assert.Equal(new TocStyle(2, "-", 10, 4, "Contents"), themed.Navigation.Toc);
    }

    /// <summary>
    ///     Proves that highlighted code has a default token palette, highlight, line number color, and caption, and that
    ///     a theme restyles the token colors and keeps the colors it does not name.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_CodeHighlighting_HasDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "styles:\n  code: {tokens: {keyword: \"#AA0000\"}, highlight: \"#FFEEAA\", line-number-color: \"#666666\", label: \"Code {n}\"}\n";
        var diagnostics = new List<Diagnostic>();
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert: defaults
        Assert.Equal(TokenColors.Default, builtIn.Code.EffectiveTokens);
        Assert.True(builtIn.Code.Number);
        Assert.Equal("Listing {n}: ", builtIn.Code.Label);

        // Assert: the named keyword color and the other values apply, the other token colors are the defaults
        Assert.Empty(diagnostics);
        Assert.Equal((Rgb?)Rgb.FromHex("#AA0000"), themed.Code.EffectiveTokens.Keyword);
        Assert.Equal(TokenColors.Default.Comment, themed.Code.EffectiveTokens.Comment);
        Assert.Equal(Rgb.FromHex("#FFEEAA"), themed.Code.EffectiveHighlight);
        Assert.Equal(Rgb.FromHex("#666666"), themed.Code.EffectiveLineNumberColor);
        Assert.Equal("Code {n}", themed.Code.Label);
    }

    /// <summary>
    ///     Proves that the five kinds of admonition have a default style and that a theme changes one and adds another.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_Admonitions_HaveDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "styles:\n  admonitions:\n    note: {title: Hint, bar: \"#112233\"}\n    verdict: {fill: \"#FFFFFF\", title: Final Verdict}\n";
        var diagnostics = new List<Diagnostic>();
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal(["caution", "important", "note", "tip", "warning"], builtIn.Admonitions.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(diagnostics);
        Assert.Equal(("Hint", Rgb.FromHex("#112233")), (themed.Admonitions["note"].Title, themed.Admonitions["note"].Bar));
        Assert.Equal("Final Verdict", themed.FindAdmonition("verdict", out var verdict));
        Assert.Equal(Rgb.FromHex("#FFFFFF"), verdict.Fill);
        Assert.Equal(builtIn.Admonitions["warning"], themed.Admonitions["warning"]);
    }

    /// <summary>
    ///     Proves that the signatory blocks have a default style (three groups, five columns, headers) and that a theme
    ///     restyles the title, groups, columns, and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_Signatories_HaveDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "signatories:\n  title: Sign-off\n  groups:\n    - {id: owners, key: owner.list, heading: Owners, empty: \"N/A\", show-empty: false}\n  columns:\n    - {field: name, header: Who, width: 30%}\n    - {field: signature, header: Sign, width: 50}\n  column-headers: false\n  row-height: 40\n  line: {color: \"#112233\", width: 1, inset: 2, bottom-gap: 5}\n";
        var diagnostics = new List<Diagnostic>();
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal(("Signatures", true, 34.0), (builtIn.Signatories.Title, builtIn.Signatories.ColumnHeaders, builtIn.Signatories.RowHeight));
        Assert.Equal(["authors", "reviewers", "approvers"], builtIn.Signatories.Groups.Select(group => group.Id));
        Assert.Equal(["name", "role", "company", "signature", "date"], builtIn.Signatories.Columns.Select(column => column.Field));
        Assert.Empty(diagnostics);
        Assert.Equal(("Sign-off", false, 40.0), (themed.Signatories.Title, themed.Signatories.ColumnHeaders, themed.Signatories.RowHeight));
        Assert.Equal(["owners"], themed.Signatories.Groups.Select(group => group.Id));
        Assert.Equal(["Who", "Sign"], themed.Signatories.Columns.Select(column => column.Header));
        Assert.Equal(new SignatoryLine(Rgb.FromHex("#112233"), 1, 2, 5), themed.Signatories.Line);
    }

    /// <summary>
    ///     Proves that the revision history has a default style (four columns, oldest first) and that a theme restyles
    ///     the title, key, columns, and order.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_ContentStyles_Revisions_HaveDefaultsAndCanBeRestyled()
    {
        // Arrange
        const string yaml = "revisions:\n  title: Changes\n  key: history\n  columns: [{field: rev, header: \"#\", width: 10}, {field: what, width: 90}]\n  empty: Nothing yet.\n  newest-first: true\n";
        var diagnostics = new List<Diagnostic>();
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Act
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal(("Revision History", "revisions", false), (builtIn.Revisions.Title, builtIn.Revisions.Key, builtIn.Revisions.NewestFirst));
        Assert.Equal(["version", "date", "description", "author"], builtIn.Revisions.Columns.Select(column => column.Field));
        Assert.Empty(diagnostics);
        Assert.Equal(("Changes", "history", true, "Nothing yet."), (themed.Revisions.Title, themed.Revisions.Key, themed.Revisions.NewestFirst, themed.Revisions.Empty));
        Assert.Equal(["rev", "what"], themed.Revisions.Columns.Select(column => column.Field));
    }

    /// <summary>
    ///     Proves that a page template written in a theme has its own size and margins, inherits what it does not name
    ///     from another template, and that an inheriting template changes only what it names.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_SizeMarginsAndInheritance_ApplyPerTemplate()
    {
        // Arrange: a landscape A4 template with its own margins, and a template that inherits it and changes one margin
        const string yaml = """
            page-templates:
              wide:
                size: a4
                orientation: landscape
                margins: {top: 40, right: 50, bottom: 60, left: 70}
              wide-tight:
                inherits: wide
                margins: {left: 20}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var wide = theme.Templates["wide"];
        var tight = theme.Templates["wide-tight"];

        // Assert: size and margins of the first template, and the unchanged built-in default template
        Assert.Empty(diagnostics);
        Assert.Equal((841.89, 595.28), (Math.Round(wide.Geometry.Width, 2), Math.Round(wide.Geometry.Height, 2)));
        Assert.Equal((40.0, 50.0, 60.0, 70.0), (wide.Margins.Top.ToPoints(0), wide.Margins.Right.ToPoints(0), wide.Margins.Bottom.ToPoints(0), wide.Margins.Left.ToPoints(0)));
        Assert.Equal(612, theme.Templates["default"].Geometry.Width, 2);

        // Assert: the inheriting template has the size and the other margins of its parent and its own left margin
        Assert.Equal(wide.Geometry, tight.Geometry);
        Assert.Equal((40.0, 50.0, 60.0, 20.0), (tight.Margins.Top.ToPoints(0), tight.Margins.Right.ToPoints(0), tight.Margins.Bottom.ToPoints(0), tight.Margins.Left.ToPoints(0)));
    }

    /// <summary>
    ///     Proves that the header and footer of a template have rows for odd, even, and first pages, that one row can
    ///     serve both sides, and that the first page can be suppressed, chosen by the side and the role of the page.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_HeaderAndFooterRows_DifferOnOddEvenAndFirstPages()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  odd: {right: "{title}"}
                  even: {left: "{title}"}
                  first: none
                footer:
                  all: {center: "{page}"}
                  first: {center: "first"}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var template = BindOverBuiltIn(yaml, diagnostics).Templates["default"];

        // Assert: the header rows follow the side, and the first page of a part has none
        Assert.Empty(diagnostics);
        Assert.Equal(["{title}"], template.Header!.RowFor(PageSide.Recto, PageRole.Body)!.Right!.Lines);
        Assert.Equal(["{title}"], template.Header.RowFor(PageSide.Verso, PageRole.Body)!.Left!.Lines);
        Assert.Null(template.Header.RowFor(PageSide.Recto, PageRole.First));

        // Assert: one footer row serves both sides, and the first page has a row of its own
        Assert.Equal(["{page}"], template.Footer!.RowFor(PageSide.Recto, PageRole.Body)!.Center!.Lines);
        Assert.Equal(["{page}"], template.Footer.RowFor(PageSide.Verso, PageRole.Body)!.Center!.Lines);
        Assert.Equal(["first"], template.Footer.RowFor(PageSide.Recto, PageRole.First)!.Center!.Lines);
    }

    /// <summary>
    ///     Proves that the layers of a template are read in painting order with their kind, side, and opacity.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_Layers_AreReadInPaintingOrder()
    {
        // Arrange
        const string yaml = """
            page-templates:
              cover:
                layers:
                  - {id: band, kind: rect, fill: "#102030", opacity: 0.5, box: {left: 0, right: 0, top: 0, height: 20}}
                  - {id: logo, kind: image, src: logo.png, on: recto, box: {left: 10, top: 10, width: 50, height: 50}}
                  - {id: mark, kind: watermark, text: DRAFT, rotate: 45, opacity: 0.2, z: over}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var layers = BindOverBuiltIn(yaml, diagnostics).Templates["cover"].Layers;

        // Assert
        Assert.Empty(diagnostics);
        var customLayers = layers.Where(layer => layer.Id is "band" or "logo" or "mark").ToList();
        Assert.Equal(["band", "logo", "mark"], customLayers.Select(layer => layer.Id));
        Assert.IsType<RectLayer>(customLayers[0]);
        Assert.Equal(0.5, customLayers[0].Opacity);
        var logo = Assert.IsType<ImageLayer>(customLayers[1]);
        Assert.Equal((PageSide.Recto, "logo.png"), (logo.On, logo.Src));
        var mark = Assert.IsType<TextLayer>(customLayers[2]);
        Assert.Equal((LayerZ.Over, 45.0, true), (mark.Z, mark.Rotate, mark.Artifact));
    }

    /// <summary>
    ///     Proves that the fields of a header expand from the metadata for the title, number, version, date, and any
    ///     other key, that page, page count, and section fields are supplied by the page context, and that a field with
    ///     no value is reported.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Fields_MetadataPageAndMissingValues_ExpandOrAreReported()
    {
        // Arrange
        var metadata = MetaMap.Empty
            .With("title", new MetaScalar("Field Manual"))
            .With("docnumber", new MetaScalar("FM-7"))
            .With("version", new MetaScalar("2.1"))
            .With("date", new MetaScalar("2026-03-01"))
            .With("customer", new MetaScalar("Acme"));
        var diagnostics = new List<Diagnostic>();

        // Act
        var metadataText = FieldTemplate.Expand("{title}|{docnumber}|{version}|{date}|{customer}", new FieldContext(metadata), diagnostics);
        var pageText = FieldTemplate.Expand("Page {page} of {pages}, {section}", new PageFields(metadata), diagnostics);
        var missing = FieldTemplate.Expand("[{approver}]", new FieldContext(metadata), diagnostics);

        // Assert
        Assert.Equal("Field Manual|FM-7|2.1|2026-03-01|Acme", metadataText);
        Assert.Equal("Page 3 of 12, Setup", pageText);
        Assert.Equal("[]", missing);
        var report = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.MissingField, DiagnosticSeverity.Info), (report.Code, report.Severity));
    }

    /// <summary>
    ///     Proves that a field can give a default for a value that is missing or empty, that doubled braces are literal
    ///     braces, and that malformed field syntax is reported as an error.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Fields_DefaultsBracesAndSyntax_FollowTheRules()
    {
        // Arrange
        var context = new FieldContext(MetaMap.Empty.With("title", new MetaScalar("Guide")));
        var diagnostics = new List<Diagnostic>();

        // Act
        var defaulted = FieldTemplate.Expand("{edition|First} {{{title}}}", context, diagnostics);
        var malformed = FieldTemplate.Expand("{title", context, diagnostics);

        // Assert
        Assert.Equal("First {Guide}", defaulted);
        Assert.Equal(string.Empty, malformed);
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.BadField, DiagnosticSeverity.Error), (error.Code, error.Severity));
    }

    /// <summary>
    ///     Proves that the page masters that parts use when they name none are the built-in body, cover, table of
    ///     contents, and back cover masters, with no master of its own for blank pages, and that a theme can name others.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_Defaults_NameBodyCoverTocAndBackCover()
    {
        // Arrange
        const string yaml = "defaults: {parts: {content: main, cover: front, toc: contents, back-cover: back}, blank-template: blank}\n";
        var diagnostics = new List<Diagnostic>();

        // Act
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);
        var themed = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new ThemeDefaults("body", "cover", "toc", null, "back-cover"), builtIn.Defaults);
        Assert.Equal(new ThemeDefaults("main", "front", "contents", "blank", "back"), themed.Defaults);
    }

    /// <summary>
    ///     Proves that the constants of a theme layer like the rest of the theme (a higher layer wins by name) and that
    ///     no document metadata, not even a key with the name of a constant, changes them.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Constants_LayerAndAreNotChangedByMetadata()
    {
        // Arrange: a theme file layer and a project overrides layer on top of the built-in theme, and metadata that tries
        // to set the same names (as a top-level key, as a map named theme, and as a dotted key)
        var diagnostics = new List<Diagnostic>();
        var file = ThemeLayers.FromText("printmark-theme: 1\nconstants: {template-pn: OI-TPL-2207, template-rev: D}\n", "t.yaml", diagnostics)!;
        var overrides = ThemeLayers.FromText("printmark-theme: 1\nconstants: {template-rev: E}\n", "overrides", diagnostics)!;
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), file, overrides]), diagnostics);
        var metadata = MetaMap.Empty
            .With("template-pn", new MetaScalar("FROM-METADATA"))
            .With("theme", MetaMap.Empty.With("template-rev", new MetaScalar("FROM-METADATA")));

        // Act
        var context = new FieldContext(metadata, null, false, theme.Constants);
        var expanded = FieldTemplate.Expand("{theme.template-pn} Rev {theme.template-rev} / {template-pn}", context, diagnostics);

        // Assert: the overrides win over the file, the metadata never wins over a constant, and the metadata key that is
        // read through its own name is still the metadata value
        Assert.Equal(["template-pn", "template-rev"], theme.Constants.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("OI-TPL-2207 Rev E / FROM-METADATA", expanded);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
    }

    /// <summary>
    ///     Proves that the prefix theme. reads the constants of the theme even when the metadata has a map named theme,
    ///     that the bare name theme stays a metadata key, and that a constant that is not defined is reported as a
    ///     missing field.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Fields_ThemeNamespace_WinsOverMetadataKeyTheme()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var theme = BindOverBuiltIn("constants: {pn: X}\n", diagnostics);
        var metadata = MetaMap.Empty.With("theme", MetaMap.Empty.With("pn", new MetaScalar("M")).With("other", new MetaScalar("O")));
        var context = new FieldContext(metadata, null, false, theme.Constants);

        // Act
        var constant = FieldTemplate.Expand("{theme.pn}", context, diagnostics);
        var bare = FieldTemplate.Expand("{theme}", context, diagnostics);
        var hidden = FieldTemplate.Expand("{theme.other}", context, diagnostics);

        // Assert: the constant wins with a PM0016 warning; the bare key is the metadata; the metadata child is hidden
        Assert.Equal("X", constant);
        Assert.Equal("M, O", bare);
        Assert.Equal(string.Empty, hidden);
        Assert.Equal(2, diagnostics.Count(d => d is { Code: DiagnosticCodes.BadField, Severity: DiagnosticSeverity.Warning }));
        Assert.Contains(diagnostics, d => d is { Code: DiagnosticCodes.MissingField, Severity: DiagnosticSeverity.Info });
    }

    /// <summary>
    ///     Proves that a theme file binds the vertical alignment of the cells of a footer, from the footer, the row, and
    ///     the cell, into the page template.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_CellValign_BindsFromFooterRowAndCell()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                footer:
                  all: none
                  odd:
                    valign: bottom
                    left: ["Confidential", "Template {theme.pn}"]
                    right: {text: "Page {page}", valign: top}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var template = BindOverBuiltIn(yaml, diagnostics).Templates["default"];

        // Assert
        Assert.Empty(diagnostics);
        var row = template.Footer!.RowFor(PageSide.Recto, PageRole.Body)!;
        Assert.Equal(ContentValign.Bottom, row.Valign);
        Assert.Equal(2, row.Left!.Lines.Count);
        Assert.Null(row.Left.Valign);
        Assert.Equal(ContentValign.Top, row.Right!.Valign);
    }

    /// <summary>
    ///     Proves that a theme file binds the vertical alignment at every level (cell over row, row over all, all over
    ///     the footer itself), that middle is bound, that an absent alignment stays unset (the layout then uses top), and
    ///     that a value that is not top, middle, or bottom is reported with the file and line of the value.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_PageTemplate_CellValign_PrecedenceMiddleDefaultAndInvalid()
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
                header:
                  all:
                    left: H
                    valign: bottom
              broken:
                footer:
                  all:
                    left: {text: L, valign: sideways}
                    valign: diagonal

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert: the cell wins over the row, the row over all, and all over the footer; middle is bound
        var footer = theme.Templates["default"].Footer!;
        Assert.Equal(ContentValign.Bottom, footer.Odd!.Valign);
        Assert.Null(footer.Odd.Left!.Valign);
        Assert.Equal(ContentValign.Bottom, footer.Odd.Right!.Valign);
        Assert.Equal(ContentValign.Middle, footer.Even!.Valign);
        Assert.Equal(ContentValign.Top, footer.Even.Left!.Valign);
        Assert.Equal(ContentValign.Bottom, footer.Even.Right!.Valign);
        Assert.Equal(ContentValign.Bottom, theme.Templates["default"].Header!.Odd!.Valign);

        // Assert: nothing written means nothing bound, which the layout reads as top
        var plain = BindOverBuiltIn("page-templates: {default: {footer: {all: {left: x}}}}\n", []).Templates["default"].Footer!.Odd!;
        Assert.Null(plain.Valign);
        Assert.Null(plain.Left!.Valign);

        // Assert: both bad values are errors with the file and the line of the value, and the cell is still bound
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(2, errors.Count);
        Assert.All(errors, error => Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code));
        Assert.All(errors, error => Assert.Contains("valign", error.Message, StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Equal(("project.theme.yaml", true), (error.Source, error.Line > 0)));
        Assert.Equal("L", theme.Templates["broken"].Footer!.Odd!.Left!.Lines.Single());
    }

    /// <summary>
    ///     Proves that a theme file binds the geometry of a header and footer into the page template: the offset of the rule
    ///     and of a cell rule, the inset of a row in both of its forms, and the alignment of a cell, and that the cover
    ///     of a theme takes the header and footer of the template it inherits when it says <c>inherit</c> while a cover
    ///     that does not say it keeps having none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_HeaderFooter_OffsetInsetAlignAndInherit_BindFromThemeFiles()
    {
        // Arrange
        const string yaml = """
            page-templates:
              body:
                header:
                  rule: {color: "#2F6B3A", thickness: 1pt, offset: 9pt}
                  inset: {left: -6pt, right: 12pt}
                  all:
                    left: {text: Orchard, align: right}
                    center: {text: Lane, rule: {offset: 5pt}}
                footer:
                  inset: 18pt
                  all: {right: Fruit}
              cover:
                inherits: body
                header: inherit
                footer: inherit
              contents:
                inherits: body

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var body = theme.Templates["body"];
        Assert.Equal(9, body.Header!.Rule!.Offset);
        Assert.Equal(new SlotInset(-6, 12), body.Header.Inset);
        Assert.Equal(TextAlignment.Right, body.Header.Odd!.Left!.Align);
        Assert.Equal(5, body.Header.Odd.Center!.Rule!.Offset);
        Assert.Equal(new SlotInset(18, 18), body.Footer!.Inset);
        var cover = theme.Templates["cover"];
        Assert.Equal(body.Header.Inset, cover.Header!.Inset);
        Assert.Equal(["Orchard"], cover.Header.Odd!.Left!.Lines);
        Assert.Equal(["Fruit"], cover.Footer!.Odd!.Right!.Lines);
        Assert.Equal(new SlotInset(18, 18), cover.Footer.Inset);
        Assert.Equal(body.Header.Rule.Offset, cover.Header.Rule!.Offset);

        // Assert: a template with another name and no keyword inherits as before, and the default is untouched
        Assert.Equal(["Orchard"], theme.Templates["contents"].Header!.Odd!.Left!.Lines);
        Assert.Null(theme.Templates["default"].Header!.Inset);
        Assert.Null(theme.Templates["default"].Header!.Rule);
    }

    /// <summary>
    ///     Proves that invalid values of the geometry keys are reported with their file and line and do not stop the rest of
    ///     the theme from binding: an offset in a relative unit, an inset beyond its range, an alignment of justify, and
    ///     <c>inherit</c> where there is no parent that could supply a header.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_HeaderFooter_InvalidValues_ReportFileAndLine()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  rule: {offset: 4%}
                  inset: {left: 1em, right: 500pt}
                  all: {left: {text: A, align: justify}}
                footer: inherit
              cover:
                header: inherit

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert: the four value errors and the one for the default template, each with the file and a line
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(5, errors.Count);
        Assert.All(errors, error => Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml", true), (error.Code, error.Source, error.Line > 0)));
        Assert.Contains(errors, error => error.Message.Contains("'offset'", StringComparison.Ordinal) && error.Line == 5);
        Assert.Contains(errors, error => error.Message.Contains("inset", StringComparison.Ordinal) && error.Message.Contains("left", StringComparison.Ordinal) && error.Line == 6);
        Assert.Contains(errors, error => error.Message.Contains("inset", StringComparison.Ordinal) && error.Message.Contains("right", StringComparison.Ordinal) && error.Line == 6);
        Assert.Contains(errors, error => error.Message.Contains("align", StringComparison.Ordinal) && error.Line == 7);
        Assert.Contains(errors, error => error.Message.Contains("inherit", StringComparison.Ordinal) && error.Line == 8);

        // Assert: the theme still binds; a cover that inherits the default takes its header where the default has one
        Assert.Equal(["A"], theme.Templates["default"].Header!.Odd!.Left!.Lines);
        Assert.Null(theme.Templates["default"].Header!.Rule!.Offset);
        Assert.Equal(new SlotInset(0, 0), theme.Templates["default"].Header!.Inset);
        Assert.Null(theme.Templates["default"].Footer);
        Assert.NotNull(theme.Templates["cover"].Header);
    }

    /// <summary>
    ///     Proves that a theme file binds the presentation of the table of contents: page numbers on or off, the connector
    ///     (glyph, color, and levels), the absolute offset of a level, and that unwritten keys keep the built-in look.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Navigation_TocPresentationKeys_BindFromThemeFiles()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                page-numbers: false
                connector: {glyph: "└", color: "#2F6B3A", levels: [3, 2]}
            styles:
              toc-1: {indent: 0}
              toc-2: {indent: 30}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.False(theme.Navigation.Toc.PageNumbers);
        var connector = Assert.IsType<TocConnector>(theme.Navigation.Toc.Connector);
        Assert.Equal("└", connector.Glyph);
        Assert.Equal(Rgb.FromHex("#2F6B3A"), connector.Color);
        Assert.Equal([2, 3], connector.Levels);
        Assert.Equal(0, theme.GetTocEntryStyle(1).Indent);
        Assert.Equal(30, theme.GetTocEntryStyle(2).Indent);
        Assert.Null(theme.GetTocEntryStyle(3).Indent);

        // The plain theme keeps the built-in look: page numbers, no connector, the step of the level
        Assert.True(plain.Navigation.Toc.PageNumbers);
        Assert.Null(plain.Navigation.Toc.Connector);
        Assert.Null(plain.GetTocEntryStyle(2).Indent);
    }

    /// <summary>
    ///     Proves that invalid values of the contents keys are reported as errors with their file and line, that the
    ///     built-in value stays for each, and that <c>none</c> switches a connector off.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Navigation_TocPresentationKeys_InvalidValuesReportFileAndLine()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                page-numbers: maybe
                connector: {glyph: ab}
            styles:
              toc-2: {indent: 500}
              toc-title: {indent: 4}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var off = BindOverBuiltIn("navigation: {toc: {connector: {glyph: \"-\"}}}\n", []);
        var cleared = BindOverBuiltIn("navigation: {toc: {connector: none}}\n", []);

        // Assert: three errors and the unknown key warning of toc-title, each with the file and the line of its value
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(3, errors.Count);
        Assert.All(errors, error => Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml"), (error.Code, error.Source)));
        Assert.Contains(errors, error => error.Message.Contains("'page-numbers'", StringComparison.Ordinal) && error.Line == 4);
        Assert.Contains(errors, error => error.Message.Contains("'glyph'", StringComparison.Ordinal) && error.Line == 5);
        Assert.Contains(errors, error => error.Message.Contains("'indent'", StringComparison.Ordinal) && error.Line == 7);
        var unknown = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal(8, unknown.Line);
        Assert.Contains("indent", unknown.Message, StringComparison.Ordinal);

        // Assert: the built-in values stay where a value was wrong
        Assert.True(theme.Navigation.Toc.PageNumbers);
        Assert.Null(theme.Navigation.Toc.Connector);
        Assert.Null(theme.GetTocEntryStyle(2).Indent);
        Assert.Equal(TocConnector.DefaultLevels, off.Navigation.Toc.Connector!.Levels);
        Assert.Null(cleared.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> binds on the block styles, the table, and the caption, is carried by the
    ///     styles that follow the body, and is an unknown key (not a key of a later release) on the code style, and that a
    ///     wrong value is an error with file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_TextTransform_BindsOnBlockTableAndCaption_NotOnCode()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {text-transform: lowercase}
              h2: {text-transform: uppercase}
              furn: {text-transform: uppercase}
              table: {text-transform: uppercase}
              caption: {text-transform: uppercase}
              code: {text-transform: uppercase}
              h3: {text-transform: caps}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal(TextTransform.Lowercase, theme.Body.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.Headings[1].Text.Transform);
        Assert.Equal(TextTransform.None, theme.Headings[0].Text.Transform);
        Assert.Equal(TextTransform.None, theme.Headings[2].Text.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.Furniture.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.FindText("furn")!.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.EffectiveCaption.Block.Text.Transform);
        Assert.Equal(TextTransform.None, theme.Code.Text.Transform);

        // Assert: the code style reports an unknown key, the wrong value an error, and nothing a later-release warning
        var unknown = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal(8, unknown.Line);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml", 9), (error.Code, error.Source, error.Line));
        Assert.DoesNotContain(diagnostics, d => d.Code == DiagnosticCodes.LaterFeature);
    }

    /// <summary>
    ///     Proves that <c>text-transform</c> binds on the contents styles (the title and the six levels) and on custom
    ///     styles, that a style that starts from another one (the contents title from <c>h1</c>, a contents level from the
    ///     body) takes its transform unless it states its own, and that a custom style and a style nobody states are not
    ///     transformed.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_TextTransform_ContentsAndCustomStyles_BindAndInherit()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {text-transform: lowercase}
              h1: {text-transform: uppercase}
              toc-1: {text-transform: uppercase}
              toc-3: {size: 10, text-transform: none}
              label: {size: 9, text-transform: uppercase}
              note: {size: 8}
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert: the title follows h1; levels state their own or follow the body
        Assert.Empty(diagnostics);
        Assert.Equal(TextTransform.Uppercase, theme.TocTitleStyle.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, theme.GetTocEntryStyle(1).Text.Transform);
        Assert.Equal(TextTransform.Lowercase, theme.GetTocEntryStyle(2).Text.Transform);
        Assert.Equal(TextTransform.None, theme.GetTocEntryStyle(3).Text.Transform);
        Assert.Equal(TextTransform.Lowercase, theme.GetTocEntryStyle(6).Text.Transform);

        // Assert: a custom style states its own transform, and has none when it states none (it starts from the furniture look)
        Assert.Equal(TextTransform.Uppercase, theme.Styles["label"].Text.Transform);
        Assert.Equal(TextTransform.None, theme.Styles["note"].Text.Transform);

        // Assert: a theme that states nothing has no transform on any contents style
        Assert.Equal(TextTransform.None, plain.TocTitleStyle.Text.Transform);
        Assert.All(Enumerable.Range(1, 6), level => Assert.Equal(TextTransform.None, plain.GetTocEntryStyle(level).Text.Transform));
    }

    /// <summary>
    ///     Proves how layers of a theme recover from an invalid connector: the layers are merged key by key before the
    ///     values are read, so a wrong member of the connector in a higher layer is reported with the file and line of
    ///     that layer and the connector of the built-in look (none) is in effect, not the valid connector of the layer
    ///     below, while a valid member of a higher layer changes only that member of the lower connector.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Navigation_TocConnector_LayeredOverrides_RecoverToTheBuiltInLook()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var baseLayer = ThemeLayers.FromText("printmark-theme: 1\nnavigation:\n  toc:\n    connector: {glyph: \"-\", color: \"#2F6B3A\", levels: [2]}\n", "base.theme.yaml", diagnostics)!;
        var colored = ThemeLayers.FromText("printmark-theme: 1\nnavigation:\n  toc:\n    connector: {color: \"#112233\"}\n", "colored.theme.yaml", diagnostics)!;
        var wrongGlyph = ThemeLayers.FromText("printmark-theme: 1\nnavigation:\n  toc:\n    connector: {glyph: ab}\n", "wrong.theme.yaml", diagnostics)!;
        var wrongColor = ThemeLayers.FromText("printmark-theme: 1\nnavigation:\n  toc:\n    connector: {color: red}\n", "color.theme.yaml", diagnostics)!;
        var emptyLevels = ThemeLayers.FromText("printmark-theme: 1\nnavigation:\n  toc:\n    connector: {levels: []}\n", "levels.theme.yaml", diagnostics)!;
        Theme Bind(YamlMap layer, List<Diagnostic> problems) => ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), baseLayer, layer]), problems);

        // Act
        var baseOnly = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), baseLayer]), diagnostics);
        var recolored = Bind(colored, diagnostics);
        var glyphProblems = new List<Diagnostic>();
        var glyphTheme = Bind(wrongGlyph, glyphProblems);
        var colorProblems = new List<Diagnostic>();
        var colorTheme = Bind(wrongColor, colorProblems);
        var levelProblems = new List<Diagnostic>();
        var levelTheme = Bind(emptyLevels, levelProblems);

        // Assert: the valid layers bind, and the higher valid layer changes one member of the connector
        Assert.Empty(diagnostics);
        Assert.Equal(new TocConnector("-", Rgb.FromHex("#2F6B3A"), [2]), baseOnly.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector("-", Rgb.FromHex("#112233"), [2]), recolored.Navigation.Toc.Connector);

        // Assert: each wrong member is one error naming the file of the higher layer, and no connector is in effect
        foreach (var (problems, theme, file) in new[] { (glyphProblems, glyphTheme, "wrong.theme.yaml"), (colorProblems, colorTheme, "color.theme.yaml"), (levelProblems, levelTheme, "levels.theme.yaml") })
        {
            var error = Assert.Single(problems, d => d.Severity == DiagnosticSeverity.Error);
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, file, 4), (error.Code, error.Source, error.Line ?? 0));
            Assert.Null(theme.Navigation.Toc.Connector);
        }
    }

    /// <summary>
    ///     Proves that <c>header: inherit</c> and <c>footer: inherit</c> work on a contents template like on a cover: the
    ///     contents template takes the header and footer of the template it inherits in place of the none of the built-in
    ///     contents template, keeps none without the words, and the word is an error with its line where the parent has no
    ///     header or footer to give.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_HeaderFooter_InheritOnContentsTemplate_TakesTheParentFurnitureOrReports()
    {
        // Arrange
        const string body = "page-templates:\n  body:\n    header: {all: {left: Orchard}}\n    footer: none\n  toc:\n    inherits: body\n";
        var with = new List<Diagnostic>();
        var without = new List<Diagnostic>();
        var missing = new List<Diagnostic>();

        // Act
        var inherited = BindOverBuiltIn(body + "    header: inherit\n", with);
        var kept = BindOverBuiltIn(body, without);
        var reported = BindOverBuiltIn(body + "    footer: inherit\n", missing);

        // Assert
        Assert.Empty(with);
        Assert.Equal(["Orchard"], inherited.Templates["toc"].Header!.Odd!.Left!.Lines);
        Assert.Empty(without);
        Assert.Null(kept.Templates["toc"].Header);
        var error = Assert.Single(missing);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, 8), (error.Code, error.Severity, error.Line ?? 0));
        Assert.Contains("footer: inherit", error.Message, StringComparison.Ordinal);
        Assert.Null(reported.Templates["toc"].Footer);
    }

    /// <summary>
    ///     Proves that a theme file binds the table options: the vertical border mode, the color of the frame, the vertical
    ///     alignment, the first striped row, the padding of each side, and the width as a percentage, and that a table that
    ///     says none of them keeps the built-in look.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Table_NewKeys_BindFromThemeFiles()
    {
        // Arrange
        const string yaml = """
            palette: {frame: "#2F6B3A"}
            styles:
              table:
                borders: vertical
                outer-border-color: $frame
                valign: middle
                stripe-start: odd
                padding: [2, 4, 6, 8]
                width: 80%

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        var table = theme.EffectiveTable;
        Assert.Equal((TableBorders.Vertical, Rgb.FromHex("#2F6B3A"), ContentValign.Middle, StripeStart.Odd), (table.Borders, table.OuterColor, table.CellValign, table.StripeStart));
        Assert.Equal((2.0, 4.0, 6.0, 8.0), (table.PadTop, table.PadRight, table.PadBottom, table.PadLeft));
        Assert.Equal(0.8, table.WidthFraction);
        Assert.True(table.FullWidth);

        // Assert: the plain theme keeps the built-in look
        Assert.Equal(TableStyle.For(plain.Body.Text), plain.EffectiveTable);
        Assert.Equal((ContentValign.Top, StripeStart.Even, null, null), (plain.EffectiveTable.CellValign, plain.EffectiveTable.StripeStart, plain.EffectiveTable.OuterBorderColor, plain.EffectiveTable.WidthFraction));
    }

    /// <summary>
    ///     Proves that invalid table values are errors with their file and line (message of PM0012), and that each keeps the
    ///     built-in value.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Table_NewKeys_InvalidValuesReportFileAndLine()
    {
        // Arrange
        const string yaml = """
            styles:
              table:
                borders: dotted
                valign: center
                stripe-start: third
                padding: [1, 2, 3]
                width: 120%
                outer-border-color: red

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(6, errors.Count);
        Assert.All(errors, error => Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml"), (error.Code, error.Source)));
        Assert.Contains(errors, error => error.Message.Contains("'borders'", StringComparison.Ordinal) && error.Line == 4);
        Assert.Contains(errors, error => error.Message.Contains("'valign'", StringComparison.Ordinal) && error.Line == 5);
        Assert.Contains(errors, error => error.Message.Contains("'stripe-start'", StringComparison.Ordinal) && error.Line == 6);
        Assert.Contains(errors, error => error.Message.Contains("'padding'", StringComparison.Ordinal) && error.Line == 7);
        Assert.Contains(errors, error => error.Message.Contains("'width'", StringComparison.Ordinal) && error.Line == 8);
        Assert.Contains(errors, error => error.Message.Contains("'outer-border-color'", StringComparison.Ordinal) && error.Line == 9);
        Assert.Equal(TableStyle.For(theme.Body.Text), theme.EffectiveTable);
    }

    /// <summary>
    ///     Proves that constants are flattened to dotted names (maps and list items), that a name or a section that is not
    ///     valid is reported with its file and line while the other constants are kept, and that a field reads a constant
    ///     with a default, with literal braces, and through the value filter of its place, and reports one that is not
    ///     defined.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Constants_NestedNamesInvalidInputAndFieldRules_FollowTheRules()
    {
        // Arrange
        const string yaml = """
            constants:
              org: {name: Acme, unit: {code: U/1}}
              tags: [first, second]
              empty: none
              "bad name": x
              ok: {"-no": y, fine: z}

            """;
        var diagnostics = new List<Diagnostic>();
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var sectionDiagnostics = new List<Diagnostic>();
        var broken = BindOverBuiltIn("constants: oops\n", sectionDiagnostics);
        var context = new FieldContext(MetaMap.Empty, null, false, theme.Constants);
        var fieldDiagnostics = new List<Diagnostic>();

        // Act
        var nested = FieldTemplate.Expand("{theme.org.name}/{theme.org.unit.code}/{theme.tags.1}[{theme.empty}]", context, fieldDiagnostics);
        var defaulted = FieldTemplate.Expand("{theme.nothing|fallback}", context, fieldDiagnostics);
        var literal = FieldTemplate.Expand("{{theme.org.name}} {theme.org.name}", context, fieldDiagnostics);
        var filtered = FieldTemplate.Expand("{theme.org.unit.code}", context, fieldDiagnostics, null, null, value => value.Replace('/', '-'));
        var missing = FieldTemplate.Expand("a{theme.nothing}b", context, fieldDiagnostics);

        // Assert: the dotted names of the valid constants; the invalid name is reported and left out
        Assert.Equal(["empty", "ok.fine", "org.name", "org.unit.code", "tags.0", "tags.1"], theme.Constants.Keys.Order(StringComparer.Ordinal));
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal(2, errors.Count);
        Assert.All(errors, error => Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml", true), (error.Code, error.Source, error.Line > 0)));
        Assert.Contains(errors, error => error.Message.Contains("bad name", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("-no", StringComparison.Ordinal));

        // Assert: a section that is not a map is an error with its line and gives no constants
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error), (Assert.Single(sectionDiagnostics).Code, sectionDiagnostics[0].Severity));
        Assert.Empty(broken.Constants);

        // Assert: the rules of every field; only the missing constant is reported, as a missing field
        Assert.Equal("Acme/U/1/second[]", nested);
        Assert.Equal("fallback", defaulted);
        Assert.Equal("{theme.org.name} Acme", literal);
        Assert.Equal("U-1", filtered);
        Assert.Equal("ab", missing);
        Assert.Equal(DiagnosticCodes.MissingField, Assert.Single(fieldDiagnostics).Code);
    }

    /// <summary>
    ///     Proves that <c>letter-spacing</c> binds from a theme file on every kind of style that carries text (body, headings,
    ///     contents, table, caption, furniture, and custom styles), flows into the styles that follow the body, is refused
    ///     (as an unknown key) on code, and that a wrong value is an error with its file and line that keeps the built-in
    ///     look; the key is no longer a key of a later release.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LetterSpacing_BindsFromThemeFilesAndReportsInvalid()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {size: 10, letter-spacing: 0.02em}
              h1: {letter-spacing: 1pt}
              toc-1: {letter-spacing: 0.3pt}
              furn: {letter-spacing: 0.1pt}
              caption: {letter-spacing: 0.2pt}
              code: {letter-spacing: 2pt}

            """;
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var broken = BindOverBuiltIn("styles:\n  h2: {letter-spacing: 90}\n", invalid);

        // Assert
        Assert.Equal(0.2, theme.Body.Text.LetterSpacing, 6);
        Assert.Equal(1, theme.Headings[0].Text.LetterSpacing);
        Assert.Equal(0, theme.Headings[1].Text.LetterSpacing);
        Assert.Equal(0.3, theme.GetTocEntryStyle(1).Text.LetterSpacing);
        Assert.Equal(0.2, theme.GetTocEntryStyle(2).Text.LetterSpacing, 6);
        Assert.Equal(0.1, theme.Furniture.Text.LetterSpacing);
        Assert.Equal(0.2, theme.EffectiveCaption.Block.Text.LetterSpacing);
        Assert.Equal(0.2, theme.EffectiveTable.Text.LetterSpacing, 6);
        Assert.Equal(0, theme.Code.Text.LetterSpacing);
        var unknown = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.UnknownKey, "project.theme.yaml", 8), (unknown.Code, unknown.Source, unknown.Line ?? 0));
        Assert.DoesNotContain(diagnostics, d => d.Code == DiagnosticCodes.LaterFeature);

        // Assert: a wrong value is an error with its line and keeps the built-in look
        var error = Assert.Single(invalid);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "project.theme.yaml", 3), (error.Code, error.Severity, error.Source, error.Line ?? 0));
        Assert.Equal(0, broken.Headings[1].Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that character styles bind from a theme file for the theme and for a template (which adds to the classes of
    ///     the theme), that a class named in a header or footer cell, a text layer, or a signatory text and defined by no style
    ///     is an error with its file and line, and that a theme that states none has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_BindInTemplatesAndReportUnknownClass()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                label: {bold: true}
                caps: {text-transform: uppercase, letter-spacing: 0.08em, size: 85%}
            signatories:
              title: "[Sign]{.label}"
            page-templates:
              default:
                header:
                  all: {left: "[Doc: ]{.label}{docnumber}"}
              wide:
                styles:
                  spans: {local: {italic: true}}
                layers:
                  - {kind: text, box: {width: 100pt}, text: "[local]{.local} and [x]{.caps}"}

            """;
        const string broken = "page-templates:\n  default:\n    header:\n      all: {left: \"[Doc: ]{.nope}\"}\n";
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);
        BindOverBuiltIn(broken, invalid);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["caps", "label"], theme.Spans.Keys.Order());
        Assert.Equal(["caps", "label", "local"], theme.Templates["wide"].ScopedTheme!.Spans.Keys.Order());
        Assert.Empty(plain.Spans);
        var error = Assert.Single(invalid);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml", 5), (error.Code, error.Source, error.Line ?? 0));
        Assert.Contains("nope", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the number gaps of the headings and of the contents bind from a theme file as one length or a list per
    ///     level, that a wrong value is an error with its file and line, and that a theme that states none has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_NumberGap_BindsFromThemeFilesAndReportsInvalid()
    {
        // Arrange
        const string yaml = """
            heading-numbers: {enabled: true, gap: [28, 36]}
            navigation:
              toc: {number-gap: 30pt}

            """;
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);
        BindOverBuiltIn("heading-numbers:\n  gap: 10%\nnavigation:\n  toc:\n    number-gap: [1, 2em]\n", invalid);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal([28d, 36d], theme.HeadingNumbers.Gap!.Values);
        Assert.Equal([30d], theme.Navigation.Toc.NumberGap!.Values);
        Assert.Null(plain.HeadingNumbers.Gap);
        Assert.Null(plain.Navigation.Toc.NumberGap);
        Assert.Equal(["project.theme.yaml", "project.theme.yaml"], invalid.Select(d => d.Source));
        Assert.Equal([3, 6], invalid.Select(d => d.Line ?? 0));
        Assert.All(invalid, d => Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error), (d.Code, d.Severity)));
    }

    /// <summary>
    ///     Proves that inline code (family, size or scale, color, and background) and the line height of lists bind from a
    ///     theme file, that a size together with a scale and a line height out of range are errors with their file and line,
    ///     and that a theme that states none keeps the built-in look.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_InlineCodeAndList_BindFromThemeFilesAndReportInvalid()
    {
        // Arrange
        const string yaml = """
            palette: {chip: "#EDF3EE"}
            styles:
              inline-code: {size: 9, color: "#1F4D2B", background: $chip}
              list: {line-height: 1.15}

            """;
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);
        BindOverBuiltIn("styles:\n  inline-code: {size: 9, scale: 1}\n  list: {line-height: 9}\n", invalid);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((9.0, Rgb.FromHex("#1F4D2B"), (Rgb?)Rgb.FromHex("#EDF3EE")), (theme.InlineCode.Size, theme.InlineCode.Color, theme.InlineCode.Background));
        Assert.Equal(1.15, theme.List.LineHeight);
        Assert.Equal(((double?)null, (Rgb?)null, 0.9), (plain.InlineCode.Size, plain.InlineCode.Color, plain.InlineCode.SizeScale));
        Assert.Null(plain.List.LineHeight);
        Assert.Equal([3, 4], invalid.Select(d => d.Line ?? 0).Order());
        Assert.All(invalid, d => Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml"), (d.Code, d.Source)));
    }

    /// <summary>
    ///     Proves that the space between the rule of a header or footer and the body binds from a theme file for a template
    ///     and for a template that inherits it, that a wrong value is an error with its file and line, and that a rule that
    ///     states none has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_RuleContentGap_BindsFromThemeFilesAndReportsInvalid()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  rule: {content-gap: 0}
                  all: {left: A}
                footer:
                  rule: {thickness: 1pt}
                  all: {left: B}
              wide:
                inherits: default

            """;
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        BindOverBuiltIn("page-templates:\n  default:\n    footer:\n      rule: {content-gap: 4em}\n      all: {left: B}\n", invalid);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(0, theme.Templates["default"].Header!.Rule!.ContentGap);
        Assert.Null(theme.Templates["default"].Footer!.Rule!.ContentGap);
        Assert.Equal(0, theme.Templates["wide"].Header!.Rule!.ContentGap);
        var error = Assert.Single(invalid);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml", 5), (error.Code, error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     A field context that supplies the page fields of a test, as the page painter does for real pages.
    /// </summary>
    private sealed class PageFields(MetaMap metadata) : FieldContext(metadata)
    {
        /// <inheritdoc/>
        public override bool TryGetLateField(string name, out string value)
        {
            value = name switch
            {
                "page" or "page.number" => "3",
                "pages" or "pages.total" => "12",
                "section" => "Setup",
                _ => string.Empty
            };
            return value.Length > 0;
        }
    }

    /// <summary>
    ///     Proves that the stacked signatory keys work through the whole binder together with the character styles and the
    ///     page templates: the theme and a layer of a template read their own layout and rows, a row may name a class that the
    ///     theme defines, and every wrong value is an error (PM0012) with the file and the line that wrote it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLayout_Binds()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                label: {bold: true}
            signatories:
              layout: stacked
              rows: ["[Signed]{.label} {signature-line:40ch}", "{name}"]
              signer-gap: 10
              line: {style: underscore, length: 120}
              empty-text: {align: center, columns: [name, role]}
            page-templates:
              cover:
                layers:
                  - {kind: signatories, layout: table, box: {of: content, left: 0, right: 0, top: 100}}

            """;
        const string wrong = "signatories:\n  layout: wide\n  signer-gap: -3\n  line: {length: 0}\n";
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        BindOverBuiltIn(wrong, invalid);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((SignatoryLayout.Stacked, 10d, SignatoryLineStyle.Underscore, 120d), (theme.Signatories.Layout, theme.Signatories.SignerGap, theme.Signatories.Line.Style, theme.Signatories.Line.Length));
        Assert.Equal(["[Signed]{.label} {signature-line:40ch}", "{name}"], theme.Signatories.Rows);
        Assert.Equal(new SignatoryEmptyText(TextAlignment.Center, 0, 0, ["name", "role"]), theme.Signatories.EmptyText);
        Assert.Equal(SignatoryLayout.Table, theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single().Layout);
        Assert.Equal([(3, "project.theme.yaml"), (4, "project.theme.yaml"), (5, "project.theme.yaml")], invalid.Where(d => d.Code == DiagnosticCodes.ProjectFileProblem).Select(d => (d.Line ?? 0, d.Source ?? string.Empty)).Order());
    }
}
