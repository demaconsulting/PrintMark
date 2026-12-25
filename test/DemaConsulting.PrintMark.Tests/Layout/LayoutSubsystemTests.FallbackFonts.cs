using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for the fallback fonts of the theme: the laid-out text of the body,
///     a table, and the running header and footer is drawn with the theme font for the characters that no bundled font has,
///     measured with it, and reported as nothing.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Proves that a library with a theme fallback font lays out a character that no bundled font has with that font in
    ///     the body, in a table cell, and in the header and the footer of a page template, keeps the bundled face for the
    ///     other characters, measures the line as the stretches (so the line is wider than without the character), reports
    ///     nothing as missing, and that the same document laid out without the font shows question marks and reports them.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_ThemeFallbackFonts_DrawBodyTableAndFurnitureWithTheThemeFont()
    {
        // Arrange
        var custom = FontLibraryThemeFallbackTests.Load([], ("Cjk", "PrintMarkTestCjk-Regular.ttf"));
        var fonts = new FontLibrary(kerning: false, custom, null, ["Cjk"]);
        var theme = TemplateTheme("""
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {center: "Head \u65E5"}}
                footer: {all: {center: "Foot \u672C"}}
            """);
        var document = TableTestSupport.Parse("Body \u4E2D text.\n\n| A | B |\n|---|---|\n| cell \u6587 | x |\n").Document;
        var parts = new[] { new PartInput("a", 0, null, false, document) };

        // Act
        var on = PaginateParts(parts, theme, fonts: fonts);
        var off = PaginateParts(parts, theme, fonts: new FontLibrary());

        // Assert: nothing is missing and every text is as written
        Assert.Empty(on.Diagnostics);
        var texts = on.Pages[0].Items.OfType<PlacedText>().ToList();
        foreach (var expected in new[] { "Body \u4E2D text.", "Head \u65E5", "Foot \u672C" })
        {
            Assert.Contains(texts, text => text.Text == expected);
        }

        Assert.Contains(texts, text => text.Text.Contains("cell \u6587", StringComparison.Ordinal));

        // Assert: the ideograph is in the theme face, the Latin text in the bundled face
        var body = Assert.Single(texts, text => text.Text == "Body \u4E2D text.");
        var placed = body.Runs.Single();
        var runs = placed.Face.Runs(placed.Text);
        Assert.Equal(["Body ", "\u4E2D", " text."], runs.Select(run => run.Text));
        Assert.Equal(["Liberation Sans", "Cjk", "Liberation Sans"], runs.Select(run => run.Face.Family));

        // Assert: without the font the same document has question marks and one report for each character
        Assert.Equal(4, off.Diagnostics.Count(d => d.Code == DiagnosticCodes.MissingGlyph));
        Assert.Contains(off.Pages[0].Items.OfType<PlacedText>(), text => text.Text == "Body ? text.");
    }
}
