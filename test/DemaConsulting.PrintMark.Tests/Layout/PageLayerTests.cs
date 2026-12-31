using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the page-layer model: binding of layers, backgrounds, cell boxes, and content placement from theme YAML,
///     and every layer kind drawn into a real PDF file and read back (shapes, opacity, images and their fit, text with
///     fields, clipping, lines, watermarks, badges, cover and back cover parts, vertical alignment, drawing order,
///     artifacts), plus the diagnostics for bad input.
/// </summary>
public class PageLayerTests
{
    private const string Page = "Body text.\n";

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static void WriteBytes(ScratchDirectory scratch, string relative, byte[] bytes)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private static Theme BindTheme(string yaml, out List<Diagnostic> diagnostics)
    {
        diagnostics = [];
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
    }

    /// <summary>
    ///     Builds a project with one theme file and returns the finished PDF.
    /// </summary>
    private static PdfReadback Build(ScratchDirectory scratch, string theme, string project, out CompileResult result)
    {
        Write(scratch, "t.yaml", "printmark-theme: 1\n" + theme);
        Write(scratch, "a.md", Page);
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: Guide, subtitle: Sub}\n" + project);
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml");
        Assert.False(loaded.HasErrors, string.Join("; ", loaded.Diagnostics.Select(d => d.Message)));
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out result);
        return PdfReadback.Open(bytes);
    }

    private static PdfReadback BuildFlat(ScratchDirectory scratch, string theme, out CompileResult result) =>
        Build(scratch, theme, "files: [a.md]\n", out result);

    // ----- binding -----

    /// <summary>
    ///     Proves that every layer kind and its keys are bound to typed layers with units kept, in the order written, and
    ///     that <c>background</c> comes first.
    /// </summary>
    [Fact]
    public void Binder_Layers_BindEveryKind()
    {
        // Arrange
        const string yaml = """
            palette: {scrim: "#101820"}
            styles: {cover-title: {size: 30, bold: true}}
            page-templates:
              splash:
                background: {color: $scrim}
                layers:
                  - {id: r, kind: rect, fill: $scrim, opacity: 0.5, radius: 4, stroke: {color: "#FF0000", width: 2}, box: {inset: [10, 20]}}
                  - {id: i, kind: image, src: img.png, fit: contain, focus: {x: 0%, y: 100%}, z: over, on: verso, box: {left: 0, right: 0, top: 0, height: 40%}}
                  - id: t
                    kind: text
                    when: "{subtitle}"
                    box: {of: content, anchor: top, y: 22%, width: 70%}
                    align: center
                    valign: middle
                    gap: 4pt
                    padding: [2pt, 6pt]
                    text: [{style: cover-title, text: "{title}"}, plain]
                  - {id: l, kind: rule, style: double, color: "#333333", thickness: 4pt, box: {left: 0, right: 0, top: 100}}
                  - {id: w, kind: watermark, text: DRAFT, style: cover-title}
            """;

        // Act
        var theme = BindTheme(yaml, out var diagnostics);

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var layers = theme.Templates["splash"].Layers;
        Assert.Equal(["background", "r", "i", "t", "l", "w"], layers.Select(l => l.Id));
        var rect = Assert.IsType<RectLayer>(layers[1]);
        Assert.Equal(0.5, rect.Opacity);
        Assert.Equal(4, rect.Radius);
        Assert.Equal(2, rect.StrokeWidth);
        var box = Assert.IsType<EdgeBox>(rect.Box);
        Assert.Equal(Length.Points(10), box.Top);
        Assert.Equal(Length.Points(20), box.Left);
        var image = Assert.IsType<ImageLayer>(layers[2]);
        Assert.Equal(LayerZ.Over, image.Z);
        Assert.Equal(PageSide.Verso, image.On);
        Assert.Equal(ImageFit.Contain, image.Fit);
        Assert.Equal(0, image.FocusX);
        Assert.Equal(1, image.FocusY);
        Assert.Equal(new Length(40, LengthUnit.Percent), ((EdgeBox)image.Box).Height);
        var text = Assert.IsType<TextLayer>(layers[3]);
        Assert.Equal("{subtitle}", text.When);
        Assert.Equal(2, text.Entries.Count);
        Assert.Equal("cover-title", text.Entries[0].Style);
        Assert.Equal(ContentValign.Middle, text.Valign);
        Assert.Equal(TextAlignment.Center, text.Align);
        Assert.Equal(new Insets(2, 6, 2, 6), text.Padding);
        var anchored = Assert.IsType<AnchorBox>(text.Box);
        Assert.Equal(BoxReference.Content, anchored.Of);
        Assert.Equal(Anchor.Top, anchored.Anchor);
        var line = Assert.IsType<LineLayer>(layers[4]);
        Assert.Equal(RuleLineStyle.Double, line.Rule.Style);
        var watermark = Assert.IsType<TextLayer>(layers[5]);
        Assert.True(watermark.Artifact);
        Assert.Equal(45, watermark.Rotate);
        Assert.Equal(0.15, watermark.Opacity);
    }

    /// <summary>
    ///     Proves that the <c>background</c> shorthand becomes a layer named <c>background</c> (color, then image).
    /// </summary>
    [Fact]
    public void Binder_Background_BecomesLayers()
    {
        // Act
        var theme = BindTheme("page-templates:\n  p: {background: {color: \"#EEEEEE\", image: bg.png, fit: stretch, opacity: 0.4}}\n", out var diagnostics);

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var layers = theme.Templates["p"].Layers;
        Assert.IsType<RectLayer>(layers[0]);
        var image = Assert.IsType<ImageLayer>(layers[1]);
        Assert.Equal(ImageFit.Stretch, image.Fit);
        Assert.Equal(0.4, image.Opacity);
    }

    /// <summary>
    ///     Proves that layers are merged by <c>id</c> when a template inherits another one, and that
    ///     <c>enabled: false</c> removes an inherited layer.
    /// </summary>
    [Fact]
    public void Binder_InheritedLayers_MergeByIdAndCanBeDisabled()
    {
        // Arrange
        const string yaml = """
            page-templates:
              base:
                layers:
                  - {id: a, kind: rect, fill: "#111111", box: {inset: 0}}
                  - {id: b, kind: rect, fill: "#222222", box: {inset: 0}}
              child:
                inherits: base
                layers:
                  - {id: a, fill: "#999999"}
                  - {id: b, enabled: false}
                  - {id: c, kind: rect, fill: "#333333", box: {inset: 0}}
            """;

        // Act
        var theme = BindTheme(yaml, out var diagnostics);

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var layers = theme.Templates["child"].Layers;
        Assert.Equal(["a", "c"], layers.Select(l => l.Id));
        Assert.Equal(new Rgb(0x99, 0x99, 0x99), ((RectLayer)layers[0]).Fill);
        Assert.Equal(2, theme.Templates["base"].Layers.Count);
    }

    /// <summary>
    ///     Proves the diagnostics of bad layers: an unknown kind names the known kinds, a negative size, a box with both
    ///     edges and an anchor, a rect with nothing to paint, an undefined style, a missing image source, and a bad
    ///     opacity are errors that leave the other layers alone.
    /// </summary>
    [Theory]
    [InlineData("{kind: blob, box: {inset: 0}}", "rect, image, text, rule, watermark")]
    [InlineData("{kind: rect, fill: \"#000000\", box: {width: -5}}", "must not be negative")]
    [InlineData("{kind: rect, fill: \"#000000\", box: {anchor: top, left: 3}}", "either edges")]
    [InlineData("{kind: rect, fill: \"#000000\", box: {left: 1, right: 1, width: 5}}", "at most two of left, right, and width")]
    [InlineData("{kind: rect}", "'fill' or a 'stroke'")]
    [InlineData("{kind: text, text: hi, style: nowhere}", "'nowhere' is not defined")]
    [InlineData("{kind: image}", "needs 'src'")]
    [InlineData("{kind: rect, fill: \"#000000\", opacity: 2}", "'opacity' must be a number from 0 to 1")]
    [InlineData("{kind: rect, fill: \"#000000\", box: {anchor: middle}}", "anchors are")]
    [InlineData("{kind: image, src: a.png, focus: {x: 50}}", "percentage")]
    public void Binder_BadLayers_AreErrors(string layer, string expected)
    {
        // Act
        var theme = BindTheme($"page-templates:\n  p:\n    layers: [{layer}, {{kind: rect, fill: \"#010101\", box: {{inset: 0}}, id: ok}}]\n", out var diagnostics);

        // Assert
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Equal(["ok"], theme.Templates["p"].Layers.Where(l => l.Id == "ok").Select(l => l.Id));
    }

    /// <summary>
    ///     Proves that content placement binds (<c>valign</c>, <c>none</c>), a template can scope its styles, and that a
    ///     badge box binds on a cell.
    /// </summary>
    [Fact]
    public void Binder_ContentStylesAndCellBox_Bind()
    {
        // Arrange
        const string yaml = """
            page-templates:
              divider:
                content: {valign: middle}
                styles: {h1: {align: center, size: 28}}
              empty: {content: none}
              badge:
                header:
                  all:
                    right: {text: "{page}", style: furn, box: {background: "#7F7F7F", padding: [2pt, 6pt], min-width: 26pt, radius: 3}, rule: {style: single, thickness: 1pt}}
            """;

        // Act
        var theme = BindTheme(yaml, out var diagnostics);

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(ContentValign.Middle, theme.Templates["divider"].Content.Valign);
        Assert.Equal(28, theme.Templates["divider"].ScopedTheme!.Headings[0].Text.Size);
        Assert.Equal(TextAlignment.Center, theme.Templates["divider"].ScopedTheme!.Headings[0].Alignment);
        Assert.Equal(26, theme.Headings[0].Text.Size);
        Assert.True(theme.Templates["empty"].Content.None);
        var cell = theme.Templates["badge"].Header!.Odd!.Right!;
        Assert.Equal(new Rgb(0x7F, 0x7F, 0x7F), cell.Box!.Background);
        Assert.Equal(26, cell.Box.MinWidth);
        Assert.Equal(3, cell.Box.Radius);
        Assert.Equal(new Insets(2, 6, 2, 6), cell.Box.Padding);
        Assert.Equal(1, cell.Rule!.Thickness);
    }

    /// <summary>
    ///     Proves that a template's own <c>styles</c> are added to the theme styles rather than replacing them, so a layer
    ///     of that template can still use a style defined for the whole theme.
    /// </summary>
    [Fact]
    public void Binder_TemplateStyles_KeepThemeStyles()
    {
        // Arrange
        const string yaml = """
            styles: {label: {size: 11, bold: true}}
            page-templates:
              divider:
                styles: {h1: {size: 40}}
                layers:
                  - {id: kicker, kind: text, style: label, box: {left: 10, top: 10}, text: "Part"}
            """;

        // Act
        var theme = BindTheme(yaml, out var diagnostics);

        // Assert
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("kicker", theme.Templates["divider"].Layers.Select(l => l.Id));
        Assert.Equal(40, theme.Templates["divider"].ScopedTheme!.Headings[0].Text.Size);
        Assert.True(theme.Templates["divider"].ScopedTheme!.Styles.ContainsKey("label"));
    }

    // ----- rendering -----

    /// <summary>
    ///     Proves the splash cover: a full-page image with a scrim of 55 percent opacity (the opacity is an ExtGState),
    ///     centered title text in the cover styles at the anchored position, tagged as document content, the cover has no
    ///     header or footer, and counts as page 1 of 2.
    /// </summary>
    [Fact]
    public void Render_SplashCover_ImageScrimAndTitle()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteBytes(scratch, "images/cover.png", TestImages.Png(40, 20));
        const string theme = """
            palette: {scrim: "#101820"}
            styles:
              cover-title: {font: Liberation Sans, size: 30, bold: true, color: "#FFFFFF"}
              cover-sub: {font: Liberation Sans, size: 14, color: "#DDDDDD"}
            page-templates:
              splash:
                margins: 0
                header: none
                footer: none
                layers:
                  - {id: photo, kind: image, src: images/cover.png, fit: cover, box: {inset: 0}}
                  - {id: scrim, kind: rect, fill: $scrim, opacity: 0.55, box: {inset: 0}}
                  - id: title
                    kind: text
                    box: {anchor: top, y: 22%, width: 70%}
                    align: center
                    text: [{style: cover-title, text: "{title}"}, {style: cover-sub, text: "{subtitle}"}]
            """;

        // Act
        using var pdf = Build(scratch, theme, "parts:\n  - {id: cover, kind: cover, template: splash}\n  - {id: body, files: [a.md]}\n", out var result);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var operators = pdf.Operators(0);
        Assert.Contains("Do", operators);
        Assert.Contains("gs", operators);
        Assert.Contains("/ca 0.55", pdf.Raw, StringComparison.Ordinal);
        var photo = ImageBox(pdf, 0);
        Assert.Equal(1584, photo.Width, 0.5);
        Assert.Equal(792, photo.Height, 0.5);
        Assert.Equal(-486, photo.Left, 0.5);
        Assert.Contains("W", operators);

        Assert.Contains(pdf.Rectangles(0), r => r.Width > 600 && r.Height > 780);
        var lines = pdf.Lines(0);
        var title = lines.First(l => l.Text == "Guide");
        Assert.Equal(612 / 2.0, (title.Left + title.Right) / 2, 1.0);
        Assert.Equal(30, title.FontSize, 0.5);
        Assert.True(title.Top > 792 * 0.22 - 2 && title.Top < 792 * 0.22 + 30, "the title hangs from 22 percent of the page");
        Assert.Contains("Sub", lines.Select(l => l.Text));
        Assert.Equal(["Guide", "Sub"], pdf.Elements.Where(e => e.Type == "P").Select(e => e.Text).Take(2));
        Assert.DoesNotContain("Page", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 2", pdf.Text(1), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Reads where the first image of a page is drawn (the matrix before its <c>Do</c>), as a rectangle from the top left.
    /// </summary>
    private static (double Left, double Top, double Width, double Height) ImageBox(PdfReadback pdf, int pageIndex)
    {
        var page = pdf.Document.Pages[pageIndex];
        var operations = page.GetContentOperations().ToList();
        var doIndex = operations.FindIndex(o => o.Operator == "Do");
        Assert.True(doIndex > 0, "the page draws an image");
        var cm = operations.Take(doIndex).Last(o => o.Operator == "cm");
        var numbers = System.Text.RegularExpressions.Regex
            .Matches(cm.ToString(), @"-?\d+(\.\d+)?", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5))
            .Select(m => double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        var height = page.MediaBox.Height;
        return (numbers[4], height - numbers[5] - numbers[3], numbers[0], numbers[3]);
    }

    /// <summary>
    ///     Proves that an image is clipped to its box (cover) and contained inside it (contain): the clip operator is
    ///     written, and the contained image keeps its proportions.
    /// </summary>
    [Fact]
    public void Render_Image_CoverClipsAndContainKeepsProportions()
    {
        // Arrange: a 2:1 image in a 200 x 200 box
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteBytes(scratch, "wide.png", TestImages.Png(40, 20));
        const string cover = "page-templates:\n  default:\n    layers: [{kind: image, src: wide.png, fit: cover, box: {left: 50, top: 100, width: 200, height: 200}}]\n";
        const string contain = "page-templates:\n  default:\n    layers: [{kind: image, src: wide.png, fit: contain, box: {left: 50, top: 100, width: 200, height: 200}}]\n";

        // Act
        using var covered = BuildFlat(scratch, cover, out _);
        using var contained = BuildFlat(scratch, contain, out _);

        // Assert
        var c = ImageBox(covered, 0);
        Assert.Equal(400, c.Width, 0.5);
        Assert.Equal(200, c.Height, 0.5);
        Assert.Equal(-50, c.Left, 0.5);
        Assert.Contains("W", covered.Operators(0));
        var k = ImageBox(contained, 0);
        Assert.Equal(200, k.Width, 0.5);
        Assert.Equal(100, k.Height, 0.5);
        Assert.Equal(150, k.Top, 0.5);
        Assert.Empty(covered.AccessibilityIssues);
        Assert.Empty(contained.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a JPEG is accepted by its first bytes, whatever the file name says.
    /// </summary>
    [Fact]
    public void Render_Jpeg_IsDrawn()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteBytes(scratch, "photo.dat", TestImages.Jpeg(30, 30));
        const string theme = "page-templates:\n  default:\n    layers: [{kind: image, src: photo.dat, fit: stretch, opacity: 0.5, box: {inset: 20}}]\n";

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Contains("Do", pdf.Operators(0));
        Assert.Contains("/DCTDecode", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains("/ca 0.5", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an image path is found relative to the folder of the theme file first and then in the resource
    ///     path of the project.
    /// </summary>
    [Fact]
    public void Render_ImagePaths_ThemeFolderThenResourcePath()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteBytes(scratch, "themes/img/logo.png", TestImages.Png(10, 10));
        WriteBytes(scratch, "assets/seal.png", TestImages.Png(10, 10));
        Write(scratch, "themes/t.yaml", """
            printmark-theme: 1
            page-templates:
              default:
                layers:
                  - {kind: image, src: img/logo.png, box: {left: 10, top: 10, width: 50, height: 50}}
                  - {kind: image, src: seal.png, box: {left: 100, top: 10, width: 50, height: 50}}
            """);
        Write(scratch, "a.md", Page);
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [themes/t.yaml]\nresource-path: [assets]\nfiles: [a.md]\n");

        // Act
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        var bytes = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out var result);
        using var pdf = PdfReadback.Open(bytes);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Equal(2, pdf.Operators(0).Count(o => o == "Do"));
    }

    /// <summary>
    ///     Proves that a missing, unreadable, or unsupported image gives PM0019 and leaves only that layer out.
    /// </summary>
    [Theory]
    [InlineData("missing.png", "was not found")]
    [InlineData("readme.txt", "neither a PNG nor a JPEG")]
    [InlineData("bad.png", "cannot be used")]
    public void Render_BadImage_IsWarningAndLayerIsLeftOut(string src, string expected)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "readme.txt", "hello");
        WriteBytes(scratch, "bad.png", TestImages.WithBadCrc(TestImages.Png(4, 4)));
        var theme = $"page-templates:\n  default:\n    layers:\n      - {{id: pic, kind: image, src: {src}, box: {{inset: 10}}}}\n      - {{id: bar, kind: rect, fill: \"#336699\", box: {{left: 0, right: 0, top: 0, height: 20}}}}\n";

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        var problem = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Equal(DiagnosticSeverity.Warning, problem.Severity);
        Assert.Contains(expected, problem.Message, StringComparison.Ordinal);
        Assert.Contains("'pic'", problem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Do", pdf.Operators(0));
        Assert.Contains(pdf.Rectangles(0), r => r.Width > 600 && r.Height < 21);
        Assert.Contains("Body text.", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a rect layer fills its box, that a rounded rect and an outline are drawn, that opacity is an
    ///     ExtGState and only on layers that ask for it, and that everything is an artifact (the checker is clean).
    /// </summary>
    [Fact]
    public void Render_Rect_FillOpacityAndStroke()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            page-templates:
              default:
                layers:
                  - {kind: rect, fill: "#FF0000", opacity: 0.25, box: {left: 10, top: 20, width: 100, height: 50}}
                  - {kind: rect, stroke: {color: "#0000FF", width: 2}, box: {left: 200, top: 20, width: 100, height: 50}}
                  - {kind: rect, fill: "#00FF00", radius: 8, box: {of: content, anchor: bottom-right, width: 60, height: 30}}
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out _);

        // Assert
        var rectangles = pdf.Rectangles(0);
        Assert.Contains(rectangles, r => Math.Abs(r.Left - 10) < 0.01 && Math.Abs(r.Top - 20) < 0.01 && Math.Abs(r.Width - 100) < 0.01 && Math.Abs(r.Height - 50) < 0.01);
        Assert.Contains(rectangles, r => Math.Abs(r.Left - 201) < 0.01 && Math.Abs(r.Width - 98) < 0.01);
        Assert.Equal(1, pdf.Operators(0).Count(o => o == "gs"));
        Assert.Contains("/ca 0.25", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains("c", pdf.Operators(0));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Contains("Body text.", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text wraps to the width of its box, aligns, is vertically aligned in a taller box, and that fields
    ///     of the metadata and the page are expanded.
    /// </summary>
    [Fact]
    public void Render_Text_WrapsAlignsAndExpandsFields()
    {
        // Arrange: a 150 pt wide box with right alignment, long text
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {note: {font: Liberation Sans, size: 12, color: "#000000", line-height: 1.5}}
            page-templates:
              default:
                header: none
                footer: none
                layers:
                  - kind: text
                    style: note
                    align: right
                    valign: bottom
                    box: {left: 100, top: 300, width: 150, height: 200}
                    text: "Title {title}: one two three four five six seven eight nine ten page {page} of {pages}"
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        var lines = pdf.Lines(0).Where(l => Math.Abs(l.FontSize - 12) < 0.01).ToList();
        Assert.True(lines.Count >= 3, "the text wrapped");
        Assert.All(lines, l => Assert.True(l.Right <= 250.5 && l.Left >= 99.5, "each line is inside the box"));
        Assert.All(lines, l => Assert.Equal(250, l.Right, 1.0));
        Assert.Contains("Title Guide:", lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("page 1 of 1", string.Join(' ', lines.Select(l => l.Text)), StringComparison.Ordinal);
        Assert.Equal(500, lines[^1].Bottom, 4.0);
    }

    /// <summary>
    ///     Proves that text that does not fit its box is clipped and reported once as PM0022: the clip operator is
    ///     written and lines wholly below the box are not drawn.
    /// </summary>
    [Fact]
    public void Render_Text_OverflowIsClippedAndReported()
    {
        // Arrange: room for about two lines of 20 pt text
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {big: {font: Liberation Sans, size: 20, color: "#000000"}}
            page-templates:
              default:
                header: none
                footer: none
                layers:
                  - {kind: text, style: big, box: {left: 100, top: 100, width: 100, height: 50}, text: "alpha beta gamma delta epsilon zeta eta theta"}
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        var overflow = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Equal(DiagnosticSeverity.Warning, overflow.Severity);
        Assert.Contains("is clipped", overflow.Message, StringComparison.Ordinal);
        Assert.Contains("W", pdf.Operators(0));
        var drawn = pdf.Lines(0).Where(l => Math.Abs(l.FontSize - 20) < 0.01).ToList();
        Assert.InRange(drawn.Count, 1, 3);
        Assert.All(drawn, l => Assert.True(l.Top < 150, "no line starts below the box"));
        Assert.DoesNotContain("theta", string.Join(' ', drawn.Select(l => l.Text)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text with no height grows to its text (no overflow) and that padding and a background are drawn
    ///     behind the text.
    /// </summary>
    [Fact]
    public void Render_Text_AutoHeightWithBackgroundAndPadding()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {chip: {font: Liberation Sans, size: 10, color: "#FFFFFF", line-height: 1.2}}
            page-templates:
              default:
                header: none
                footer: none
                layers:
                  - {kind: text, style: chip, background: "#2B6CB0", padding: [4pt, 8pt], box: {left: 50, top: 50, width: 200}, text: "Label"}
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        var panel = pdf.Rectangles(0).First(r => Math.Abs(r.Width - 200) < 0.01);
        Assert.Equal(50, panel.Top, 0.01);
        Assert.Equal(12 + 8, panel.Height, 0.01);
        var label = pdf.Lines(0).First(l => l.Text == "Label");
        Assert.Equal(58, label.Left, 1.0);
    }

    /// <summary>
    ///     Proves <c>on</c> and <c>when</c>: a layer for verso pages only is absent from the recto page, and a layer with
    ///     a <c>when</c> field is drawn only when the field has a value.
    /// </summary>
    [Fact]
    public void Render_OnAndWhen_SelectPages()
    {
        // Arrange: two pages (an H2 starts a new page)
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "b.md", "One.\n\n## Two\n\nTwo.\n");
        const string theme = """
            page-templates:
              default:
                layers:
                  - {kind: rect, fill: "#112233", on: verso, box: {left: 0, top: 0, width: 77, height: 33}}
                  - {kind: rect, fill: "#332211", when: "{subtitle}", box: {left: 0, top: 100, width: 66, height: 22}}
                  - {kind: rect, fill: "#445566", when: "{nothing}", box: {left: 0, top: 200, width: 55, height: 11}}
            """;
        Write(scratch, "t.yaml", "printmark-theme: 1\n" + theme);
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nmetadata: {title: G, subtitle: S}\nfiles: [b.md]\noverrides: {styles: {h2: {start: next}}}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out _));

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.DoesNotContain(pdf.Rectangles(0), r => Math.Abs(r.Width - 77) < 0.01);
        Assert.Contains(pdf.Rectangles(1), r => Math.Abs(r.Width - 77) < 0.01);
        Assert.Contains(pdf.Rectangles(0), r => Math.Abs(r.Width - 66) < 0.01);
        Assert.Contains(pdf.Rectangles(1), r => Math.Abs(r.Width - 66) < 0.01);
        Assert.DoesNotContain(pdf.Rectangles(0), r => Math.Abs(r.Width - 55) < 0.01);
    }

    /// <summary>
    ///     Proves the drawing order: layers under the content are drawn before its text, layers over it after, and the
    ///     order of the layers is kept within each group.
    /// </summary>
    [Fact]
    public void Render_UnderAndOver_OrderAroundContent()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            page-templates:
              default:
                header: none
                footer: none
                layers:
                  - {id: over1, kind: rect, fill: "#AA0000", z: over, box: {left: 0, top: 0, width: 11, height: 11}}
                  - {id: under1, kind: rect, fill: "#00AA00", box: {left: 0, top: 0, width: 22, height: 22}}
                  - {id: under2, kind: rect, fill: "#0000AA", box: {left: 0, top: 0, width: 33, height: 33}}
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out _);

        // Assert
        var operations = pdf.Document.Pages[0].GetContentOperations().Select(o => o.ToString()).ToList();
        var under1 = operations.FindIndex(o => o.EndsWith("re", StringComparison.Ordinal) && o.Contains(" 22 22 re", StringComparison.Ordinal));
        var under2 = operations.FindIndex(o => o.Contains(" 33 33 re", StringComparison.Ordinal));
        var text = operations.FindIndex(o => o.EndsWith("Tj", StringComparison.Ordinal) || o.EndsWith("TJ", StringComparison.Ordinal));
        var over = operations.FindIndex(o => o.Contains(" 11 11 re", StringComparison.Ordinal));
        Assert.True(under1 >= 0 && under2 >= 0 && text >= 0 && over >= 0, string.Join('\n', operations.Take(40)));
        Assert.True(under1 < under2 && under2 < text && text < over);
    }

    /// <summary>
    ///     Proves the rule layer: a horizontal single rule is a thin rectangle of the thickness, a double rule is two
    ///     lines with the gap, and a vertical rule is made from a box that is higher than wide.
    /// </summary>
    [Fact]
    public void Render_RuleLayers_HorizontalDoubleAndVertical()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            page-templates:
              default:
                header: none
                footer: none
                layers:
                  - {kind: rule, thickness: 2pt, color: "#333333", box: {left: 50, right: 50, top: 300}}
                  - {kind: rule, style: double, thickness: 5pt, gap: 1pt, box: {left: 50, width: 200, top: 400}}
                  - {kind: rule, thickness: 3pt, box: {left: 300, top: 100, bottom: 100}}
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out _);

        // Assert
        var rectangles = pdf.Rectangles(0);
        var single = Assert.Single(rectangles, r => Math.Abs(r.Width - 512) < 0.01);
        Assert.Equal(2, single.Height, 0.01);
        Assert.Equal(299, single.Top, 0.01);
        var doubled = rectangles.Where(r => Math.Abs(r.Width - 200) < 0.01).OrderBy(r => r.Top).ToList();
        Assert.Equal(2, doubled.Count);
        Assert.Equal(2, doubled[0].Height, 0.01);
        Assert.Equal(1, doubled[1].Top - (doubled[0].Top + doubled[0].Height), 0.01);
        var vertical = Assert.Single(rectangles, r => Math.Abs(r.Width - 3) < 0.01);
        Assert.Equal(592, vertical.Height, 0.01);
        Assert.Equal(298.5, vertical.Left, 0.01);
    }

    /// <summary>
    ///     Proves the watermark: rotated about the center of its box, translucent, and marked as a watermark artifact, so
    ///     that its text is not part of the structure and the accessibility checker stays clean.
    /// </summary>
    [Fact]
    public void Render_Watermark_RotatedTranslucentArtifact()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {wm: {font: Liberation Sans, size: 90, bold: true, color: "#999999"}}
            page-templates:
              default:
                layers:
                  - {kind: watermark, text: DRAFT, style: wm, align: center}
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Contains("/Watermark", pdf.Raw, StringComparison.Ordinal);
        Assert.Contains("/ca 0.15", pdf.Raw, StringComparison.Ordinal);
        var rotation = pdf.Document.Pages[0].GetContentOperations().Where(o => o.Operator == "cm").Select(o => o.ToString()).ToList();
        Assert.Contains(rotation, o => o.StartsWith("0.7071", StringComparison.Ordinal));
        Assert.DoesNotContain(pdf.Elements, e => e.Text.Contains("DRAFT", StringComparison.Ordinal));
        Assert.Empty(pdf.AccessibilityIssues);

        // The page can still be read: the watermark does not disturb the body text
        Assert.Contains("Body text.", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the page-number badge: a filled box behind the cell text with padding and a minimum width, flush with the
    ///     right edge of the frame, drawn as an artifact, that grows with the number of digits when it has no minimum, and
    ///     that makes the header taller so that the content moves down.
    /// </summary>
    [Fact]
    public void Render_HeaderBadge_BoxBehindCellText()
    {
        // Arrange: pages 1..10 so that the badge has one and two digits
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "many.md", string.Join("\n\n", Enumerable.Range(1, 10).Select(i => $"## Chapter {i}\n\nText {i}.")));
        const string theme = """
            palette: {badge: "#7F7F7F"}
            styles:
              badge-num: {font: Liberation Sans, size: 10, bold: true, color: "#FFFFFF"}
            page-templates:
              default:
                margins: {left: 72, right: 72, top: 72, bottom: 72}
                header:
                  rule: none
                  all:
                    right: {text: "{page}", style: badge-num, box: {background: $badge, padding: [3pt, 6pt]}}
                footer: none
            """;
        Write(scratch, "t.yaml", "printmark-theme: 1\n" + theme);
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nfiles: [many.md]\noverrides: {styles: {h2: {start: next}}}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out _));

        // Assert
        Assert.Equal(10, pdf.PageCount);
        var one = BadgeBox(pdf, 0);
        var ten = BadgeBox(pdf, 9);
        Assert.Equal(540, one.Left + one.Width, 0.5);
        Assert.Equal(540, ten.Left + ten.Width, 0.5);
        Assert.True(ten.Width > one.Width + 4, "two digits make a wider badge");
        Assert.Equal(10 * 1.2 + 6, one.Height, 0.5);
        Assert.Contains("1", pdf.Text(0), StringComparison.Ordinal);
        Assert.Empty(pdf.AccessibilityIssues);

        // The badge pushes the content down: the heading starts below the badge
        var heading = pdf.Lines(0).First(l => l.Text.Contains("Chapter 1", StringComparison.Ordinal));
        Assert.True(heading.Top >= one.Top + one.Height - 1);
    }

    private static (double Left, double Top, double Width, double Height) BadgeBox(PdfReadback pdf, int page) =>
        pdf.Rectangles(page).Single(r => r.Top < 60);

    /// <summary>
    ///     Proves that a badge with a minimum width keeps it for short text and centers the text in the box.
    /// </summary>
    [Fact]
    public void Render_HeaderBadge_MinWidthCentersText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {num: {font: Liberation Sans, size: 10, color: "#FFFFFF"}}
            page-templates:
              default:
                header: {rule: none, all: {left: {text: "7", style: num, box: {background: "#000000", min-width: 40pt, padding: 2pt}}}}
                footer: none
            """;

        // Act
        using var pdf = BuildFlat(scratch, theme, out _);

        // Assert
        var box = pdf.Rectangles(0).Single(r => r.Top < 60);
        Assert.Equal(40, box.Width, 0.01);
        var digit = pdf.Lines(0).First(l => l.Text == "7");
        Assert.Equal(box.Left + (box.Width / 2), (digit.Left + digit.Right) / 2, 1.0);
    }

    /// <summary>
    ///     Proves a solid-color divider page: a background color fills the page, the heading is vertically centered by
    ///     <c>content.valign</c>, and the template's own <c>styles</c> center it without changing other templates.
    /// </summary>
    [Fact]
    public void Render_DividerPage_BackgroundValignAndScopedStyles()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "two.md", "# Part Two\n");
        const string theme = """
            palette: {accent: "#2B6CB0"}
            page-templates:
              divider:
                margins: {top: 20mm, bottom: 20mm, left: 20mm, right: 20mm}
                background: {color: $accent}
                content: {valign: middle}
                styles: {h1: {align: center, size: 28}}
                header: none
                footer: none
            """;
        Write(scratch, "t.yaml", "printmark-theme: 1\n" + theme);
        Write(scratch, "a.md", "# First\n\nBody.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nparts:\n  - {id: one, files: [a.md]}\n  - {id: two, files: [two.md], template: divider, start: next}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out var result));

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(pdf.Rectangles(1), r => r.Width > 611 && r.Height > 791);
        var heading = pdf.Lines(1).First(l => l.Text.Contains("Part Two", StringComparison.Ordinal));
        Assert.Equal(28, heading.FontSize, 0.5);
        Assert.Equal(306, (heading.Left + heading.Right) / 2, 1.5);
        Assert.Equal(396, (heading.Top + heading.Bottom) / 2, 12.0);

        // The other template is untouched: its heading is at the default size and starts at the margin
        var first = pdf.Lines(0).First(l => l.Text == "First");
        Assert.Equal(26, first.FontSize, 0.5);
        Assert.Equal(72, first.Left, 2.0);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves a legacy-style cover on a cover part that keeps the header and footer of its template inheritance, with
    ///     a bordered rect and text relative to the content frame, a back cover at the end, and the page count.
    /// </summary>
    [Fact]
    public void Render_CoverAndBackCoverParts_RenderTheirLayers()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {cover-title: {font: Liberation Sans, size: 24, bold: true, color: "#000000"}, small: {size: 10, color: "#000000"}}
            page-templates:
              legacy-cover:
                layers:
                  - {kind: text, box: {of: content, anchor: top, y: 1.3in, width: 100%}, align: center, text: [{style: cover-title, text: "{title}"}]}
                  - {kind: rect, box: {of: content, anchor: bottom, y: 0.9in, width: 90%, height: 1.2in}, stroke: {color: "#333333", width: 0.75pt}}
                  - {kind: text, box: {of: content, anchor: bottom, y: 1.0in, width: 85%, height: 0.8in}, text: "Approvals: {justification|N/A}", style: small}
              end:
                header: none
                footer: none
                layers: [{kind: text, style: small, box: {anchor: center, width: 50%}, align: center, text: "The end"}]
            """;

        // Act
        using var pdf = Build(scratch, theme, "parts:\n  - {id: cover, kind: cover, template: legacy-cover}\n  - {id: body, files: [a.md]}\n  - {id: back, kind: back-cover, template: end}\n", out var result);

        // Assert
        Assert.Equal(3, pdf.PageCount);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("Guide", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Approvals: N/A", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Page 1 of 3", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains("Body text.", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("Page 2 of 3", pdf.Text(1), StringComparison.Ordinal);
        Assert.Contains("The end", pdf.Text(2), StringComparison.Ordinal);
        Assert.DoesNotContain("Page", pdf.Text(2), StringComparison.Ordinal);
        var frame = Assert.Single(pdf.Rectangles(0), r => r.Width > 400 && r.Height > 80);
        Assert.Equal((612 - (2 * 72)) * 0.9, frame.Width, 2.5);
        Assert.Equal(72 + ((612 - 144) * 0.05), frame.Left, 2.5);
        Assert.Empty(pdf.AccessibilityIssues);
    }

    /// <summary>
    ///     Proves that a back cover with no template of its own falls back to a page with no furniture, and that a
    ///     template can be named for it with <c>defaults.parts.back-cover</c>.
    /// </summary>
    [Fact]
    public void Render_BackCover_DefaultsAndThemeDefault()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles: {small: {size: 12, color: "#000000"}}
            defaults: {parts: {back-cover: closing}}
            page-templates:
              closing:
                layers: [{kind: text, style: small, box: {anchor: center, width: 50%}, text: "Thank you"}]
            """;

        // Act
        using var pdf = Build(scratch, theme, "parts:\n  - {id: body, files: [a.md]}\n  - {id: back, kind: back-cover}\n", out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Thank you", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a built-in cover part with no layers is a page without header and footer.
    /// </summary>
    [Fact]
    public void Render_CoverWithoutLayers_HasNoFurniture()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");

        // Act
        using var pdf = Build(scratch, "page-templates: {}\n", "parts:\n  - {id: cover, kind: cover}\n  - {id: body, files: [a.md]}\n", out _);

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Equal(string.Empty, pdf.Text(0).Trim());
        Assert.Contains("Page 2 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves a cover that suppresses header and footer ("artistic" cover) while the body keeps them, and that the
    ///     cover still takes page number 1.
    /// </summary>
    [Fact]
    public void Render_ArtisticCover_SuppressesFurniture()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            page-templates:
              art:
                header: none
                footer: none
                layers: [{kind: rect, fill: "#123456", box: {inset: 0}}]
            """;

        // Act
        using var pdf = Build(scratch, theme, "parts:\n  - {id: cover, kind: cover, template: art}\n  - {id: body, files: [a.md]}\n", out _);

        // Assert
        Assert.DoesNotContain("Page", pdf.Text(0), StringComparison.Ordinal);
        Assert.Contains(pdf.Rectangles(0), r => r.Width > 611 && r.Height > 791);
        Assert.Contains("Page 2 of 2", pdf.Text(1), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves content placement: <c>valign: bottom</c> puts the text at the bottom of the frame and <c>middle</c> in the
    ///     middle.
    /// </summary>
    [Theory]
    [InlineData("bottom", 720)]
    [InlineData("middle", 402)]
    public void Render_ContentValign_PlacesFlowInFrame(string valign, double expectedBottom)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var theme = $"page-templates:\n  default:\n    header: none\n    footer: none\n    content: {{valign: {valign}}}\n";

        // Act
        using var pdf = BuildFlat(scratch, theme, out _);

        // Assert
        var line = pdf.Lines(0).First(l => l.Text == "Body text.");
        Assert.Equal(expectedBottom, line.Bottom, 6.0);
    }

    /// <summary>
    ///     Proves that the image library caches: one image used by two pages is embedded once.
    /// </summary>
    [Fact]
    public void Render_SameImageOnTwoPages_IsEmbeddedOnce()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteBytes(scratch, "logo.png", TestImages.Png(8, 8));
        Write(scratch, "b.md", "One.\n\n## Two\n\nTwo.\n");
        const string theme = "page-templates:\n  default:\n    layers: [{kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}]\n";
        Write(scratch, "t.yaml", "printmark-theme: 1\n" + theme);
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nfiles: [b.md]\noverrides: {styles: {h2: {start: next}}}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out _));

        // Assert
        Assert.Equal(2, pdf.PageCount);
        Assert.Contains("Do", pdf.Operators(1));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(pdf.Raw, "/Subtype /Image", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(5)));
    }

    /// <summary>
    ///     Proves that an image path can use a static field: <c>{part.hero}</c> reads the front matter of the part's file,
    ///     and a part without it gives a diagnostic for that page only.
    /// </summary>
    [Fact]
    public void Render_ImageSourceFromPartField_IsResolvedPerPart()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteBytes(scratch, "pics/one.png", TestImages.Png(8, 8));
        Write(scratch, "one.md", "---\nhero: pics/one.png\n---\nFirst.\n");
        Write(scratch, "two.md", "Second.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    layers: [{id: hero, kind: image, src: \"{part.hero}\", box: {left: 10, top: 10, width: 30, height: 30}}]\n");
        Write(scratch, "printmark.yaml", "printmark: 1\ntheme: [t.yaml]\nparts:\n  - {id: one, files: [one.md]}\n  - {id: two, files: [two.md], start: next}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var loaded = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act
        using var pdf = PdfReadback.Open(new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(loaded, out var result));

        // Assert
        Assert.Contains("Do", pdf.Operators(0));
        Assert.DoesNotContain("Do", pdf.Operators(1));
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
    }

    /// <summary>
    ///     Proves that a cell rule is drawn under the cell text and counted in the height of the header.
    /// </summary>
    [Fact]
    public void Render_CellRule_IsDrawnUnderCellText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = "page-templates:\n  default:\n    header: {rule: none, all: {left: {text: Title, rule: {style: single, thickness: 1pt}}}}\n    footer: none\n";

        // Act
        using var pdf = BuildFlat(scratch, theme, out _);

        // Assert
        var rule = Assert.Single(pdf.Rectangles(0), r => Math.Abs(r.Height - 1) < 0.01 && r.Top < 80);
        var title = pdf.Lines(0).First(l => l.Text == "Title");
        Assert.True(rule.Top >= title.Bottom - 2, "the rule is below the text");
    }

    /// <summary>
    ///     Proves that a conditional group in a header cell and in a footer cell writes its literal text with the field when
    ///     the field has a value and leaves the whole group out when it has none (issue 38).
    /// </summary>
    [Theory]
    [InlineData("subtitle", true)]
    [InlineData("docrev", false)]
    public void Render_ConditionalGroupInHeaderAndFooter_FollowsTheField(string field, bool shown)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var cell = "{title}{? Rev {" + field + "}}";
        var theme = "page-templates:\n  default:\n    header: {rule: none, all: {right: {text: \"H " + cell + "\"}}}\n    footer: {rule: none, all: {left: {text: \"F " + cell + "\"}}}\n";

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert: the cell has no trailing "Rev" when the field is unset, and nothing is reported about the missing field
        var text = pdf.Text(0);
        Assert.Contains(shown ? "H Guide Rev Sub" : "H Guide", text, StringComparison.Ordinal);
        Assert.Contains(shown ? "F Guide Rev Sub" : "F Guide", text, StringComparison.Ordinal);
        Assert.Equal(shown, text.Contains("Rev", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
    }

    /// <summary>
    ///     Proves that a span inside a conditional group of a text layer is styled when the group stays, that the group goes
    ///     with its span when the field is empty, and that a layer condition and a cover layer use groups too.
    /// </summary>
    [Fact]
    public void Render_ConditionalGroupInTextLayerWhenAndCover_ExpandsEverywhere()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = """
            styles:
              note: {font: Liberation Sans, size: 12, color: "#000000"}
              spans: {label: {bold: true}}
            page-templates:
              default:
                header: none
                footer: none
              splash:
                header: none
                footer: none
                layers:
                  - kind: text
                    style: note
                    when: "{? {docrev}}{? {subtitle}}"
                    box: {left: 100, top: 100, width: 300, height: 40}
                    text: "A {? [Revision: ]{.label}{docrev}}|{? [Subtitle: ]{.label}{subtitle}}"
                  - kind: text
                    style: note
                    when: "{? {docrev}}"
                    box: {left: 100, top: 200, width: 300, height: 40}
                    text: HIDDEN
            """;

        // Act
        using var pdf = Build(scratch, theme, "parts:\n  - {id: cover, kind: cover, template: splash}\n  - {id: body, files: [a.md]}\n", out var result);

        // Assert
        Assert.Contains(pdf.Lines(0), l => l.Text == "A | Subtitle: Sub");
        Assert.DoesNotContain("HIDDEN", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain("Revision", pdf.Text(0), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
    }

    /// <summary>
    ///     Proves that a group with bad syntax in a header cell is reported as a bad field (PM0016) with the project not
    ///     succeeding.
    /// </summary>
    [Fact]
    public void Render_NestedConditionalGroupInHeader_IsReportedAsBadField()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        const string theme = "page-templates:\n  default:\n    header: {rule: none, all: {right: {text: \"H {? a {title}{? b {subtitle} } }\"}}}\n    footer: none\n";

        // Act
        using var pdf = BuildFlat(scratch, theme, out var result);

        // Assert
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.BadField && d.Severity == DiagnosticSeverity.Error);
    }
}
