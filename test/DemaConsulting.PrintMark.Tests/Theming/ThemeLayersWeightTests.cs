using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the merge of the weight keys in the ThemeLayers unit: <c>bold</c> and <c>weight</c> are one
///     setting in two spellings, so a layer that states one replaces what a lower layer said with the other, and layering
///     never makes a contradiction that no file wrote. The trees are inspected as they are; the unit uses the YAML reader,
///     a documented dependency.
/// </summary>
public class ThemeLayersWeightTests
{
    /// <summary>
    ///     Reads theme text that has the header of a theme file, with the keys given.
    /// </summary>
    /// <param name="yaml">The keys of the theme.</param>
    /// <returns>The tree.</returns>
    private static YamlMap Text(string yaml) =>
        ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", [])
        ?? throw new InvalidOperationException("The theme text of the test is not valid.");

    /// <summary>
    ///     Reads the keys of a map at a path in a tree.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="path">The keys to follow.</param>
    /// <returns>The keys of the map, in order.</returns>
    private static List<string> KeysAt(YamlNode tree, params string[] path)
    {
        var node = tree;
        foreach (var key in path)
        {
            node = ((YamlMap)node).Find(key)!.Value;
        }

        return [.. ((YamlMap)node).Entries.Select(entry => entry.Key)];
    }

    /// <summary>
    ///     Proves that a higher layer with <c>bold</c> removes the <c>weight</c> of the lower layer, and the reverse, so that
    ///     the merged style holds one of the two keys.
    /// </summary>
    [Theory]
    [InlineData("weight: light", "bold: true", "bold")]
    [InlineData("bold: true", "weight: light", "weight")]
    [InlineData("bold: false, weight: 300", "weight: black", "weight")]
    [InlineData("bold: true, weight: 800", "bold: false", "bold")]
    public void ThemeLayers_Layer_HigherBoldOrWeight_ReplacesTheOtherSpellingOfTheLowerLayer(string lower, string higher, string survivor)
    {
        // Arrange
        var low = Text($"styles:\n  h1: {{size: 20, {lower}}}\n");
        var high = Text($"styles:\n  h1: {{{higher}}}\n");

        // Act
        var merged = ThemeLayers.Layer([low, high]);

        // Assert: the size of the lower layer stays, and exactly one of the two weight keys is left
        var keys = KeysAt(merged, "styles", "h1");
        Assert.Contains("size", keys);
        Assert.Single(keys, key => key is "bold" or "weight");
        Assert.Contains(survivor, keys);
    }

    /// <summary>
    ///     Proves that a higher layer that states neither key leaves the lower layer's weight keys alone, and that one that
    ///     states both keeps both (a file that states both is checked by the binder).
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_HigherStatesNeitherOrBoth_KeepsWhatTheKeysSay()
    {
        // Arrange
        var low = Text("styles:\n  h1: {bold: true, weight: 800}\n  h2: {weight: light}\n");
        var high = Text("styles:\n  h1: {size: 30}\n  h2: {bold: true, weight: 600}\n");

        // Act
        var merged = ThemeLayers.Layer([low, high]);

        // Assert
        Assert.Equal(["bold", "weight", "size"], KeysAt(merged, "styles", "h1"));
        Assert.Equal(["weight", "bold"], KeysAt(merged, "styles", "h2").Order().Reverse());
    }

    /// <summary>
    ///     Proves that the rule reaches the styles of a page template and the classes of spans, and the layers of a page
    ///     template, which merge by id.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_WeightRuleInTemplatesAndSpans_Applies()
    {
        // Arrange
        var low = Text("styles:\n  spans:\n    label: {weight: light}\npage-templates:\n  wide:\n    styles:\n      body: {weight: light}\n");
        var high = Text("styles:\n  spans:\n    label: {bold: true}\npage-templates:\n  wide:\n    styles:\n      body: {bold: true}\n");

        // Act
        var merged = ThemeLayers.Layer([low, high]);

        // Assert
        Assert.Equal(["bold"], KeysAt(merged, "styles", "spans", "label"));
        Assert.Equal(["bold"], KeysAt(merged, "page-templates", "wide", "styles", "body"));
    }

    /// <summary>
    ///     Proves that the font paths of the slots of the other weights (<c>light</c>, <c>extra-bold-italic</c>, and the
    ///     rest) are rewritten like those of the four basic faces: beside the theme file first, then in the resource
    ///     folders, and the path beside the theme file when there is none.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_FontPathsOfWeightSlots_AreRewrittenLikeTheBasicFaces()
    {
        // Arrange: a family whose weight slots are beside the theme file, in a resource folder, and nowhere
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes"));
        Directory.CreateDirectory(Path.Join(scratch.Path, "res"));
        File.WriteAllText(
            Path.Join(scratch.Path, "themes", "t.yaml"),
            "printmark-theme: 1\nfonts:\n  Brand: {regular: r.ttf, light: light.ttf, extra-bold: res-bold.ttf, black-italic: nowhere.ttf, semi-bold: bold/sb.ttf}\n");
        File.WriteAllText(Path.Join(scratch.Path, "themes", "r.ttf"), "font");
        File.WriteAllText(Path.Join(scratch.Path, "themes", "light.ttf"), "font");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes", "bold"));
        File.WriteAllText(Path.Join(scratch.Path, "themes", "bold", "sb.ttf"), "font");
        File.WriteAllText(Path.Join(scratch.Path, "res", "res-bold.ttf"), "font");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.LoadFile(scope, "themes/t.yaml", ["res"], diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var fonts = (YamlMap)tree!.Find("fonts")!.Value;
        var brand = (YamlMap)fonts.Find("Brand")!.Value;
        Assert.Equal("themes/light.ttf", ((YamlScalar)brand.Find("light")!.Value).Value);
        Assert.Equal("themes/bold/sb.ttf", ((YamlScalar)brand.Find("semi-bold")!.Value).Value);
        Assert.Equal("res/res-bold.ttf", ((YamlScalar)brand.Find("extra-bold")!.Value).Value);
        Assert.Equal("themes/nowhere.ttf", ((YamlScalar)brand.Find("black-italic")!.Value).Value);
    }

    /// <summary>
    ///     Proves that the rule does not touch the names that the author chooses (constants and the palette) nor the font
    ///     files of <c>fonts</c>, where <c>bold</c> names the file of the bold face.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_WeightRuleOutsideStyles_LeavesNamesAndFontFilesAlone()
    {
        // Arrange
        var low = Text("constants:\n  weight: 12\n  bold: 3\nfonts:\n  Custom: {regular: a.ttf, bold: b.ttf, light: l.ttf}\n");
        var high = Text("constants:\n  bold: 4\nfonts:\n  Custom: {bold: c.ttf}\n");

        // Act
        var merged = ThemeLayers.Layer([low, high]);

        // Assert
        Assert.Equal(["weight", "bold"], KeysAt(merged, "constants"));
        Assert.Equal(["regular", "bold", "light"], KeysAt(merged, "fonts", "Custom"));
    }
}
