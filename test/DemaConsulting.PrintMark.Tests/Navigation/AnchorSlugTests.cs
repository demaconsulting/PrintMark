using DemaConsulting.PrintMark.Navigation;

namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Unit tests for the heading anchors: the slug rules, custom identifiers, and the per-file numbering of repeats.
/// </summary>
public class AnchorSlugTests
{
    /// <summary>
    ///     Proves the slug rules on typical heading texts.
    /// </summary>
    [Theory]
    [InlineData("Hello, World!", "hello-world")]
    [InlineData("A - B", "a---b")]
    [InlineData("Foo_Bar", "foo_bar")]
    [InlineData("What is 1.2?", "what-is-12")]
    [InlineData("!!!", "heading")]
    [InlineData("Code `x` here", "code-x-here")]
    public void AnchorSlug_Slug_HeadingText_FollowsGitHubRules(string text, string expected)
    {
        // Act and assert
        Assert.Equal(expected, AnchorSlug.Slug(text.Replace("`", string.Empty, StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a letter outside the basic Latin range is kept and converted to lower case.
    /// </summary>
    [Fact]
    public void AnchorSlug_Slug_NonAsciiLetter_IsKeptInLowerCase()
    {
        // Arrange: an upper case letter U with diaeresis between two plain letters
        var text = "x" + char.ConvertFromUtf32(0x00DC) + "y";

        // Act and assert
        Assert.Equal("x" + char.ConvertFromUtf32(0x00FC) + "y", AnchorSlug.Slug(text));
    }

    /// <summary>
    ///     Proves that a combining mark after a letter is kept, so that a letter written with a separate mark keeps it.
    /// </summary>
    [Fact]
    public void AnchorSlug_Slug_CombiningMark_IsKept()
    {
        // Arrange: a letter followed by a combining acute accent
        var text = "e" + char.ConvertFromUtf32(0x0301) + "x";

        // Act and assert
        Assert.Equal(text, AnchorSlug.Slug(text));
    }

    /// <summary>
    ///     Proves that a heading text without a letter, digit, or mark gets the fallback anchor.
    /// </summary>
    [Fact]
    public void AnchorSlug_Slug_NothingToKeep_GivesFallbackAnchor()
    {
        // Act and assert
        Assert.Equal(AnchorSlug.EmptyAnchor, AnchorSlug.Slug("?!"));
    }

    /// <summary>
    ///     Proves that a null heading text is rejected.
    /// </summary>
    [Fact]
    public void AnchorSlug_Slug_NullText_ThrowsArgumentNullException()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => AnchorSlug.Slug(null!));
        Assert.Throws<ArgumentNullException>(() => AnchorSlug.SplitCustomId(null!));
    }

    /// <summary>
    ///     Proves that a trailing custom identifier is split from the text, and other braces are not.
    /// </summary>
    [Theory]
    [InlineData("Title {#custom-id}", "Title", "custom-id")]
    [InlineData("Title {#custom-id .class}", "Title", "custom-id")]
    [InlineData("Title {width=50%}", "Title {width=50%}", null)]
    [InlineData("Plain", "Plain", null)]
    public void AnchorSlug_SplitCustomId_TrailingAttribute_IsSplitOff(string text, string expectedText, string? expectedId)
    {
        // Act
        var (rest, id) = AnchorSlug.SplitCustomId(text);

        // Assert
        Assert.Equal(expectedText, rest);
        Assert.Equal(expectedId, id);
    }

    /// <summary>
    ///     Proves that repeated headings of one file get GitHub's numeric suffixes and that the destination names start
    ///     with the file name.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_RepeatedText_NumbersTheRepeats()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var anchors = new[] { "Intro", "Intro", "Intro", "Other" }.Select(text => table.Add(text).Anchor).ToList();

        // Assert
        Assert.Equal(["intro", "intro-1", "intro-2", "other"], anchors);
        Assert.Equal("a.md#intro", table.First);
        Assert.True(table.TryFind("intro-2", out var destination));
        Assert.Equal("a.md#intro-2", destination);
    }

    /// <summary>
    ///     Proves that a custom identifier that an earlier heading of the file already uses is not used again: the later
    ///     heading gets its automatic anchor.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_RepeatedCustomIdentifier_FallsBackToAutomaticAnchor()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var first = table.Add("One {#same}").Anchor;
        var second = table.Add("Two {#same}").Anchor;

        // Assert
        Assert.Equal("same", first);
        Assert.Equal("two", second);
        Assert.True(table.TryFind("two", out var destination));
        Assert.Equal("a.md#two", destination);
    }

    /// <summary>
    ///     Proves that a destination name is the prefix of the file and the anchor, that two files give different names
    ///     for the same anchor, and that a file without a heading has no first destination.
    /// </summary>
    [Fact]
    public void AnchorSlug_DestinationName_PrefixAndAnchor_AreJoinedPerFile()
    {
        // Act
        var first = new AnchorTable("s1").Add("Intro").Destination;
        var second = new AnchorTable("s2").Add("Intro").Destination;

        // Assert
        Assert.Equal("s1#intro", first);
        Assert.Equal("s2#intro", second);
        Assert.Equal("s1#intro", AnchorTable.DestinationName("s1", "intro"));
        Assert.Null(new AnchorTable("s3").First);
    }

    /// <summary>
    ///     Proves that the same title in two files gets no suffix in either, because the numbering is per file.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_SameTitleInTwoFiles_HasNoSuffix()
    {
        // Act
        var first = new AnchorTable("a.md").Add("Intro").Anchor;
        var second = new AnchorTable("b.md").Add("Intro").Anchor;

        // Assert
        Assert.Equal("intro", first);
        Assert.Equal("intro", second);
    }

    /// <summary>
    ///     Proves that a custom identifier replaces the slug as the anchor while the automatic slug and a different case
    ///     still find the heading.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_CustomIdentifier_ReplacesSlugButSlugStillResolves()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var (anchor, _, text) = table.Add("Getting Started {#start}");

        // Assert
        Assert.Equal("start", anchor);
        Assert.Equal("Getting Started", text);
        Assert.True(table.TryFind("start", out var byId));
        Assert.True(table.TryFind("getting-started", out var bySlug));
        Assert.True(table.TryFind("START", out var byCase));
        Assert.Equal("a.md#start", byId);
        Assert.Equal(byId, bySlug);
        Assert.Equal(byId, byCase);
        Assert.False(table.TryFind("missing", out _));
    }
}
