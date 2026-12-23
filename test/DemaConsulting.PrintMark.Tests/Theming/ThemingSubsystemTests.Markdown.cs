using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Subsystem-level tests of Theming for the styles of the Markdown extensions: a theme file states the keys of the
///     definition list style, the boxes of task lists, and the size of superscripts, and layout and rendering consume the
///     bound values as the theme states them.
/// </summary>
public partial class ThemingSubsystemTests
{
    /// <summary>
    ///     Proves that the Markdown styles bind from a theme file and style the document: the color and indent of the terms
    ///     and definitions, the boxes and their color, and the size of scripts, and that a theme that states none of them
    ///     gives the built-in look.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_MarkdownStyles_BindFromAThemeFileAndStyleTheDocument()
    {
        // Arrange
        const string markdown = "Term\n: Definition.\n\n- [x] Done\n\nm^2^\n";
        var theme = TableTestSupport.BindTheme(
            "styles:\n  definitions:\n    term: {color: \"#AA0000\", italic: true}\n    indent: 50\n  list: {task-checked: \"+\", task-color: \"#00AA00\"}\ntypography: {script-scale: 0.5}\n",
            out var diagnostics);

        // Act
        var styled = TableTestSupport.Layout(markdown, theme);
        var plain = TableTestSupport.Layout(markdown);
        var lines = styled.Pages[0].Items.OfType<PlacedText>().Where(t => t.Role == ItemRole.Content).ToList();
        var term = lines.Single(l => l.Text == "Term");
        var definition = lines.Single(l => l.Text == "Definition.");
        var plainDefinition = plain.Pages[0].Items.OfType<PlacedText>().Single(t => t.Text == "Definition.");
        var box = lines.Single(l => l.Text == "+");
        var script = lines.Single(l => l.Text == "m2").Runs.Single(run => run.Text == "2");

        // Assert: the theme file bound without a report and every value reached the layout
        Assert.Empty(diagnostics);
        Assert.Equal(Rgb.FromHex("#AA0000"), term.Runs[0].Color);
        Assert.True(term.Runs[0].Face.Italic);
        Assert.True(definition.Bounds.X - term.Bounds.X > 49);
        Assert.True(plainDefinition.Bounds.X - term.Bounds.X < 25);
        Assert.Equal(Rgb.FromHex("#00AA00"), box.Runs[0].Color);
        Assert.Equal(11 * 0.5, script.Size, 6);
    }
}
