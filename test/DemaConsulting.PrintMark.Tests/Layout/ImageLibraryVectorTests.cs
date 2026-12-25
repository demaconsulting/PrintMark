using DemaConsulting.CanvasNet.Viewer;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the pictures that the image library draws as vectors: SVG files, and diagrams (Mermaid, PlantUML,
///     Vega-Lite) through the export of CanvasNet, with the size that the pixel drawing has, and for everything that falls
///     back to pixels with a reason (a failing export, a pattern, an image, a character
///     outside the bundled fonts, too many operations), and for the errors that stay errors.
/// </summary>
public class ImageLibraryVectorTests
{
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"200\" height=\"100\" fill=\"#2060c0\"/><circle cx=\"100\" cy=\"50\" r=\"30\" fill=\"#ffffff\"/><text x=\"100\" y=\"20\" text-anchor=\"middle\" font-size=\"12\" fill=\"#ffffff\">Logo</text></svg>";

    private const string Flowchart = "flowchart LR\n  A[Start] --> B{Check}\n  B -->|yes| C(Done)\n  B -.->|no| D((Retry))\n";

    private static readonly FigureStyle Style = FigureStyle.Default;

    /// <summary>
    ///     Gets a diagram with a mistake of each of the three languages.
    /// </summary>
    public static TheoryData<string, string> BadDiagrams => new()
    {
        { "this is not ( a diagram\n", ".mmd" },
        { "@startuml\nAlice -> : \nclass\n@enduml\n", ".puml" },
        { "{ not json", ".vl.json" }
    };

    /// <summary>
    ///     Gets one diagram of every kind that CanvasNet draws: the ten kinds of Mermaid, the five kinds of PlantUML that
    ///     it draws, and the Vega-Lite marks bar, line, area, and arc.
    /// </summary>
    public static TheoryData<string, string, string> Corpus => new()
    {
        { "flow", ".mmd", "flowchart TD\n  subgraph S[Group]\n    A[Start] --> B{Check}\n  end\n  B -->|yes| C(Done)\n  B -.->|no| D((Retry))\n  D ==> B\n  style A fill:#f9f,stroke:#333,stroke-width:4px\n" },
        { "sequence", ".mmd", "sequenceDiagram\n  participant A as Alice\n  A->>B: Hi\n  B-->>A: Hello\n  Note over A,B: A note\n  loop Every minute\n    A->>B: Ping\n  end\n" },
        { "class", ".mmd", "classDiagram\n  Animal <|-- Duck\n  Animal : +int age\n  Animal : +isMammal()\n  class Duck{\n    +String beakColor\n    +swim()\n  }\n" },
        { "state", ".mmd", "stateDiagram-v2\n  [*] --> Still\n  Still --> Moving\n  Moving --> Crash\n  Crash --> [*]\n" },
        { "er", ".mmd", "erDiagram\n  CUSTOMER ||--o{ ORDER : places\n  ORDER ||--|{ LINE-ITEM : contains\n  CUSTOMER { string name }\n" },
        { "pie", ".mmd", "pie title Pets\n  \"Dogs\" : 386\n  \"Cats\" : 85\n  \"Rats\" : 15\n" },
        { "gantt", ".mmd", "gantt\n  title Plan\n  dateFormat YYYY-MM-DD\n  section A\n  Task1 :a1, 2026-01-01, 10d\n  Task2 :after a1, 5d\n" },
        { "mindmap", ".mmd", "mindmap\n  root((Root))\n    A\n      B\n    C\n" },
        { "git", ".mmd", "gitGraph\n  commit\n  branch dev\n  commit\n  checkout main\n  merge dev\n" },
        { "packet", ".mmd", "packet-beta\n  0-15: \"Source Port\"\n  16-31: \"Destination Port\"\n" },
        { "themed", ".mmd", "%%{init: {'theme':'dark'}}%%\nflowchart LR\n  A-->B\n" },
        { "puml-sequence", ".puml", "@startuml\nAlice -> Bob: Hello\nBob --> Alice: Hi\n@enduml\n" },
        { "puml-class", ".puml", "@startuml\nclass Foo {\n  +bar : int\n}\nFoo <|-- Baz\n@enduml\n" },
        { "puml-activity", ".puml", "@startuml\nstart\n:Step;\nif (ok?) then (yes)\n  :A;\nelse (no)\n  :B;\nendif\nstop\n@enduml\n" },
        { "puml-use-case", ".puml", "@startuml\nactor User\nUser --> (Login)\n@enduml\n" },
        { "puml-component", ".puml", "@startuml\n[Comp] --> [Other]\nnode N\n@enduml\n" },
        { "puml-state", ".puml", "@startuml\n[*] --> A\nA --> B : go\n@enduml\n" },
        { "vl-bar", ".vl.json", "{\"$schema\":\"https://vega.github.io/schema/vega-lite/v5.json\",\"title\":\"T\",\"data\":{\"values\":[{\"a\":\"A\",\"b\":28,\"c\":\"x\"},{\"a\":\"B\",\"b\":55,\"c\":\"y\"}]},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"},\"color\":{\"field\":\"c\",\"type\":\"nominal\"}}}" },
        { "vl-line", ".vl.json", "{\"data\":{\"values\":[{\"a\":1,\"b\":28},{\"a\":2,\"b\":55},{\"a\":3,\"b\":43}]},\"mark\":{\"type\":\"line\",\"point\":true},\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"quantitative\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}" },
        { "vl-area", ".vl.json", "{\"data\":{\"values\":[{\"a\":1,\"b\":28},{\"a\":2,\"b\":55},{\"a\":3,\"b\":43}]},\"mark\":\"area\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"quantitative\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}" },
        { "vl-arc", ".vl.json", "{\"data\":{\"values\":[{\"a\":\"A\",\"b\":28},{\"a\":\"B\",\"b\":55}]},\"mark\":\"arc\",\"encoding\":{\"theta\":{\"field\":\"b\",\"type\":\"quantitative\"},\"color\":{\"field\":\"a\",\"type\":\"nominal\"}}}" }
    };

    private static PictureRef File(string path) =>
        new(path, null, System.IO.Path.GetExtension(path).ToLowerInvariant(), null, null, null);

    private static PictureRef Text(string text, string extension) => new(null, text, extension, null, null, null);

    private static (int Width, int Height) PixelSize(byte[] source, string extension)
    {
        using var stream = new MemoryStream(source, false);
        using var rendered = CanvasNetViewer.Render(stream, "picture" + extension, new ViewerRenderOptions());
        return (rendered.Surface.Width, rendered.Surface.Height);
    }

    private static string DrawnText(Picture picture) => string.Join('|', picture.Drawing!.Ops.OfType<VectorText>().Select(run => run.Text));

    // ----- SVG files -----

    /// <summary>
    ///     Proves that an SVG file is a drawing with the natural size that its pixel drawing has, the same for the natural
    ///     size and for the placed size, and that it has real text.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_DrawingWithTheNaturalSizeOfThePixels()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", Svg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", null, Style, FontLibrary.Default, out var natural, out _));
        Assert.True(library.TryGetPicture(File("logo.svg"), "doc.md", 216, Style, FontLibrary.Default, out var placed, out var problem), problem?.Message);

        // Assert
        Assert.NotNull(natural.Drawing);
        Assert.Null(natural.Image);
        Assert.Null(natural.FallbackReason);
        Assert.True(natural.IsVector);
        Assert.Equal(PixelSize(System.Text.Encoding.UTF8.GetBytes(Svg), ".svg"), (natural.PixelWidth, natural.PixelHeight));
        Assert.Same(natural.Drawing, placed.Drawing);
        Assert.Equal("Logo", DrawnText(placed));
    }

    /// <summary>
    ///     Proves that an SVG file is a drawing even with no trusted scope: it is read through the scope, and nothing else is
    ///     touched.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_ContainedScope_StillADrawing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("logo.svg", Svg);
        using var contained = Scope.Contained(scratch.Path, [scratch.Path], LinkMode.Within);
        var library = new ImageLibrary(contained, []);

        // Act
        var found = library.TryGetPicture(File("logo.svg"), "doc.md", 200, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
    }

    /// <summary>
    ///     Proves that an SVG picture in the style of the design views that sysml2tools renders (arrowhead and diamond markers,
    ///     a label with the white background filter, and middle-aligned text) is a drawing with no fallback, with the
    ///     markers as clipped shapes and the label as text.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_DesignViewStyle_MarkersAndLabelFilterAreADrawing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("view.svg", FigureWorkspace.DesignViewSvg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("view.svg"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert: a drawing of the natural size, the two heads inside clips, and the label text after its white box
        Assert.True(found, problem?.Message);
        Assert.Null(picture.Image);
        Assert.Empty(picture.FallbackReason ?? string.Empty);
        var drawing = Assert.IsType<VectorDrawing>(picture.Drawing);
        Assert.Equal(2, drawing.Ops.OfType<VectorClipStart>().Count());
        Assert.Equal(2, drawing.Ops.OfType<VectorClipEnd>().Count());
        var ops = drawing.Ops.ToList();
        var label = ops.OfType<VectorText>().Single(text => text.Text.Contains("depend", StringComparison.Ordinal));
        var box = Assert.IsType<VectorPath>(ops[ops.IndexOf(label) - 1]);
        Assert.Equal(new Rgb(255, 255, 255), box.Fill);
    }

    /// <summary>
    ///     Proves that the notes of the pixel drawing (text without its dominant baseline) are not reported for an SVG file that
    ///     is drawn as vectors, because the drawing does not leave that out, and that they are reported when the same text is
    ///     drawn as pixels.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_NotesOfThePixelsOnlyWhenDrawnAsPixels()
    {
        // Arrange: the same middle-aligned text in a picture that is a drawing and in one that is not (a pattern)
        const string Text = "<text x=\"100\" y=\"50\" text-anchor=\"middle\" dominant-baseline=\"middle\" font-size=\"12\">Middle</text>";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("vector.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">{Text}</svg>");
        scratch.WriteText("pixels.svg", $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><pattern id=\"g\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/>{Text}</svg>");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        Assert.True(library.TryGetPicture(File("vector.svg"), "doc.md", 200, Style, FontLibrary.Default, out var vector, out _));
        Assert.True(library.TryGetPicture(File("pixels.svg"), "doc.md", 200, Style, FontLibrary.Default, out var pixels, out _));

        // Assert
        Assert.NotNull(vector.Drawing);
        Assert.Empty(vector.Notes);
        Assert.Null(pixels.Drawing);
        Assert.Contains(pixels.Notes, note => note.Contains("dominant-baseline", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a marker that uses itself is refused by the translator and is an error of the source as CanvasNet says
    ///     (it refuses the SVG too), so that the picture is not drawn and the error is reported, never an endless drawing.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_MarkerThatUsesItself_IsAnErrorOfTheSource()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("loop.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><defs><marker id=\"m\" markerWidth=\"5\" markerHeight=\"5\"><path d=\"M0 0 L5 5\" stroke=\"#000\" marker-end=\"url(#m)\"/></marker></defs><path d=\"M 10 10 L 100 50\" stroke=\"#000\" marker-end=\"url(#m)\"/></svg>");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(File("loop.svg"), "doc.md", 300, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.NotNull(problem);
        Assert.Contains("marker", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that an SVG that cannot be drawn as vectors is drawn as pixels, with the reason, and that its size is the
    ///     same as the drawing would have had.
    /// </summary>
    [Theory]
    [InlineData("<defs><pattern id=\"g\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/>", "pattern")]
    [InlineData("<rect width=\"200\" height=\"100\" fill=\"#ccc\"/><image href=\"missing.png\" width=\"10\" height=\"10\"/>", "image")]
    [InlineData("<rect width=\"200\" height=\"100\" fill=\"#ccc\"/><text x=\"5\" y=\"30\">\u65E5\u672C\u8A9E</text>", "U+65E5")]
    [InlineData("<rect width=\"200\" height=\"100\" fill=\"#ccc\" filter=\"url(#f)\"/>", "filter")]
    [InlineData("<path d=\"M 10 10 L 100 50\" stroke=\"#000\" marker-end=\"url(#nope)\"/>", "marker 'nope'")]
    public void ImageLibrary_TryGetPicture_SvgFile_UnsupportedFeature_PixelsWithTheReason(string body, string expected)
    {
        // Arrange
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">{body}</svg>";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("pic.svg", svg);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        Assert.True(library.TryGetPicture(File("pic.svg"), "doc.md", null, Style, FontLibrary.Default, out var natural, out _));
        var found = library.TryGetPicture(File("pic.svg"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert: pixels at the placed width (300 points at 300 dpi), and the natural size that a drawing would have had, which is
        // all that the picture asked for without a width holds
        Assert.True(found, problem?.Message);
        Assert.Null(picture.Drawing);
        Assert.NotNull(picture.Image);
        Assert.Contains(expected, picture.FallbackReason, StringComparison.Ordinal);
        Assert.Null(natural.Image);
        Assert.Equal((200, 100), (natural.PixelWidth, natural.PixelHeight));
        Assert.Equal((200, 100), (picture.PixelWidth, picture.PixelHeight));
        Assert.Equal((1250, 625), (picture.Image.Width, picture.Image.Height));
    }

    /// <summary>
    ///     Proves that a drawing with more operations than the limit is drawn as pixels with a reason (the SVG comes from an
    ///     export that is not limited by CanvasNet, which itself refuses an SVG file with more than 100000 elements).
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_TooManyOperations_PixelsWithTheReason()
    {
        // Arrange: one rectangle more than the limit allows
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">" + string.Concat(Enumerable.Repeat("<rect x=\"1\" y=\"1\" width=\"1\" height=\"1\"/>", ImageLibrary.MaxVectorOperations + 1)) + "</svg>";
        var library = new ImageLibrary(null, [], null, (_, _, _) => new ViewerSvg(svg, 200, 100, "svg", []));

        // Act
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Null(picture.Drawing);
        Assert.Contains("too many operations", picture.FallbackReason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SVG file that is not SVG is a problem with the same code as before (not decodable), a missing file is
    ///     not found, and neither is a fallback.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_CorruptOrMissing_ProblemsAsBefore()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("corrupt.svg", "this is not svg at all");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var corrupt = library.TryGetPicture(File("corrupt.svg"), "doc.md", null, Style, FontLibrary.Default, out _, out var corruptProblem);
        var missing = library.TryGetPicture(File("gone.svg"), "doc.md", null, Style, FontLibrary.Default, out _, out var missingProblem);

        // Assert
        Assert.False(corrupt);
        Assert.Equal(DiagnosticCodes.ImageNotDecodable, corruptProblem.Code);
        Assert.False(missing);
        Assert.Equal(DiagnosticCodes.ImageNotFound, missingProblem.Code);
    }

    /// <summary>
    ///     Proves that a hostile SVG file (a document type declaration with entities, deep nesting, huge numbers) never throws:
    ///     it is a problem, a drawing, or pixels.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgFile_Hostile_NeverThrows()
    {
        // Arrange
        var bomb = "<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;\">]><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\"><text x=\"0\" y=\"10\">&b;</text></svg>";
        var nested = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">" + string.Concat(Enumerable.Repeat("<g>", 5000)) + string.Concat(Enumerable.Repeat("</g>", 5000)) + "</svg>";
        var huge = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\" viewBox=\"0 0 200 100\"><rect width=\"1e308\" height=\"1e308\"/><path d=\"M0 0 L1e400 1e400\"/></svg>";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("bomb.svg", bomb);
        scratch.WriteText("nested.svg", nested);
        scratch.WriteText("huge.svg", huge);
        var library = new ImageLibrary(scratch.Scope, []);

        // Act / Assert: each is answered (true or false), and when it is true it has a drawing or a pixel image
        foreach (var name in new[] { "bomb.svg", "nested.svg", "huge.svg" })
        {
            var found = library.TryGetPicture(File(name), "doc.md", 200, Style, FontLibrary.Default, out var picture, out var problem);
            Assert.True(found ? picture.Drawing is not null || picture.Image is not null : !string.IsNullOrEmpty(problem.Message), name);
        }
    }

    // ----- the natural size that the width and height of an SVG declare -----

    private const string UnevenSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" fill=\"#eef\" stroke=\"#336\" stroke-width=\"4\"/><circle cx=\"50\" cy=\"50\" r=\"25\" fill=\"none\" stroke=\"#933\" stroke-width=\"3\"/></svg>";

    private static string Root(string attributes) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" {attributes}><rect width=\"50\" height=\"50\" fill=\"#336\" stroke=\"#933\" stroke-width=\"2\"/></svg>";

    private static Picture Draw(string svg, IReadOnlyList<KeyValuePair<string, string>>? options = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);
        var found = library.TryGetPicture(new PictureRef(null, svg, ".svg", null, null, null, null, options), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);
        Assert.True(found, problem?.Message);
        return picture;
    }

    /// <summary>
    ///     Proves that the file of the issue (300 by 100 over a 100 by 100 view box with <c>preserveAspectRatio="none"</c>) is
    ///     a drawing of 300 by 100 at its natural size, with the square stretched to a rectangle and the strokes under the scale of
    ///     (3, 1), as a browser draws it, although CanvasNet reports the size of the view box.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgWithWidthAndHeightOfOtherProportions_NaturalSizeIsTheDeclaredOne()
    {
        // Act
        var picture = Draw(UnevenSvg);

        // Assert
        Assert.Equal((300, 100), (picture.PixelWidth, picture.PixelHeight));
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.FallbackReason);
        Assert.Equal((300.0, 100.0), (picture.Drawing.Width, picture.Drawing.Height));
        var paths = picture.Drawing.Ops.OfType<VectorPath>().ToList();
        Assert.Equal(3, paths.Count);
        Assert.Equal([30.0, 10, 270, 10, 270, 90, 30, 90], paths[0].Coordinates);
        Assert.Equal(2, paths.Count(path => path.Transform is { A: 3, B: 0, C: 0, D: 1, E: 0, F: 0 }));
    }

    /// <summary>
    ///     Proves that the units of the width and height count: <c>pt</c>, <c>mm</c>, and <c>in</c> are worked out at 96 per
    ///     inch, and an unusual one that gives another proportion is what makes the size.
    /// </summary>
    /// <param name="attributes">The attributes of the root element.</param>
    /// <param name="width">The expected width.</param>
    /// <param name="height">The expected height.</param>
    [Theory]
    [InlineData("width=\"300px\" height=\"100px\" viewBox=\"0 0 100 100\"", 300, 100)]
    [InlineData("width=\"225pt\" height=\"75pt\" viewBox=\"0 0 100 100\"", 300, 100)]
    [InlineData("width=\"3in\" height=\"1in\" viewBox=\"0 0 100 100\"", 288, 96)]
    [InlineData("width=\"30mm\" height=\"10mm\" viewBox=\"0 0 100 100\"", 113, 38)]
    [InlineData("width=\"3cm\" height=\"1cm\" viewBox=\"0 0 100 100\"", 113, 38)]
    [InlineData("width=\"18pc\" height=\"6pc\" viewBox=\"0 0 100 100\"", 288, 96)]
    [InlineData("width=\"2.6\" height=\"1\" viewBox=\"0 0 100 100\"", 3, 1)]
    public void ImageLibrary_TryGetPicture_SvgWithWidthAndHeightInAUnit_NaturalSizeIsInPixels(string attributes, int width, int height)
    {
        // Act
        var picture = Draw(Root(attributes));

        // Assert
        Assert.Equal((width, height), (picture.PixelWidth, picture.PixelHeight));
        Assert.Equal((double)width, picture.Drawing!.Width);
    }

    /// <summary>
    ///     Proves that every other SVG keeps the size that CanvasNet gives: a width alone, a percentage, a relative unit, a
    ///     missing viewBox, the same proportions as the viewBox (whatever the size), and a width or height that is not a
    ///     positive number.
    /// </summary>
    /// <param name="attributes">The attributes of the root element.</param>
    /// <param name="width">The expected width.</param>
    /// <param name="height">The expected height.</param>
    [Theory]
    [InlineData("width=\"300\" viewBox=\"0 0 100 100\"", 100, 100)]
    [InlineData("height=\"300\" viewBox=\"0 0 100 50\"", 100, 50)]
    [InlineData("width=\"50%\" height=\"100\" viewBox=\"0 0 100 100\"", 100, 100)]
    [InlineData("width=\"300\" height=\"10em\" viewBox=\"0 0 100 100\"", 100, 100)]
    [InlineData("width=\"300\" height=\"100\"", 300, 100)]
    [InlineData("width=\"200\" height=\"100\" viewBox=\"0 0 100 50\"", 100, 50)]
    [InlineData("width=\"0\" height=\"100\" viewBox=\"0 0 100 100\"", 100, 100)]
    [InlineData("width=\"-5\" height=\"100\" viewBox=\"0 0 100 100\"", 100, 100)]
    [InlineData("width=\"auto\" height=\"100\" viewBox=\"0 0 100 100\"", 100, 100)]
    [InlineData("viewBox=\"0 0 100 40\"", 100, 40)]
    public void ImageLibrary_TryGetPicture_SvgWithoutBothAbsoluteSizesOfOtherProportions_NaturalSizeIsWhatCanvasNetGives(string attributes, int width, int height)
    {
        // Act
        var picture = Draw(Root(attributes));

        // Assert
        Assert.Equal((width, height), (picture.PixelWidth, picture.PixelHeight));
        Assert.Equal(((double)width, (double)height), (picture.Drawing!.Width, picture.Drawing.Height));
    }

    /// <summary>
    ///     Proves that a <c>size</c> or <c>scale</c> option decides the size, as it did: the picture is not the size that its
    ///     width and height declare.
    /// </summary>
    /// <param name="name">The option.</param>
    /// <param name="value">The value of the option.</param>
    /// <param name="width">The expected width.</param>
    /// <param name="height">The expected height.</param>
    [Theory]
    [InlineData("size", "300x100", 300, 100)]
    [InlineData("size", "50x50", 50, 50)]
    [InlineData("scale", "2", 200, 200)]
    public void ImageLibrary_TryGetPicture_SvgWithWidthAndHeightAndASizingOption_TheOptionDecidesTheSize(string name, string value, int width, int height)
    {
        // Act
        var picture = Draw(UnevenSvg, [new KeyValuePair<string, string>(name, value)]);

        // Assert
        Assert.Equal((width, height), (picture.PixelWidth, picture.PixelHeight));
        Assert.NotNull(picture.Drawing);
        Assert.Equal((double)width, picture.Drawing.Width);
    }

    /// <summary>
    ///     Proves that the size that is declared is the size of the picture that is drawn as pixels too: a picture that the
    ///     translator cannot draw (a pattern) has the declared natural size, and its pixels have the proportions of it.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_SvgWithDeclaredSizeDrawnAsPixels_KeepsTheDeclaredNaturalSize()
    {
        // Arrange
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"300\" height=\"100\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"><defs><pattern id=\"p\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"100\" height=\"100\" fill=\"url(#p)\"/></svg>";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(new PictureRef(null, svg, ".svg", null, null, null), "doc.md", 150, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Null(picture.Drawing);
        Assert.NotNull(picture.FallbackReason);
        Assert.Equal((300, 100), (picture.PixelWidth, picture.PixelHeight));
        Assert.NotNull(picture.Image);
        Assert.Equal(3.0, (double)picture.Image.Width / picture.Image.Height, 1);
    }

    // ----- diagrams through the export -----

    /// <summary>
    ///     Proves that every kind of diagram that CanvasNet draws is a drawing (no fallback) through a trusted scope, with
    ///     text, and with exactly the natural size that its pixel drawing has.
    /// </summary>
    [Theory]
    [MemberData(nameof(Corpus))]
    public void ImageLibrary_TryGetPicture_DiagramCorpus_TrustedScope_DrawingWithTheNaturalSizeOfThePixels(string name, string extension, string source)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(Text(source, extension), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, $"{name}: {problem?.Message}");
        Assert.True(picture.Drawing is not null, $"{name}: {picture.FallbackReason}");
        Assert.Null(picture.FallbackReason);
        Assert.NotEmpty(picture.Drawing.Ops.OfType<VectorText>());
        Assert.NotEmpty(picture.Drawing.Ops.OfType<VectorPath>());
        Assert.Equal(PixelSize(System.Text.Encoding.UTF8.GetBytes(source), extension), (picture.PixelWidth, picture.PixelHeight));
        Assert.Equal((double)picture.PixelWidth, picture.Drawing.Width);
    }

    /// <summary>
    ///     Proves that the labels of a Mermaid diagram are the text of the drawing.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Mermaid_LabelsAreText()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        var labels = picture.Drawing!.Ops.OfType<VectorText>().Select(run => run.Text).ToList();
        Assert.All(["Start", "Check", "Done", "Retry", "yes", "no"], label => Assert.Contains(label, labels));
    }

    /// <summary>
    ///     Proves that the font family of a diagram is the same font for CanvasNet, which measures the labels to size the
    ///     nodes, and for PrintMark, which draws them: a diagram in Noto Sans is laid out wider than the same diagram in
    ///     Liberation Sans (the two fonts have different widths), and its labels are drawn with the real Noto Sans, so a
    ///     label fits the node that CanvasNet sized for it.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Mermaid_NotoSansIsMeasuredAndDrawnAsNotoSans()
    {
        // Arrange: the same flowchart in two font families
        const string body = "flowchart LR\n  A[Hello wide world label] --> B[Another label here]\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var noto = library.TryGetPicture(Text("%%{init: {'themeVariables': {'fontFamily': 'Noto Sans'}}}%%\n" + body, ".mmd"), "noto.md", null, Style, FontLibrary.Default, out var notoPicture, out var notoProblem);
        var liberation = library.TryGetPicture(Text("%%{init: {'themeVariables': {'fontFamily': 'Liberation Sans'}}}%%\n" + body, ".mmd"), "lib.md", null, Style, FontLibrary.Default, out var liberationPicture, out var liberationProblem);

        // Assert: both are vector drawings, the Noto Sans one is wider, and each draws its labels with its own family
        Assert.True(noto, notoProblem?.Message);
        Assert.True(liberation, liberationProblem?.Message);
        var notoLabels = notoPicture.Drawing!.Ops.OfType<VectorText>().Where(run => run.Text.Contains("label", StringComparison.Ordinal)).ToList();
        var liberationLabels = liberationPicture.Drawing!.Ops.OfType<VectorText>().Where(run => run.Text.Contains("label", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, notoLabels.Count);
        Assert.All(notoLabels, run => Assert.Equal("Noto Sans", run.Face.Source!.Family));
        Assert.All(liberationLabels, run => Assert.Equal("Liberation Sans", run.Face.Source!.Family));
        Assert.True(notoPicture.Drawing.Width > liberationPicture.Drawing.Width);
    }

    /// <summary>
    ///     Proves that a diagram of a library with no scope is a drawing (paths and text, no image) with no fallback reason: the
    ///     private scratch folder of the export is open whatever the scope.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_NoScope_IsADrawing()
    {
        // Act
        var found = ImageLibrary.None.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.Image);
        Assert.True(picture.IsVector);
        Assert.Null(picture.FallbackReason);
        Assert.NotEmpty(DrawnText(picture));
    }

    /// <summary>
    ///     Proves that a contained scope (within and block) draws a diagram as a drawing as well, with no fallback reason: the
    ///     scope is neither asked nor widened for the scratch folder of the tool.
    /// </summary>
    /// <param name="mode">The link mode of the contained scope.</param>
    [Theory]
    [InlineData(LinkMode.Within)]
    [InlineData(LinkMode.Block)]
    public void ImageLibrary_TryGetPicture_Diagram_ContainedScope_IsADrawing(LinkMode mode)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var contained = Scope.Contained(scratch.Path, [scratch.Path], mode);
        var library = new ImageLibrary(contained, []);

        // Act
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.FallbackReason);
    }

    /// <summary>
    ///     Proves that a renderer that fails in some way other than a mistake in the diagram (an I/O error of its own) is a
    ///     problem with the diagram code, never an exception and never a retry that would fail the same way.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_RendererFailure_IsAProblemNotAnException()
    {
        // Arrange
        var calls = 0;
        var library = new ImageLibrary(null, [], null, (_, _, _) =>
        {
            calls++;
            throw new IOException("the renderer failed");
        });

        // Act
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
        Assert.Contains("the renderer failed", problem.Message, StringComparison.Ordinal);
        Assert.Equal(1, calls);
    }

    /// <summary>
    ///     Proves that a mistake in the diagram that the renderer reports is a problem (not a fallback) and that the pixel route
    ///     is not tried, because it would fail the same way.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_RendererSourceError_ProblemWithoutPixelAttempt()
    {
        // Arrange
        var calls = 0;
        var library = new ImageLibrary(null, [], null, (_, _, _) =>
        {
            calls++;
            throw new ViewerException("mermaid-error", "broken", "fix it");
        });

        // Act: this text is a valid diagram, so a pixel attempt would succeed
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out _, out var problem);

        // Assert
        Assert.False(found);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
        Assert.Equal("The diagram cannot be drawn: broken fix it", problem.Message);
        Assert.Equal(1, calls);
    }

    /// <summary>
    ///     Proves that an export whose SVG cannot be drawn as vectors (a pattern, a character outside the fonts) falls back
    ///     to pixels of the diagram with the reason.
    /// </summary>
    [Theory]
    [InlineData("<defs><pattern id=\"g\" width=\"4\" height=\"4\" patternUnits=\"userSpaceOnUse\"><rect width=\"2\" height=\"2\"/></pattern></defs><rect width=\"100\" height=\"50\" fill=\"url(#g)\"/>", "pattern")]
    [InlineData("<text x=\"1\" y=\"10\">\u65E5</text>", "U+65E5")]
    public void ImageLibrary_TryGetPicture_Diagram_ExportedSvgNotDrawable_PixelsWithTheReason(string body, string expected)
    {
        // Arrange
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" viewBox=\"0 0 100 50\">{body}</svg>";
        var library = new ImageLibrary(null, [], null, (_, _, _) => new ViewerSvg(svg, 100, 50, "svg", []));

        // Act
        var found = library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.Null(picture.Drawing);
        Assert.Contains(expected, picture.FallbackReason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same diagram text is exported once however many times and from however many Markdown files it is
    ///     asked for.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_SameTextTwice_ExportedOnce()
    {
        // Arrange
        var calls = 0;
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"50\" viewBox=\"0 0 100 50\"><rect width=\"10\" height=\"10\"/></svg>";
        var library = new ImageLibrary(null, [], null, (_, _, _) =>
        {
            calls++;
            return new ViewerSvg(svg, 100, 50, "svg", []);
        });

        // Act
        Assert.True(library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", null, Style, FontLibrary.Default, out var natural, out _));
        Assert.True(library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out var placed, out _));
        Assert.True(library.TryGetPicture(Text(Flowchart, ".mmd"), "other.md", 300, Style, FontLibrary.Default, out var other, out _));

        // Assert
        Assert.Equal(1, calls);
        Assert.Same(natural.Drawing, placed.Drawing);
        Assert.Same(natural.Drawing, other.Drawing);
    }

    /// <summary>
    ///     Proves that a MathML equation, which CanvasNet gives as SVG, is a vector drawing with text that can be selected
    ///     (not pixels), through the same route as the diagrams, and that no reason is reported for it.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_MathMl_VectorDrawingWithoutReason()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var library = new ImageLibrary(scratch.Scope, []);

        // Act
        var found = library.TryGetPicture(Text("<math display=\"block\"><mfrac><mi>a</mi><mi>b</mi></mfrac></math>", ".mml"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem);

        // Assert
        Assert.True(found, problem?.Message);
        Assert.NotNull(picture.Drawing);
        Assert.Null(picture.Image);
        Assert.Null(picture.FallbackReason);
    }

    /// <summary>
    ///     Proves that a mistake in a diagram through the export is the same problem (code and message) as through the pixel
    ///     route, and that the message names no scratch folder.
    /// </summary>
    [Theory]
    [MemberData(nameof(BadDiagrams))]
    public void ImageLibrary_TryGetPicture_Diagram_Mistake_SameProblemAsThePixelRouteNoScratchPath(string source, string extension)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var trusted = new ImageLibrary(scratch.Scope, []);

        // Act
        var viaExport = trusted.TryGetPicture(Text(source, extension), "doc.md", null, Style, FontLibrary.Default, out _, out var exportProblem);
        var viaPixels = ImageLibrary.None.TryGetPicture(Text(source, extension), "doc.md", null, Style, FontLibrary.Default, out _, out var pixelProblem);

        // Assert
        Assert.False(viaExport);
        Assert.False(viaPixels);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, exportProblem.Code);
        Assert.Equal(pixelProblem.Code, exportProblem.Code);
        Assert.Equal(pixelProblem.Message, exportProblem.Message);
        Assert.DoesNotContain("pm_vec_", exportProblem.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(scratch.Path, exportProblem.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ----- the export itself -----

    /// <summary>
    ///     Proves that the renderer gives SVG text with real text and paths and no image, the natural size of the pixels, and
    ///     no file or folder of its own: it is given only a resolver that refuses everything.
    /// </summary>
    [Fact]
    public void PictureRenderer_Vector_Diagram_SvgWithTextAndPathsAndTheNaturalSize()
    {
        // Arrange
        var source = System.Text.Encoding.UTF8.GetBytes(Flowchart);
        using var stream = new MemoryStream(source, false);

        // Act
        var result = PictureRenderer.Vector(stream, ContentLocation.Parse("picture.mmd"), PictureRenderer.Options(NoResources.Instance, 0));

        // Assert
        Assert.Contains("<text", result.Text, StringComparison.Ordinal);
        Assert.Contains("<path", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("<image", result.Text, StringComparison.Ordinal);
        Assert.Equal(PixelSize(source, ".mmd"), (result.Width, result.Height));
    }

    /// <summary>
    ///     Proves that the renderer gives the same text every time, and from several threads at once.
    /// </summary>
    [Fact]
    public void PictureRenderer_Vector_SameSourceTwiceAndInParallel_SameText()
    {
        // Arrange
        var source = System.Text.Encoding.UTF8.GetBytes(Flowchart);
        string Render()
        {
            using var stream = new MemoryStream(source, false);
            return PictureRenderer.Vector(stream, ContentLocation.Parse("picture.mmd"), PictureRenderer.Options(NoResources.Instance, 0)).Text;
        }

        // Act
        var first = Render();
        var second = Render();
        var parallel = new string[8];
        Parallel.For(0, parallel.Length, i => parallel[i] = Render());

        // Assert
        Assert.Equal(first, second);
        Assert.All(parallel, text => Assert.Equal(first, text));
    }

    /// <summary>
    ///     Proves that the options of every render give CanvasNet the resolver and nothing else to read with: no folder and
    ///     the default file access, which CanvasNet refuses to combine with a resolver, so a picture can only read what the
    ///     resolver gives.
    /// </summary>
    /// <param name="width">The pixel width to draw at, or 0 for the natural size.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(640)]
    public void PictureRenderer_Options_GiveTheResolverAndNoFolderOrFileAccessPolicy(int width)
    {
        // Arrange
        var resolver = new MemoryResources();

        // Act
        var options = PictureRenderer.Options(resolver, width);

        // Assert
        Assert.Same(resolver, options.Resources);
        Assert.Null(options.Folder);
        Assert.Equal(new ViewerRenderOptions().FileAccess.Name, options.FileAccess.Name);
        Assert.Equal(width > 0 ? width : (int?)null, options.Width);
    }

    /// <summary>
    ///     Proves that a diagram with a mistake is a source problem with a location and no folder of the machine in the message.
    /// </summary>
    [Fact]
    public void PictureRenderer_ProblemOf_MistakeInTheDiagram_ProblemWithLocation()
    {
        // Arrange
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("this is not ( a diagram\n"), false);
        ViewerException? thrown = null;

        // Act
        try
        {
            PictureRenderer.Vector(stream, ContentLocation.Parse("docs/picture.mmd"), PictureRenderer.Options(NoResources.Instance, 0));
        }
        catch (ViewerException ex)
        {
            thrown = ex;
        }

        // Assert
        Assert.NotNull(thrown);
        var problem = PictureRenderer.ProblemOf(thrown, true);
        Assert.Equal(DiagnosticCodes.DiagramRenderFailed, problem.Code);
        Assert.Contains("picture.mmd", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a library draws a diagram the same under every scope: none, a contained scope (within and block), and
    ///     a trusted one give the same drawing, because it is drawn in memory and the scope is never
    ///     consulted for a diagram that names no file.
    /// </summary>
    [Fact]
    public void ImageLibrary_TryGetPicture_Diagram_EveryScope_SameDrawing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        using var within = Scope.Contained(scratch.Path, [scratch.Path], LinkMode.Within);
        using var block = Scope.Contained(scratch.Path, [scratch.Path], LinkMode.Block);
        var libraries = new[] { new ImageLibrary(null, []), new ImageLibrary(within, []), new ImageLibrary(block, []), new ImageLibrary(scratch.Scope, []) };

        // Act
        var pictures = libraries.Select(library =>
        {
            Assert.True(library.TryGetPicture(Text(Flowchart, ".mmd"), "doc.md", 300, Style, FontLibrary.Default, out var picture, out var problem), problem?.Message);
            return picture;
        }).ToList();

        // Assert
        Assert.All(pictures, picture =>
        {
            Assert.NotNull(picture.Drawing);
            Assert.Null(picture.FallbackReason);
            Assert.Equal((pictures[0].PixelWidth, pictures[0].PixelHeight), (picture.PixelWidth, picture.PixelHeight));
            Assert.Equal(DrawnText(pictures[0]), DrawnText(picture));
        });
    }
}
