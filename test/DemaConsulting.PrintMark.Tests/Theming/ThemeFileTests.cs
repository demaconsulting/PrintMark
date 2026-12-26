using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests that read theme text through the layering and the binder together: the five-level precedence, the built-in
///     theme in a layout, page templates (inheritance, slots, margins), and ignored and unknown keys. The unit-level
///     tests of the binder and of the layering are in <see cref="ThemeBinderTests"/> and <see cref="ThemeLayersTests"/>.
/// </summary>
/// <remarks>
///     <b>Test scope.</b> These tests deliberately cross unit boundaries: besides <c>ThemeLayers</c> (reading and layering the
///     text) they exercise <c>ThemeBinder</c> (typing the merged tree), <c>FontLibrary</c> and <c>Paginator</c> (the theme
///     applied in a layout), and <c>FieldTemplate</c> (fields in templates). They are integration tests of the theme
///     pipeline, not unit tests of <c>ThemeLayers</c>: the unit requirements of <c>ThemeLayers</c> cite only the
///     <c>ThemeLayersTests</c> file, and this file is reviewed with the Theming subsystem. The dependency on the Layout
///     subsystem is documented and justified in the Interfaces section of the Theming design (test-only dependency).
/// </remarks>
public class ThemeFileTests
{
    /// <summary>
    ///     Reads theme text through the layering, with the header added, as a layer of the test file <c>test.yaml</c>.
    /// </summary>
    /// <param name="yaml">The theme text below the header line.</param>
    /// <param name="diagnostics">Receives the problems, or <see langword="null"/> to collect them and throw when the text is unusable.</param>
    /// <returns>The layer.</returns>
    private static YamlMap Text(string yaml, List<Diagnostic>? diagnostics = null)
    {
        diagnostics ??= [];
        return ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics) ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
    }

    /// <summary>
    ///     Binds the built-in theme with the given layers above it into a typed theme.
    /// </summary>
    /// <param name="diagnostics">Receives the problems of binding.</param>
    /// <param name="layers">The layers, lowest first; a null layer is skipped.</param>
    /// <returns>The typed theme.</returns>
    private static Theme Bind(List<Diagnostic> diagnostics, params YamlMap?[] layers) =>
        ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. layers]), diagnostics);

    /// <summary>
    ///     Proves that the layout of the built-in theme file equals the layout of the code-built theme when kerning is off:
    ///     the same positions, baselines, and texts on every page (the golden test for step-1 output).
    /// </summary>
    [Fact]
    public void ThemingSubsystem_BuiltIn_LayoutEqualsStepOneLayout()
    {
        // Arrange
        var blocks = new List<Block> { LayoutTestSupport.Head(1, "Title") };
        for (var i = 0; i < 40; i++)
        {
            blocks.Add(LayoutTestSupport.Para(LayoutTestSupport.Words(60), i + 2));
        }

        blocks.Add(LayoutTestSupport.ListOf(false, true, "one", "two"));
        var document = LayoutTestSupport.Doc([.. blocks]);
        var theme = Bind([]);
        var metadata = MetaMap.Empty.With("title", new MetaScalar("The Title"));

        // Act
        var old = Paginator.Paginate(document, BuiltInTheme.Create(PageSize.Letter), FontLibrary.Default, "The Title");
        var now = Paginator.Paginate([new PartInput("body", 0, null, false, document)], theme with { Typography = theme.Typography with { Kerning = false } }, new FontLibrary(false), metadata);

        // Assert
        Assert.Equal(old.PageCount, now.PageCount);
        for (var i = 0; i < old.PageCount; i++)
        {
            var before = old.Pages[i].Items.OfType<PlacedText>().Select(t => (t.Bounds, t.Baseline, t.Text, t.Role)).ToList();
            var after = now.Pages[i].Items.OfType<PlacedText>().Select(t => (t.Bounds, t.Baseline, t.Text, t.Role)).ToList();
            Assert.Equal(before, after);
        }
    }

    /// <summary>
    ///     Proves the five-level precedence with golden values: each level overrides the one below, and a command-line
    ///     scalar counts only when given.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Precedence_FiveLevels_HaveGoldenValues()
    {
        // Arrange: the same key (typography.justify) is written by every level
        var projectTheme = Text("typography: {justify: true}\n");
        var cliTheme = Text("typography: {justify: false}\n");
        var overrides = Text("typography: {justify: true}\n");

        // Act / Assert
        Assert.False(Bind([]).Typography.Justify);
        Assert.True(Bind([], projectTheme).Typography.Justify);
        Assert.False(Bind([], projectTheme, cliTheme).Typography.Justify);
        Assert.True(Bind([], projectTheme, cliTheme, overrides).Typography.Justify);
        Assert.False(Bind([], projectTheme, cliTheme, overrides, ThemeLayers.CommandLine(null, false, null)).Typography.Justify);
        Assert.True(Bind([], projectTheme, cliTheme, overrides, ThemeLayers.CommandLine(null, null, null)).Typography.Justify);
    }

    /// <summary>
    ///     Proves that the command-line scalars set the page size and heading numbers above every theme.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_CommandLineScalars_SetPageSizeAndHeadingNumbers()
    {
        // Arrange
        var fileTheme = Text("page-templates:\n  default:\n    size: a5\nheading-numbers: {enabled: false}\n");

        // Act
        var plain = Bind([], fileTheme);
        var scaled = Bind([], fileTheme, ThemeLayers.CommandLine(PageSize.A4, null, true));

        // Assert
        Assert.Equal(419.53, plain.Templates["default"].Geometry.Width, 0.01);
        Assert.False(plain.NumberHeadings);
        Assert.Equal(595.28, scaled.Templates["default"].Geometry.Width, 0.01);
        Assert.Equal(595.28, scaled.Page.Width, 0.01);
        Assert.True(scaled.NumberHeadings);
    }

    /// <summary>
    ///     Proves that <c>none</c> replaces an inherited node while other keys of the map are kept.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_None_ReplacesInheritedNode()
    {
        // Act
        var theme = Bind([], Text("page-templates:\n  default:\n    header: none\n    footer:\n      all: none\n"));

        // Assert: the header is gone, the footer set is there but has no row
        var template = theme.Templates["default"];
        Assert.Null(template.Header);
        Assert.NotNull(template.Footer);
        Assert.Null(template.Footer.Odd);
    }

    /// <summary>
    ///     Proves the slot set semantics: all, odd, even, first falls back to odd, first none suppresses, and cells can be
    ///     a string, a list, or a map with a style.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_SlotSet_BindsRowsAndFirstRules()
    {
        // Arrange
        var yaml = """
            styles:
              note: {size: 7}
            page-templates:
              default:
                header:
                  all: {left: "L", right: ["R1", "R2"]}
                  even: {left: {text: "E", style: note}}
                  first: none
                  rule: {style: double, thickness: 4pt}
            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var header = Bind(diagnostics, Text(yaml)).Templates["default"].Header;
        Assert.NotNull(header);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["L"], header.Odd!.Left!.Lines);
        Assert.Equal(["R1", "R2"], header.Odd.Right!.Lines);
        Assert.Equal("note", header.Even!.Left!.Style);
        Assert.Equal(["R1", "R2"], header.Even.Right!.Lines);
        Assert.True(header.SuppressFirst);
        Assert.Null(header.RowFor(PageSide.Recto, PageRole.First));
        Assert.Same(header.Odd, header.RowFor(PageSide.Recto, PageRole.Body));
        Assert.Same(header.Even, header.RowFor(PageSide.Verso, PageRole.Body));
        Assert.Equal(RuleLineStyle.Double, header.Rule!.Style);
        Assert.Equal(4, header.Rule.Thickness);
    }

    /// <summary>
    ///     Proves that margins with a gutter and mirroring move the frame on verso pages while its width stays equal.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Margins_Mirror_ShiftsFrameAndKeepsWidth()
    {
        // Arrange
        var margins = Bind([], Text("page-templates:\n  default:\n    margins: {top: 1in, bottom: 1in, left: 1in, right: 0.5in, gutter: 0.25in, mirror: true}\n")).Templates["default"];

        // Act
        var recto = margins.Margins.Frame(margins.Geometry, PageSide.Recto);
        var verso = margins.Margins.Frame(margins.Geometry, PageSide.Verso);

        // Assert: inside = 1in + gutter, outside = 0.5in
        Assert.Equal(90, recto.X, 0.001);
        Assert.Equal(36, verso.X, 0.001);
        Assert.Equal(recto.Width, verso.Width, 0.001);
        Assert.Equal(612 - 90 - 36, recto.Width, 0.001);
    }

    /// <summary>
    ///     Proves that a template inherits the default and a derived template changes only what it names, and that an unknown
    ///     parent is PM0023.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Templates_Inherit()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var yaml = "page-templates:\n  wide:\n    margins: {left: 0.5in}\n  odd-one:\n    inherits: nothing\n";

        // Act
        var theme = Bind(diagnostics, Text(yaml));

        // Assert
        Assert.Equal(36, theme.Templates["wide"].Margins.Left.ToPoints(612));
        Assert.Equal(72, theme.Templates["wide"].Margins.Right.ToPoints(612));
        Assert.NotNull(theme.Templates["wide"].Footer);
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownTemplate && d.Message.Contains("nothing", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the character styles of two theme layers merge by class and by key (the upper layer changes one value of
    ///     a class and adds a class), that the layered theme lays out a header cell with the merged style, and that a class
    ///     that no layer defines is an error with its file and line.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Spans_MergeAcrossLayersAndStyleAHeaderCell()
    {
        // Arrange
        var lower = Text("styles:\n  spans:\n    label: {bold: true, color: \"#102030\"}\n    old: {italic: true}\n");
        var upper = Text("styles:\n  spans:\n    label: {color: \"#405060\"}\n    extra: {bold: true}\npage-templates:\n  default:\n    header:\n      all: {left: \"[Doc]{.label} [x]{.extra}\"}\n");
        var wrong = Text("page-templates:\n  default:\n    header:\n      all: {left: \"[Doc]{.label}\"}\n");
        var diagnostics = new List<Diagnostic>();
        var unknown = new List<Diagnostic>();

        // Act
        var theme = Bind(diagnostics, lower, upper);
        Bind(unknown, wrong);
        var layout = Paginator.Paginate([new PartInput("body", 0, null, false, LayoutTestSupport.Doc(LayoutTestSupport.Para("Body.")))], theme, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("T")));

        // Assert: merged by key
        Assert.Empty(diagnostics);
        Assert.Equal(["extra", "label", "old"], theme.Spans.Keys.Order());
        Assert.Equal(new SpanStyle(Weight: 700, Color: Rgb.FromHex("#405060")), theme.Spans["label"]);

        // Assert: the header cell has a run with the merged style and one with the style of the upper layer
        var header = layout.Pages[0].Items.OfType<PlacedText>().Single(item => item.Role == ItemRole.Header);
        Assert.Equal(["Doc", " ", "x"], header.Runs.Select(run => run.Text));
        Assert.Equal((true, Rgb.FromHex("#405060")), (header.Runs[0].Face.Bold, header.Runs[0].Color));
        Assert.True(header.Runs[2].Face.Bold);

        // Assert: a class that no layer defines is an error on the line of the text
        var error = Assert.Single(unknown);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "test.yaml", 5), (error.Code, error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that keys of later releases are PM0017 warnings and ignored (a later theme still loads), and that unknown
    ///     keys are PM0013 with a suggestion.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_LaterAndUnknownKeys_AreWarnings()
    {
        // Arrange
        var yaml = """
            typographic: {kerning: false}
            defaults: {blank-template: blank}
            page-templates:
              default:
                content: {columns: 2}
            styles:
              h1: {size: 20, start: recto, letter-spacing: 1pt, text-transform: uppercase}
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(diagnostics, Text(yaml));

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("typography", StringComparison.Ordinal));
        Assert.Equal(1, diagnostics.Count(d => d.Code == DiagnosticCodes.LaterFeature));
        Assert.DoesNotContain(diagnostics, d => d.Message.Contains("text-transform", StringComparison.Ordinal));
        Assert.DoesNotContain(diagnostics, d => d.Message.Contains("letter-spacing", StringComparison.Ordinal));
        Assert.Equal(TextTransform.Uppercase, theme.Headings[0].Text.Transform);
        Assert.Equal(1, theme.Headings[0].Text.LetterSpacing);
        Assert.True(theme.Typography.Kerning);
        Assert.Equal(20, theme.Headings[0].Text.Size);
        Assert.True(theme.Headings[0].StartsPage);
        Assert.Equal(PageSide.Recto, theme.Headings[0].StartSide);
        Assert.Equal("blank", theme.Defaults.BlankTemplate);
    }

    /// <summary>
    ///     Proves the late fields of a page and that a late field in a static context stays an error.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_FieldTemplate_LateFields_ExpandOnlyWithPageContext()
    {
        // Arrange
        var identity = new PageIdentity(3, PageSide.Recto, "guide", 1, PageRole.Body, "main", 3, "3");
        var page = new PageFieldContext(MetaMap.Empty, new Dictionary<string, string>(), false, identity, 9, 9, "Alpha", "2");
        var diagnostics = new List<Diagnostic>();

        // Act
        var late = FieldTemplate.Expand("{page} of {pages}/{pages.total} {physical-page} {section-number} {section} {part} {page.number}", page, diagnostics);
        var staticContext = FieldTemplate.Expand("{page}", new FieldContext(MetaMap.Empty), diagnostics);

        // Assert
        Assert.Equal("3 of 9/9 3 2 Alpha guide 3", late);
        Assert.Equal(string.Empty, staticContext);
        Assert.Single(diagnostics, d => d.Code == DiagnosticCodes.BadField);
    }
}
