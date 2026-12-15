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
            // Arrange / Act: create the default theme
            var theme = BuiltInTheme.Create(size);

            // Assert: body text and code have a family, a positive size, and a line height
            foreach (var text in new[] { theme.Body.Text, theme.Code.Text })
            {
                Assert.False(string.IsNullOrWhiteSpace(text.Family));
                Assert.True(text.Size > 0);
                Assert.True(text.LineHeight > 0);
            }

            // Assert: all six heading levels have a style that can be read by level
            Assert.Equal(6, theme.Headings.Count);
            foreach (var level in Enumerable.Range(1, 6))
            {
                var heading = theme.GetHeading(level);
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
}
