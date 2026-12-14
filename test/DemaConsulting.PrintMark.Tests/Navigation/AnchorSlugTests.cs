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
    [InlineData("\u00dcberblick", "\u00fcberblick")]
    [InlineData("What is 1.2?", "what-is-12")]
    [InlineData("!!!", "heading")]
    [InlineData("Code `x` here", "code-x-here")]
    public void AnchorSlug_Slug_HeadingText_FollowsGitHubRules(string text, string expected)
    {
        // Act and assert
        Assert.Equal(expected, AnchorSlug.Slug(text.Replace("`", string.Empty, StringComparison.Ordinal)));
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
    public void AnchorTable_Add_RepeatedText_NumbersTheRepeats()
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
    ///     Proves that the same title in two files gets no suffix in either, because the numbering is per file.
    /// </summary>
    [Fact]
    public void AnchorTable_Add_SameTitleInTwoFiles_HasNoSuffix()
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
    public void AnchorTable_Add_CustomIdentifier_ReplacesSlugButSlugStillResolves()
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
