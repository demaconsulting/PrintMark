using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests for Theming: the typed theme values and the built-in theme working together, as layout
///     and rendering consume them.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     A theme that defines the family <c>Brand</c> from the font file <c>Body-Regular.ttf</c> and draws the images
    ///     <c>logo.png</c> and <c>hero.png</c> on every page of the default template.
    /// </summary>
    private const string BrandTheme = "printmark-theme: 1\nfonts: {Brand: {regular: Body-Regular.ttf}}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n      - {id: hero, kind: image, src: hero.png, box: {left: 50, top: 10, width: 30, height: 30}}\n";

    /// <summary>
    ///     Writes a text file below a scratch folder, creating the folders.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path below it.</param>
    /// <param name="text">The text.</param>
    private static void WriteFile(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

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
    ///     Proves that theme sources supplied as text join the layers above the built-in theme and below the command-line
    ///     options: a later source wins, a key that no later source names survives, and a command-line option beats them.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_ThemeSources_SitAboveTheBuiltInThemeAndBelowTheCommandLine()
    {
        // Arrange: two sources that set the page size and justification, the second changing the size only
        var diagnostics = new List<Diagnostic>();
        List<ThemeSource> sources =
        [
            new("first", "printmark-theme: 1\ntypography: {justify: true}\npage-templates:\n  default:\n    size: a4\n"),
            new("second", "printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n")
        ];
        var layers = ThemeLayers.FromSources(sources, null, [], diagnostics);

        // Act
        var plain = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. layers, ThemeLayers.CommandLine(null, null, null)]), diagnostics);
        var option = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. layers, ThemeLayers.CommandLine(PageSize.A4, false, null)]), diagnostics);
        var builtIn = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn()]), diagnostics);

        // Assert: the second source wins for the size, the first survives for justification, the options win over both
        Assert.Empty(diagnostics);
        Assert.Equal(612, plain.Page.Width, 2);
        Assert.True(plain.Typography.Justify);
        Assert.False(builtIn.Typography.Justify);
        Assert.Equal(595.28, option.Page.Width, 2);
        Assert.False(option.Typography.Justify);
    }

    /// <summary>
    ///     Proves that a theme source that cannot be used is reported as an error (PM0012) that names the source, gives
    ///     no layer, and does not stop the sources around it: text without the header, empty text, text with only a
    ///     comment, and text that extends a file are each skipped, and the good source still applies.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_ThemeSourceProblems_AreReportedNamingTheSourceAndTheOthersStillApply()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        List<ThemeSource> sources =
        [
            new("no-header", "typography: {justify: true}\n"),
            new("empty", string.Empty),
            new("only-a-comment", "# nothing here\n"),
            new("extends-a-file", "printmark-theme: 1\nextends: other.yaml\ntypography: {justify: true}\n"),
            new("good", "printmark-theme: 1\nextends: default\ntypography: {widows: 3}\n")
        ];

        // Act
        var layers = ThemeLayers.FromSources(sources, null, [], diagnostics);
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. layers]), diagnostics);

        // Assert: one entry per source, null for the four that cannot be used, and one named error for each of them
        Assert.Equal(5, layers.Count);
        Assert.All(layers.Take(4), layer => Assert.Null(layer));
        Assert.NotNull(layers[4]);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error), (d.Code, d.Severity)));
        Assert.Equal(["no-header", "empty", "only-a-comment", "extends-a-file"], diagnostics.Select(d => d.Source));
        Assert.Contains("empty", diagnostics[1].Message, StringComparison.Ordinal);

        // Assert: the good source applies and the skipped ones changed nothing
        Assert.Equal(3, theme.Typography.Widows);
        Assert.False(theme.Typography.Justify);
    }

    /// <summary>
    ///     Proves that the fonts and images that a theme source names are looked for in its base folder, then on the
    ///     resource path, through the file scope, and that without a scope the paths stay as written.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_ThemeSourceFontsAndImages_AreFoundInTheBaseFolderThenOnTheResourcePathThroughTheScope()
    {
        // Arrange: a font and an image in the base folder "assets", and an image only in the resource folder "res"
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFile(scratch, "assets/Body-Regular.ttf", "font");
        WriteFile(scratch, "assets/logo.png", "png");
        WriteFile(scratch, "res/hero.png", "png");
        using var scope = Scope.Trusted(scratch.Path);
        var source = new ThemeSource("brand", BrandTheme) { BaseFolder = "assets" };
        var diagnostics = new List<Diagnostic>();

        // Act
        var withScope = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. ThemeLayers.FromSources([source], scope, ["res"], diagnostics)]), diagnostics);
        var withoutScope = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. ThemeLayers.FromSources([source], null, ["res"], diagnostics)]), diagnostics);

        // Assert: found beside the source first, then in the resource folder, and no problem is reported by this stage
        Assert.Empty(diagnostics);
        Assert.Equal("assets/Body-Regular.ttf", withScope.Fonts["Brand"].Regular);
        Assert.Equal(["assets/logo.png", "res/hero.png"], withScope.Templates["default"].Layers.OfType<ImageLayer>().Select(layer => layer.Src));

        // Assert: without a scope nothing can be tested, so the paths stay as written
        Assert.Equal("Body-Regular.ttf", withoutScope.Fonts["Brand"].Regular);
        Assert.Equal(["logo.png", "hero.png"], withoutScope.Templates["default"].Layers.OfType<ImageLayer>().Select(layer => layer.Src));
    }

    /// <summary>
    ///     Proves that a folder that the file scope refuses counts as not holding the image: the image is taken from the
    ///     resource folder that the scope allows instead of the refused base folder, and nothing is thrown, while a scope
    ///     that allows the base folder finds the image there.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_ThemeSourceImage_InAFolderTheScopeRefuses_IsNotUsed()
    {
        // Arrange: the same image name in a folder beside the scope (refused) and in a resource folder of the scope
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFile(scratch, "outside/logo.png", "png");
        WriteFile(scratch, "p/res/logo.png", "png");
        using var contained = Scope.Create(new ScopeOptions { BaseDirectory = Path.Join(scratch.Path, "p"), LinkMode = LinkMode.Within, Roots = ["."] });
        using var trusted = Scope.Trusted(Path.Join(scratch.Path, "p"));
        var source = new ThemeSource("brand", BrandTheme) { BaseFolder = "../outside" };
        var diagnostics = new List<Diagnostic>();

        // Act
        var refused = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. ThemeLayers.FromSources([source], contained, ["res"], diagnostics)]), diagnostics);
        var allowed = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. ThemeLayers.FromSources([source], trusted, ["res"], diagnostics)]), diagnostics);

        // Assert: the refused folder is not used and no exception or error comes from this stage
        Assert.Empty(diagnostics);
        Assert.Equal("res/logo.png", refused.Templates["default"].Layers.OfType<ImageLayer>().First().Src);
        Assert.Equal("../outside/logo.png", allowed.Templates["default"].Layers.OfType<ImageLayer>().First().Src);
    }

    /// <summary>
    ///     Proves, through the layers and the binder, that a host theme names its fonts and layer images beside its own file
    ///     (so the typed theme holds those references although the resource folder of the project has files of the same
    ///     names), that the assets read them from there, and that nothing else in the base folder is reachable through them.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Layers_HostTheme_AssetsComeFromTheFolderOfTheThemeFileAndNowhereElse()
    {
        // Arrange: the theme files in "themes" with an image beside them, a same-named image in a resource folder, and a secret
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFile(scratch, "themes/t.yaml", BrandTheme);
        WriteFile(scratch, "themes/logo.png", "theme logo");
        WriteFile(scratch, "res/logo.png", "resource logo");
        WriteFile(scratch, "secret.txt", "secret");
        using var host = Scope.Trusted(scratch.Path);
        var assets = new ThemeAssets();
        var diagnostics = new List<Diagnostic>();

        // Act
        var tree = ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. ThemeLayers.FromSources([ThemeSource.FromHostFile(host, "themes/t.yaml")], null, ["res"], diagnostics, assets)]);
        var theme = ThemeBinder.Bind(tree, diagnostics);
        var logo = theme.Templates["default"].Layers.OfType<ImageLayer>().First().Src;

        // Assert: the layer names the image beside the theme file, and the assets read it from there
        Assert.Empty(diagnostics);
        Assert.Equal("themes/logo.png", logo);
        Assert.True(assets.TryOpen(logo, ContentLocation.Root, out var opened, out _));
        using (var reader = new StreamReader(opened.Stream))
        {
            Assert.Equal("theme logo", reader.ReadToEnd());
        }

        opened.Dispose();

        // Assert: the resource folder and the other files of the base folder are not reachable through the assets
        Assert.False(assets.TryOpen("res/logo.png", ContentLocation.Root, out _, out var resourceDecision));
        Assert.True(resourceDecision.IsMissing());
        Assert.False(assets.TryOpen("secret.txt", ContentLocation.Root, out _, out var secretDecision));
        Assert.True(secretDecision.IsMissing());
        Assert.False(assets.TryOpen("themes/../secret.txt", ContentLocation.Root, out _, out var parentDecision));
        Assert.True(parentDecision.IsMissing());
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
    ///     Proves that a conditional group <c>{? ...}</c> is written with its literal text when a field in it has a value and
    ///     is left out as a whole when every field in it is empty (issue 38), that a nested or an unclosed group is an error,
    ///     and that <c>{{?</c> is a literal.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Fields_ConditionalGroups_AreWrittenOrLeftOutAsAWhole()
    {
        // Arrange
        var withRevision = new FieldContext(MetaMap.Empty.With("docnumber", new MetaScalar("TBD00000")).With("docrev", new MetaScalar("B")));
        var withoutRevision = new FieldContext(MetaMap.Empty.With("docnumber", new MetaScalar("TBD00000")));
        var diagnostics = new List<Diagnostic>();

        // Act
        var shown = FieldTemplate.Expand("{docnumber}{? Rev {docrev}}", withRevision, diagnostics);
        var hidden = FieldTemplate.Expand("{docnumber}{? Rev {docrev}}", withoutRevision, diagnostics);
        var literal = FieldTemplate.Expand("{{? Rev}}", withRevision, diagnostics);
        var clean = diagnostics.Count;
        var nested = FieldTemplate.Expand("a{? {docrev}{? b}  }", withRevision, diagnostics);
        var unclosed = FieldTemplate.Expand("a{? {docrev}", withRevision, diagnostics);

        // Assert
        Assert.Equal("TBD00000 Rev B", shown);
        Assert.Equal("TBD00000", hidden);
        Assert.Equal("{? Rev}", literal);
        Assert.Equal(0, clean);
        Assert.Equal(("a", "a"), (nested, unclosed));
        Assert.Equal(2, diagnostics.Count(d => d is { Code: DiagnosticCodes.BadField, Severity: DiagnosticSeverity.Error }));
    }

    /// <summary>
    ///     Proves that the names of the fields of a template can be read without any value, in order, with whether a default is
    ///     given, also from a conditional group that would be left out, and that literal braces and the closing of a group
    ///     are not fields (issue 60).
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Fields_FieldNames_ListTheFieldsOfATemplateWithoutValues()
    {
        // Act
        var fields = FieldTemplate.FieldNames("{docnumber}{? Rev {docrev}} {{literal}} {edition|First} {note|}");

        // Assert
        Assert.Equal(
            [new TemplateField("docnumber", false), new TemplateField("docrev", false), new TemplateField("edition", true), new TemplateField("note", true)],
            fields);
        Assert.Empty(FieldTemplate.FieldNames("plain {{text}}"));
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
    ///     Proves that <c>letter-spacing</c> is read in points, millimeters, centimeters, inches, and ems of the font size of
    ///     the style that states it (whatever the order of its keys), at both ends of the range from -5 to 50 points, and
    ///     on a custom style as well as on a heading and on the furniture.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LetterSpacing_UnitsBoundariesAndCustomStyle_BindFromThemeFiles()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {size: 10, letter-spacing: 1pt}
              h1: {letter-spacing: 0.05em, size: 20}
              h2: {letter-spacing: 0.5mm}
              h3: {letter-spacing: 0.1cm}
              h4: {letter-spacing: 0.01in}
              h5: {letter-spacing: -5}
              h6: {letter-spacing: 50pt}
              furn: {letter-spacing: -0.5pt}
              label: {size: 8, letter-spacing: 0.25em}
              boundary: {size: 10, letter-spacing: 5em}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(1, theme.Body.Text.LetterSpacing);
        Assert.Equal(1, theme.Headings[0].Text.LetterSpacing, 6);
        Assert.Equal(0.5 * 72 / 25.4, theme.Headings[1].Text.LetterSpacing, 6);
        Assert.Equal(0.1 * 72 / 2.54, theme.Headings[2].Text.LetterSpacing, 6);
        Assert.Equal(0.72, theme.Headings[3].Text.LetterSpacing, 6);
        Assert.Equal(-5, theme.Headings[4].Text.LetterSpacing);
        Assert.Equal(50, theme.Headings[5].Text.LetterSpacing);
        Assert.Equal(-0.5, theme.Furniture.Text.LetterSpacing);
        Assert.Equal(2, theme.Styles["label"].Text.LetterSpacing, 6);
        Assert.Equal(50, theme.Styles["boundary"].Text.LetterSpacing, 6);
    }

    /// <summary>
    ///     Proves that the table and the caption follow the letter spacing of the body style unless they state their own,
    ///     that a table that states its own does not change the caption (nor the other way round), and that a theme that
    ///     states no spacing has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LetterSpacing_TableAndCaption_FollowTheBodyOrStateTheirOwn()
    {
        // Arrange
        var plain = BindOverBuiltIn("name: Plain\n", []);
        var followed = BindOverBuiltIn("styles:\n  body: {letter-spacing: 0.4pt}\n", []);
        var tableOwn = BindOverBuiltIn("styles:\n  body: {letter-spacing: 0.4pt}\n  table: {letter-spacing: 0.1pt}\n", []);
        var captionOwn = BindOverBuiltIn("styles:\n  body: {letter-spacing: 0.4pt}\n  caption: {letter-spacing: 0.2pt}\n", []);
        var tableSized = BindOverBuiltIn("styles:\n  body: {letter-spacing: 0.4pt}\n  table: {size: 9}\n  caption: {size: 9}\n", []);

        // Assert
        Assert.Equal((0d, 0d), (plain.EffectiveTable.Text.LetterSpacing, plain.EffectiveCaption.Block.Text.LetterSpacing));
        Assert.Equal((0.4, 0.4), (followed.EffectiveTable.Text.LetterSpacing, followed.EffectiveCaption.Block.Text.LetterSpacing));
        Assert.Equal((0.1, 0.4), (tableOwn.EffectiveTable.Text.LetterSpacing, tableOwn.EffectiveCaption.Block.Text.LetterSpacing));
        Assert.Equal((0.4, 0.2), (captionOwn.EffectiveTable.Text.LetterSpacing, captionOwn.EffectiveCaption.Block.Text.LetterSpacing));
        Assert.Equal((0.4, 0.4), (tableSized.EffectiveTable.Text.LetterSpacing, tableSized.EffectiveCaption.Block.Text.LetterSpacing));
    }

    /// <summary>
    ///     Proves that a letter spacing outside -5 to 50 points (also as ems of the size of the style), in percent, or that
    ///     is not a number is one error (PM0012) with its file and line, and that the style keeps the spacing it starts from.
    /// </summary>
    [Theory]
    [InlineData("-5.01pt")]
    [InlineData("50.01pt")]
    [InlineData("6em")]
    [InlineData("-0.6em")]
    [InlineData("\"5%\"")]
    [InlineData("wide")]
    public void ThemingSubsystem_LetterSpacing_InvalidValues_AreOneErrorWithFileAndLine(string value)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn($"styles:\n  body: {{letter-spacing: 0.5pt}}\n  label: {{size: 10, letter-spacing: {value}}}\n", diagnostics);

        // Assert
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "project.theme.yaml", 4), (error.Code, error.Severity, error.Source, error.Line ?? 0));
        Assert.Equal(0, theme.Styles["label"].Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that the styles whose text must keep its grid or that have no text of their own (code, quote, list, rule,
    ///     link, and inline code) report <c>letter-spacing</c> as an unknown key at its line, and that no theme key is
    ///     reported as a key of a later release.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LetterSpacing_OnCodeQuoteListRuleLinkAndInlineCode_IsAnUnknownKey()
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

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal([3, 4, 5, 6, 7, 8], diagnostics.Select(d => d.Line ?? 0).Order());
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticCodes.UnknownKey, "project.theme.yaml"), (d.Code, d.Source)));
        Assert.Equal(0, theme.Code.Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that character styles bind from a theme file: a class states any of the family, the size (points, or
    ///     relative to the surrounding text), the weight, the slant, the color, a background, the text transform, and the
    ///     letter spacing (absolute, or relative to the size of the span), and that a theme that states none has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_BindFromThemeFile_ReadEveryKey()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                full:
                  font: Liberation Serif
                  size: 85%
                  bold: true
                  italic: false
                  color: "#102030"
                  background: "#EEF3FB"
                  text-transform: uppercase
                  letter-spacing: 0.08em
                points: {size: 9pt, letter-spacing: -0.5pt}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(
            new SpanStyle("Liberation Serif", new SizeSpec(0.85, true), 700, false, Rgb.FromHex("#102030"), Rgb.FromHex("#EEF3FB"), TextTransform.Uppercase, new SizeSpec(0.08, true)),
            theme.Spans["full"]);
        Assert.Equal(new SpanStyle(Size: new SizeSpec(9, false), LetterSpacing: new SizeSpec(-0.5, false)), theme.Spans["points"]);
        Assert.Empty(plain.Spans);
    }

    /// <summary>
    ///     Proves that the letter spacing of a character style is accepted from -5 to 50 points or from -0.5 to 5 times the
    ///     size of the span, reported outside that range with its file and line, and that the spacing that an em value
    ///     resolves to is held to -5 to 50 points when it is applied to text.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_LetterSpacing_RangeOfTheStatedValueAndClampOfTheResolvedValue()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                low: {letter-spacing: -5pt}
                high: {letter-spacing: 50pt}
                relative-low: {letter-spacing: -0.5em}
                relative-high: {letter-spacing: 5em}

            """;
        var diagnostics = new List<Diagnostic>();
        var invalid = new List<Diagnostic>();
        var fonts = FontLibrary.Default;
        var surrounding = new RunStyle(fonts.Resolve("Liberation Sans", false, false), 20, new Rgb(0, 0, 0), false, false, null, null);

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        BindOverBuiltIn("styles:\n  spans:\n    a: {letter-spacing: -5.1pt}\n    b: {letter-spacing: 50.1pt}\n    c: {letter-spacing: 5.1em}\n    d: {letter-spacing: -0.6em}\n", invalid);
        var edge = BlockLayouter.ApplySpan(fonts, surrounding, theme.Spans["relative-high"]);
        var clamped = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle(Size: new SizeSpec(2, true), LetterSpacing: new SizeSpec(5, true)));
        var low = BlockLayouter.ApplySpan(fonts, surrounding, new SpanStyle(Size: new SizeSpec(2, true), LetterSpacing: new SizeSpec(-0.5, true)));

        // Assert: the stated values at both ends of both ranges are accepted
        Assert.Empty(diagnostics);
        Assert.Equal([-5d, 50d], new[] { theme.Spans["low"], theme.Spans["high"] }.Select(span => span.LetterSpacing!.Value.Value));
        Assert.Equal([-0.5, 5d], new[] { theme.Spans["relative-low"], theme.Spans["relative-high"] }.Select(span => span.LetterSpacing!.Value.Value));

        // Assert: a stated value outside either range is an error at its line
        Assert.Equal([4, 5, 6, 7], invalid.Select(d => d.Line ?? 0));
        Assert.All(invalid, d => Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml"), (d.Code, d.Source)));

        // Assert: 5em of a 20 point span is 100 points and is held to 50; a larger or smaller span is held the same way
        Assert.Equal(50, edge.LetterSpacing, 6);
        Assert.Equal(50, clamped.LetterSpacing, 6);
        Assert.Equal(-5, low.LetterSpacing, 6);
    }

    /// <summary>
    ///     Proves that a theme file that defines the background of a character class as a color gives a panel, that
    ///     <c>none</c> is a clear of the panel of the text around, that a later layer that states a color ends the clear, and
    ///     that a class that does not state a background keeps the one it had; applied to text with a panel around it, the
    ///     color replaces the panel, <c>none</c> clears it, and the absent key keeps it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_Background_ColorNoneAndAbsent_ReplaceClearOrKeepThePanel()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var theme = SignatoryOptionChecks.BindLayers(
            [
                "styles:\n  spans:\n    clear: {background: none}\n    panel: {background: \"#102030\"}\n    silent: {bold: true}\n    later: {background: none}\n",
                "styles:\n  spans:\n    later: {background: \"#708090\"}\n    clear: {italic: true}\n"
            ],
            diagnostics);
        var fonts = FontLibrary.Default;
        var around = new Rgb(1, 2, 3);
        var surrounding = new RunStyle(fonts.Resolve("Liberation Sans", false, false), 10, new Rgb(0, 0, 0), false, false, around, null);

        // Act
        Rgb? Applied(string name) => BlockLayouter.ApplySpan(fonts, surrounding, theme.Spans[name]).Background;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(Rgb.FromHex("#102030"), Applied("panel"));
        Assert.Null(Applied("clear"));
        Assert.True(theme.Spans["clear"].ClearBackground);
        Assert.Equal(around, Applied("silent"));
        Assert.Equal(Rgb.FromHex("#708090"), Applied("later"));
        Assert.False(theme.Spans["later"].ClearBackground);
    }

    /// <summary>
    ///     Proves that character styles bind in a page template, which adds to the classes of the theme for its own layers
    ///     only and changes a class of the theme for them, and that a theme without character styles has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_BindInTemplates_AddToAndChangeTheClassesOfTheTheme()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                label: {bold: true}
                caps: {text-transform: uppercase, letter-spacing: 0.08em, size: 85%}
            page-templates:
              wide:
                styles:
                  spans: {local: {italic: true}, label: {color: "#102030"}}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["caps", "label"], theme.Spans.Keys.Order());
        Assert.Equal(["caps", "label", "local"], theme.Templates["wide"].ScopedTheme!.Spans.Keys.Order());
        Assert.Equal(new SpanStyle(Weight: 700, Color: Rgb.FromHex("#102030")), theme.Templates["wide"].ScopedTheme!.Spans["label"]);
        Assert.Equal(new SpanStyle(Weight: 700), theme.Spans["label"]);
        Assert.Null(theme.Templates["default"].ScopedTheme);
        Assert.Empty(plain.Spans);
    }

    /// <summary>
    ///     Proves that the text of a header cell is split into spans of a class before its fields are expanded: the text of a
    ///     span may hold a field, the pieces keep their classes, and a field value that holds a span marker stays plain text.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_HeaderText_IsSplitIntoSpansBeforeFieldsAreExpanded()
    {
        // Arrange
        const string yaml = """
            styles:
              spans: {label: {bold: true}, num: {italic: true}}
            page-templates:
              default:
                header:
                  all: {left: "[Doc: ]{.label}{docnumber} [{version}]{.num}"}

            """;
        var diagnostics = new List<Diagnostic>();
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var template = theme.Templates["default"].Header!.Odd!.Left!.Lines[0];
        var context = new FieldContext(MetaMap.Empty.With("docnumber", new MetaScalar("[x]{.label}")).With("version", new MetaScalar("2.1")));

        // Act
        var pieces = FieldTemplate.SplitSpans(template);
        var expanded = pieces.Select(piece => (FieldTemplate.Expand(piece.Text, context, []), piece.Class)).ToList();

        // Assert: the pieces are cut from the template, and the value of the field is plain text in its piece
        Assert.Empty(diagnostics);
        Assert.Equal(
            new List<(string, string?)> { ("Doc: ", "label"), ("[x]{.label} ", null), ("2.1", "num") },
            expanded);
    }

    /// <summary>
    ///     Proves that a class named in a header cell, a footer cell, a text layer, the title of a signatories layer, the
    ///     title of the signatories, a group heading, an empty text, or a row template and defined by no style is one
    ///     error (PM0012) with its file and the line of the text, that a defined class gives none, and that the classes
    ///     of a page template are those of its own layers.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_ClassCheck_CellsLayersAndSignatoryTexts_ReportUndefinedWithFileAndLine()
    {
        // Arrange: the same texts with a defined class and with an undefined one
        const string template = """
            styles:
              spans: {label: {bold: true}}
            signatories:
              title: "[T]{.CLASS}"
              groups:
                - {id: a, heading: "[H]{.CLASS}", empty: "[E]{.CLASS}"}
              rows: ["[R]{.CLASS} {name}"]
            page-templates:
              default:
                header:
                  all: {left: "[h]{.CLASS}"}
                footer:
                  all: {left: "[f]{.CLASS}"}
                layers:
                  - {kind: text, box: {width: 100pt}, text: "[l]{.CLASS}"}
                  - {kind: signatories, title: "[S]{.CLASS}", box: {of: content, left: 0, right: 0, top: 10}}

            """;
        var defined = new List<Diagnostic>();
        var undefined = new List<Diagnostic>();

        // Act
        BindOverBuiltIn(template.Replace("CLASS", "label", StringComparison.Ordinal), defined);
        BindOverBuiltIn(template.Replace("CLASS", "ghost", StringComparison.Ordinal), undefined);

        // Assert: a defined class is not reported
        Assert.Empty(defined);

        // Assert: each of the eight texts is one error at its own line
        var lines = template.Split('\n');
        int LineOf(string text) => Array.FindIndex(lines, line => line.Contains(text, StringComparison.Ordinal)) + 2;
        Assert.Equal(8, undefined.Count);
        Assert.All(undefined, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, "project.theme.yaml"), (d.Severity, d.Code, d.Source)));
        Assert.All(undefined, d => Assert.Contains("'ghost'", d.Message, StringComparison.Ordinal));
        foreach (var text in new[] { "title: \"[T]", "heading: \"[H]", "empty: \"[E]", "rows: [", "left: \"[h]", "left: \"[f]", "text: \"[l]", "title: \"[S]" })
        {
            Assert.Contains(undefined, d => d.Line == LineOf(text));
        }
    }

    /// <summary>
    ///     Proves that a font family that a character style names and that is neither bundled nor defined is a font problem
    ///     (PM0018) with its file and line, that every other wrong value is PM0012 with its file and line, and that the
    ///     value that is wrong is not used.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CharacterStyles_WrongValues_ArePm0012AndAnUnknownFontIsPm0018()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                x:
                  bold: true
                  font: Comic Nowhere
                  size: 0.5
                  color: reddish
                  text-transform: small-caps
                  letter-spacing: 60

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert: the font is PM0018 and the others PM0012, each at its line
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, "project.theme.yaml"), (d.Severity, d.Source)));
        Assert.Equal([(6, DiagnosticCodes.FontProblem)], diagnostics.Where(d => d.Code == DiagnosticCodes.FontProblem).Select(d => (d.Line ?? 0, d.Code)));
        Assert.Equal([7, 8, 9, 10], diagnostics.Where(d => d.Code == DiagnosticCodes.ProjectFileProblem).Select(d => d.Line ?? 0).Order());
        Assert.Equal(5, diagnostics.Count);
        Assert.Equal(new SpanStyle(Weight: 700), theme.Spans["x"]);
    }

    /// <summary>
    ///     Proves that a theme file binds a stacked layout and a stacked signatories layer with the signatory options of
    ///     one theme at once: the row style, the date line, the drop of the lines, an absolute length of a line token, and
    ///     the rows of a layer.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLayout_RowStyleDateLineDropAndTokenLengths_BindTogether()
    {
        // Arrange
        const string yaml = """
            signatories:
              layout: stacked
              rows: ["{signature-line:90pt} {date-line:2cm}", "{name}"]
              row-style: h3
              line: {drop: 2mm, length: 3cm}
            page-templates:
              cover:
                layers:
                  - {kind: signatories, layout: stacked, rows: ["{signature-line:30mm}", "{role}"], box: {of: content, left: 0, right: 0, top: 10}}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["{signature-line:90pt} {date-line:2cm}", "{name}"], theme.Signatories.Rows);
        Assert.Equal(("h3", SignatoryLayout.Stacked), (theme.Signatories.RowStyle, theme.Signatories.Layout));
        Assert.Equal(2 * 72 / 25.4, theme.Signatories.Line.Drop, 6);
        Assert.Equal(3 * 72 / 2.54, theme.Signatories.Line.Length, 6);
        var layer = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single();
        Assert.Equal(SignatoryLayout.Stacked, layer.Layout);
        Assert.Equal(["{signature-line:30mm}", "{role}"], layer.Rows);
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
    ///     Proves that <c>content-gap</c> is an unknown key (PM0013) at its line on the rule of a cell and on a rule layer,
    ///     while the rule of a header takes it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_RuleContentGap_OnCellAndRuleLayer_IsAnUnknownKey()
    {
        // Arrange
        const string yaml = """
            page-templates:
              default:
                header:
                  rule: {content-gap: 4pt}
                  all: {left: {text: L, rule: {content-gap: 4pt}}}
                layers:
                  - {id: r, kind: rule, content-gap: 4pt, box: {left: 0, right: 0, top: 10}}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal([(6, DiagnosticCodes.UnknownKey), (8, DiagnosticCodes.UnknownKey)], diagnostics.Select(d => (d.Line ?? 0, d.Code)).Order());
        Assert.All(diagnostics, d => Assert.Equal(("project.theme.yaml", DiagnosticSeverity.Warning), (d.Source, d.Severity)));
        Assert.Equal(4, theme.Templates["default"].Header!.Rule!.ContentGap);
    }

    /// <summary>
    ///     Proves that a key that the <c>line</c> or the <c>empty-text</c> of the signatories does not know is a warning
    ///     (PM0013) at its line, and that the known values next to it are still read.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLayout_UnknownKeyUnderLineOrEmptyText_IsAWarning()
    {
        // Arrange
        const string yaml = "signatories:\n  line: {length: 100, weight: 3}\n  empty-text: {align: right, gap: 2}\n";
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal([3, 4], diagnostics.Select(d => d.Line ?? 0).Order());
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, "project.theme.yaml"), (d.Severity, d.Code, d.Source)));
        Assert.Equal((100d, TextAlignment.Right), (theme.Signatories.Line.Length, theme.Signatories.EmptyText.Align));
    }

    /// <summary>
    ///     Proves the recovery of the space between the rule of a header or footer and the body in layered themes: a layer
    ///     that does not write it keeps the value of the lower layer (and a rule that no layer gives a space has none, so
    ///     that layout uses its own space), a space of zero is a space, and a wrong space is one error with the file and
    ///     the line of the layer that wrote it and is not used.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_RuleContentGap_LayeredThemes_AbsentZeroAndInvalidRecover()
    {
        // Arrange
        const string lower = "page-templates:\n  default:\n    header:\n      rule: {content-gap: 8pt}\n      all: {left: A}\n    footer:\n      rule: {thickness: 1pt}\n      all: {left: B}\n";
        var absentProblems = new List<Diagnostic>();
        var zeroProblems = new List<Diagnostic>();
        var invalidProblems = new List<Diagnostic>();

        // Act
        var absent = SignatoryOptionChecks.BindLayers([lower, "page-templates:\n  default:\n    header:\n      rule: {thickness: 2pt}\n"], absentProblems);
        var zero = SignatoryOptionChecks.BindLayers([lower, "page-templates:\n  default:\n    header:\n      rule: {content-gap: 0}\n"], zeroProblems);
        var invalid = SignatoryOptionChecks.BindLayers([lower, "page-templates:\n  default:\n    header:\n      rule: {content-gap: -2pt}\n"], invalidProblems);

        // Assert
        Assert.Empty(absentProblems);
        Assert.Equal(8, absent.Templates["default"].Header!.Rule!.ContentGap);
        Assert.Null(absent.Templates["default"].Footer!.Rule!.ContentGap);
        Assert.Empty(zeroProblems);
        Assert.Equal(0, zero.Templates["default"].Header!.Rule!.ContentGap);
        var error = Assert.Single(invalidProblems);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "layer2.yaml", 5), (error.Code, error.Source, error.Line ?? 0));
        Assert.Null(invalid.Templates["default"].Header!.Rule!.ContentGap);
    }

    /// <summary>
    ///     Proves that the background of inline code binds from a theme file as a color or as <c>none</c>, that <c>none</c>
    ///     of a higher layer ends the color of a lower layer, that a layer that does not write it keeps it, and that a theme
    ///     that states none has no background for inline code.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_InlineCode_Background_ColorNoneAndAbsent_BindOverLayers()
    {
        // Arrange
        const string panel = "styles:\n  inline-code: {background: \"#EDF3EE\"}\n";
        var diagnostics = new List<Diagnostic>();

        // Act
        var colored = SignatoryOptionChecks.BindLayers([panel], diagnostics);
        var cleared = SignatoryOptionChecks.BindLayers([panel, "styles:\n  inline-code: {background: none}\n"], diagnostics);
        var kept = SignatoryOptionChecks.BindLayers([panel, "styles:\n  inline-code: {color: \"#1F4D2B\"}\n"], diagnostics);
        var plain = SignatoryOptionChecks.BindLayers(["name: Plain\n"], diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(Rgb.FromHex("#EDF3EE"), colored.InlineCode.Background);
        Assert.Null(cleared.InlineCode.Background);
        Assert.Equal(Rgb.FromHex("#EDF3EE"), kept.InlineCode.Background);
        Assert.Null(plain.InlineCode.Background);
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

    /// <summary>
    ///     Proves the layout of the signatory blocks in a theme file: a table unless the theme says stacked, the stacked layout
    ///     is read, a higher layer wins, and any other value is one error with its file and line after which the table applies.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLayout_TableOrStacked_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  layout: {VALUE}\n",
            theme => theme.Signatories.Layout,
            SignatoryLayout.Table,
            [("stacked", SignatoryLayout.Stacked), ("table", SignatoryLayout.Table)],
            ["columns", "5"]);
    }

    /// <summary>
    ///     Proves the row templates of a stacked block in a theme file: the default rows, one to eight texts with line tokens
    ///     in characters and in absolute units, a higher layer that wins, and a row that is empty, too many rows, and a token
    ///     with a wrong length as one error each with file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryRows_TemplatesAndLineTokens_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  rows: {VALUE}\n",
            theme => theme.Signatories.Rows,
            new[] { "{signature-line} {date-line}", "{name}", "{role}", "{company}" },
            [
                ("[\"{signature-line:44ch} {date-line:2cm}\", \"{name}\"]", new[] { "{signature-line:44ch} {date-line:2cm}", "{name}" }),
                ("[\"{signature-line:90pt}\", \"{date-line:1in}\"]", new[] { "{signature-line:90pt}", "{date-line:1in}" })
            ],
            ["[]", "[a, b, c, d, e, f, g, h, i]", "[\"{name}\", \"\"]", "[\"{signature-line:0ch}\"]", "[\"{date-line:50%}\"]", "[\"{date-line:3000pt}\"]"]);
    }

    /// <summary>
    ///     Proves the row style of a stacked block in a theme file: the body style unless the theme names another, a name is
    ///     read, a higher layer wins, and a value that is not a name is one error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryRowStyle_StyleName_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  row-style: {VALUE}\n",
            theme => theme.Signatories.RowStyle,
            "body",
            [("h3", "h3"), ("furn", "furn")],
            ["[a]", "{a: b}"]);
    }

    /// <summary>
    ///     Proves the gap between the signers of a stacked block in a theme file: 14 points by default, an absolute length
    ///     from 0 to 200 points, a higher layer that wins, and a relative unit, a value out of range, or text as one error
    ///     with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignerGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  signer-gap: {VALUE}\n",
            theme => theme.Signatories.SignerGap,
            14d,
            [("0.5in", 36d), ("0", 0d), ("200", 200d)],
            ["-1", "201", "12em", "\"5%\""]);
    }

    /// <summary>
    ///     Proves the <c>row-gap</c> of the stacked signatories in a theme file: none by default, an absolute length from 0
    ///     to 200 points, a higher layer that wins, and a relative unit, a value out of range, or text as one error with its
    ///     file and line after which no gap applies.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_RowGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  row-gap: {VALUE}\n",
            theme => theme.Signatories.RowGap,
            0d,
            [("6", 6d), ("0.5in", 36d), ("0", 0d), ("200", 200d)],
            ["-1", "201", "12em", "\"5%\"", "wide"]);
    }

    /// <summary>
    ///     Proves that a theme file and the layers of a theme bind a drawn connector for the table of contents (style, color,
    ///     width, length, and levels), that a higher layer changes only the member it writes, that <c>none</c> removes it,
    ///     and that a theme that says nothing has no connector.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Navigation_TocConnectorLine_BindsFromThemeFilesAndLayers()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                connector: {style: line, color: "#2F6B3A", width: 0.75pt, length: 10pt, levels: [3, 2]}

            """;
        const string baseLayer = "navigation:\n  toc:\n    connector: {style: line, width: 1pt, length: 8pt, levels: [2]}\n";
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var recolored = SignatoryOptionChecks.BindLayers([baseLayer, "navigation:\n  toc:\n    connector: {color: \"#112233\"}\n"], diagnostics);
        var widened = SignatoryOptionChecks.BindLayers([baseLayer, "navigation:\n  toc:\n    connector: {width: 2pt}\n"], diagnostics);
        var cleared = SignatoryOptionChecks.BindLayers([baseLayer, "navigation:\n  toc:\n    connector: none\n"], diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new TocConnector(string.Empty, Rgb.FromHex("#2F6B3A"), [2, 3], TocConnectorStyle.Line, 0.75, 10), theme.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector(string.Empty, Rgb.FromHex("#112233"), [2], TocConnectorStyle.Line, 1, 8), recolored.Navigation.Toc.Connector);
        Assert.Equal(new TocConnector(string.Empty, null, [2], TocConnectorStyle.Line, 2, 8), widened.Navigation.Toc.Connector);
        Assert.Null(cleared.Navigation.Toc.Connector);
        Assert.Null(plain.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that a wrong style, width, or length of a connector, and a glyph of a drawn connector or a width of a glyph
    ///     connector, are each one error with the file and line of the connector that keeps the built-in look (no connector),
    ///     and that a layer that makes the merged connector inconsistent is reported at the member that causes it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Navigation_TocConnectorLine_InvalidValuesReportFileAndLine()
    {
        // Arrange: each wrong connector on line 4 of the theme file, with the text that its message must hold
        (string Connector, string Message)[] cases =
        [
            ("{style: dashed, glyph: \"-\"}", "'style' of a connector must be glyph or line."),
            ("{style: line, glyph: \"-\"}", "has no 'glyph'"),
            ("{glyph: \"-\", width: 1}", "'width' is only for a connector with style: line."),
            ("{style: line, width: 5.5}", "'width'"),
            ("{style: line, length: 0.5pt}", "'length'"),
            ("{style: line, length: \"20%\"}", "'length' must be an absolute length"),
        ];

        foreach (var (connector, message) in cases)
        {
            // Act
            var diagnostics = new List<Diagnostic>();
            var theme = BindOverBuiltIn($"navigation:\n  toc:\n    connector: {connector}\n", diagnostics);

            // Assert
            var error = Assert.Single(diagnostics);
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "project.theme.yaml", 4), (error.Code, error.Severity, error.Source, error.Line ?? 0));
            Assert.Contains(message, error.Message, StringComparison.Ordinal);
            Assert.Null(theme.Navigation.Toc.Connector);
        }

        // Act: a drawn connector of a lower layer that gets a glyph from a higher one, and the other way round
        var glyphOverLine = new List<Diagnostic>();
        var glyphTheme = SignatoryOptionChecks.BindLayers(["navigation:\n  toc:\n    connector: {style: line, width: 1}\n", "navigation:\n  toc:\n    connector: {glyph: \"-\"}\n"], glyphOverLine);
        var lineOverGlyph = new List<Diagnostic>();
        var lineTheme = SignatoryOptionChecks.BindLayers(["navigation:\n  toc:\n    connector: {glyph: \"-\"}\n", "navigation:\n  toc:\n    connector: {style: line}\n"], lineOverGlyph);

        // Assert: one error each, at the glyph that does not belong to the line, and no connector
        var glyphError = Assert.Single(glyphOverLine);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "layer2.yaml", 4), (glyphError.Code, glyphError.Source, glyphError.Line ?? 0));
        Assert.Null(glyphTheme.Navigation.Toc.Connector);
        var lineError = Assert.Single(lineOverGlyph);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "layer1.yaml", 4), (lineError.Code, lineError.Source, lineError.Line ?? 0));
        Assert.Null(lineTheme.Navigation.Toc.Connector);
    }

    /// <summary>
    ///     Proves that the <c>leader</c> of the contents binds from a theme file as one character or as a map of glyph and
    ///     spacing, that a layer binds over another, that a wrong glyph or spacing is one error with its file and line
    ///     and that the value in effect stays, and that an unknown key of the map is a warning.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Navigation_TocLeader_ScalarAndMapForms_BindFromThemeFilesAndReportInvalid()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var scalar = BindOverBuiltIn("navigation:\n  toc:\n    leader: \"-\"\n", diagnostics);
        var map = BindOverBuiltIn("navigation:\n  toc:\n    leader: {glyph: \"·\", spacing: 1.5pt}\n", diagnostics);
        var tight = BindOverBuiltIn("navigation:\n  toc:\n    leader: {spacing: 0}\n", diagnostics);
        var layered = SignatoryOptionChecks.BindLayers(["navigation:\n  toc:\n    leader: {glyph: \"-\", spacing: 4}\n", "navigation:\n  toc:\n    leader: {spacing: 2}\n"], diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(("-", (double?)null), (scalar.Navigation.Toc.Leader, scalar.Navigation.Toc.LeaderSpacing));
        Assert.Equal(("·", (double?)1.5), (map.Navigation.Toc.Leader, map.Navigation.Toc.LeaderSpacing));
        Assert.Equal((".", (double?)0), (tight.Navigation.Toc.Leader, tight.Navigation.Toc.LeaderSpacing));
        Assert.Equal(("-", (double?)2), (layered.Navigation.Toc.Leader, layered.Navigation.Toc.LeaderSpacing));
        Assert.Equal((".", (double?)null), (plain.Navigation.Toc.Leader, plain.Navigation.Toc.LeaderSpacing));

        // Act / Assert: each wrong leader is one error at line 4, and the dot without spacing stays
        foreach (var wrong in new[] { "ab", "{glyph: ab}", "{spacing: 51}", "{spacing: \"50%\"}", "{spacing: 2em}", "{spacing: wide}" })
        {
            var problems = new List<Diagnostic>();
            var theme = BindOverBuiltIn($"navigation:\n  toc:\n    leader: {wrong}\n", problems);
            var error = Assert.Single(problems);
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "project.theme.yaml", 4), (error.Code, error.Severity, error.Source, error.Line ?? 0));
            Assert.Equal((".", (double?)null), (theme.Navigation.Toc.Leader, theme.Navigation.Toc.LeaderSpacing));
        }

        // Act / Assert: an unknown key of the map is a warning and the known keys next to it are read
        var unknownProblems = new List<Diagnostic>();
        var unknown = BindOverBuiltIn("navigation:\n  toc:\n    leader: {glyph: \"-\", pitch: 3, spacing: 2}\n", unknownProblems);
        var warning = Assert.Single(unknownProblems);
        Assert.Equal((DiagnosticCodes.UnknownKey, DiagnosticSeverity.Warning, "project.theme.yaml", 4), (warning.Code, warning.Severity, warning.Source, warning.Line ?? 0));
        Assert.Equal(("-", (double?)2), (unknown.Navigation.Toc.Leader, unknown.Navigation.Toc.LeaderSpacing));
    }

    /// <summary>
    ///     Proves that <c>font-variant</c> and <c>small-caps-size</c> bind from a theme file on every kind of style that
    ///     carries text (body, headings, contents, furniture, custom, table, and caption), that the styles that follow the body
    ///     take its small capitals, that the furniture style reaches the text of the page layers, and that a theme that says
    ///     nothing has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SmallCaps_BindsFromThemeFilesOnEveryAcceptingStyle()
    {
        // Arrange
        const string yaml = """
            styles:
              body: {font-variant: small-caps, small-caps-size: 75%}
              h1: {small-caps-size: 0.6em}
              h2: {font-variant: small-caps, small-caps-size: 60%}
              toc-1: {font-variant: normal}
              toc-title: {font-variant: small-caps}
              furn: {font-variant: small-caps, small-caps-size: 90%}
              label: {size: 9, font-variant: small-caps, small-caps-size: 50%}
              note: {size: 8}
              table: {font-variant: normal}
              spans:
                sc: {font-variant: small-caps}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((true, 0.75), (theme.Body.Text.SmallCaps, theme.Body.Text.SmallCapsSize));
        Assert.Equal((false, 0.6), (theme.Headings[0].Text.SmallCaps, theme.Headings[0].Text.SmallCapsSize));
        Assert.Equal((true, 0.6), (theme.Headings[1].Text.SmallCaps, theme.Headings[1].Text.SmallCapsSize));
        Assert.Equal((false, 0.75), (theme.GetTocEntryStyle(1).Text.SmallCaps, theme.GetTocEntryStyle(1).Text.SmallCapsSize));
        Assert.Equal((true, 0.75), (theme.GetTocEntryStyle(2).Text.SmallCaps, theme.GetTocEntryStyle(2).Text.SmallCapsSize));
        Assert.Equal((true, 0.6), (theme.TocTitleStyle.Text.SmallCaps, theme.TocTitleStyle.Text.SmallCapsSize));
        Assert.Equal((true, 0.9), (theme.Furniture.Text.SmallCaps, theme.Furniture.Text.SmallCapsSize));
        Assert.Equal(theme.Furniture.Text, theme.FindText("furn"));
        Assert.Equal((true, 0.5), (theme.Styles["label"].Text.SmallCaps, theme.Styles["label"].Text.SmallCapsSize));
        Assert.Equal((false, TextStyle.DefaultSmallCapsSize), (theme.Styles["note"].Text.SmallCaps, theme.Styles["note"].Text.SmallCapsSize));
        Assert.False(theme.EffectiveTable.Text.SmallCaps);
        Assert.Equal((true, 0.75), (theme.EffectiveCaption.Block.Text.SmallCaps, theme.EffectiveCaption.Block.Text.SmallCapsSize));
        Assert.Equal(new SpanStyle(SmallCaps: true), theme.Spans["sc"]);

        // Assert: a theme that states nothing has no small capitals on any style
        Assert.False(plain.Body.Text.SmallCaps);
        Assert.All(plain.Headings, heading => Assert.False(heading.Text.SmallCaps));
        Assert.False(plain.Furniture.Text.SmallCaps);
        Assert.False(plain.TocTitleStyle.Text.SmallCaps);
        Assert.All(Enumerable.Range(1, 6), level => Assert.False(plain.GetTocEntryStyle(level).Text.SmallCaps));
        Assert.False(plain.EffectiveTable.Text.SmallCaps);
        Assert.False(plain.EffectiveCaption.Block.Text.SmallCaps);
    }

    /// <summary>
    ///     Proves the <c>font-variant</c> of a style in a theme file: normal by default, <c>small-caps</c> and <c>normal</c>
    ///     are read, a higher layer wins, and any other value is one error with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SmallCaps_FontVariant_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "styles:\n  h1: {font-variant: {VALUE}}\n",
            theme => theme.Headings[0].Text.SmallCaps,
            false,
            [("small-caps", true), ("normal", false)],
            ["capitals", "3", "[small-caps]", "all-small-caps"]);
    }

    /// <summary>
    ///     Proves the <c>small-caps-size</c> of a style in a theme file: 80 percent by default, a percentage or ems from 50% to
    ///     100% are read, a higher layer wins, and a value out of the range, in an absolute unit, or that is not a length is one
    ///     error with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SmallCaps_SmallCapsSize_PercentOrEmWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "styles:\n  h1: {small-caps-size: {VALUE}}\n",
            theme => theme.Headings[0].Text.SmallCapsSize,
            0.8,
            [("70%", 0.7), ("0.9em", 0.9), ("50%", 0.5), ("100%", 1d), ("1em", 1d), ("0.5em", 0.5)],
            ["49%", "101%", "0.4em", "1.1em", "12pt", "0.8", "wide", "[80%]"]);
    }

    /// <summary>
    ///     Proves that the styles that never change their text (code, quote, list, rule, link, and inline code) report
    ///     <c>font-variant</c> and <c>small-caps-size</c> as unknown keys at their lines, and that no theme key is reported as
    ///     a key of a later release.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SmallCaps_OnCodeQuoteListRuleLinkAndInlineCode_IsAnUnknownKey()
    {
        // Arrange
        const string yaml = """
            styles:
              code: {font-variant: small-caps}
              quote: {font-variant: small-caps}
              list: {small-caps-size: 70%}
              rule: {font-variant: small-caps}
              link: {small-caps-size: 70%}
              inline-code: {font-variant: small-caps}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal([3, 4, 5, 6, 7, 8], diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => d.Line ?? 0).Order());
        Assert.Equal(6, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, "project.theme.yaml"), (d.Severity, d.Source)));
        Assert.False(theme.Code.Text.SmallCaps);
        Assert.Equal(BindOverBuiltIn("name: Plain\n", []).InlineCode, theme.InlineCode);
    }

    /// <summary>
    ///     Proves that the table and the caption follow the small capitals of the body unless they state their own, and
    ///     that the styles of a page template take the keys: a template changes the small capitals of its own styles and its
    ///     character styles, takes the setting of the theme for what it does not state, and leaves the theme and the other
    ///     templates as they are.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SmallCaps_TableCaptionAndTemplateStyles_FollowTheBodyOrStateTheirOwn()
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

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var tableOwn = BindOverBuiltIn("styles:\n  body: {font-variant: small-caps}\n  table: {font-variant: normal}\n  caption: {small-caps-size: 60%}\n", diagnostics);
        var wrong = new List<Diagnostic>();
        BindOverBuiltIn("page-templates:\n  wide:\n    styles:\n      h1: {font-variant: bold-caps}\n", wrong);

        // Assert: the table and the caption follow the body
        Assert.Empty(diagnostics);
        Assert.Equal((true, 0.75), (theme.EffectiveTable.Text.SmallCaps, theme.EffectiveTable.Text.SmallCapsSize));
        Assert.Equal((true, 0.75), (theme.EffectiveCaption.Block.Text.SmallCaps, theme.EffectiveCaption.Block.Text.SmallCapsSize));
        Assert.Equal((false, true), (tableOwn.EffectiveTable.Text.SmallCaps, tableOwn.EffectiveCaption.Block.Text.SmallCaps));
        Assert.Equal(0.6, tableOwn.EffectiveCaption.Block.Text.SmallCapsSize);

        // Assert: the template changes its own styles only
        var scoped = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.False(scoped.Body.Text.SmallCaps);
        Assert.False(scoped.EffectiveTable.Text.SmallCaps);
        Assert.Equal((true, 0.6), (scoped.Headings[0].Text.SmallCaps, scoped.Headings[0].Text.SmallCapsSize));
        Assert.Equal((true, TextStyle.DefaultSmallCapsSize), (scoped.Styles["label"].Text.SmallCaps, scoped.Styles["label"].Text.SmallCapsSize));
        Assert.Equal(new SpanStyle(SmallCaps: true, SmallCapsSize: 0.7), scoped.Spans["caps"]);
        Assert.False(theme.Headings[0].Text.SmallCaps);
        Assert.True(theme.Body.Text.SmallCaps);
        Assert.Empty(theme.Spans);
        Assert.Null(theme.Templates["default"].ScopedTheme);

        // Assert: a wrong value in a template is one error at its line
        var error = Assert.Single(wrong);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "project.theme.yaml", 5), (error.Code, error.Severity, error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that <c>font-variant</c> and <c>small-caps-size</c> bind for the character styles of a theme file as a
    ///     switch (a style that says <c>normal</c> resets) and a multiple of the size, and that a wrong value is one error
    ///     with its file and line that leaves the character style as the others of its keys made it.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SmallCaps_CharacterStyles_BindFromThemeFilesAndReportInvalid()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                caps: {font-variant: small-caps, small-caps-size: 85%}
                off: {font-variant: normal}
                big: {small-caps-size: 1em}
                broken: {bold: true, small-caps-size: 5em}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Equal(new SpanStyle(SmallCaps: true, SmallCapsSize: 0.85), theme.Spans["caps"]);
        Assert.Equal(new SpanStyle(SmallCaps: false), theme.Spans["off"]);
        Assert.Equal(new SpanStyle(SmallCapsSize: 1), theme.Spans["big"]);
        Assert.Equal(new SpanStyle(Weight: 700), theme.Spans["broken"]);
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Error, "project.theme.yaml", 7), (error.Code, error.Severity, error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that <c>keep-space-at-top</c> binds from a theme file on the body, heading, contents, and custom styles
    ///     and in the styles of a page template, that the contents title follows the first heading, that the caption refuses
    ///     the key as an unknown key whose value is not applied, and that a value that is not a boolean is one error with its
    ///     file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_KeepSpaceAtTop_BindsOnBlockStylesAndTemplates_CaptionRefusesIt()
    {
        // Arrange
        const string yaml = """
            styles:
              h1: {space-before: 36, keep-space-at-top: true}
              caption: {keep-space-at-top: true}
              h2: {keep-space-at-top: perhaps}
              label: {keep-space-at-top: true}
            page-templates:
              wide:
                styles:
                  body: {keep-space-at-top: true}
                  toc-title: {keep-space-at-top: false}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert: the styles of the theme
        Assert.True(theme.Headings[0].KeepSpaceAtTop);
        Assert.Equal(36, theme.Headings[0].SpaceBefore);
        Assert.False(theme.Headings[1].KeepSpaceAtTop);
        Assert.True(theme.TocTitleStyle.KeepSpaceAtTop);
        Assert.True(theme.Styles["label"].KeepSpaceAtTop);
        Assert.False(theme.Body.KeepSpaceAtTop);
        Assert.False(theme.EffectiveCaption.Block.KeepSpaceAtTop);

        // Assert: the styles of the template take the setting of the theme for what they do not state
        var scoped = Assert.IsType<Theme>(theme.Templates["wide"].ScopedTheme);
        Assert.True(scoped.Body.KeepSpaceAtTop);
        Assert.True(scoped.Headings[0].KeepSpaceAtTop);
        Assert.False(scoped.TocTitleStyle.KeepSpaceAtTop);

        // Assert: the refused caption key is a warning and the wrong value an error, each at its line
        var warning = Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.Equal((DiagnosticSeverity.Warning, "project.theme.yaml", 4), (warning.Severity, warning.Source, warning.Line ?? 0));
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "project.theme.yaml", 5), (error.Code, error.Source, error.Line ?? 0));
        Assert.Equal(2, diagnostics.Count);

        // Assert: a theme that says nothing drops the space of every style
        Assert.False(plain.Body.KeepSpaceAtTop);
        Assert.All(plain.Headings, heading => Assert.False(heading.KeepSpaceAtTop));
        Assert.False(plain.TocTitleStyle.KeepSpaceAtTop);
    }

    /// <summary>
    ///     Proves the <c>keep-space-at-top</c> of a style in a theme file: off by default, <c>true</c> and <c>false</c> are
    ///     read, a higher layer wins, and any other value is one error with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_KeepSpaceAtTop_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "styles:\n  h1: {keep-space-at-top: {VALUE}}\n",
            theme => theme.Headings[0].KeepSpaceAtTop,
            false,
            [("true", true), ("false", false)],
            ["maybe", "2", "[true]"]);
    }

    /// <summary>
    ///     Proves that a theme that restates every default of the fidelity keys (also in the styles of a page template)
    ///     binds to the same styles as a theme that does not write them, with no diagnostic.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_FidelityKeys_RestatedDefaults_EqualTheThemeWithoutThem()
    {
        // Arrange
        const string yaml = """
            navigation:
              toc:
                leader: {glyph: "."}
            signatories:
              row-gap: 0
            styles:
              body: {font-variant: normal, small-caps-size: 80%, keep-space-at-top: false}
              h2: {font-variant: normal, small-caps-size: 0.8em, keep-space-at-top: false}
              toc-title: {font-variant: normal, keep-space-at-top: false}
              table: {font-variant: normal, small-caps-size: 80%}
              caption: {font-variant: normal}
            page-templates:
              wide:
                styles:
                  body: {font-variant: normal, small-caps-size: 80%, keep-space-at-top: false}
                  h1: {keep-space-at-top: false}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var restated = BindOverBuiltIn(yaml, diagnostics);
        var plain = BindOverBuiltIn("name: Plain\n", []);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(plain.Navigation, restated.Navigation);
        Assert.Equal(plain.Signatories, restated.Signatories);
        Assert.Equal(plain.Body, restated.Body);
        Assert.Equal(plain.Headings, restated.Headings);
        Assert.Equal(plain.EffectiveTable, restated.EffectiveTable);
        Assert.Equal(plain.EffectiveCaption, restated.EffectiveCaption);
        Assert.Equal(plain.TocTitleStyle, restated.TocTitleStyle);
        Assert.All(Enumerable.Range(1, 6), level => Assert.Equal(plain.GetTocEntryStyle(level), restated.GetTocEntryStyle(level)));
        var scoped = Assert.IsType<Theme>(restated.Templates["wide"].ScopedTheme);
        Assert.Equal(plain.Body, scoped.Body);
        Assert.Equal(plain.Headings, scoped.Headings);
    }

    /// <summary>
    ///     Proves the style of the signature and date lines in a theme file: a drawn rule by default, underscores when the
    ///     theme says so, a higher layer that wins, and any other value as one error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLineStyle_RuleOrUnderscore_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  line: {style: {VALUE}}\n",
            theme => theme.Signatories.Line.Style,
            SignatoryLineStyle.Rule,
            [("underscore", SignatoryLineStyle.Underscore), ("rule", SignatoryLineStyle.Rule)],
            ["dashed", "5"]);
    }

    /// <summary>
    ///     Proves the length of a line that gives none of its own in a theme file: 160 points by default, an absolute length
    ///     from 1 to 2000 points, a higher layer that wins, and a relative unit, a value out of range, or text as one error
    ///     with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLineLength_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  line: {length: {VALUE}}\n",
            theme => theme.Signatories.Line.Length,
            160d,
            [("5cm", 5 * 72 / 2.54), ("120", 120d), ("2000pt", 2000d)],
            ["0", "2001pt", "\"50%\"", "2em"]);
    }

    /// <summary>
    ///     Proves how far a drawn rule of a line stands below the baseline in a theme file: 1.5 points by default, an
    ///     absolute length from 0 to 20 points, a higher layer that wins, and a relative unit, a value out of range, or text
    ///     as one error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLineDrop_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  line: {drop: {VALUE}}\n",
            theme => theme.Signatories.Line.Drop,
            1.5,
            [("2mm", 2 * 72 / 25.4), ("0", 0d), ("20", 20d)],
            ["-1", "21", "\"50%\"", "1em"]);
    }

    /// <summary>
    ///     Proves the alignment of the empty text of a group in a theme file: that of the empty style by default, left,
    ///     center, or right, a higher layer that wins, and any other value as one error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryEmptyTextAlign_LeftCenterRight_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  empty-text: {align: {VALUE}}\n",
            theme => theme.Signatories.EmptyText.Align,
            null,
            [("center", TextAlignment.Center), ("right", TextAlignment.Right)],
            ["middle", "5"]);
    }

    /// <summary>
    ///     Proves the inset of the empty text of a group in a theme file: none by default, one absolute length for both sides
    ///     or a left and a right (a side not written is zero), from 0 to 400 points, a higher layer that wins, and a relative
    ///     unit, a value out of range, or text as one error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryEmptyTextInset_OneLengthOrBothSides_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  empty-text: {inset: {VALUE}}\n",
            theme => (theme.Signatories.EmptyText.InsetLeft, theme.Signatories.EmptyText.InsetRight),
            (0d, 0d),
            [("8", (8d, 8d)), ("{left: 4, right: 2}", (4d, 2d)), ("{left: 4}", (4d, 0d))],
            ["-4", "401", "\"5%\"", "2em", "{left: \"5%\"}"]);
    }

    /// <summary>
    ///     Proves the first and the last column of the area of the empty text of a group in a theme file: the whole width by
    ///     default, two field names, a higher layer that wins, and any other list as one error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryEmptyTextColumns_FirstAndLastColumn_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  empty-text: {columns: {VALUE}}\n",
            theme => theme.Signatories.EmptyText.Columns,
            null,
            [("[name, role]", new[] { "name", "role" }), ("[role, company]", new[] { "role", "company" })],
            ["[name]", "[a, b, c]", "[]"]);
    }

    /// <summary>
    ///     Proves that a signatories layer of a page template chooses its own layout and rows over those of the theme (and
    ///     inherits the theme when it says nothing), that a row of a layer is checked against the classes of its own
    ///     template, and that a wrong layout, row, or token is an error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryLayer_LayoutAndRows_OverrideTheThemeAndReportInvalid()
    {
        // Arrange
        const string good = """
            signatories:
              layout: stacked
              rows: ["{name}"]
            page-templates:
              cover:
                styles:
                  spans: {label: {bold: true}}
                layers:
                  - {id: own, kind: signatories, layout: table, rows: ["[Signed]{.label} {signature-line:30ch}"], box: {of: content, left: 0, right: 0, top: 10}}
                  - {id: silent, kind: signatories, box: {of: content, left: 0, right: 0, top: 200}}

            """;
        const string bad = """
            page-templates:
              cover:
                layers:
                  - kind: signatories
                    layout: rows
                    rows: ["[Signed]{.ghost} {signature-line:0ch}", ""]
                    box: {of: content, left: 0, right: 0, top: 10}

            """;
        var diagnostics = new List<Diagnostic>();
        var problems = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(good, diagnostics);
        BindOverBuiltIn(bad, problems);

        // Assert: the layer says its own, and the silent layer says nothing so that the theme applies at layout
        Assert.Empty(diagnostics);
        var layers = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().ToList();
        Assert.Equal(SignatoryLayout.Table, layers[0].Layout);
        Assert.Equal(["[Signed]{.label} {signature-line:30ch}"], layers[0].Rows);
        Assert.Null(layers[1].Layout);
        Assert.Null(layers[1].Rows);
        Assert.Equal(SignatoryLayout.Stacked, theme.Signatories.Layout);
        Assert.Equal(["{name}"], theme.Signatories.Rows);

        // Assert: each wrong value is an error at its line of the project theme file
        Assert.All(problems, d => Assert.Equal((DiagnosticSeverity.Error, "project.theme.yaml"), (d.Severity, d.Source)));
        Assert.Contains(problems, d => d.Line == 6 && d.Message.Contains("must be table or stacked", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Line == 7 && d.Message.Contains("'0ch'", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Line == 7 && d.Message.Contains("ghost", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the empty rows of the signatories of a theme and of a layer are read through the theme file, the
    ///     layer's winning over the theme's and a silent layer leaving the theme's to apply at layout, and that a wrong list
    ///     is an error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryEmptyRows_ThemeAndLayer_AreReadAndInvalidReported()
    {
        // Arrange
        const string good = """
            signatories:
              layout: stacked
              empty-rows: ["{group:80pt:right}{empty}"]
            page-templates:
              cover:
                layers:
                  - {id: own, kind: signatories, empty-rows: ["{empty}"], box: {of: content, left: 0, right: 0, top: 10}}
                  - {id: silent, kind: signatories, box: {of: content, left: 0, right: 0, top: 200}}

            """;
        const string bad = """
            page-templates:
              cover:
                layers:
                  - {kind: signatories, empty-rows: [], box: {of: content, left: 0, right: 0, top: 10}}

            """;
        var diagnostics = new List<Diagnostic>();
        var problems = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(good, diagnostics);
        BindOverBuiltIn(bad, problems);

        // Assert
        Assert.Empty(diagnostics);
        var layers = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().ToList();
        Assert.Equal(["{group:80pt:right}{empty}"], theme.Signatories.EmptyRows);
        Assert.Equal(["{empty}"], layers[0].EmptyRows);
        Assert.Null(layers[1].EmptyRows);
        var problem = Assert.Single(problems);
        Assert.Equal((DiagnosticSeverity.Error, "project.theme.yaml", 5), (problem.Severity, problem.Source, problem.Line));
        Assert.Contains("one to", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the theme and a signatories layer name how the signers continue on the next page (a marker and a page
    ///     template; a template of a layer wins, and a layer that says nothing takes the theme), that the defaults are the
    ///     marker (continued) and no template, and that a value that is not text is an error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryContinuation_Keys_LayerOverridesThemeAndReportInvalid()
    {
        // Arrange
        const string good = """
            signatories:
              continued-marker: "(cont.)"
              continuation-template: wide
            page-templates:
              cover:
                layers:
                  - {id: own, kind: signatories, continuation-template: narrow, continuation-title: Approvals - more, box: {of: content, left: 0, right: 0, top: 10}}
                  - {id: silent, kind: signatories, box: {of: content, left: 0, right: 0, top: 200}}

            """;
        const string bad = """
            signatories:
              continued-marker: [a]
            page-templates:
              cover:
                layers:
                  - {kind: signatories, continuation-template: {a: b}, box: {of: content, left: 0, right: 0, top: 10}}

            """;
        var diagnostics = new List<Diagnostic>();
        var problems = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(good, diagnostics);
        BindOverBuiltIn(bad, problems);
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);

        // Assert: the defaults, the theme, and the layer
        Assert.Empty(diagnostics);
        Assert.Equal(("(continued)", null), (builtIn.Signatories.ContinuedMarker, builtIn.Signatories.ContinuationTemplate));
        Assert.Equal(("(cont.)", "wide"), (theme.Signatories.ContinuedMarker, theme.Signatories.ContinuationTemplate));
        var layers = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().ToList();
        Assert.Equal(("narrow", "Approvals - more"), (layers[0].ContinuationTemplate, layers[0].ContinuationTitle));
        Assert.Equal((null, null), (layers[1].ContinuationTemplate, layers[1].ContinuationTitle));

        // Assert: each wrong value is an error at its line of the project theme file
        Assert.All(problems, d => Assert.Equal((DiagnosticSeverity.Error, "project.theme.yaml"), (d.Severity, d.Source)));
        Assert.Contains(problems, d => d.Line == 3 && d.Message.Contains("'continued-marker'", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Line == 7 && d.Message.Contains("'continuation-template'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the Theming subsystem reads the keys that give the continuation pages of a signatories layer a border and
    ///     a place for the repeated title from a theme file (the border of the layer, none, or its own; the title inside the
    ///     box or above it), that a layer without them has none, and that a wrong value is an error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SignatoryContinuation_BoxKeys_AreReadDefaultAndReportInvalid()
    {
        // Arrange
        const string good = """
            page-templates:
              cover:
                layers:
                  - {id: a, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, border: {color: "#cc0000"}}
                  - {id: b, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, border: {color: "#cc0000"}, continuation-border: none, continuation-title-position: above}
                  - {id: c, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, continuation-border: {color: "#0000cc", width: 1.5}}

            """;
        const string bad = """
            page-templates:
              cover:
                layers:
                  - {kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, continuation-border: 3, continuation-title-position: below}

            """;
        var diagnostics = new List<Diagnostic>();
        var problems = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(good, diagnostics);
        BindOverBuiltIn(bad, problems);

        // Assert
        Assert.Empty(diagnostics);
        var layers = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().ToList();
        Assert.Equal((null, ContinuationTitlePosition.Inside), (layers[0].ContinuationBorder, layers[0].ContinuationTitlePosition));
        Assert.Equal((new ContinuationBorder(null, 0), ContinuationTitlePosition.Above), (layers[1].ContinuationBorder, layers[1].ContinuationTitlePosition));
        Assert.Equal(new ContinuationBorder(new Rgb(0, 0, 204), 1.5), layers[2].ContinuationBorder);
        Assert.Equal(2, problems.Count);
        Assert.All(problems, d => Assert.Equal((DiagnosticSeverity.Error, "project.theme.yaml", 5), (d.Severity, d.Source, d.Line)));
        Assert.Contains(problems, d => d.Message.Contains("'continuation-border'", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Message.Contains("'continuation-title-position'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the Theming subsystem reads the limits and the layer-relative edges of a layer box from a theme file
    ///     (<c>min-height</c>, <c>max-height</c>, <c>height: auto</c>, <c>top: {below}</c>, <c>bottom: {above}</c> with
    ///     <c>gap</c>) into the page template, and that a theme without them has none.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LayerBox_LimitsAndEdges_AreBoundFromAThemeFile()
    {
        // Arrange
        const string yaml = """
            page-templates:
              cover:
                layers:
                  - {id: title, kind: text, text: [T], box: {left: 0, right: 0, top: 150, height: 60}}
                  - {id: approvals, kind: signatories, box: {left: 0, right: 0, top: {below: title, gap: 12pt}, bottom: 66, height: auto, min-height: 40, max-height: 300}}
                  - {id: date, kind: text, text: [D], box: {left: 0, right: 0, bottom: {above: approvals, gap: 6pt}}}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = BindOverBuiltIn(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var layers = theme.Templates["cover"].Layers;
        Assert.Null(((EdgeBox)layers[0].Box).TopEdge);
        var approvals = (EdgeBox)layers[1].Box;
        Assert.Equal((new LayerEdge("title", Length.Points(12)), Length.Points(66), true), (approvals.TopEdge, approvals.Bottom, approvals.FitHeight));
        Assert.Equal((Length.Points(40), Length.Points(300)), (approvals.MinHeight, approvals.MaxHeight));
        Assert.Equal(new LayerEdge("approvals", Length.Points(6)), ((EdgeBox)layers[2].Box).BottomEdge);
    }

    /// <summary>
    ///     Proves that the Theming subsystem refuses layers that are placed against each other in a circle, against
    ///     themselves, or against a layer that is not there, as PM0012 errors at the line of the edge in the theme file.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LayerBox_BadReferences_AreRefusedAtTheLineOfTheEdge()
    {
        // Arrange
        const string yaml = """
            page-templates:
              cover:
                layers:
                  - {id: a, kind: text, text: [A], box: {left: 0, bottom: {above: b}}}
                  - {id: b, kind: text, text: [B], box: {left: 0, bottom: {above: a}}}
                  - {id: c, kind: text, text: [C], box: {left: 0, top: {below: ghost}}}

            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = BindOverBuiltIn(yaml, diagnostics);

        // Assert: the circle is reported at the edge that closes it (line 6), the unknown layer at its own line (7)
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.All(errors, d => Assert.Equal(DiagnosticCodes.ProjectFileProblem, d.Code));
        Assert.Contains(errors, d => d.Line == 6 && d.Message.Contains("a -> b -> a", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Line == 7 && d.Message.Contains("'ghost'", StringComparison.Ordinal));
    }
}
