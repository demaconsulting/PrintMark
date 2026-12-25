using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests of the Theming subsystem for the fallback fonts of a theme: the key of the typography section
///     is bound over the built-in look, checked against the fonts of the theme, and layered.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that a theme names fallback fonts that it defines under <c>fonts</c>: the list reaches the typography of the
    ///     bound theme in order, the built-in look has none, an unknown name is reported with the key and the name, and a
    ///     higher layer replaces the list of a lower one.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Binder_FallbackFonts_AreBoundCheckedAndLayered()
    {
        // Arrange
        const string fonts = "fonts:\n  Cjk: {regular: fonts/cjk.ttf}\n  Other: {regular: fonts/other.ttf}\n";
        var diagnostics = new List<Diagnostic>();
        var lower = ThemeLayers.FromText("printmark-theme: 1\n" + fonts + "typography: {fallback-fonts: [Cjk, Other, Missing]}\n", "lower.yaml", diagnostics)!;
        var higher = ThemeLayers.FromText("printmark-theme: 1\ntypography: {fallback-fonts: Other}\n", "higher.yaml", diagnostics)!;

        // Act
        var builtIn = ThemeBinder.Bind(ThemeLayers.BuiltIn(), []);
        var lowerOnly = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), lower]), diagnostics);
        var lowerErrors = diagnostics.Count;
        var layered = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), lower, higher]), diagnostics);

        // Assert: the built-in look has none, the unknown name is an error that names the key and the name and is left out
        Assert.Empty(builtIn.Typography.FallbackFonts);
        Assert.Equal(["Cjk", "Other"], lowerOnly.Typography.FallbackFonts);
        var error = diagnostics.First(d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("'fallback-fonts'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'Missing'", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, lowerErrors);

        // Assert: the higher layer replaces the list (it does not extend it), and the font stays defined by the lower layer
        Assert.Equal(["Other"], layered.Typography.FallbackFonts);
        Assert.True(layered.Fonts.ContainsKey("Cjk"));
        Assert.Equal(builtIn.Typography with { FallbackFonts = ["Other"] }, layered.Typography);
    }
}
