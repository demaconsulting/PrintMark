using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem-level tests of the Layout subsystem for font weights: a theme that states weights gives the lines of the
///     body, the headings, and the running header the face of the nearest weight of their family, the derived text
///     (strong, emphasis, inline code, and a bold table header) follows the weight rules, and a family of the theme with
///     weight slots draws the face of the slot.
/// </summary>
public partial class LayoutSubsystemTests
{
    /// <summary>
    ///     Proves that a theme with a Light body, an ExtraBold heading, and a Light running header lays the text out in
    ///     those faces, that strong text in the body is bold and in the heading stays ExtraBold, that emphasis keeps the
    ///     weight, that inline code is in the regular code face, and that the bold header of a Light table is bold while its
    ///     cells are Light, with nothing reported.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Paginate_FontWeights_DrawTheFaceOfTheStyleAndDerivedText()
    {
        // Arrange
        var theme = TemplateTheme("""
            styles:
              body: {font: Montserrat, weight: light}
              h1: {font: Montserrat, weight: extra-bold}
              furn: {font: Montserrat, weight: light}
              table: {font: Montserrat, weight: light}
            page-templates:
              default:
                size: letter
                margins: {top: 72, bottom: 72, left: 72, right: 72}
                header: {all: {center: "Headword"}}
            """);
        var document = TableTestSupport.Parse("# Titleword **Innerstrong**\n\nLightword *Slantword* **Strongword** `codeword`\n\n| Tabhead | B |\n|---|---|\n| Cellword | x |\n").Document;

        // Act
        var layout = PaginateParts([new PartInput("a", 0, null, false, document)], theme);

        // Assert: nothing is reported, and every word is in the face that the rules give it
        Assert.Empty(layout.Diagnostics);
        var runs = layout.Pages[0].Items.OfType<PlacedText>().SelectMany(text => text.Runs).ToList();
        FontFace FaceOf(string word) => runs.First(run => run.Text.Contains(word, StringComparison.Ordinal)).Face;
        Assert.Equal(300, FaceOf("Headword").Font.Weight);
        Assert.Equal(800, FaceOf("Titleword").Font.Weight);
        Assert.Equal(800, FaceOf("Innerstrong").Font.Weight);
        Assert.Equal(300, FaceOf("Lightword").Font.Weight);
        Assert.True(FaceOf("Slantword").Italic);
        Assert.Equal(700, FaceOf("Strongword").Font.Weight);
        Assert.Equal(("Liberation Mono", 400), (FaceOf("codeword").Family, FaceOf("codeword").Font.Weight));
        Assert.Equal(700, FaceOf("Tabhead").Font.Weight);
        Assert.Equal(300, FaceOf("Cellword").Font.Weight);
    }
}
