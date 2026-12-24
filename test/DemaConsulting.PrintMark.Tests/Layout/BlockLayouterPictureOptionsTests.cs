using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the place that a picture takes when its author gave it a <c>scale</c> or a <c>size</c>: a figure is placed at
///     its natural size, which the options change, and a picture in a line of text is as high as the line unless the options
///     give it a size of its own. They run under every kind of file scope that the image library can have.
/// </summary>
public class BlockLayouterPictureOptionsTests
{
    private static readonly Theme Default = LayoutTestSupport.DefaultTheme();

    private static readonly double LineHeight = Default.Body.Text.LineHeight * Default.Body.Text.Size;

    /// <summary>
    ///     Gets each kind of scope that provides the files.
    /// </summary>
    public static TheoryData<string> Scopes => new() { "trusted", "contained", "block" };

    private static List<RowImage> Place(FigureWorkspace workspace, string markdown, out BlockLayouter layouter)
    {
        layouter = new BlockLayouter(Default, FontLibrary.Default, workspace.Library);
        return [.. layouter.Layout(FigureWorkspace.Parse(markdown).Document).SelectMany(row => row.Items).OfType<RowImage>()];
    }

    /// <summary>
    ///     Proves that a figure is placed at the natural size that <c>scale</c> gives (a PNG file of 40 by 20 pixels is 30 by 15
    ///     points, and twice that with a scale of 2), the same as the diagram that CanvasNet draws at the scaled size, and that
    ///     nothing is reported.
    /// </summary>
    /// <param name="scope">The kind of scope of the image library: <c>trusted</c>, <c>contained</c>, or <c>block</c>.</param>
    [Theory]
    [MemberData(nameof(Scopes))]
    public void BlockLayouter_Layout_FigureWithScale_IsPlacedAtTheScaledNaturalSize(string scope)
    {
        // Arrange
        using var workspace = new FigureWorkspace(Enum.Parse<WorkspaceScope>(scope, true));
        workspace.Write("pic.png", TestImages.Png(40, 20));
        workspace.WriteText("d.mmd", "graph LR; A-->B");

        // Act
        var plain = Assert.Single(Place(workspace, "![x](pic.png)\n", out var plainLayouter));
        var twice = Assert.Single(Place(workspace, "![x](pic.png){scale=2}\n", out var twiceLayouter));
        var diagram = Assert.Single(Place(workspace, "![x](d.mmd)\n", out _));
        var half = Assert.Single(Place(workspace, "![x](d.mmd){scale=0.5}\n", out var halfLayouter));

        // Assert
        Assert.Equal((30d, 15d), (plain.Width, plain.Height));
        Assert.Equal((60d, 30d), (twice.Width, twice.Height));
        Assert.InRange(half.Width, (diagram.Width / 2) - 1, (diagram.Width / 2) + 1);
        Assert.InRange(half.Height, (diagram.Height / 2) - 1, (diagram.Height / 2) + 1);
        Assert.Empty(plainLayouter.Diagnostics);
        Assert.Empty(twiceLayouter.Diagnostics);
        Assert.Empty(halfLayouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a figure with <c>size=200x100</c> is placed at 200 by 100 pixels (150 by 75 points), and that the width
    ///     the author asks for still wins over the natural size that the options give.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_FigureWithSize_IsPlacedAtThatSize()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.WriteText("d.mmd", "graph LR; A-->B");

        // Act
        var sized = Assert.Single(Place(workspace, "![x](d.mmd){size=200x100}\n", out _));
        var asked = Assert.Single(Place(workspace, "![x](d.mmd){size=200x100 width=75pt}\n", out _));

        // Assert
        Assert.Equal((150d, 75d), (sized.Width, sized.Height));
        Assert.Equal(75d, asked.Width, 6);
    }

    /// <summary>
    ///     Proves that a picture in a line of text with <c>scale</c> or <c>size</c> is placed at the size that they give, and
    ///     not as high as the line, and that without them it is as high as the line.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_InlineImageWithScaleOrSize_KeepsItsOwnSize()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var line = Assert.Single(Place(workspace, "Before ![x](pic.png) after.\n", out _));
        var scaled = Assert.Single(Place(workspace, "Before ![x](pic.png){scale=2} after.\n", out _));
        var sized = Assert.Single(Place(workspace, "Before ![x](pic.png){size=80x40} after.\n", out var layouter));

        // Assert
        Assert.Equal(LineHeight, line.Height, 6);
        Assert.Equal((60d, 30d), (scaled.Width, scaled.Height));
        Assert.Equal((60d, 30d), (sized.Width, sized.Height));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that a parameter that a picture does not use is reported once for the figure as PM0044 with the line of the
    ///     figure, in a figure and in a line of text, and that the picture is still placed.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_ParameterThatThePictureDoesNotUse_IsPM0044WithTheLine()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("pic.png", TestImages.Png(40, 20));

        // Act
        var figure = Place(workspace, "Text\n\n![x](pic.png){theme=dark}\n", out var figureLayouter);
        var inline = Place(workspace, "Text ![x](pic.png){theme=dark} text\n", out var inlineLayouter);

        // Assert
        Assert.Single(figure);
        Assert.Single(inline);
        var problem = Assert.Single(figureLayouter.Diagnostics);
        Assert.Equal((DiagnosticCodes.PictureOptionIgnored, DiagnosticSeverity.Warning, 3), (problem.Code, problem.Severity, problem.Line));
        Assert.Contains("'theme'", problem.Message, StringComparison.Ordinal);
        Assert.Contains("pic.png", problem.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.PictureOptionIgnored, Assert.Single(inlineLayouter.Diagnostics).Code);
    }
}
