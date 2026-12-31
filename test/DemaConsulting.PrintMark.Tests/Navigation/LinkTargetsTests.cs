using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Unit tests for the LinkTargets unit: inputs are found by their real path through a file scope, and by their
///     normalized names without one.
/// </summary>
public class LinkTargetsTests
{
    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Proves that a path with a parent segment names the same input as the plain path.
    /// </summary>
    [Fact]
    public void LinkTargets_TryFindSource_DotSegments_FindsInput()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "docs/a.md", "# A\n");
        Write(scratch, "docs/b.md", "# B\n");
        using var scope = Scope.Trusted(scratch.Path);
        var sources = new[] { MarkdownSource.FromFile(scope, "docs/a.md"), MarkdownSource.FromFile(scope, "docs/b.md") };
        var targets = LinkTargets.ForScope(sources, scope, null, string.Empty, false);

        // Act and assert
        Assert.True(targets.TryFindSource("docs/sub/../b.md", out var name));
        Assert.Equal("docs/b.md", name);
        Assert.False(targets.TryFindSource("docs/c.md", out _));
    }

    /// <summary>
    ///     Proves that a link written in another case finds the input exactly when the operating system compares paths
    ///     ignoring case (Windows and macOS), and does not on a case-sensitive system.
    /// </summary>
    [Fact]
    public void LinkTargets_TryFindSource_OtherCase_FollowsPathIdentityRuleOfTheSystem()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "Docs/Guide.md", "# Guide\n");
        using var scope = Scope.Trusted(scratch.Path);
        var targets = LinkTargets.ForScope([MarkdownSource.FromFile(scope, "Docs/Guide.md")], scope, null, string.Empty, false);
        var ignoresCase = PathIdentity.Comparer.Equals("a", "A");

        // Act
        var found = targets.TryFindSource("docs/guide.md", out var name);

        // Assert
        Assert.Equal(ignoresCase, found);
        if (found)
        {
            Assert.Equal("Docs/Guide.md", name);
        }
    }

    /// <summary>
    ///     Proves that without a file scope the inputs are compared by the identity rule of the system too: two names
    ///     that differ only in case are one input where case is ignored, and two inputs where it is not.
    /// </summary>
    [Fact]
    public void LinkTargets_ForNames_NamesDifferingInCase_FollowPathIdentityRuleOfTheSystem()
    {
        // Arrange
        var ignoresCase = PathIdentity.Comparer.Equals("a", "A");
        var targets = LinkTargets.ForNames([new MarkdownSource("A.md", "# A\n"), new MarkdownSource("a.md", "# a\n")], null, string.Empty, false);

        // Act
        var found = targets.TryFindSource("a.md", out var name);

        // Assert
        Assert.True(found);
        Assert.Equal(ignoresCase ? "A.md" : "a.md", name);
    }

    /// <summary>
    ///     Proves that a link between files of a document read through a scope is resolved by the parser.
    /// </summary>
    [Fact]
    public void LinkTargets_Parse_ScopeBased_ResolvesLinkAcrossFolders()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "p/a/one.md", "# One\n\n[two](../b/two.md#second)\n");
        Write(scratch, "p/b/two.md", "# Two\n\n## Second\n");
        using var scope = Scope.Trusted(scratch.Path);
        var sources = new[] { MarkdownSource.FromFile(scope, "p/a/one.md"), MarkdownSource.FromFile(scope, "p/b/two.md") };

        // Act
        var result = MarkdownParser.Parse(sources, LinkTargets.ForScope(sources, scope, null, "p", false), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var link = result.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Content).OfType<Link>().Single();
        Assert.Equal("s2#second", link.Destination);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that the path appended to the base address is relative to the root folder, that a file outside the
    ///     root folder is resolved against the base address too (stepping up from it), and that without a base address
    ///     there is no address.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_RootFolder_StripsRootAndResolvesOutside()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/blob/main", "proj", false);

        // Act and assert
        Assert.Equal("https://example.com/blob/main/src/x.cs#L1", targets.MakeUrl("proj/src/x.cs", "L1"));
        Assert.Equal("https://example.com/blob/other/x.cs", targets.MakeUrl("other/x.cs", string.Empty));
        Assert.Null(LinkTargets.None.MakeUrl("x.cs", string.Empty));
    }

    /// <summary>
    ///     Proves that a path that leaves the root folder is an RFC 3986 relative reference against the base address:
    ///     one or two levels up, from the base folder of the scope or from a folder below it.
    /// </summary>
    [Theory]
    [InlineData("", "../other/README.md", "https://example.com/repo/docs/other/README.md")]
    [InlineData("", "../../other/README.md", "https://example.com/repo/other/README.md")]
    [InlineData("proj", "other/README.md", "https://example.com/repo/docs/other/README.md")]
    [InlineData("proj", "../other/README.md", "https://example.com/repo/other/README.md")]
    [InlineData("a/b", "a/other/README.md", "https://example.com/repo/docs/other/README.md")]
    [InlineData("a/b", "other/README.md", "https://example.com/repo/other/README.md")]
    [InlineData("a/b", "a/b/../../../other/README.md", "https://example.com/other/README.md")]
    public void LinkTargets_MakeUrl_OutsideRoot_StepsUpFromBase(string root, string path, string expected)
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/repo/docs/proj/", root, false);

        // Act
        var url = targets.MakeUrl(path, string.Empty);

        // Assert
        Assert.Equal(expected, url);
    }

    /// <summary>
    ///     Proves that a base address without a trailing slash is a folder, so that stepping up leaves its last name
    ///     and not the name before it.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_BaseWithoutTrailingSlash_IsAFolder()
    {
        // Arrange
        var withoutSlash = LinkTargets.ForNames([], "https://example.com/repo/docs/proj", string.Empty, false);
        var withSlash = LinkTargets.ForNames([], "https://example.com/repo/docs/proj/", string.Empty, false);

        // Act and assert
        Assert.Equal("https://example.com/repo/docs/other/x.md", withoutSlash.MakeUrl("../other/x.md", string.Empty));
        Assert.Equal(withSlash.MakeUrl("../other/x.md", string.Empty), withoutSlash.MakeUrl("../other/x.md", string.Empty));
        Assert.Equal("https://example.com/repo/docs/proj/x.md", withoutSlash.MakeUrl("x.md", string.Empty));
    }

    /// <summary>
    ///     Proves that steps up beyond the host root stop at the host root (RFC 3986 section 5.2.4), without an error.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_AboveHostRoot_IsClampedAtTheRoot()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/a/", string.Empty, false);

        // Act
        var url = targets.MakeUrl("../../../x.md", string.Empty);

        // Assert
        Assert.Equal("https://example.com/x.md", url);
    }

    /// <summary>
    ///     Proves that a path that is only steps up is the folder above the base address.
    /// </summary>
    [Theory]
    [InlineData("..", "https://example.com/repo/docs/")]
    [InlineData("../..", "https://example.com/repo/")]
    public void LinkTargets_MakeUrl_OnlyStepsUp_IsTheParentFolder(string path, string expected)
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/repo/docs/proj/", string.Empty, false);

        // Act
        var url = targets.MakeUrl(path, string.Empty);

        // Assert
        Assert.Equal(expected, url);
    }

    /// <summary>
    ///     Proves that a root folder above the base folder of the scope has no relative path to a path that is not
    ///     under it, so that no address is made.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_RootAboveScopeBase_GivesNoAddress()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/repo/", "../proj", false);

        // Act and assert
        Assert.Null(targets.MakeUrl("x.md", string.Empty));
        Assert.Null(targets.MakeUrl("sub/x.md", string.Empty));
        Assert.Equal("https://example.com/repo/x.md", targets.MakeUrl("../proj/x.md", string.Empty));
    }

    /// <summary>
    ///     Proves that the root folder itself has no address, as before.
    /// </summary>
    [Theory]
    [InlineData("proj", "proj")]
    [InlineData("proj", "proj/")]
    [InlineData("", "")]
    [InlineData("", ".")]
    public void LinkTargets_MakeUrl_PathIsTheRootFolder_GivesNoAddress(string root, string path)
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/repo/", root, false);

        // Act and assert
        Assert.Null(targets.MakeUrl(path, string.Empty));
    }

    /// <summary>
    ///     Proves that the fragment of a path outside the root folder is kept and encoded.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_OutsideRootWithFragment_KeepsEncodedFragment()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/repo/docs/proj/", string.Empty, false);

        // Act
        var url = targets.MakeUrl("../other/README.md", "Get started");

        // Assert
        Assert.Equal("https://example.com/repo/docs/other/README.md#Get%20started", url);
    }

    /// <summary>
    ///     Proves that a colon in a name outside the root folder cannot turn the relative reference into an address
    ///     with another scheme.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_OutsideRootWithColon_StaysAPath()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/repo/docs/proj/", string.Empty, false);

        // Act
        var url = targets.MakeUrl("../x:y/z", string.Empty);

        // Assert
        Assert.Equal("https://example.com/repo/docs/x%3Ay/z", url);
    }

    /// <summary>
    ///     Proves that a path written with backslashes resolves like the one written with slashes on Windows, where the
    ///     backslash separates folders (elsewhere it is a character of a name).
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_BackslashPath_ResolvesLikeSlashesOnWindows()
    {
        // Arrange
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var targets = LinkTargets.ForNames([], "https://example.com/repo/docs/proj/", string.Empty, false);

        // Act and assert
        Assert.Equal(targets.MakeUrl("../other/README.md", string.Empty), targets.MakeUrl("..\\other\\README.md", string.Empty));
    }

    /// <summary>
    ///     Proves that an address for a file outside the project folder is made without opening any file: a project
    ///     read through a contained scope (whose policy refuses paths outside it) gives the address, whether the target
    ///     exists or not, and the same through a trusted scope.
    /// </summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void LinkTargets_Parse_OutsideFolderThroughScope_MakesAddressWithoutOpeningTheFile(bool contained, bool targetExists)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "proj/intro.md", "# Intro\n\n[A](../other/README.md#install)\n");
        if (targetExists)
        {
            Write(scratch, "other/README.md", "# Other\n");
        }

        var proj = Path.Join(scratch.Path, "proj");
        using var scope = contained ? Scope.Contained(proj, [proj], LinkMode.Block) : Scope.Trusted(scratch.Path);
        var name = contained ? "intro.md" : "proj/intro.md";
        var sources = new[] { MarkdownSource.FromFile(scope, name) };
        var targets = LinkTargets.ForScope(sources, scope, "https://example.com/repo/docs/proj/", contained ? string.Empty : "proj", true);

        // Act
        var result = MarkdownParser.Parse(sources, targets, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var link = result.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Content).OfType<Link>().Single();
        Assert.Equal("https://example.com/repo/docs/other/README.md#install", link.Uri);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    ///     Proves that without a file scope the inputs are found by their normalized names.
    /// </summary>
    [Fact]
    public void LinkTargets_ForNames_NormalizedNames_FindsInput()
    {
        // Arrange
        var targets = LinkTargets.ForNames([new MarkdownSource("docs/a.md", "# A\n"), new MarkdownSource("docs/b.md", "# B\n")], null, string.Empty, false);

        // Act and assert
        Assert.True(targets.TryFindSource("docs/sub/../b.md", out var name));
        Assert.Equal("docs/b.md", name);
        Assert.False(targets.TryFindSource("docs/c.md", out _));
        Assert.False(LinkTargets.None.TryFindSource("docs/a.md", out _));
    }

    /// <summary>
    ///     Proves that the settings given when the targets are made can be read back: the base address, the root folder,
    ///     and strict mode, which the targets without file knowledge do not have.
    /// </summary>
    [Fact]
    public void LinkTargets_ForNames_Settings_AreKept()
    {
        // Act
        var strict = LinkTargets.ForNames([], "https://example.com/repo", "proj", true);

        // Assert
        Assert.True(strict.Strict);
        Assert.Equal("https://example.com/repo", strict.BaseUrl);
        Assert.Equal("proj", strict.RootFolder);
        Assert.False(LinkTargets.None.Strict);
        Assert.Null(LinkTargets.None.BaseUrl);
        Assert.Equal(string.Empty, LinkTargets.None.RootFolder);
    }

    /// <summary>
    ///     Proves that the document-wide rule for anchors is on by default, can be turned off, and is on for the targets
    ///     without file knowledge.
    /// </summary>
    [Fact]
    public void LinkTargets_ForNames_DocumentWide_DefaultsOnAndCanBeTurnedOff()
    {
        // Act
        var defaults = LinkTargets.ForNames([], null, string.Empty, false);
        var off = LinkTargets.ForNames([], null, string.Empty, false, documentWide: false);

        // Assert
        Assert.True(defaults.DocumentWide);
        Assert.False(off.DocumentWide);
        Assert.True(LinkTargets.None.DocumentWide);
    }

    /// <summary>
    ///     Proves that the first-anchor setting is off by default, is kept when it is set, and is off for the targets
    ///     without file knowledge.
    /// </summary>
    [Fact]
    public void LinkTargets_ForNames_FirstAnchorWins_DefaultsOffAndIsKept()
    {
        // Act
        var defaults = LinkTargets.ForNames([], null, string.Empty, false);
        var first = LinkTargets.ForNames([], null, string.Empty, false, firstAnchorWins: true);

        // Assert
        Assert.False(defaults.FirstAnchorWins);
        Assert.True(first.FirstAnchorWins);
        Assert.True(first.DocumentWide);
        Assert.False(LinkTargets.None.FirstAnchorWins);
    }

    /// <summary>
    ///     Proves that a path segment of an address is escaped, that a path that climbs out of the folder is the folder
    ///     above the base address, and that an empty path gets no address.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_SpecialCharactersAndEscapingPaths_EscapedOrResolved()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/blob/main/", string.Empty, false);

        // Act and assert
        Assert.Equal("https://example.com/blob/main/src/a%20b.cs", targets.MakeUrl("src/a b.cs", string.Empty));
        Assert.Equal("https://example.com/blob/", targets.MakeUrl("..", string.Empty));
        Assert.Equal("https://example.com/blob/x.cs", targets.MakeUrl("../x.cs", string.Empty));
        Assert.Null(targets.MakeUrl(string.Empty, string.Empty));
    }

    /// <summary>
    ///     Proves that a root folder or a path written with dot segments (as a project file given as
    ///     <c>./printmark.yaml</c> produces) is judged by where it points and not by its spelling.
    /// </summary>
    [Theory]
    [InlineData("./", "src/x.cs")]
    [InlineData(".", "./src/x.cs")]
    [InlineData("proj/", "proj/./src/x.cs")]
    [InlineData("./proj", "proj/sub/../src/x.cs")]
    [InlineData("proj/sub/..", "proj/src/x.cs")]
    public void LinkTargets_MakeUrl_DotSegmentsInRootOrPath_AreNormalized(string root, string path)
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/blob/main", root, false);

        // Act
        var url = targets.MakeUrl(path, string.Empty);

        // Assert
        Assert.Equal("https://example.com/blob/main/src/x.cs", url);
    }

    /// <summary>
    ///     Proves that a path that leaves the root folder through dot segments resolves against the base address.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_DotSegmentsLeavingRoot_ResolveAgainstBase()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/blob/main", "./proj", false);

        // Act
        var outside = targets.MakeUrl("proj/../other/x.cs", string.Empty);

        // Assert
        Assert.Equal("https://example.com/blob/other/x.cs", outside);
    }

    /// <summary>
    ///     Proves that the fragment is encoded as a URI component: a space, a number sign, a non-ASCII letter, and
    ///     reserved characters cannot change the meaning of the address.
    /// </summary>
    [Fact]
    public void LinkTargets_MakeUrl_FragmentWithReservedCharacters_IsEncoded()
    {
        // Arrange
        var targets = LinkTargets.ForNames([], "https://example.com/blob/main", string.Empty, false);

        // Act
        var url = targets.MakeUrl("src/x.cs", "a b#c?d&e/" + char.ConvertFromUtf32(0x00FC));

        // Assert
        Assert.Equal("https://example.com/blob/main/src/x.cs#a%20b%23c%3Fd%26e%2F%C3%BC", url);
    }

    /// <summary>
    ///     Proves that a base address with a query or a fragment is not a usable base address, so that no address that
    ///     appends a path after the query can be made.
    /// </summary>
    [Theory]
    [InlineData("https://example.com/blob/main?ref=x")]
    [InlineData("https://example.com/blob/main#top")]
    [InlineData("https://example.com/blob/main/?")]
    public void LinkTargets_MakeUrl_BaseUrlWithQueryOrFragment_GivesNoAddress(string baseUrl)
    {
        // Arrange
        var targets = LinkTargets.ForNames([], baseUrl, string.Empty, false);

        // Act
        var url = targets.MakeUrl("src/x.cs", string.Empty);

        // Assert
        Assert.False(LinkTargets.IsValidBaseUrl(baseUrl));
        Assert.Null(url);
    }

    /// <summary>
    ///     Proves that missing sources are rejected when the targets are made.
    /// </summary>
    [Fact]
    public void LinkTargets_ForNames_NullSources_ThrowsArgumentNullException()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => LinkTargets.ForNames(null!, null, string.Empty, false));
    }

    /// <summary>
    ///     Proves which texts are accepted as a base address.
    /// </summary>
    [Theory]
    [InlineData("https://example.com/x/", true)]
    [InlineData("http://example.com", true)]
    [InlineData("ftp://example.com", false)]
    [InlineData("relative/path", false)]
    [InlineData("https://example.com/x?y=1", false)]
    [InlineData("https://example.com/x#frag", false)]
    [InlineData(null, false)]
    public void LinkTargets_IsValidBaseUrl_Text_AcceptsWebAddressesOnly(string? text, bool expected)
    {
        // Act and assert
        Assert.Equal(expected, LinkTargets.IsValidBaseUrl(text));
    }
}
