using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests of the Theming subsystem for font weights: the <c>weight</c> of a style is read from a theme
///     layered over the built-in look, <c>bold</c> and <c>weight</c> are one setting across layers and are checked within a
///     style, and the weight slots of a font family are bound with their files.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that weights are bound as the theme states them: keywords and numbers for the body, a heading, a custom
    ///     style, and a character style, <c>bold</c> as 700 or 400, a layer that states <c>bold</c> over a layer that
    ///     states <c>weight</c> (and the reverse) without a conflict, a conflict within one style as a warning that names
    ///     the style, a value that is not a weight as an error that leaves the inherited weight, and the weight slots of a
    ///     family with the weight and slant of their keys.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Binder_FontWeights_AreBoundLayeredAndChecked()
    {
        // Arrange: a lower theme file that states weights, a higher one that states bold over some of them, and a family
        var lower = ThemeLayers.FromText(
            "printmark-theme: 1\nstyles:\n  body: {weight: light}\n  h1: {weight: extra-bold}\n  h2: {weight: 300}\n  note: {weight: medium}\n  spans: {firm: {weight: 800}}\n"
            + "fonts:\n  Brand: {regular: r.ttf, light: l.ttf, extra-bold-italic: x.ttf}\n",
            "lower.theme.yaml",
            []) ?? throw new InvalidOperationException("The lower theme is not valid.");
        var higher = ThemeLayers.FromText(
            "printmark-theme: 1\nstyles:\n  h1: {bold: true}\n  h2: {weight: 600}\n  spans: {firm: {bold: false}}\n  h3: {bold: true, weight: thin}\n  h4: {weight: heavy}\n",
            "higher.theme.yaml",
            []) ?? throw new InvalidOperationException("The higher theme is not valid.");
        var diagnostics = new List<Diagnostic>();

        // Act
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), lower, higher]), diagnostics);

        // Assert: the lower layer's weights, replaced where the higher layer states the other spelling
        Assert.Equal(300, theme.Body.Text.Weight);
        Assert.Equal(700, theme.Headings[0].Text.Weight);
        Assert.Equal(600, theme.Headings[1].Text.Weight);
        Assert.Equal(500, theme.Styles["note"].Text.Weight);
        Assert.Equal(400, theme.Spans["firm"].Weight);

        // Assert: the one conflict and the one wrong value are the only findings, each with its file
        var conflict = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Warning);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "higher.theme.yaml"), (conflict.Code, conflict.Source));
        Assert.Contains("'h3'", conflict.Message, StringComparison.Ordinal);
        Assert.Equal(100, theme.Headings[2].Text.Weight);
        var wrong = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, "higher.theme.yaml"), (wrong.Code, wrong.Source));
        Assert.Contains("'weight' of 'h4'", wrong.Message, StringComparison.Ordinal);
        Assert.Equal(700, theme.Headings[3].Text.Weight);
        Assert.Equal(2, diagnostics.Count);

        // Assert: the weight slots of the family
        var brand = theme.Fonts["Brand"];
        Assert.Equal(("r.ttf", null), (brand.Regular, brand.Bold));
        Assert.Equal([("l.ttf", 300, false), ("x.ttf", 800, true)], brand.OtherFaces.Select(face => (face.Path, face.Weight, face.Italic)));
    }
}
