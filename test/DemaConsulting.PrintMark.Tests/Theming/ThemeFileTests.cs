using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for theme files: layering of YAML trees, the five-level precedence, the binder, lengths and margins,
///     extends cycles, ignored and unknown keys, and the built-in theme written as a theme file.
/// </summary>
public class ThemeFileTests
{
    private static YamlMap Text(string yaml, List<Diagnostic>? diagnostics = null)
    {
        diagnostics ??= [];
        return ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics) ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
    }

    private static Theme Bind(List<Diagnostic> diagnostics, params YamlMap?[] layers) =>
        ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), .. layers]), diagnostics);

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Proves that the built-in theme file describes exactly the look of the code-built built-in theme, so step-1
    ///     output is preserved.
    /// </summary>
    [Fact]
    public void ThemeFile_BuiltIn_EqualsCodeBuiltTheme()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(diagnostics);
        var expected = BuiltInTheme.Create(PageSize.Letter);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(expected.Body, theme.Body);
        Assert.Equal(expected.Headings, theme.Headings);
        Assert.Equal(expected.Code, theme.Code);
        Assert.Equal(expected.InlineCode, theme.InlineCode);
        Assert.Equal(expected.Link, theme.Link);
        Assert.Equal(expected.Quote, theme.Quote);
        Assert.Equal(expected.List, theme.List);
        Assert.Equal(expected.Rule, theme.Rule);
        Assert.Equal(expected.Furniture.Text, theme.Furniture.Text);
        Assert.Equal(expected.Furniture.HeaderDistance, theme.Furniture.HeaderDistance);
        Assert.Equal(expected.Page, theme.Page);
        Assert.False(theme.NumberHeadings);
        Assert.True(theme.Typography.Kerning);
    }

    /// <summary>
    ///     Proves that the layout of the built-in theme file equals the layout of the code-built theme when kerning is off:
    ///     the same positions, baselines, and texts on every page (the golden test for step-1 output).
    /// </summary>
    [Fact]
    public void ThemeFile_BuiltIn_LayoutEqualsStepOneLayout()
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
    public void ThemeFile_Precedence_FiveLevels_HaveGoldenValues()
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
    public void ThemeFile_CommandLineScalars_SetPageSizeAndHeadingNumbers()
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
    public void ThemeFile_None_ReplacesInheritedNode()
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
    public void ThemeFile_SlotSet_BindsRowsAndFirstRules()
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
    public void Margins_Mirror_ShiftsFrameAndKeepsWidth()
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
    ///     Proves the units of lengths, including percentages of the page.
    /// </summary>
    [Theory]
    [InlineData("12", 12)]
    [InlineData("12pt", 12)]
    [InlineData("1in", 72)]
    [InlineData("25.4mm", 72)]
    [InlineData("2.54cm", 72)]
    [InlineData("50%", 100)]
    public void Length_Parse_ConvertsUnitsToPoints(string text, double points)
    {
        // Act
        var parsed = Length.TryParse(text, out var length);

        // Assert
        Assert.True(parsed);
        Assert.Equal(points, length.ToPoints(200), 0.001);
        Assert.False(Length.TryParse("wide", out _));
    }

    /// <summary>
    ///     Proves that a template inherits the default and a derived template changes only what it names, and that an unknown
    ///     parent is PM0023.
    /// </summary>
    [Fact]
    public void ThemeFile_Templates_Inherit()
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
    ///     Proves that keys of later releases are PM0017 warnings and ignored (a later theme still loads), and that unknown
    ///     keys are PM0013 with a suggestion.
    /// </summary>
    [Fact]
    public void ThemeFile_LaterAndUnknownKeys_AreWarnings()
    {
        // Arrange
        var yaml = """
            typografy: {kerning: false}
            defaults: {blank-template: blank}
            page-templates:
              default:
                background: {color: "#EEEEEE"}
                layers: [{kind: rect}]
                content: {valign: middle}
                styles: {h1: {size: 20}}
            styles:
              h1: {size: 20, start: recto, letter-spacing: 1pt}
            """;
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(diagnostics, Text(yaml));

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("typography", StringComparison.Ordinal));
        Assert.True(diagnostics.Count(d => d.Code == DiagnosticCodes.LaterFeature) >= 4);
        Assert.True(theme.Typography.Kerning);
        Assert.Equal(20, theme.Headings[0].Text.Size);
        Assert.True(theme.Headings[0].StartsPage);
        Assert.Equal(PageSide.Recto, theme.Headings[0].StartSide);
        Assert.Equal("blank", theme.Defaults.BlankTemplate);
    }

    /// <summary>
    ///     Proves that a bad value is an error with the place, and the value of the built-in theme stays.
    /// </summary>
    [Fact]
    public void ThemeFile_BadValues_AreErrors()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = Bind(diagnostics, Text("styles:\n  body: {color: $nowhere, size: huge, font: Comic Nonsense}\n"));

        // Assert
        Assert.Equal(3, diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.FontProblem);
        Assert.Equal(BuiltInTheme.Create(PageSize.Letter).Body, theme.Body);
    }

    /// <summary>
    ///     Proves that a theme null value and an extends cycle are rejected with the codes of the plan.
    /// </summary>
    [Fact]
    public void ThemeFile_Load_NullAndCycles_AreRejected()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.yaml", "printmark-theme: 1\nextends: b.yaml\n");
        Write(scratch, "b.yaml", "printmark-theme: 1\nextends: a.yaml\n");
        Write(scratch, "n.yaml", "printmark-theme: 1\ntypography: {kerning: null}\n");
        Write(scratch, "ok.yaml", "printmark-theme: 1\nextends: base.yaml\ntypography: {widows: 3}\n");
        Write(scratch, "base.yaml", "printmark-theme: 1\ntypography: {orphans: 4, widows: 9}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var cycle = new List<Diagnostic>();
        var cycleResult = ThemeLayers.LoadFile(scope, "a.yaml", [], cycle);
        var nulls = new List<Diagnostic>();
        var nullResult = ThemeLayers.LoadFile(scope, "n.yaml", [], nulls);
        var good = new List<Diagnostic>();
        var goodResult = ThemeLayers.LoadFile(scope, "ok.yaml", [], good);

        // Assert
        Assert.Null(cycleResult);
        Assert.Contains(cycle, d => d.Code == DiagnosticCodes.ThemeCycle);
        Assert.Null(nullResult);
        Assert.Contains(nulls, d => d.Code == DiagnosticCodes.ProjectFileProblem);
        Assert.NotNull(goodResult);
        var typography = Bind([], goodResult).Typography;
        Assert.Equal(4, typography.Orphans);
        Assert.Equal(3, typography.Widows);
    }

    /// <summary>
    ///     Proves that heading numbers follow the theme format and depth.
    /// </summary>
    [Fact]
    public void HeadingNumbering_FormatAndDepth_AreHonored()
    {
        // Arrange
        var numbering = new HeadingNumbering(true, "{1}.{2}", 2);

        // Act / Assert
        Assert.Equal("3", numbering.FormatNumber([3, 0, 0, 0, 0, 0], 1));
        Assert.Equal("3.2", numbering.FormatNumber([3, 2, 0, 0, 0, 0], 2));
        Assert.Null(numbering.FormatNumber([3, 2, 1, 0, 0, 0], 3));
        Assert.Equal("3.2.1", (HeadingNumbering.Default with { Enabled = true }).FormatNumber([3, 2, 1, 0, 0, 0], 3));
    }

    /// <summary>
    ///     Proves the late fields of a page and that a late field in a static context stays an error.
    /// </summary>
    [Fact]
    public void FieldTemplate_LateFields_ExpandOnlyWithPageContext()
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
