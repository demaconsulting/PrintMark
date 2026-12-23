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
    ///     Proves that letters, digits, and marks outside the Basic Multilingual Plane (surrogate pairs in UTF-16) are
    ///     kept whole and not dropped, and that an enclosing mark is kept like the other marks.
    /// </summary>
    [Fact]
    public void AnchorSlug_Slug_SupplementaryAndEnclosingCharacters_AreKept()
    {
        // Arrange: a mathematical bold capital A (letter), a mathematical bold digit zero (digit), a CJK extension B
        // ideograph (letter), a musical combining mark (non-spacing mark), and a combining enclosing circle
        var letter = char.ConvertFromUtf32(0x1D400);
        var digit = char.ConvertFromUtf32(0x1D7CE);
        var ideograph = char.ConvertFromUtf32(0x20000);
        var mark = char.ConvertFromUtf32(0x1D167);
        var enclosing = char.ConvertFromUtf32(0x20DD);
        var text = "a " + letter + digit + ideograph + mark + "1" + enclosing;

        // Act
        var slug = AnchorSlug.Slug(text);

        // Assert
        Assert.Equal("a-" + letter + digit + ideograph + mark + "1" + enclosing, slug);
    }

    /// <summary>
    ///     Proves that a supplementary character that a slug does not keep (an emoji) is dropped whole, without leaving
    ///     half of a surrogate pair behind.
    /// </summary>
    [Fact]
    public void AnchorSlug_Slug_SupplementarySymbol_IsDroppedWhole()
    {
        // Arrange: a grinning face emoji between two letters
        var text = "a" + char.ConvertFromUtf32(0x1F600) + "b";

        // Act
        var slug = AnchorSlug.Slug(text);

        // Assert
        Assert.Equal("ab", slug);
    }

    /// <summary>
    ///     Proves that a heading with a custom identifier reserves it against a later heading whose automatic anchor
    ///     would be the same: the later heading is numbered and no two headings share an anchor or a destination.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_CustomIdentifierBeforeSameAutomaticSlug_KeepsAnchorsUnique()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var custom = table.Add("Details {#foo}");
        var automatic = table.Add("Foo");

        // Assert
        Assert.Equal("foo", custom.Anchor);
        Assert.Equal("foo-1", automatic.Anchor);
        Assert.NotEqual(custom.Destination, automatic.Destination);
        Assert.True(table.TryFind("foo", out var byCustom));
        Assert.Equal("a.md#foo", byCustom);
        Assert.True(table.TryFind("foo-1", out var byAutomatic));
        Assert.Equal("a.md#foo-1", byAutomatic);
    }

    /// <summary>
    ///     Proves that a repeated custom identifier that also equals the automatic slug of its own heading falls back to
    ///     a free, numbered anchor and that the destinations of a mixed document stay unique.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_MixedCustomAndAutomaticHeadings_AllDestinationsAreUnique()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var destinations = new[] { "Foo {#foo-1}", "Foo", "Foo", "Bar {#foo}", "Foo {#foo}", "Foo" }
            .Select(text => table.Add(text).Destination)
            .ToList();

        // Assert
        Assert.Equal(destinations.Count, destinations.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that a custom identifier that an earlier automatic anchor already owns falls back to an anchor that is
    ///     not taken.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_CustomIdentifierOfEarlierAutomaticAnchor_FallsBackToFreeAnchor()
    {
        // Arrange
        var table = new AnchorTable("a.md");
        var first = table.Add("Foo");

        // Act
        var second = table.Add("Foo {#foo}");

        // Assert
        Assert.Equal("foo", first.Anchor);
        Assert.Equal("foo-1", second.Anchor);
        Assert.NotEqual(first.Destination, second.Destination);
    }

    /// <summary>
    ///     Proves that a null heading text is rejected by the anchor table.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_NullText_ThrowsArgumentNullException()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act and assert
        Assert.Throws<ArgumentNullException>(() => table.Add(null!));
    }

    /// <summary>
    ///     Proves that braces that are not an identifier at the end of the heading (braces inside the text, an
    ///     attribute without an identifier, and an unclosed brace) stay in the heading text and give no identifier.
    /// </summary>
    [Theory]
    [InlineData("Use {braces} inside", "Use {braces} inside")]
    [InlineData("Title {.class}", "Title {.class}")]
    [InlineData("Title {#}", "Title {#}")]
    [InlineData("Title {#open", "Title {#open")]
    public void AnchorSlug_SplitCustomId_OtherBraces_AreHeadingText(string text, string expectedText)
    {
        // Act
        var (rest, id) = AnchorSlug.SplitCustomId(text);

        // Assert
        Assert.Equal(expectedText, rest);
        Assert.Null(id);
    }

    /// <summary>
    ///     Proves that a heading with a custom identifier still counts in the numbering of the automatic anchors, so
    ///     that who wrote an identifier does not change the numbers of the other headings.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_HeadingWithCustomIdentifier_StillCountsInTheNumbering()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var anchors = new[] { "Intro", "Intro {#start}", "Intro" }.Select(text => table.Add(text).Anchor).ToList();

        // Assert: the third heading is the third "Intro", whatever the second one is called
        Assert.Equal(["intro", "start", "intro-2"], anchors);
    }

    /// <summary>
    ///     Proves that an anchor that no heading has is not found, in the exact form, the automatic form, and ignoring case.
    /// </summary>
    [Fact]
    public void AnchorSlug_TryFind_UnknownAnchor_IsNotFound()
    {
        // Arrange
        var table = new AnchorTable("a.md");
        table.Add("Intro");

        // Act
        var found = table.TryFind("outro", out var destination);

        // Assert
        Assert.False(found);
        Assert.Equal(string.Empty, destination);
    }

    /// <summary>
    ///     Proves that the destination of the first heading of the file is the one that was added first, whatever its
    ///     anchor, and that a file without a heading has none.
    /// </summary>
    [Fact]
    public void AnchorSlug_First_FirstHeadingOrNone()
    {
        // Arrange
        var table = new AnchorTable("s1");

        // Act
        var before = table.First;
        table.Add("Zebra {#z}");
        table.Add("Apple");

        // Assert
        Assert.Null(before);
        Assert.Equal("s1#z", table.First);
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

    /// <summary>
    ///     Proves that a trailing attribute block is split into its identifier, classes, and pairs, and that the dash is the
    ///     class unnumbered.
    /// </summary>
    [Theory]
    [InlineData("Title {-}", "Title", null, "unnumbered", "")]
    [InlineData("Title {.unnumbered}", "Title", null, "unnumbered", "")]
    [InlineData("Title {#intro .unnumbered .unlisted}", "Title", "intro", "unnumbered,unlisted", "")]
    [InlineData("Title{#a}", "Title", "a", "", "")]
    [InlineData("A {.x key=value other=\"two words\"}", "A", null, "x", "key=value,other=two words")]
    public void AnchorSlug_SplitAttributes_AttributeBlock_IsSplitOff(string text, string expectedText, string? id, string classes, string pairs)
    {
        // Act
        var (kept, attributes) = AnchorSlug.SplitAttributes(text);

        // Assert
        Assert.Equal(expectedText, kept);
        Assert.NotNull(attributes);
        Assert.Equal(id, attributes.Id);
        Assert.Equal(classes, string.Join(',', attributes.Classes));
        Assert.Equal(pairs, string.Join(',', attributes.Pairs.Select(pair => pair.Key + "=" + pair.Value)));
    }

    /// <summary>
    ///     Proves that braces that are not an attribute block stay in the text.
    /// </summary>
    /// <param name="text">The heading text.</param>
    [Theory]
    [InlineData("Fill in {Placeholder}")]
    [InlineData("Fill in {field name}")]
    [InlineData("Title {}")]
    [InlineData("Title {.}")]
    [InlineData("Title {#}")]
    [InlineData("Title {.bad class!}")]
    [InlineData("Title {key=\"open}")]
    [InlineData("No braces")]
    [InlineData("Open { only")]
    public void AnchorSlug_SplitAttributes_NotAttributes_AreText(string text)
    {
        // Act
        var (kept, attributes) = AnchorSlug.SplitAttributes(text);

        // Assert
        Assert.Equal(text, kept);
        Assert.Null(attributes);
    }

    /// <summary>
    ///     Proves that a span does not read a lone dash as an attribute, and a heading does.
    /// </summary>
    [Fact]
    public void AnchorSlug_TryParseAttributes_Dash_OnlyWhenAllowed()
    {
        // Act / Assert
        Assert.True(AnchorSlug.TryParseAttributes("-", true, out var heading));
        Assert.Equal(["unnumbered"], heading.Classes);
        Assert.False(AnchorSlug.TryParseAttributes("-", false, out _));
        Assert.True(AnchorSlug.TryParseAttributes(".a #b c=d", false, out var span));
        Assert.Equal(["a"], span.Classes);
        Assert.Equal("b", span.Id);
        Assert.Equal("c", Assert.Single(span.Pairs).Key);
    }

    /// <summary>
    ///     Proves that attributes after a heading give the identifier as its anchor, never the text of the attributes, and
    ///     are handed back.
    /// </summary>
    [Fact]
    public void AnchorSlug_Add_Attributes_AreReturnedAndKeptOutOfTheAnchor()
    {
        // Arrange
        var table = new AnchorTable("a.md");

        // Act
        var (plainAnchor, _, plainText) = table.Add("Preface {-}", out var plain);
        var (customAnchor, _, customText) = table.Add("Notes {#my-notes .unlisted}", out var custom);
        var (looseAnchor, _, looseText) = table.Add("Old {#loose some more words}", out var loose);

        // Assert: the slug never holds the dash or the class; the older loose form still names the heading
        Assert.Equal(("preface", "Preface"), (plainAnchor, plainText));
        Assert.Equal(["unnumbered"], plain!.Classes);
        Assert.Equal(("my-notes", "Notes"), (customAnchor, customText));
        Assert.Equal(["unlisted"], custom!.Classes);
        Assert.Equal(("loose", "Old"), (looseAnchor, looseText));
        Assert.Null(loose);
    }

    /// <summary>
    ///     Proves that a missing text is rejected when attributes are split or parsed.
    /// </summary>
    [Fact]
    public void AnchorSlug_SplitAttributes_NullText_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => AnchorSlug.SplitAttributes(null!));
        Assert.Throws<ArgumentNullException>(() => AnchorSlug.TryParseAttributes(null!, true, out _));
    }
}
