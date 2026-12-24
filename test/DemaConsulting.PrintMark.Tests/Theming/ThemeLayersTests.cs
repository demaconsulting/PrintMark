using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the ThemeLayers unit: reading theme files and text into trees and layering them (built-in theme,
///     theme files with their <c>extends</c> chain, overrides, command-line options). The trees are inspected as they
///     are, so no theme is bound; the unit uses the YAML reader and the file scope, which are documented dependencies.
/// </summary>
public class ThemeLayersTests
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
    ///     Follows a path of keys through maps.
    /// </summary>
    /// <param name="node">The node to start from.</param>
    /// <param name="path">The keys to follow.</param>
    /// <returns>The node at the end of the path, or null when a key is missing or a node on the way is not a map.</returns>
    private static YamlNode? Node(YamlNode? node, params string[] path)
    {
        foreach (var key in path)
        {
            node = (node as YamlMap)?.Find(key)?.Value;
        }

        return node;
    }

    /// <summary>
    ///     Reads the text of a scalar at the end of a path of keys.
    /// </summary>
    /// <param name="node">The node to start from.</param>
    /// <param name="path">The keys to follow.</param>
    /// <returns>The text, or null when there is no scalar at the end of the path.</returns>
    private static string? Scalar(YamlNode? node, params string[] path) => (Node(node, path) as YamlScalar)?.Value;

    /// <summary>
    ///     Writes a text file below the scratch folder.
    /// </summary>
    /// <param name="scratch">The scratch folder.</param>
    /// <param name="relative">The path of the file below the scratch folder.</param>
    /// <param name="text">The text of the file.</param>
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Proves that the built-in theme is available as a tree that describes the default look.
    /// </summary>
    [Fact]
    public void ThemeLayers_BuiltIn_ReturnsTreeOfTheDefaultTheme()
    {
        // Act
        var tree = ThemeLayers.BuiltIn();

        // Assert: the tree has the styles and the default page template of the built-in theme
        Assert.Equal("Liberation Sans", Scalar(tree, "styles", "body", "font"));
        Assert.Equal("26", Scalar(tree, "styles", "h1", "size"));
        Assert.NotNull(Node(tree, "page-templates", "default"));
    }

    /// <summary>
    ///     Proves that layering merges maps by key, so that a layer can change one key of a nested value without
    ///     restating the rest, and that a scalar of a higher layer replaces the one below.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_MapsMergeByKeyAndScalarsReplace()
    {
        // Arrange: a lower layer and a higher layer that name some of the same keys
        var lower = Text("typography: {kerning: true, widows: 2}\nstyles:\n  body: {size: 11}\n");
        var higher = Text("typography: {widows: 3}\nstyles:\n  body: {size: 12, bold: true}\n  h1: {size: 30}\n");

        // Act
        var merged = ThemeLayers.Layer([lower, higher]);

        // Assert: keys that only the lower layer names are kept, the higher scalars win, and new keys are added
        Assert.Equal("true", Scalar(merged, "typography", "kerning"));
        Assert.Equal("3", Scalar(merged, "typography", "widows"));
        Assert.Equal("12", Scalar(merged, "styles", "body", "size"));
        Assert.Equal("true", Scalar(merged, "styles", "body", "bold"));
        Assert.Equal("30", Scalar(merged, "styles", "h1", "size"));
    }

    /// <summary>
    ///     Proves that a list of a higher layer replaces the list below it instead of adding to it.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_ListReplacesLowerList()
    {
        // Arrange
        var lower = Text("styles:\n  list: {bullets: [\"a\", \"b\", \"c\"]}\n");
        var higher = Text("styles:\n  list: {bullets: [\"x\"]}\n");

        // Act
        var merged = ThemeLayers.Layer([lower, higher]);

        // Assert: only the bullet of the higher layer is left
        var bullets = Assert.IsType<YamlSequence>(Node(merged, "styles", "list", "bullets"));
        Assert.Equal("x", Assert.IsType<YamlScalar>(Assert.Single(bullets.Items)).Value);
    }

    /// <summary>
    ///     Proves that the keyword <c>none</c> replaces whatever the lower layer has at that place, while the keys beside
    ///     it are kept.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_NoneReplacesLowerNode()
    {
        // Arrange: a lower layer with a header and a footer and a higher layer that removes the header
        var lower = Text("page-templates:\n  default:\n    header: {all: {left: \"L\"}}\n    footer: {all: {center: \"F\"}}\n");
        var higher = Text("page-templates:\n  default:\n    header: none\n");

        // Act
        var merged = ThemeLayers.Layer([lower, higher]);

        // Assert: the header is the keyword and nothing of the lower header is left; the footer is kept
        var header = Assert.IsType<YamlScalar>(Node(merged, "page-templates", "default", "header"));
        Assert.True(header.IsNone);
        Assert.Equal("F", Scalar(merged, "page-templates", "default", "footer", "all", "center"));
    }

    /// <summary>
    ///     Proves that a layer that is not there is skipped and that no layer gives an empty tree.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_MissingLayers_AreSkipped()
    {
        // Arrange
        var layer = Text("typography: {widows: 3}\n");

        // Act
        var merged = ThemeLayers.Layer([null, layer, null]);
        var empty = ThemeLayers.Layer([]);
        var onlyMissing = ThemeLayers.Layer([null]);

        // Assert: the layer that is there is the result, and nothing gives an empty tree
        Assert.Equal("3", Scalar(merged, "typography", "widows"));
        Assert.Empty(empty.Entries);
        Assert.Empty(onlyMissing.Entries);
    }

    /// <summary>
    ///     Proves that the page layers of a template are merged by their id: a layer with the id of a lower one is merged
    ///     over it (so that it can be switched off) and any other layer is appended.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_PageLayersWithSameId_MergeOverTheLowerLayer()
    {
        // Arrange: two layers below, and above them one with the id of the first (switching it off) and a new one
        const string lowerYaml = """
            page-templates:
              default:
                layers:
                  - {id: logo, kind: image, src: a.png}
                  - {id: note, kind: text}

            """;
        const string higherYaml = """
            page-templates:
              default:
                layers:
                  - {id: logo, enabled: false}
                  - {id: extra, kind: rect}

            """;

        // Act
        var merged = ThemeLayers.Layer([Text(lowerYaml), Text(higherYaml)]);

        // Assert: three layers in order; the first keeps its own keys and gains the switch
        var layers = Assert.IsType<YamlSequence>(Node(merged, "page-templates", "default", "layers"));
        Assert.Equal(["logo", "note", "extra"], layers.Items.Select(layer => Scalar(layer, "id")));
        Assert.Equal(("image", "a.png", "false"), (Scalar(layers.Items[0], "kind"), Scalar(layers.Items[0], "src"), Scalar(layers.Items[0], "enabled")));
        Assert.Equal("rect", Scalar(layers.Items[2], "kind"));
    }

    /// <summary>
    ///     Proves the order of precedence of the layers with golden values: each level overrides the one below it, and a
    ///     command-line option counts only when it is given.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_FiveLevels_HigherLevelWins()
    {
        // Arrange: the same key (typography.justify) is written by the project theme, a command-line theme, and the
        // overrides, above the built-in theme
        var builtIn = ThemeLayers.BuiltIn();
        var project = Text("typography: {justify: true}\n");
        var cliTheme = Text("typography: {justify: false}\n");
        var overrides = Text("typography: {justify: true}\n");

        // Act
        static string? Justify(params YamlMap?[] layers) => Scalar(ThemeLayers.Layer(layers), "typography", "justify");

        // Assert: every level overrides the levels below it
        Assert.Equal("false", Justify(builtIn));
        Assert.Equal("true", Justify(builtIn, project));
        Assert.Equal("false", Justify(builtIn, project, cliTheme));
        Assert.Equal("true", Justify(builtIn, project, cliTheme, overrides));

        // Assert: a command-line option that is given wins, and one that is not given leaves the level below
        Assert.Equal("false", Justify(builtIn, project, cliTheme, overrides, ThemeLayers.CommandLine(null, false, null)));
        Assert.Equal("true", Justify(builtIn, project, cliTheme, overrides, ThemeLayers.CommandLine(null, null, null)));
    }

    /// <summary>
    ///     Proves that the command-line options give a layer that sets the page size, the justification, and the heading
    ///     numbers, and that an option that is not given sets nothing.
    /// </summary>
    [Fact]
    public void ThemeLayers_CommandLine_Options_SetOnlyWhatIsGiven()
    {
        // Act: all three options, the other paper size, and only the justification
        var all = ThemeLayers.CommandLine(PageSize.A4, true, true);
        var letter = ThemeLayers.CommandLine(PageSize.Letter, null, null);
        var justify = ThemeLayers.CommandLine(null, false, null);

        // Assert: all three options are set, with the source that names the command line
        Assert.NotNull(all);
        Assert.Equal(ThemeLayers.CommandLineSource, all.Source);
        Assert.Equal("a4", Scalar(all, "page-templates", "default", "size"));
        Assert.Equal("true", Scalar(all, "typography", "justify"));
        Assert.Equal("true", Scalar(all, "heading-numbers", "enabled"));

        // Assert: the paper size alone, and the justification alone
        Assert.Equal("letter", Scalar(letter, "page-templates", "default", "size"));
        Assert.Null(Node(letter, "typography"));
        Assert.Equal("false", Scalar(justify, "typography", "justify"));
        Assert.Null(Node(justify, "page-templates"));
        Assert.Null(Node(justify, "heading-numbers"));
    }

    /// <summary>
    ///     Proves that no command-line option gives no layer at all.
    /// </summary>
    [Fact]
    public void ThemeLayers_CommandLine_NoOptions_ReturnsNull()
    {
        // Act / Assert
        Assert.Null(ThemeLayers.CommandLine(null, null, null));
    }

    /// <summary>
    ///     Proves that the layer that switches heading numbering on has the depth only when a depth is given, and names
    ///     the file that the setting came from.
    /// </summary>
    [Fact]
    public void ThemeLayers_HeadingNumbers_DepthGivenOrNot_SetsEnabledAndDepth()
    {
        // Act
        var withDepth = ThemeLayers.HeadingNumbers("project.yaml", 3);
        var withoutDepth = ThemeLayers.HeadingNumbers("project.yaml", null);

        // Assert
        Assert.Equal("project.yaml", withDepth.Source);
        Assert.Equal(("true", "3"), (Scalar(withDepth, "heading-numbers", "enabled"), Scalar(withDepth, "heading-numbers", "depth")));
        Assert.Equal("true", Scalar(withoutDepth, "heading-numbers", "enabled"));
        Assert.Null(Node(withoutDepth, "heading-numbers", "depth"));
    }

    /// <summary>
    ///     Proves that theme text is read to a tree without the keys of the header (<c>printmark-theme</c>, <c>extends</c>,
    ///     and <c>name</c>), and that text without the header, with another version, or that is not a map gives no tree
    ///     and a problem.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromText_HeaderAndShape_AreChecked()
    {
        // Act: a good theme, a theme without the header, a theme of another version, and a list
        var good = ThemeLayers.FromText("printmark-theme: 1\nname: mine\nextends: default\ntypography: {widows: 3}\n", "good.yaml", []);
        var noHeader = new List<Diagnostic>();
        var noHeaderTree = ThemeLayers.FromText("typography: {widows: 3}\n", "none.yaml", noHeader);
        var otherVersion = new List<Diagnostic>();
        var otherTree = ThemeLayers.FromText("printmark-theme: 2\n", "other.yaml", otherVersion);
        var list = new List<Diagnostic>();
        var listTree = ThemeLayers.FromText("- a\n- b\n", "list.yaml", list);

        // Assert: the tree of the good theme has its keys but none of the header
        Assert.NotNull(good);
        Assert.Equal("3", Scalar(good, "typography", "widows"));
        Assert.Null(Node(good, "name"));
        Assert.Null(Node(good, "printmark-theme"));
        Assert.Null(Node(good, "extends"));

        // Assert: the others give no tree and one problem each, with the source that was named
        Assert.Null(noHeaderTree);
        Assert.Null(otherTree);
        Assert.Null(listTree);
        var problems = new[] { noHeader, otherVersion, list }.Select(diagnostics => Assert.Single(diagnostics)).ToList();
        Assert.All(problems, problem => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem), (problem.Severity, problem.Code)));
        Assert.Equal(["none.yaml", "other.yaml", "list.yaml"], problems.Select(problem => problem.Source));
        Assert.Contains("printmark-theme: 1", problems[0].Message, StringComparison.Ordinal);
        Assert.Contains("must be a map", problems[2].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a theme file is read through the file scope, without the header keys, and that a file that is
    ///     missing, has no header, or that the YAML reader rejects gives no tree and a problem.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_GoodAndBadFiles_GiveTreeOrProblem()
    {
        // Arrange: a good file in a folder, a file without the header, and a file with a null value
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nname: Mine\ntypography: {widows: 3}\n");
        Write(scratch, "missing-header.yaml", "typography: {widows: 3}\n");
        Write(scratch, "null.yaml", "printmark-theme: 1\ntypography: {kerning: null}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var good = ThemeLayers.LoadFile(scope, "themes/t.yaml", [], []);
        var missingProblems = new List<Diagnostic>();
        var missing = ThemeLayers.LoadFile(scope, "nothing.yaml", [], missingProblems);
        var noHeaderProblems = new List<Diagnostic>();
        var noHeader = ThemeLayers.LoadFile(scope, "missing-header.yaml", [], noHeaderProblems);
        var nullProblems = new List<Diagnostic>();
        var nullValue = ThemeLayers.LoadFile(scope, "null.yaml", [], nullProblems);

        // Assert: the good file gives its keys without the header
        Assert.NotNull(good);
        Assert.Equal("3", Scalar(good, "typography", "widows"));
        Assert.Null(Node(good, "name"));

        // Assert: each bad file gives no tree and a problem
        Assert.Null(missing);
        Assert.Contains(missingProblems, d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Message.Contains("was not found", StringComparison.Ordinal));
        Assert.Null(noHeader);
        Assert.Contains(noHeaderProblems, d => d.Code == DiagnosticCodes.ProjectFileProblem && d.Message.Contains("printmark-theme: 1", StringComparison.Ordinal));
        Assert.Null(nullValue);
        Assert.Contains(nullProblems, d => d.Code == DiagnosticCodes.ProjectFileProblem);
    }

    /// <summary>
    ///     Proves that a theme file that extends the built-in theme or another file starts from that theme and changes
    ///     only what it names, and that the path of <c>extends</c> is relative to the file that names it.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_Extends_StartsFromTheParentTheme()
    {
        // Arrange: a file that extends the built-in theme, and a chain across folders
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "d.yaml", "printmark-theme: 1\nextends: default\ntypography: {widows: 3}\n");
        Write(scratch, "shared/base.yaml", "printmark-theme: 1\ntypography: {orphans: 4, widows: 9}\nstyles:\n  body: {size: 13}\n");
        Write(scratch, "a/child.yaml", "printmark-theme: 1\nextends: ../shared/base.yaml\ntypography: {widows: 3}\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var diagnostics = new List<Diagnostic>();
        var fromDefault = ThemeLayers.LoadFile(scope, "d.yaml", [], diagnostics);
        var fromBase = ThemeLayers.LoadFile(scope, "a/child.yaml", [], diagnostics);

        // Assert: the built-in values are under the file, and the file wins where it names a key
        Assert.Empty(diagnostics);
        Assert.Equal("11", Scalar(fromDefault, "styles", "body", "size"));
        Assert.Equal("3", Scalar(fromDefault, "typography", "widows"));

        // Assert: the parent in another folder is found, its keys are under the child, and the child wins
        Assert.Equal("4", Scalar(fromBase, "typography", "orphans"));
        Assert.Equal("3", Scalar(fromBase, "typography", "widows"));
        Assert.Equal("13", Scalar(fromBase, "styles", "body", "size"));
        Assert.Null(Node(fromBase, "extends"));
    }

    /// <summary>
    ///     Proves that themes that extend each other, or a theme that extends itself, give no tree and a theme cycle
    ///     problem.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_ExtendsCycle_IsThemeCycle()
    {
        // Arrange: two files that extend each other and a file that extends itself
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.yaml", "printmark-theme: 1\nextends: b.yaml\n");
        Write(scratch, "b.yaml", "printmark-theme: 1\nextends: a.yaml\n");
        Write(scratch, "self.yaml", "printmark-theme: 1\nextends: self.yaml\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var cycle = new List<Diagnostic>();
        var cycleResult = ThemeLayers.LoadFile(scope, "a.yaml", [], cycle);
        var selfCycle = new List<Diagnostic>();
        var selfResult = ThemeLayers.LoadFile(scope, "self.yaml", [], selfCycle);

        // Assert: no tree, and a problem with the code of a theme cycle that names the theme
        Assert.Null(cycleResult);
        Assert.Contains(cycle, d => d.Code == DiagnosticCodes.ThemeCycle && d.Message.Contains("extends itself", StringComparison.Ordinal));
        Assert.Null(selfResult);
        Assert.Contains(selfCycle, d => d.Code == DiagnosticCodes.ThemeCycle);
    }

    /// <summary>
    ///     Proves that a chain of <c>extends</c> of the greatest depth that is followed loads and that a chain that is one
    ///     file longer is a theme cycle problem.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_ExtendsChainDepth_IsLimited()
    {
        // Arrange: a chain of exactly the greatest depth, and a chain that is one file longer
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var depth = ThemeLayers.MaxExtendsDepth;
        for (var i = 0; i < depth; i++)
        {
            var more = i < depth - 1 ? $"extends: ok{i + 1}.yaml\n" : string.Empty;
            Write(scratch, $"ok{i}.yaml", "printmark-theme: 1\n" + more + $"typography: {{widows: {i + 1}}}\n");
        }

        for (var i = 0; i < depth + 1; i++)
        {
            var more = i < depth ? $"extends: long{i + 1}.yaml\n" : string.Empty;
            Write(scratch, $"long{i}.yaml", "printmark-theme: 1\n" + more);
        }

        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var okProblems = new List<Diagnostic>();
        var ok = ThemeLayers.LoadFile(scope, "ok0.yaml", [], okProblems);
        var longProblems = new List<Diagnostic>();
        var tooLong = ThemeLayers.LoadFile(scope, "long0.yaml", [], longProblems);

        // Assert: the chain of the greatest depth loads, with the key of the file at its start
        Assert.Empty(okProblems);
        Assert.Equal("1", Scalar(ok, "typography", "widows"));

        // Assert: the longer chain gives no tree and says how deep it may be
        Assert.Null(tooLong);
        Assert.Contains(longProblems, d => d.Code == DiagnosticCodes.ThemeCycle && d.Message.Contains($"more than {depth}", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the font paths of a theme file are rewritten to paths that exist: the folder of the theme file
    ///     first, then the resource folders of the project, and the path beside the theme file when there is none.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_FontPaths_AreFoundBesideTheFileThenInResourceFolders()
    {
        // Arrange: a theme with fonts that are beside it, in a resource folder, and nowhere
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts:\n  Beside: {regular: beside.ttf, bold: bold/beside-bold.ttf}\n  Shared: {regular: shared.ttf}\n  Nowhere: {regular: nowhere.ttf}\n");
        Write(scratch, "themes/beside.ttf", "font");
        Write(scratch, "themes/bold/beside-bold.ttf", "font");
        Write(scratch, "res/shared.ttf", "font");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.LoadFile(scope, "themes/t.yaml", ["res"], diagnostics);

        // Assert: the fonts beside the file are found there, the shared one in the resource folder, and the one
        // that is nowhere is named beside the file
        Assert.Empty(diagnostics);
        Assert.Equal("themes/beside.ttf", Scalar(tree, "fonts", "Beside", "regular"));
        Assert.Equal("themes/bold/beside-bold.ttf", Scalar(tree, "fonts", "Beside", "bold"));
        Assert.Equal("res/shared.ttf", Scalar(tree, "fonts", "Shared", "regular"));
        Assert.Equal("themes/nowhere.ttf", Scalar(tree, "fonts", "Nowhere", "regular"));
    }

    /// <summary>
    ///     Proves that the font path of a theme that another theme extends stays relative to the file that names it, so
    ///     that the merged tree holds paths that open whichever file named them.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_FontPathOfExtendedTheme_StaysRelativeToItsOwnFile()
    {
        // Arrange: a base theme in one folder with a font beside it, extended by a theme in another folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "shared/base.yaml", "printmark-theme: 1\nfonts:\n  Base: {regular: base.ttf}\n");
        Write(scratch, "shared/base.ttf", "font");
        Write(scratch, "a/child.yaml", "printmark-theme: 1\nextends: ../shared/base.yaml\nfonts:\n  Own: {regular: own.ttf}\n");
        Write(scratch, "a/own.ttf", "font");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var tree = ThemeLayers.LoadFile(scope, "a/child.yaml", [], []);

        // Assert: each font is named by the path of the file that holds it
        Assert.Equal("shared/base.ttf", Scalar(tree, "fonts", "Base", "regular"));
        Assert.Equal("a/own.ttf", Scalar(tree, "fonts", "Own", "regular"));
    }

    /// <summary>
    ///     Proves that the image paths of the layers and backgrounds of page templates are rewritten the same way, and that
    ///     a path with a field in it stays a template that is anchored to the folder of the theme file.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_ImagePaths_AreFoundBesideTheFileAndFieldPathsAreAnchored()
    {
        // Arrange: a template with a background and two image layers, one of which has a field in its path
        const string yaml = """
            printmark-theme: 1
            page-templates:
              cover:
                background: {image: art/background.png}
                layers:
                  - {id: logo, kind: image, src: logo.png}
                  - {id: hero, kind: image, src: "{part.hero}"}

            """;
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/t.yaml", yaml);
        Write(scratch, "themes/art/background.png", "image");
        Write(scratch, "themes/logo.png", "image");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var tree = ThemeLayers.LoadFile(scope, "themes/t.yaml", [], []);

        // Assert: the literal paths are beside the file and the path with a field keeps the field and the folder of the file
        Assert.Equal("themes/art/background.png", Scalar(tree, "page-templates", "cover", "background", "image"));
        var layers = Assert.IsType<YamlSequence>(Node(tree, "page-templates", "cover", "layers"));
        Assert.Equal("themes/logo.png", Scalar(layers.Items[0], "src"));
        Assert.Equal("themes/{part.hero}", Scalar(layers.Items[1], "src"));
    }

    /// <summary>
    ///     Proves that a field path of a nested theme keeps the folder of the theme file that named it, so that a theme with
    ///     its own folder of images wins over a resource folder that holds the same relative path (findings ThemeLayers#1
    ///     and #3).
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_NestedThemeFieldPaths_KeepTheFolderOfTheNamingTheme()
    {
        // Arrange: a parent theme in themes/base, a child in themes/child, and a resource folder; both folders and the
        // resource folder hold an images folder, and each theme names its image through a field
        const string parent = "printmark-theme: 1\npage-templates:\n  cover:\n    layers:\n      - {id: hero, kind: image, src: \"images/{part.hero}\"}\n";
        const string child = "printmark-theme: 1\nextends: ../base/base.yaml\npage-templates:\n  back:\n    layers:\n      - {id: logo, kind: image, src: \"art/{part.logo}.png\"}\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/base/base.yaml", parent);
        Write(scratch, "themes/base/images/keep.txt", "x");
        Write(scratch, "themes/child/child.yaml", child);
        Write(scratch, "themes/child/art/keep.txt", "x");
        Write(scratch, "res/images/keep.txt", "x");
        Write(scratch, "res/art/keep.txt", "x");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var tree = ThemeLayers.LoadFile(scope, "themes/child/child.yaml", ["res"], []);

        // Assert: each field path starts at the folder of the theme file that wrote it, not at the resource folder
        Assert.Equal("themes/base/images/{part.hero}", Scalar(Assert.IsType<YamlSequence>(Node(tree, "page-templates", "cover", "layers")).Items[0], "src"));
        Assert.Equal("themes/child/art/{part.logo}.png", Scalar(Assert.IsType<YamlSequence>(Node(tree, "page-templates", "back", "layers")).Items[0], "src"));
    }

    /// <summary>
    ///     Proves that a field path whose folder part is in no theme folder but in the resource folder is anchored there, so
    ///     the resource fallback still works for field paths.
    /// </summary>
    [Fact]
    public void ThemeLayers_LoadFile_FieldPathInResourceFolder_IsAnchoredToTheResourceFolder()
    {
        // Arrange: the folder 'shared' exists only in the resource folder
        const string yaml = "printmark-theme: 1\npage-templates:\n  cover:\n    layers:\n      - {id: hero, kind: image, src: \"shared/{part.hero}\"}\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/t.yaml", yaml);
        Write(scratch, "res/shared/keep.txt", "x");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        var tree = ThemeLayers.LoadFile(scope, "themes/t.yaml", ["res"], []);

        // Assert
        Assert.Equal("res/shared/{part.hero}", Scalar(Assert.IsType<YamlSequence>(Node(tree, "page-templates", "cover", "layers")).Items[0], "src"));
    }

    /// <summary>
    ///     Proves bug B8 at the unit level: the shared resolver rewrites the font and image paths of any tree (the overrides
    ///     of a project) against the given folder and resource path.
    /// </summary>
    [Fact]
    public void ThemeLayers_ResolveResources_FontAndImagePaths_AreResolvedAgainstFolderAndResourcePath()
    {
        // Arrange: a tree that names a font in the folder and an image only in the resource folder
        const string yaml = "fonts:\n  Mine: {regular: mine.ttf}\npage-templates:\n  cover:\n    layers:\n      - {id: logo, kind: image, src: logo.png}\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/mine.ttf", "font");
        Write(scratch, "res/logo.png", "image");
        using var scope = Scope.Trusted(scratch.Path);
        var tree = Assert.IsType<YamlMap>(YamlReader.Read(yaml, "overrides", []));

        // Act
        var resolved = ThemeLayers.ResolveResources(tree, scope, "p", ["res"]);

        // Assert
        Assert.Equal("p/mine.ttf", Scalar(resolved, "fonts", "Mine", "regular"));
        Assert.Equal("res/logo.png", Scalar(Assert.IsType<YamlSequence>(Node(resolved, "page-templates", "cover", "layers")).Items[0], "src"));
    }

    /// <summary>
    ///     Proves that a theme read from text that extends anything other than the built-in theme is rejected with PM0012
    ///     instead of silently losing the inheritance (finding ThemeLayers#2).
    /// </summary>
    [Fact]
    public void ThemeLayers_FromText_ExtendsOtherThanDefault_IsReportedAsError()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var tree = ThemeLayers.FromText("printmark-theme: 1\nextends: other.yaml\n", "text", diagnostics);
        var accepted = ThemeLayers.FromText("printmark-theme: 1\nextends: default\n", "text", []);

        // Assert
        Assert.Null(tree);
        var problem = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, 2), (problem.Severity, problem.Code, problem.Line));
        Assert.NotNull(accepted);
    }

    /// <summary>
    ///     Proves that a theme source is read like text (header and <c>extends</c> rules, the header keys stripped) and that
    ///     <see cref="ThemeLayers.FromText"/> is not changed by it: text with nothing in it still gives no tree and no
    ///     diagnostic there, where the source reports it.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromSource_Text_ReadsLikeFromTextAndReportsEmptyText()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var tree = ThemeLayers.FromSource(new ThemeSource("brand", "printmark-theme: 1\nname: x\ntypography: {widows: 3}\n"), null, [], diagnostics);
        var extends = ThemeLayers.FromSource(new ThemeSource("ext", "printmark-theme: 1\nextends: other.yaml\n"), null, [], diagnostics);
        var viaText = ThemeLayers.FromText("  \n", "text", diagnostics);
        var empty = ThemeLayers.FromSource(new ThemeSource("blank", "# nothing\n"), null, [], diagnostics);

        // Assert: the header keys are stripped and the settings are there
        Assert.Null(Node(tree, "printmark-theme"));
        Assert.Null(Node(tree, "name"));
        Assert.Equal("3", Scalar(tree, "typography", "widows"));

        // Assert: the other-extends problem is the one of FromText, FromText stays silent about empty text, the source reports it
        Assert.Null(extends);
        Assert.Null(viaText);
        Assert.Null(empty);
        Assert.Collection(
            diagnostics,
            first => Assert.Equal(("ext", 2), (first.Source, first.Line)),
            second =>
            {
                Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, "blank"), (second.Severity, second.Code, second.Source));
                Assert.Contains("is empty", second.Message, StringComparison.Ordinal);
            });
    }

    /// <summary>
    ///     Proves that a theme source resolves the fonts and images it names against its base folder and then the resource
    ///     folders when it has a scope, and leaves the paths as written when it has none.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromSource_Resources_AreResolvedAgainstTheBaseFolderOnlyWithAScope()
    {
        // Arrange: a font in the base folder, a font in a resource folder, an image in neither
        const string yaml = "printmark-theme: 1\nfonts:\n  Beside: {regular: beside.ttf}\n  Shared: {regular: shared.ttf}\npage-templates:\n  cover:\n    layers:\n      - {id: logo, kind: image, src: logo.png}\n";
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "assets/beside.ttf", "font");
        Write(scratch, "res/shared.ttf", "font");
        using var scope = Scope.Trusted(scratch.Path);
        var source = new ThemeSource("brand", yaml) { BaseFolder = "assets" };

        // Act
        var diagnostics = new List<Diagnostic>();
        var withScope = ThemeLayers.FromSource(source, scope, ["res"], diagnostics);
        var withoutScope = ThemeLayers.FromSource(source, null, ["res"], diagnostics);
        var list = ThemeLayers.FromSources([source, new ThemeSource("bad", "x: 1\n")], scope, [], diagnostics);

        // Assert: found beside the source, found in the resource folder, and an image that is nowhere is named in the base folder
        Assert.Equal("assets/beside.ttf", Scalar(withScope, "fonts", "Beside", "regular"));
        Assert.Equal("res/shared.ttf", Scalar(withScope, "fonts", "Shared", "regular"));
        Assert.Equal("assets/logo.png", Scalar(Assert.IsType<YamlSequence>(Node(withScope, "page-templates", "cover", "layers")).Items[0], "src"));

        // Assert: without a scope nothing is rewritten
        Assert.Equal("beside.ttf", Scalar(withoutScope, "fonts", "Beside", "regular"));
        Assert.Equal("logo.png", Scalar(Assert.IsType<YamlSequence>(Node(withoutScope, "page-templates", "cover", "layers")).Items[0], "src"));

        // Assert: a list gives one entry per source, in order, with null for the one that cannot be used
        Assert.Equal(2, list.Count);
        Assert.NotNull(list[0]);
        Assert.Null(list[1]);
        Assert.Single(diagnostics);
    }

    /// <summary>
    ///     Proves that the constants of a theme layer like every other key: by name through the extends chain, theme
    ///     files, and the overrides of the project, where the higher layer wins, and a constant that no higher layer names
    ///     is kept.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_ConstantsAcrossFileOverridesAndExtends_HigherLayerWins()
    {
        // Arrange: a parent file, a child file that extends it, and the overrides of a project
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "base.yaml", "printmark-theme: 1\nconstants: {a: base, b: base, c: base}\n");
        Write(scratch, "child.yaml", "printmark-theme: 1\nextends: base.yaml\nconstants: {b: child}\n");
        using var scope = Scope.Trusted(scratch.Path);
        var diagnostics = new List<Diagnostic>();
        var child = ThemeLayers.LoadFile(scope, "child.yaml", [], diagnostics);
        var overrides = Text("constants: {c: overrides, d: overrides}\n");

        // Act
        var merged = ThemeLayers.Layer([ThemeLayers.BuiltIn(), child, overrides]);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal("base", Scalar(merged, "constants", "a"));
        Assert.Equal("child", Scalar(merged, "constants", "b"));
        Assert.Equal("overrides", Scalar(merged, "constants", "c"));
        Assert.Equal("overrides", Scalar(merged, "constants", "d"));
        Assert.Null(Node(ThemeLayers.BuiltIn(), "constants"));
    }

    /// <summary>
    ///     Proves that a list that a constant holds under the name <c>layers</c> (at any depth of the constants) is
    ///     replaced by the higher list like every other list, and that only the <c>layers</c> of a page template merge
    ///     by id.
    /// </summary>
    [Fact]
    public void ThemeLayers_Layer_ConstantNamedLayers_IsReplacedByTheHigherList()
    {
        // Arrange
        var lower = Text("constants: {layers: [base, more], group: {layers: [x, y]}}\npage-templates:\n  default:\n    layers: [{id: a, text: lower}]\n");
        var higher = Text("constants: {layers: [top], group: {layers: [z]}}\npage-templates:\n  default:\n    layers: [{id: a, enabled: false}, {id: b}]\n");

        // Act
        var merged = ThemeLayers.Layer([lower, higher]);

        // Assert: the lists of constants are replaced, the layers of the page template are merged by id
        Assert.Equal(["top"], ((YamlSequence)Node(merged, "constants", "layers")!).Items.Cast<YamlScalar>().Select(item => item.Value));
        Assert.Equal(["z"], ((YamlSequence)Node(merged, "constants", "group", "layers")!).Items.Cast<YamlScalar>().Select(item => item.Value));
        var layers = ((YamlSequence)Node(merged, "page-templates", "default", "layers")!).Items;
        Assert.Equal(2, layers.Count);
        Assert.Equal("lower", Scalar(layers[0], "text"));
        Assert.Equal("false", Scalar(layers[0], "enabled"));
    }

    /// <summary>
    ///     Proves that the assets of a host theme file are rewritten to references that lie in the folder of the file
    ///     (never searched along the resource path of the project), are registered with the assets, and can be read
    ///     through them; this covers fonts, layer images, background images, and an image path with a field.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromSource_HostSource_RewritesAssetsRelativeToItsFolderAndRegistersThem()
    {
        // Arrange: a theme with every kind of asset, a resource folder that holds a font of the same name, and no font beside the theme
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts:\n  Brand: {regular: brand.ttf}\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: img/logo.png, box: {left: 1, top: 1, width: 2, height: 2}}\n      - {id: hero, kind: image, src: 'img/{part.hero}.png', box: {left: 1, top: 1, width: 2, height: 2}}\n    background: {image: bg.png}\n");
        Write(scratch, "themes/img/logo.png", "logo");
        Write(scratch, "res/brand.ttf", "font");
        using var host = Scope.Trusted(scratch.Path);
        var source = ThemeSource.FromHostFile(host, "themes/t.yaml");
        var assets = new ThemeAssets();
        var diagnostics = new List<Diagnostic>();

        // Act
        var tree = ThemeLayers.FromSource(source, null, ["res"], diagnostics, assets);

        // Assert: every reference starts at the folder of the theme, the resource folder was not used, and the assets read the logo
        Assert.Empty(diagnostics);
        Assert.Equal("themes/brand.ttf", Scalar(tree, "fonts", "Brand", "regular"));
        var layers = ((YamlSequence)Node(tree, "page-templates", "default", "layers")!).Items;
        Assert.Equal("themes/img/logo.png", Scalar(layers[0], "src"));
        Assert.Equal("themes/img/{part.hero}.png", Scalar(layers[1], "src"));
        Assert.Equal("themes/bg.png", Scalar(tree, "page-templates", "default", "background", "image"));
        Assert.False(assets.IsEmpty);
        Assert.True(assets.TryOpen("themes/img/logo.png", ContentLocation.Root, out var logo, out _));
        logo.Dispose();
        Assert.False(assets.TryOpen("res/brand.ttf", ContentLocation.Root, out _, out _));
    }

    /// <summary>
    ///     Proves that a host theme file that extends another file reads the assets of each file from the folder of that
    ///     file, so that the merged tree holds the right reference for each, and that the cycle and depth rules apply to the
    ///     chain.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromSource_HostSourceExtendsChain_EachFileKeepsItsOwnFolder()
    {
        // Arrange: a child in one folder that extends a base in another, and two files that extend each other
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/base/b.yaml", "printmark-theme: 1\nfonts:\n  Base: {regular: base.ttf}\n");
        Write(scratch, "themes/base/base.ttf", "base font");
        Write(scratch, "themes/child/c.yaml", "printmark-theme: 1\nextends: ../base/b.yaml\nfonts:\n  Child: {regular: child.ttf}\n");
        Write(scratch, "themes/child/child.ttf", "child font");
        Write(scratch, "themes/a.yaml", "printmark-theme: 1\nextends: b.yaml\n");
        Write(scratch, "themes/b.yaml", "printmark-theme: 1\nextends: a.yaml\n");
        using var host = Scope.Trusted(scratch.Path);
        var assets = new ThemeAssets();
        var diagnostics = new List<Diagnostic>();
        var cycleDiagnostics = new List<Diagnostic>();

        // Act
        var tree = ThemeLayers.FromSource(ThemeSource.FromHostFile(host, "themes/child/c.yaml"), null, [], diagnostics, assets);
        var cycle = ThemeLayers.FromSource(ThemeSource.FromHostFile(host, "themes/a.yaml"), null, [], cycleDiagnostics, new ThemeAssets());

        // Assert: each font is named beside its own file, and the assets read both
        Assert.Empty(diagnostics);
        Assert.Equal("themes/base/base.ttf", Scalar(tree, "fonts", "Base", "regular"));
        Assert.Equal("themes/child/child.ttf", Scalar(tree, "fonts", "Child", "regular"));
        foreach (var reference in new[] { "themes/base/base.ttf", "themes/child/child.ttf" })
        {
            Assert.True(assets.TryOpen(reference, ContentLocation.Root, out var opened, out _));
            opened.Dispose();
        }

        Assert.Null(cycle);
        Assert.Equal(DiagnosticCodes.ThemeCycle, Assert.Single(cycleDiagnostics).Code);
    }

    /// <summary>
    ///     Proves that a host theme file that cannot be read does not throw when its source is made, and is reported as a
    ///     PM0012 error that names the file when the source is applied, with no layer.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromSource_HostSourceOfAMissingFile_ReportsPm0012AndGivesNoLayer()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "work"));
        Write(scratch, "outside.yaml", "printmark-theme: 1\n");
        using var host = Scope.Trusted(scratch.Path);
        using var narrow = Scope.Create(new ScopeOptions { BaseDirectory = scratch.Path, LinkMode = LinkMode.Within, Roots = ["work"] });
        var diagnostics = new List<Diagnostic>();

        // Act
        var missing = ThemeLayers.FromSource(ThemeSource.FromHostFile(host, "nope.yaml"), null, [], diagnostics, new ThemeAssets());
        var refused = ThemeLayers.FromSource(ThemeSource.FromHostFile(narrow, "outside.yaml"), null, [], diagnostics, new ThemeAssets());

        // Assert
        Assert.Null(missing);
        Assert.Null(refused);
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticCodes.ProjectFileProblem, d.Code));
        Assert.Equal("nope.yaml", diagnostics[0].Source);
        Assert.Contains("was not found", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Equal("outside.yaml", diagnostics[1].Source);
    }

    /// <summary>
    ///     Proves that a parent segment in the path of an asset of a host theme is kept in the reference (not resolved
    ///     away), so that the real path of the opened file refuses it, also when the file is inside the base folder.
    /// </summary>
    [Fact]
    public void ThemeLayers_FromSource_HostSourceWithParentSegment_KeepsItSoTheAssetsRefuseIt()
    {
        // Arrange: the font is beside the folder of the theme, in the base folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/t.yaml", "printmark-theme: 1\nfonts:\n  Up: {regular: ../up.ttf}\n");
        Write(scratch, "up.ttf", "font");
        using var host = Scope.Trusted(scratch.Path);
        var assets = new ThemeAssets();
        var tree = ThemeLayers.FromSource(ThemeSource.FromHostFile(host, "themes/t.yaml"), null, [], [], assets);

        // Act
        var reference = Scalar(tree, "fonts", "Up", "regular")!;
        var opened = assets.TryOpen(reference, ContentLocation.Root, out _, out var decision);

        // Assert
        Assert.Equal("themes/../up.ttf", reference);
        Assert.False(opened);
        Assert.Equal(PathFault.Denied, decision.Fault);
    }
}
