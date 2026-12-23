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

    /// <summary>
    ///     Proves that the footnote section binds from a theme file and styles the document: the numbers of the references
    ///     and of the labels, the size of the notes, the rule, and the cap on the notes of a page, that a wrong value is
    ///     reported, and that a theme that says nothing gives the built-in look.
    /// </summary>
    [Fact]
    public void ThemingSubsystem_Footnotes_BindFromAThemeFileAndStyleTheDocument()
    {
        // Arrange
        const string markdown = "Text[^a].\n\n[^a]: Note.\n";
        var theme = TableTestSupport.BindTheme(
            "footnotes:\n  reference: {scale: 0.5, color: \"#AA0000\"}\n  text: {size: 7}\n  label: {format: \"{n}.\", scale: 1, rise: 0}\n  rule: {color: \"#00AA00\", width: 2, length: 100}\n",
            out var diagnostics);
        var wrong = TableTestSupport.BindTheme("footnotes: {max-height: 5, label: {format: x}}\n", out var problems);

        // Act
        var styled = TableTestSupport.Layout(markdown, theme);
        var plain = TableTestSupport.Layout(markdown);
        var lines = styled.Pages[0].Items.OfType<PlacedText>().Where(t => t.Role == ItemRole.Content).ToList();
        var number = lines[0].Runs.Single(run => run.Text == "1");
        var label = lines.Single(l => l.Text == "1.");
        var note = lines.Single(l => l.Text == "Note.");
        var rule = styled.Pages[0].Items.OfType<PlacedRule>().Single(item => item.Color == Rgb.FromHex("#00AA00"));

        // Assert: the theme bound without a report and every value reached the layout; the wrong values are reported
        Assert.Empty(diagnostics);
        Assert.Equal(11 * 0.5, number.Size, 6);
        Assert.Equal(Rgb.FromHex("#AA0000"), number.Color);
        Assert.Equal(7, note.Runs[0].Size);
        Assert.Equal(7, label.Runs[0].Size);
        Assert.Equal((100.0, 2.0), (rule.Bounds.Width, rule.Bounds.Height));
        Assert.Equal(2, problems.Count);
        Assert.Equal(FootnoteStyle.Default, wrong.Markdown.Footnotes);
        Assert.Contains(plain.Pages[0].Items.OfType<PlacedText>(), t => t.Text == "1");
    }
}
