using DemaConsulting.FileScope;
using DemaConsulting.Fonts.Montserrat;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the weight slots of the custom fonts of a theme (<see cref="CustomFonts"/> and its use by
///     <see cref="FontLibrary"/>): the slot of a font file decides its weight and slant, whatever the file says about
///     itself, and a request for a weight gets the nearest face of the family by the rules of CSS. The font files are the
///     real Montserrat faces of the Fonts package, written to a scratch folder.
/// </summary>
public class FontLibraryCustomWeightTests
{
    /// <summary>
    ///     Writes the Montserrat faces that the tests use as font files, each under a name of its own.
    /// </summary>
    /// <param name="folder">The scratch folder.</param>
    private static void WriteFaces(string folder)
    {
        File.WriteAllBytes(Path.Join(folder, "regular.ttf"), MontserratFonts.Regular.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder, "light.ttf"), MontserratFonts.Light.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder, "bold.ttf"), MontserratFonts.Bold.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder, "extra-bold.ttf"), MontserratFonts.ExtraBold.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder, "italic.ttf"), MontserratFonts.Italic.ReadAllBytes());
        File.WriteAllBytes(Path.Join(folder, "bold-italic.ttf"), MontserratFonts.BoldItalic.ReadAllBytes());
    }

    /// <summary>
    ///     Loads a family named Brand whose faces are the given slots.
    /// </summary>
    /// <param name="folder">The scratch folder with the font files.</param>
    /// <param name="spec">The font specification of the family.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The library over the custom fonts, and the custom fonts.</returns>
    private static (FontLibrary Library, CustomFonts Custom) Load(string folder, FontSpec spec, List<Diagnostic> diagnostics)
    {
        using var scope = Scope.Trusted(folder);
        var custom = CustomFonts.Load([spec], scope, diagnostics);
        return (new FontLibrary(kerning: false, custom), custom);
    }

    /// <summary>
    ///     Proves that the faces of the weight slots are loaded with the weight and slant of their slot and that a request
    ///     for a weight gives the face of that slot, or the nearest face by CSS rules where the family has none: below 400
    ///     the lighter faces first, from 600 up the heavier ones first (so 700 gets the extra-bold face when bold is missing).
    /// </summary>
    [Theory]
    [InlineData(300, "light.ttf")]
    [InlineData(100, "light.ttf")]
    [InlineData(400, "regular.ttf")]
    [InlineData(500, "regular.ttf")]
    [InlineData(600, "semi.ttf")]
    [InlineData(700, "extra-bold.ttf")]
    [InlineData(800, "extra-bold.ttf")]
    [InlineData(900, "extra-bold.ttf")]
    public void FontLibrary_Resolve_CustomFamilyWithWeightSlots_GivesTheFaceOfTheNearestSlot(int weight, string file)
    {
        // Arrange: regular, light, semi-bold (the file of the slot is a bold file, whatever it says about itself), and extra-bold
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFaces(scratch.Path);
        File.Copy(Path.Join(scratch.Path, "bold.ttf"), Path.Join(scratch.Path, "semi.ttf"));
        var spec = new FontSpec(
            "Brand",
            "regular.ttf",
            null,
            null,
            null,
            [new FontFileSpec("light.ttf", 300, false), new FontFileSpec("semi.ttf", 600, false), new FontFileSpec("extra-bold.ttf", 800, false)]);
        var diagnostics = new List<Diagnostic>();
        var (library, custom) = Load(scratch.Path, spec, diagnostics);

        // Act
        var face = library.Resolve("Brand", weight, false);

        // Assert: the face wraps the font that was loaded from the file of the expected slot, and the request is kept
        Assert.Empty(diagnostics);
        Assert.Equal(weight, face.Weight);
        var slot = custom.Faces.Single(candidate => candidate.FileName.EndsWith(file, StringComparison.Ordinal));
        Assert.True(custom.TryGetFont(slot, out var expected));
        Assert.Same(expected, face.Font);
    }

    /// <summary>
    ///     Proves that the slot decides the weight: a file that says it is regular, put in the <c>black</c> slot, is the
    ///     face of weight 900, and a request for 900 gets it while a request for 400 does not.
    /// </summary>
    [Fact]
    public void CustomFonts_Load_WeightSlot_DecidesTheWeightWhateverTheFileSays()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFaces(scratch.Path);
        var spec = new FontSpec("Brand", "regular.ttf", null, null, null, [new FontFileSpec("light.ttf", 900, false)]);
        var diagnostics = new List<Diagnostic>();

        // Act
        var (library, custom) = Load(scratch.Path, spec, diagnostics);

        // Assert: the loaded faces carry the weights of their slots
        Assert.Empty(diagnostics);
        Assert.Equal([(400, false), (900, false)], custom.Faces.Select(face => (face.Weight, face.IsItalic)));
        Assert.NotSame(library.Resolve("Brand", 400, false).Font, library.Resolve("Brand", 900, false).Font);
        Assert.Contains("light", library.Resolve("Brand", 900, false).Font.BaseFontName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Proves that the italic slots work the same way, and that a request for an italic weight finds the italic faces
    ///     first, as the CSS rules say.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_CustomFamilyWithItalicWeightSlots_GivesItalicFacesFirst()
    {
        // Arrange: upright regular and extra-bold, italic regular, and a bold italic in the extra-bold-italic slot
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFaces(scratch.Path);
        var spec = new FontSpec(
            "Brand",
            "regular.ttf",
            null,
            "italic.ttf",
            null,
            [new FontFileSpec("extra-bold.ttf", 800, false), new FontFileSpec("bold-italic.ttf", 800, true)]);
        var diagnostics = new List<Diagnostic>();
        var (library, custom) = Load(scratch.Path, spec, diagnostics);

        // Act
        var regularItalic = library.Resolve("Brand", 400, true);
        var extraBoldItalic = library.Resolve("Brand", 800, true);
        var blackItalic = library.Resolve("Brand", 900, true);
        var lightItalic = library.Resolve("Brand", 300, true);

        // Assert: 800 italic and 900 italic get the extra-bold-italic file, 300 italic the regular italic
        Assert.Empty(diagnostics);
        Assert.True(regularItalic.Italic);
        Assert.Same(extraBoldItalic.Font, blackItalic.Font);
        Assert.NotSame(regularItalic.Font, extraBoldItalic.Font);
        Assert.Same(regularItalic.Font, lightItalic.Font);
        Assert.Equal(
            [(400, false), (800, false), (400, true), (800, true)],
            custom.Faces.Select(face => (face.Weight, face.IsItalic)).OrderBy(face => face.IsItalic).ThenBy(face => face.Weight));
    }

    /// <summary>
    ///     Proves that the faces of a family for the fallback chain come in weight order: the upright faces by weight, then
    ///     the italic ones by weight, whatever the order in which the slots were written.
    /// </summary>
    [Fact]
    public void CustomFonts_FacesOf_WeightSlots_AreInWeightOrderUprightFirst()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFaces(scratch.Path);
        var spec = new FontSpec(
            "Brand",
            "regular.ttf",
            "bold.ttf",
            "italic.ttf",
            null,
            [new FontFileSpec("extra-bold.ttf", 800, false), new FontFileSpec("light.ttf", 300, false), new FontFileSpec("bold-italic.ttf", 800, true)]);
        var (_, custom) = Load(scratch.Path, spec, []);

        // Act
        var faces = custom.FacesOf(["Brand", "brand"]);

        // Assert: a repeated name counts once
        Assert.Equal([(300, false), (400, false), (700, false), (800, false), (400, true), (800, true)], faces.Select(face => (face.Weight, face.IsItalic)));
    }

    /// <summary>
    ///     Proves that a weight slot whose file cannot be used is reported as a font problem with the name of the file and
    ///     the other faces of the family still work, and that a family with only weight slots but no regular face is not
    ///     defined.
    /// </summary>
    [Fact]
    public void CustomFonts_Load_BadWeightSlotFile_IsReportedAndTheFamilyStaysUsable()
    {
        // Arrange: a light slot that names a file that is not a font and a family without a regular face
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteFaces(scratch.Path);
        File.WriteAllText(Path.Join(scratch.Path, "junk.ttf"), "this is not a font");
        var diagnostics = new List<Diagnostic>();
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var custom = CustomFonts.Load(
            [
                new FontSpec("Good", "regular.ttf", null, null, null, [new FontFileSpec("junk.ttf", 300, false), new FontFileSpec("extra-bold.ttf", 800, false)]),
                new FontSpec("Headless", "junk.ttf", null, null, null, [new FontFileSpec("light.ttf", 300, false)])
            ],
            scope,
            diagnostics);

        // Assert: one problem for the junk file of the light slot, the other one for the family without a regular face
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.FontProblem), (d.Severity, d.Code)));
        Assert.True(custom.Contains("Good"));
        Assert.Equal([400, 800], custom.FacesOf(["Good"]).Select(face => face.Weight));
        Assert.False(custom.Contains("Headless"));
        Assert.True(custom.IsUnusable("Headless"));
    }

    /// <summary>
    ///     Proves that a font specification with weight slots equals another with the same files and differs from one with
    ///     other files, and that a specification without them equals one with an empty list.
    /// </summary>
    [Fact]
    public void FontSpec_Equality_ComparesTheFilesOfTheOtherWeightsByValue()
    {
        // Arrange
        var light = new FontSpec("Brand", "r.ttf", null, null, null, [new FontFileSpec("l.ttf", 300, false)]);
        var sameLight = new FontSpec("Brand", "r.ttf", null, null, null, [new FontFileSpec("l.ttf", 300, false)]);
        var otherWeight = new FontSpec("Brand", "r.ttf", null, null, null, [new FontFileSpec("l.ttf", 200, false)]);
        var none = new FontSpec("Brand", "r.ttf", null, null, null);
        var empty = new FontSpec("Brand", "r.ttf", null, null, null, []);

        // Act and Assert
        Assert.Equal(light, sameLight);
        Assert.Equal(light.GetHashCode(), sameLight.GetHashCode());
        Assert.NotEqual(light, otherWeight);
        Assert.NotEqual(light, none);
        Assert.Equal(none, empty);
        Assert.Equal(none.GetHashCode(), empty.GetHashCode());
    }
}
