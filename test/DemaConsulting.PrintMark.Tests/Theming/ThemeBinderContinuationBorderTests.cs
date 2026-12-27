using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the keys <c>continuation-border</c> and <c>continuation-title-position</c> of a signatories layer as
///     <see cref="ThemeBinder"/> reads them: a layer that does not set them (the border of the layer, the title inside the
///     box, so that an existing theme reads as before), <c>none</c>, a map with its own color and width, the defaults of the
///     map, the shapes and values that are the project file problem PM0012 with their line (the key ignored), an unknown key
///     inside the map, the inheritance through a template that inherits another, and the effective border that the layer
///     gives its continuation pages.
/// </summary>
public class ThemeBinderContinuationBorderTests
{
    private static SignatoriesLayer Bind(string layerKeys, List<Diagnostic>? diagnostics = null)
    {
        var theme = TableTestSupport.BindTheme(
            "page-templates:\n  cover:\n    layers:\n      - {id: sign, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, border: {color: \"#cc0000\", width: 2}"
            + (layerKeys.Length == 0 ? string.Empty : ", " + layerKeys) + "}\n",
            out var found);
        diagnostics?.AddRange(found);
        return theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single();
    }

    /// <summary>
    ///     Proves that a layer that sets neither key reads as before: no border of its own for the continuation pages (so the
    ///     border of the layer is used), the title inside the box.
    /// </summary>
    [Fact]
    public void ThemeBinder_ContinuationBorder_NotSet_InheritsTheBorderAndPutsTheTitleInside()
    {
        // Arrange / Act
        var diagnostics = new List<Diagnostic>();
        var layer = Bind(string.Empty, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(layer.ContinuationBorder);
        Assert.Equal(ContinuationTitlePosition.Inside, layer.ContinuationTitlePosition);
        Assert.Equal((new Rgb(204, 0, 0), 2), PageLayerPainter.ContinuationBorderOf(layer));
    }

    /// <summary>
    ///     Proves that <c>none</c> turns the border of the continuation pages off, whatever the border of the layer is.
    /// </summary>
    [Fact]
    public void ThemeBinder_ContinuationBorder_None_TurnsTheBorderOff()
    {
        // Arrange / Act
        var diagnostics = new List<Diagnostic>();
        var layer = Bind("continuation-border: none", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.NotNull(layer.ContinuationBorder);
        Assert.Null(layer.ContinuationBorder.Color);
        Assert.Null(PageLayerPainter.ContinuationBorderOf(layer));
        Assert.Equal(new Rgb(204, 0, 0), layer.BorderColor);
    }

    /// <summary>
    ///     Proves that a map gives its own color and width, that a missing width is 0.75 points and a missing color is grey (as
    ///     for <c>border</c>), that a width of zero is no border, and that it is read whatever the border of the layer is.
    /// </summary>
    [Fact]
    public void ThemeBinder_ContinuationBorder_Map_GivesItsOwnColorAndWidth()
    {
        // Arrange / Act
        var diagnostics = new List<Diagnostic>();
        var own = Bind("continuation-border: {color: \"#0000cc\", width: 0.5}", diagnostics);
        var colorOnly = Bind("continuation-border: {color: \"#0000cc\"}", diagnostics);
        var widthOnly = Bind("continuation-border: {width: 3}", diagnostics);
        var zero = Bind("continuation-border: {color: \"#0000cc\", width: 0}", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((new Rgb(0, 0, 204), 0.5), PageLayerPainter.ContinuationBorderOf(own));
        Assert.Equal((new Rgb(0, 0, 204), 0.75), PageLayerPainter.ContinuationBorderOf(colorOnly));
        Assert.Equal(3, PageLayerPainter.ContinuationBorderOf(widthOnly)!.Value.Width);
        Assert.NotNull(PageLayerPainter.ContinuationBorderOf(widthOnly));
        Assert.Null(PageLayerPainter.ContinuationBorderOf(zero));
        Assert.Equal(2, own.BorderWidth);
    }

    /// <summary>
    ///     Proves that a layer with no border gives no border to its continuation pages unless <c>continuation-border</c> does.
    /// </summary>
    [Fact]
    public void ThemeBinder_ContinuationBorder_LayerWithoutBorder_HasNoneUnlessGiven()
    {
        // Arrange / Act
        var theme = TableTestSupport.BindTheme(
            "page-templates:\n  cover:\n    layers:\n      - {id: a, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}}\n      - {id: b, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, continuation-border: {color: \"#0000cc\"}}\n",
            out var diagnostics);
        var layers = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().ToList();

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(PageLayerPainter.ContinuationBorderOf(layers[0]));
        Assert.NotNull(PageLayerPainter.ContinuationBorderOf(layers[1]));
    }

    /// <summary>
    ///     Proves that a value that is not <c>none</c> or a map is the project file problem PM0012 at the line of the key and
    ///     leaves the border of the layer for the continuation pages, and that a key inside the map that does not exist is
    ///     reported at its line.
    /// </summary>
    /// <param name="value">The value of the key.</param>
    /// <param name="message">What the message says.</param>
    [Theory]
    [InlineData("5", "'continuation-border'")]
    [InlineData("[red]", "'continuation-border'")]
    [InlineData("{shade: red}", "shade")]
    public void ThemeBinder_ContinuationBorder_WrongShape_IsReportedWithItsLine(string value, string message)
    {
        // Arrange / Act
        var diagnostics = new List<Diagnostic>();
        var layer = Bind("continuation-border: " + value, diagnostics);

        // Assert
        var problem = Assert.Single(diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("test.yaml", problem.Source);
        Assert.Equal(5, problem.Line);
        Assert.Contains(message, problem.Message, StringComparison.Ordinal);
        if (!value.StartsWith('{'))
        {
            Assert.Null(layer.ContinuationBorder);
        }
    }

    /// <summary>
    ///     Proves <c>continuation-title-position</c>: <c>inside</c> and <c>above</c> bind, any other text is the project file
    ///     problem PM0012 at its line (the title stays inside the box), and a value that is not text is reported too.
    /// </summary>
    [Fact]
    public void ThemeBinder_ContinuationTitlePosition_InsideAboveAndInvalid_BindOrAreReported()
    {
        // Arrange / Act
        var diagnostics = new List<Diagnostic>();
        var inside = Bind("continuation-title-position: inside", diagnostics);
        var above = Bind("continuation-title-position: above", diagnostics);
        var invalid = new List<Diagnostic>();
        var below = Bind("continuation-title-position: below", invalid);
        var list = new List<Diagnostic>();
        var notText = Bind("continuation-title-position: [above]", list);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(ContinuationTitlePosition.Inside, inside.ContinuationTitlePosition);
        Assert.Equal(ContinuationTitlePosition.Above, above.ContinuationTitlePosition);
        var problem = Assert.Single(invalid);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, problem.Code);
        Assert.Equal(DiagnosticSeverity.Error, problem.Severity);
        Assert.Equal("test.yaml", problem.Source);
        Assert.Equal(5, problem.Line);
        Assert.Contains("must be inside or above", problem.Message, StringComparison.Ordinal);
        Assert.Equal(ContinuationTitlePosition.Inside, below.ContinuationTitlePosition);
        Assert.Single(list);
        Assert.Equal(ContinuationTitlePosition.Inside, notText.ContinuationTitlePosition);
    }

    /// <summary>
    ///     Proves that a template that inherits another has the layer with both keys, so that a theme sets them once, and that
    ///     two themes read from the same text have equal layers.
    /// </summary>
    [Fact]
    public void ThemeBinder_ContinuationBorder_InheritedTemplate_KeepsBothKeys()
    {
        // Arrange
        const string yaml = "page-templates:\n  cover:\n    layers:\n      - {id: sign, kind: signatories, box: {of: content, left: 0, right: 0, top: 10}, continuation-border: none, continuation-title-position: above}\n  second:\n    inherits: cover\n";

        // Act
        var theme = TableTestSupport.BindTheme(yaml, out var diagnostics);
        var again = TableTestSupport.BindTheme(yaml, out _);
        var inherited = theme.Templates["second"].Layers.OfType<SignatoriesLayer>().Single();

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(ContinuationTitlePosition.Above, inherited.ContinuationTitlePosition);
        Assert.Null(PageLayerPainter.ContinuationBorderOf(inherited));
        Assert.Equal(theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single(), again.Templates["cover"].Layers.OfType<SignatoriesLayer>().Single());
    }
}
