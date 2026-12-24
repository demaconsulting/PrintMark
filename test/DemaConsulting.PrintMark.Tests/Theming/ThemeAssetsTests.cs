using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the resolver of the assets of host themes (a unit of ThemeLayers): the references that theme files
///     register, what it opens, and what it leaves to the content resolver. The unit uses the file scope and the resolver
///     decorators of FileScope, which are documented dependencies.
/// </summary>
public class ThemeAssetsTests
{
    /// <summary>
    ///     Writes a text file below the scratch folder, creating the folders.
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
    ///     Reads a file through a resolver as text.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="reference">The reference to open.</param>
    /// <param name="decision">Receives the decision.</param>
    /// <returns>The text, or <see langword="null"/> when the reference was not opened.</returns>
    private static string? Read(IResourceResolver resolver, string reference, out PathDecision decision)
    {
        if (!resolver.TryOpen(reference, ContentLocation.Root, out var resource, out decision))
        {
            return null;
        }

        using (resource)
        {
            using var reader = new StreamReader(resource.Stream);
            return reader.ReadToEnd();
        }
    }

    /// <summary>
    ///     Proves that a reference is the folder of the theme file and the path as written, joined without resolving a
    ///     parent segment (which the real path of the opened file refuses later), with <c>${.}</c> standing for the folder
    ///     and a folder outside the base folder of the host written fully qualified.
    /// </summary>
    [Fact]
    public void ThemeAssets_Add_JoinsFolderAndTextWithoutResolvingParentSegments()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "base", "themes"));
        Directory.CreateDirectory(Path.Join(scratch.Path, "shared"));
        using var host = Scope.Trusted(Path.Join(scratch.Path, "base"));
        var assets = new ThemeAssets();

        // Act
        var nested = assets.Add(host, "themes", "fonts/a.ttf", templated: false);
        var parent = assets.Add(host, "themes", "../b.ttf", templated: false);
        var atBase = assets.Add(host, string.Empty, "c.ttf", templated: false);
        var anchored = assets.Add(host, "themes", "${.}/d.ttf", templated: false);
        var field = assets.Add(host, "themes", "img/{part.hero}.png", templated: true);
        var outside = assets.Add(host, "../shared", "e.ttf", templated: false);

        // Assert
        Assert.Equal("themes/fonts/a.ttf", nested);
        Assert.Equal("themes/../b.ttf", parent);
        Assert.Equal("c.ttf", atBase);
        Assert.Equal("themes/d.ttf", anchored);
        Assert.Equal("themes/img/{part.hero}.png", field);
        Assert.Equal(FsPath.ToForwardSlashes(host.Resolve("../shared")) + "/e.ttf", outside);
        Assert.False(assets.IsEmpty);
        Assert.True(new ThemeAssets().IsEmpty);
    }

    /// <summary>
    ///     Proves that a registered reference is read from the folder of the theme through the host scope, that a registered
    ///     file that is not there is a refusal (not a miss) that names the file and the folder of the theme, and that a
    ///     reference that no theme named is a miss even when the file is in the folder of the theme, so that it is the content
    ///     resolver's to judge.
    /// </summary>
    [Fact]
    public void ThemeAssets_TryOpen_RegisteredReferenceInTheFolder_IsOpenedAndTheRestIsAMiss()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/a.ttf", "font a");
        Write(scratch, "themes/other.ttf", "font other");
        using var host = Scope.Trusted(scratch.Path);
        var assets = new ThemeAssets();
        var reference = assets.Add(host, "themes", "a.ttf", templated: false);
        var absent = assets.Add(host, "themes", "absent.ttf", templated: false);

        // Act
        var opened = Read(assets, reference, out _);
        var missing = Read(assets, absent, out var missingDecision);
        var unregistered = Read(assets, "themes/other.ttf", out var unregisteredDecision);

        // Assert: the file that the theme names and lacks is a refusal that says which file and which folder
        Assert.Equal("font a", opened);
        Assert.Null(missing);
        Assert.False(missingDecision.IsMissing());
        Assert.Equal(PathFault.Denied, missingDecision.Fault);
        Assert.Contains("'themes/absent.ttf'", missingDecision.Message, StringComparison.Ordinal);
        Assert.Contains("'themes'", missingDecision.Message, StringComparison.Ordinal);
        Assert.Null(unregistered);
        Assert.True(unregisteredDecision.IsMissing());
    }

    /// <summary>
    ///     Proves that a file that a theme names and lacks is not supplied by a file of the same name in the content: through
    ///     a layered resolver the content file is never read, for a reference at the base folder and one in a folder, for a
    ///     content scope and for resources held in memory, while a reference that no theme named still reaches the content
    ///     resolver.
    /// </summary>
    /// <param name="memory">Whether the content is held in memory rather than in a scope.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThemeAssets_In_RegisteredButMissingReference_IsNeverReadFromTheContent(bool memory)
    {
        // Arrange: the theme folder lacks fonts/x.otf, while the content holds the same relative path and the same name
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Directory.CreateDirectory(Path.Join(scratch.Path, "themes"));
        Write(scratch, "docs/themes/fonts/x.otf", "content font");
        Write(scratch, "docs/fonts/x.otf", "content font at the root");
        Write(scratch, "docs/other.otf", "content other");
        using var host = Scope.Trusted(scratch.Path);
        using var contentScope = Scope.Contained(Path.Join(scratch.Path, "docs"), [Path.Join(scratch.Path, "docs")], LinkMode.Within);
        var recording = new MemoryResources()
            .Add("themes/fonts/x.otf", "content font")
            .Add("fonts/x.otf", "content font at the root")
            .Add("other.otf", "content other")
            .Recording();
        IResourceResolver content = memory ? recording : contentScope;
        var assets = new ThemeAssets();
        var inFolder = assets.Add(host, "themes", "fonts/x.otf", templated: false);
        var atBase = assets.Add(host, string.Empty, "fonts/x.otf", templated: false);
        var layered = assets.In(content)!;

        // Act
        var folderText = Read(layered, inFolder, out var folderDecision);
        var baseText = Read(layered, atBase, out var baseDecision);
        var unnamed = Read(layered, "other.otf", out _);

        // Assert: neither reference reads the content file, each is refused with the missing file named, and a reference
        // that no theme named is the content's
        Assert.Null(folderText);
        Assert.Null(baseText);
        foreach (var decision in new[] { folderDecision, baseDecision })
        {
            Assert.False(decision.IsMissing());
            Assert.False(decision.IsAllowed);
            Assert.Contains("fonts/x.otf", decision.Message, StringComparison.Ordinal);
        }

        Assert.Contains("'themes'", folderDecision.Message, StringComparison.Ordinal);
        Assert.Contains("the base folder", baseDecision.Message, StringComparison.Ordinal);
        Assert.Equal("content other", unnamed);
        if (memory)
        {
            Assert.DoesNotContain(recording.Accesses, access => access.Location is not null && access.Reference.Contains("fonts/x.otf", StringComparison.Ordinal));
        }
    }

    /// <summary>
    ///     Proves that a registered reference whose opened file is outside the folder of the theme (a parent segment)
    ///     is refused as a denial, not reported as a miss, so that no layer below can supply it.
    /// </summary>
    [Fact]
    public void ThemeAssets_TryOpen_ParentSegmentLeavingTheFolder_IsDeniedNotAMiss()
    {
        // Arrange: a file beside the folder of the theme, and one inside a sibling folder
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/a.ttf", "inside");
        Write(scratch, "outside.ttf", "outside");
        Write(scratch, "sibling/s.ttf", "sibling");
        using var host = Scope.Trusted(scratch.Path);
        var assets = new ThemeAssets();
        var up = assets.Add(host, "themes", "../outside.ttf", templated: false);
        var sibling = assets.Add(host, "themes", "../sibling/s.ttf", templated: false);
        var comeBack = assets.Add(host, "themes", "../themes/a.ttf", templated: false);

        // Act
        var upText = Read(assets, up, out var upDecision);
        var siblingText = Read(assets, sibling, out var siblingDecision);
        var comeBackText = Read(assets, comeBack, out _);

        // Assert: the two that leave the folder are denied with the reason; the one that comes back is inside
        Assert.Null(upText);
        Assert.Null(siblingText);
        foreach (var decision in new[] { upDecision, siblingDecision })
        {
            Assert.Equal(PathFault.Denied, decision.Fault);
            Assert.False(decision.IsMissing());
            Assert.Contains("outside the folder of the theme", decision.Message, StringComparison.Ordinal);
        }

        Assert.Equal("inside", comeBackText);
    }

    /// <summary>
    ///     Proves that a reference with a field matches a file name at the place of the field, and nothing else: not
    ///     another extension, and not a name that holds a folder separator.
    /// </summary>
    [Fact]
    public void ThemeAssets_TryOpen_ReferenceWithAField_MatchesOneNamePartOnly()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/img/hero-1.png", "one");
        Write(scratch, "themes/img/hero-1.txt", "text");
        Write(scratch, "themes/img/hero-a/b.png", "nested");
        using var host = Scope.Trusted(scratch.Path);
        var assets = new ThemeAssets();
        assets.Add(host, "themes", "img/hero-{part.hero}.png", templated: true);

        // Act
        var matching = Read(assets, "themes/img/hero-1.png", out _);
        var otherExtension = Read(assets, "themes/img/hero-1.txt", out var extensionDecision);
        var nested = Read(assets, "themes/img/hero-a/b.png", out var nestedDecision);

        // Assert
        Assert.Equal("one", matching);
        Assert.Null(otherExtension);
        Assert.True(extensionDecision.IsMissing());
        Assert.Null(nested);
        Assert.True(nestedDecision.IsMissing());
    }

    /// <summary>
    ///     Proves that layering the assets over a content resolver reads the registered references from the folder of the
    ///     theme although the content scope refuses that folder, leaves every other reference to the content scope (so a
    ///     file of the theme folder named by the document is still refused), and is the content resolver itself when
    ///     nothing was registered.
    /// </summary>
    [Fact]
    public void ThemeAssets_In_OverAContentScope_ReadsThemeReferencesAndLeavesTheRestToTheContentScope()
    {
        // Arrange: content in docs, theme assets outside the root
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/pic.png", "picture");
        Write(scratch, "themes/a.ttf", "font a");
        Write(scratch, "themes/b.ttf", "font b");
        using var host = Scope.Trusted(scratch.Path);
        using var content = Scope.Contained(scratch.Path, ["docs"]);
        var empty = new ThemeAssets();
        var assets = new ThemeAssets();
        var reference = assets.Add(host, "themes", "a.ttf", templated: false);
        var layered = assets.In(content)!;

        // Act
        var theme = Read(layered, reference, out _);
        var picture = Read(layered, "docs/pic.png", out _);
        var unnamed = Read(layered, "themes/b.ttf", out var unnamedDecision);

        // Assert
        Assert.Same(content, empty.In(content));
        Assert.Null(empty.In(null));
        Assert.Same(assets, assets.In(null));
        Assert.Equal("font a", theme);
        Assert.Equal("picture", picture);
        Assert.Null(unnamed);
        Assert.False(unnamedDecision.IsAllowed);
        Assert.False(unnamedDecision.IsMissing());
    }

    /// <summary>
    ///     Proves that the assets layer over files held in memory too: the references of a theme come from its folder, and
    ///     everything else from memory.
    /// </summary>
    [Fact]
    public void ThemeAssets_In_OverMemoryResources_ReadsThemeReferencesFromTheFolderAndTheRestFromMemory()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "themes/a.ttf", "font a");
        using var host = Scope.Trusted(scratch.Path);
        var memory = new MemoryResources();
        memory.Add("docs/pic.png", "picture");
        var assets = new ThemeAssets();
        var reference = assets.Add(host, "themes", "a.ttf", templated: false);
        var layered = assets.In(memory)!;

        // Act
        var theme = Read(layered, reference, out _);
        var picture = Read(layered, "docs/pic.png", out _);

        // Assert
        Assert.Equal("font a", theme);
        Assert.Equal("picture", picture);
    }
}
