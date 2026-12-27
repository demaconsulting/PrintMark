using DemaConsulting.PrintMark.Highlighting;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the Theme unit: the typed presentation values (styles, lengths, tables, figures, navigation,
///     signatories, revisions, and admonitions), which are built by hand here so that the tests do not depend on the
///     built-in theme.
/// </summary>
public class ThemeTests
{
    /// <summary>
    ///     Builds six heading styles whose sizes are 30, 25, 20, 15, 12, and 11 so that levels can be told apart.
    /// </summary>
    /// <returns>A new list of six heading styles that the caller owns and may change.</returns>
    private static List<BlockStyle> MakeHeadings()
    {
        var text = new TextStyle("Family", 10, FontWeight.Regular, false, new Rgb(0, 0, 0), 1.2);
        return
        [
            new(text with { Size = 30, Weight = FontWeight.Bold }, 6, 1, TextAlignment.Left),
            new(text with { Size = 25, Weight = FontWeight.Bold }, 5, 2, TextAlignment.Left),
            new(text with { Size = 20, Weight = FontWeight.Bold }, 4, 3, TextAlignment.Left),
            new(text with { Size = 15, Weight = FontWeight.Bold }, 3, 4, TextAlignment.Left),
            new(text with { Size = 12, Weight = FontWeight.Bold }, 2, 5, TextAlignment.Left),
            new(text with { Size = 11, Weight = FontWeight.Bold }, 1, 6, TextAlignment.Left)
        ];
    }

    /// <summary>
    ///     Builds a small theme whose heading sizes and spacing are distinct so that reads can be told apart.
    /// </summary>
    /// <param name="headings">The heading styles to use, or null for the six standard test headings.</param>
    /// <param name="bullets">The list bullets to use, or null for a single bullet.</param>
    /// <returns>A complete theme with page 600 by 800 points and margins of 50, 40, 60, and 30.</returns>
    private static Theme MakeTheme(IReadOnlyList<BlockStyle>? headings = null, IReadOnlyList<string>? bullets = null)
    {
        var black = new Rgb(0, 0, 0);
        var text = new TextStyle("Family", 10, FontWeight.Regular, false, black, 1.2);

        return new Theme(
            Page: new PageSetup(600, 800, new Insets(50, 40, 60, 30)),
            Body: new BlockStyle(text, 0, 8, TextAlignment.Left),
            Headings: headings ?? MakeHeadings(),
            Code: new CodeStyle(text, black, 5, 0, 9),
            InlineCode: new InlineCodeStyle("Mono", 0.9, null),
            Link: new LinkStyle(black, true),
            Quote: new QuoteStyle(black, black, 3, 18, 0, 8),
            List: new ListStyle(20, bullets ?? ["*"], 2, 8, 0, 8),
            Rule: new RuleStyle(black, 1, 10, 10),
            Furniture: new PageFurniture(null, null, text, 36, 36),
            NumberHeadings: false);
    }

    /// <summary>
    ///     Proves that the content area is the page minus the margins.
    /// </summary>
    [Fact]
    public void Theme_PageSetup_ContentArea_IsPageMinusMargins()
    {
        // Arrange: a page 600 by 800 with margins top 50, right 40, bottom 60, left 30
        var page = MakeTheme().Page;

        // Act / Assert: width is 600 - 30 - 40 and height is 800 - 50 - 60
        Assert.Equal(530, page.ContentWidth);
        Assert.Equal(690, page.ContentHeight);
    }

    /// <summary>
    ///     Proves that each heading level returns the style that was supplied for that level.
    /// </summary>
    [Fact]
    public void Theme_GetHeading_ValidLevel_ReturnsStyleOfThatLevel()
    {
        // Arrange: a theme whose heading sizes differ per level (30, 25, 20, 15, 12, 11)
        var theme = MakeTheme();

        // Act: read the style of every level
        var sizes = Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList();

        // Assert: each level returned the style supplied for it
        Assert.Equal([30.0, 25.0, 20.0, 15.0, 12.0, 11.0], sizes);
    }

    /// <summary>
    ///     Proves that a heading level outside 1 through 6 is rejected and that the first and last levels are accepted.
    /// </summary>
    [Fact]
    public void Theme_GetHeading_LevelOutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var theme = MakeTheme();

        // Act / Assert: levels just outside the six defined ones and the extremes are rejected
        foreach (var level in new[] { int.MinValue, -1, 0, 7, 8, int.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => theme.GetHeading(level));
        }

        // Assert: the boundary levels 1 and 6 are accepted
        Assert.Equal(30, theme.GetHeading(1).Text.Size);
        Assert.Equal(11, theme.GetHeading(6).Text.Size);
    }

    /// <summary>
    ///     Proves that a theme must have exactly six heading styles, so that level 7 can never be read from a longer
    ///     list: fewer, more, and none are rejected on creation and when a variant is derived.
    /// </summary>
    [Fact]
    public void Theme_Headings_NotExactlySix_AreRejected()
    {
        // Arrange: lists of 0, 5, and 7 styles
        var six = MakeHeadings();
        var fiveStyles = six.Take(5).ToList();
        var sevenStyles = six.Append(six[0]).ToList();
        var theme = MakeTheme();

        // Act / Assert: creating a theme with a wrong number of heading styles fails
        foreach (var wrong in new[] { new List<BlockStyle>(), fiveStyles, sevenStyles })
        {
            Assert.Throws<ArgumentException>(() => MakeTheme(wrong));

            // A variant is checked the same way, and the original is not affected
            Assert.Throws<ArgumentException>(() => theme with { Headings = wrong });
        }

        Assert.Throws<ArgumentNullException>(() => MakeTheme(null, null) with { Headings = null! });
        Assert.Equal(6, theme.Headings.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => theme.GetHeading(7));
    }

    /// <summary>
    ///     Proves that a theme does not change when the list that was supplied for its headings is changed afterwards, so
    ///     that one theme can be shared by many compilations.
    /// </summary>
    [Fact]
    public void Theme_Headings_SuppliedListChangedAfterwards_ThemeIsUnchanged()
    {
        // Arrange: a heading list that the caller keeps
        var headings = MakeHeadings();
        var theme = MakeTheme(headings);
        var before = Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList();

        // Act: the caller replaces and removes entries of the list it supplied
        headings[0] = headings[5];
        headings.RemoveAt(1);

        // Assert: the theme still has the six styles it was made with
        Assert.Equal(6, theme.Headings.Count);
        Assert.Equal(before, Enumerable.Range(1, 6).Select(level => theme.GetHeading(level).Text.Size).ToList());
    }

    /// <summary>
    ///     Proves that the heading list a theme hands out cannot be used to change it, and that a variant has its own
    ///     list.
    /// </summary>
    [Fact]
    public void Theme_Headings_ReadBack_CannotBeModifiedAndVariantsDoNotShare()
    {
        // Arrange
        var theme = MakeTheme();

        // Act / Assert: the list is read-only even for a caller that treats it as a mutable list
        var asList = Assert.IsAssignableFrom<IList<BlockStyle>>(theme.Headings);
        Assert.Throws<NotSupportedException>(() => asList.Add(theme.Headings[0]));
        Assert.Throws<NotSupportedException>(() => asList[0] = theme.Headings[1]);

        // Assert: a variant with other headings leaves the original headings alone
        var other = MakeHeadings();
        other.Reverse();
        var variant = theme with { Headings = other };
        Assert.Equal(11, variant.GetHeading(1).Text.Size);
        Assert.Equal(30, theme.GetHeading(1).Text.Size);
        other.Clear();
        Assert.Equal(6, variant.Headings.Count);
    }

    /// <summary>
    ///     Proves that the bullets of a list style are copied: changing the supplied list afterwards does not change the
    ///     style, the bullets cannot be modified through the style, and a style needs at least one bullet.
    /// </summary>
    [Fact]
    public void Theme_ListStyle_Bullets_AreCopiedReadOnlyAndNeverEmpty()
    {
        // Arrange: bullets that the caller keeps
        var bullets = new List<string> { "*", "-" };
        var style = new ListStyle(20, bullets, 2, 8, 0, 8);

        // Act: the caller changes the list it supplied
        bullets[0] = "x";
        bullets.Add("+");

        // Assert: the style keeps its own bullets, which cannot be changed through it
        Assert.Equal(["*", "-"], style.Bullets);
        var asList = Assert.IsAssignableFrom<IList<string>>(style.Bullets);
        Assert.Throws<NotSupportedException>(() => asList.Add("+"));

        // Assert: a variant copies too, and an empty or missing list is rejected
        var variant = style with { Bullets = bullets };
        bullets.Clear();
        Assert.Equal(["x", "-", "+"], variant.Bullets);
        Assert.Throws<ArgumentException>(() => style with { Bullets = [] });
        Assert.Throws<ArgumentException>(() => new ListStyle(20, [], 2, 8, 0, 8));
        Assert.Throws<ArgumentNullException>(() => new ListStyle(20, null!, 2, 8, 0, 8));
    }

    /// <summary>
    ///     Proves that two themes made from the same values are equal even though their lists are separate, and that a
    ///     difference in a list entry makes them unequal.
    /// </summary>
    [Fact]
    public void Theme_Equality_SameValuesInSeparateLists_IsEqual()
    {
        // Arrange: two themes from separate but equal lists, and one with a different last heading and one with other bullets
        var first = MakeTheme(MakeHeadings(), ["*", "-"]);
        var second = MakeTheme(MakeHeadings(), ["*", "-"]);
        var otherHeadings = MakeHeadings();
        otherHeadings[5] = otherHeadings[5] with { SpaceAfter = 99 };

        // Act / Assert: equal values are equal with equal hash codes; a difference in either list is a difference
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, MakeTheme(otherHeadings, ["*", "-"]));
        Assert.NotEqual(first, MakeTheme(MakeHeadings(), ["*"]));
        Assert.Equal(first.List, second.List);
        Assert.Equal(first.List.GetHashCode(), second.List.GetHashCode());
    }

    /// <summary>
    ///     Proves that the text and code styles of a theme (body text, code, and inline code) return the values that
    ///     they were created with, together with the other families that the same theme carries.
    /// </summary>
    [Fact]
    public void Theme_Styles_EveryStyleFamily_ReturnsTheValuesSupplied()
    {
        // Arrange
        var theme = MakeTheme(bullets: ["*", "-"]);

        // Act
        var body = theme.Body;
        var code = theme.Code;
        var inlineCode = theme.InlineCode;

        // Assert: body text, code, inline code, link, quotation, list, rule, and furniture carry their values
        Assert.Equal(("Family", 10.0, 1.2, 8.0), (body.Text.Family, body.Text.Size, body.Text.LineHeight, body.SpaceAfter));
        Assert.Equal((5.0, 9.0), (code.Padding, code.SpaceAfter));
        Assert.Equal(("Mono", 0.9, (Rgb?)null), (inlineCode.Family, inlineCode.SizeScale, inlineCode.Background));
        Assert.True(theme.Link.Underline);
        Assert.Equal((3.0, 18.0, 8.0), (theme.Quote.BarWidth, theme.Quote.Indent, theme.Quote.SpaceAfter));
        Assert.Equal((20.0, 2.0, 8.0), (theme.List.Indent, theme.List.TightItemSpacing, theme.List.LooseItemSpacing));
        Assert.Equal(["*", "-"], theme.List.Bullets);
        Assert.Equal((1.0, 10.0, 10.0), (theme.Rule.Thickness, theme.Rule.SpaceBefore, theme.Rule.SpaceAfter));
        Assert.Equal((null, null, 36.0, 36.0), (theme.Furniture.Header, theme.Furniture.Footer, theme.Furniture.HeaderDistance, theme.Furniture.FooterDistance));
        Assert.False(theme.NumberHeadings);
    }

    /// <summary>
    ///     Proves that the link and quotation styles of a theme return the values that they were created with.
    /// </summary>
    [Fact]
    public void Theme_Styles_LinksAndQuotations_ReturnTheValuesSupplied()
    {
        // Arrange
        var theme = MakeTheme();

        // Act
        var link = theme.Link;
        var quote = theme.Quote;

        // Assert
        Assert.True(link.Underline);
        Assert.Equal(new Rgb(0, 0, 0), link.Color);
        Assert.Equal((new Rgb(0, 0, 0), 3.0, 18.0, 0.0, 8.0), (quote.TextColor, quote.BarWidth, quote.Indent, quote.SpaceBefore, quote.SpaceAfter));
    }

    /// <summary>
    ///     Proves that the list and rule styles of a theme return the values that they were created with.
    /// </summary>
    [Fact]
    public void Theme_Styles_ListsAndRules_ReturnTheValuesSupplied()
    {
        // Arrange
        var theme = MakeTheme(bullets: ["*", "-"]);

        // Act
        var list = theme.List;
        var rule = theme.Rule;

        // Assert
        Assert.Equal((20.0, 2.0, 8.0, 0.0, 8.0), (list.Indent, list.TightItemSpacing, list.LooseItemSpacing, list.SpaceBefore, list.SpaceAfter));
        Assert.Equal(["*", "-"], list.Bullets);
        Assert.Equal((1.0, 10.0, 10.0), (rule.Thickness, rule.SpaceBefore, rule.SpaceAfter));
    }

    /// <summary>
    ///     Proves that the running header and footer style of a theme returns the values that it was created with.
    /// </summary>
    [Fact]
    public void Theme_Styles_RunningHeaderAndFooter_ReturnTheValuesSupplied()
    {
        // Arrange
        var theme = MakeTheme();

        // Act
        var furniture = theme.Furniture;

        // Assert
        Assert.Null(furniture.Header);
        Assert.Null(furniture.Footer);
        Assert.Equal((36.0, 36.0, 10.0), (furniture.HeaderDistance, furniture.FooterDistance, furniture.Text.Size));
    }

    /// <summary>
    ///     Proves that a variant derived from a theme can be changed in several places without changing the theme it came
    ///     from.
    /// </summary>
    [Fact]
    public void Theme_WithExpression_ProducesVariantAndLeavesOriginalUnchanged()
    {
        // Arrange: an original theme
        var original = MakeTheme();

        // Act: derive a variant with justified body text and numbered headings
        var variant = original with
        {
            Body = original.Body with { Alignment = TextAlignment.Justify },
            NumberHeadings = true
        };

        // Assert: the variant carries the changes and the original keeps its values
        Assert.Equal(TextAlignment.Justify, variant.Body.Alignment);
        Assert.True(variant.NumberHeadings);
        Assert.Equal(TextAlignment.Left, original.Body.Alignment);
        Assert.False(original.NumberHeadings);
    }

    /// <summary>
    ///     Proves that a valid color text is parsed into its components.
    /// </summary>
    [Fact]
    public void Theme_Rgb_FromHex_ValidText_ReturnsComponents()
    {
        // Act / Assert: black, white, and a lower-case mixed color are parsed into their components
        Assert.Equal(new Rgb(0, 0, 0), Rgb.FromHex("#000000"));
        Assert.Equal(new Rgb(255, 255, 255), Rgb.FromHex("#FFFFFF"));
        Assert.Equal(new Rgb(11, 87, 208), Rgb.FromHex("#0b57d0"));
    }

    /// <summary>
    ///     Proves that color text that is not exactly #RRGGBB is rejected.
    /// </summary>
    [Fact]
    public void Theme_Rgb_FromHex_InvalidText_ThrowsFormatException()
    {
        // Act / Assert: anything but a number sign and six hexadecimal digits is rejected
        foreach (var hex in new[] { string.Empty, "000000", "#00000", "#0000000", "#GGGGGG", "#-00000" })
        {
            Assert.Throws<FormatException>(() => Rgb.FromHex(hex));
        }
    }

    /// <summary>
    ///     Proves that a null color text is rejected with an argument exception.
    /// </summary>
    [Fact]
    public void Theme_Rgb_FromHex_Null_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => Rgb.FromHex(null!));
    }

    /// <summary>
    ///     Proves the contrast ratio at its extremes and its symmetry.
    /// </summary>
    [Fact]
    public void Theme_Rgb_ContrastRatio_ExtremesAndSymmetry()
    {
        // Arrange
        var black = new Rgb(0, 0, 0);
        var grey = Rgb.FromHex("#777777");

        // Act / Assert: black on white is 21, a color against itself is 1, and the order does not matter
        Assert.Equal(21, Rgb.ContrastRatio(black, Rgb.White), 6);
        Assert.Equal(1, Rgb.ContrastRatio(grey, grey), 6);
        Assert.Equal(Rgb.ContrastRatio(grey, Rgb.White), Rgb.ContrastRatio(Rgb.White, grey), 12);
        Assert.InRange(Rgb.ContrastRatio(grey, Rgb.White), 4.4, 4.6);
    }

    /// <summary>
    ///     Proves that the text of a length is converted to points for every unit, with a number alone taken as points.
    /// </summary>
    /// <param name="text">The length as written in a theme.</param>
    /// <param name="points">The expected number of points when a percentage is of 200 points.</param>
    [Theory]
    [InlineData("12", 12)]
    [InlineData("12pt", 12)]
    [InlineData("1in", 72)]
    [InlineData("25.4mm", 72)]
    [InlineData("2.54cm", 72)]
    [InlineData("50%", 100)]
    public void Theme_Length_Parse_ConvertsUnitsToPoints(string text, double points)
    {
        // Arrange / Act: parse the length text
        var parsed = Length.TryParse(text, out var length);

        // Assert: the text is a length and converts to the expected number of points
        Assert.True(parsed);
        Assert.Equal(points, length.ToPoints(200), 0.001);
        Assert.False(Length.TryParse("wide", out _));
    }

    /// <summary>
    ///     Proves that a missing text is not a length: it returns false and zero points instead of throwing.
    /// </summary>
    [Fact]
    public void Theme_Length_TryParse_NullText_ReturnsFalseWithZero()
    {
        // Act
        var parsed = Length.TryParse(null, out var length);

        // Assert
        Assert.False(parsed);
        Assert.Equal(Length.Zero, length);
    }

    /// <summary>
    ///     Proves that the dictionaries of a theme (fonts, styles, templates, and admonitions) are private read-only
    ///     copies: changing the source dictionary after it was assigned does not change the theme, a variant does not
    ///     share the copy, the exposed dictionary cannot be changed, and a missing dictionary is rejected.
    /// </summary>
    [Fact]
    public void Theme_Dictionaries_SourceChangedAfterwards_ThemeIsUnchanged()
    {
        // Arrange
        var theme = MakeTheme();
        var body = theme.Body;
        var styles = new Dictionary<string, BlockStyle> { ["note"] = body };
        var fonts = new Dictionary<string, FontSpec> { ["Custom"] = new("Custom", "custom.ttf", null, null, null) };
        var admonitions = new Dictionary<string, AdmonitionStyle> { ["note"] = AdmonitionStyle.Defaults["note"] };
        var templates = new Dictionary<string, PageTemplate>();
        var variant = theme with { Styles = styles, Fonts = fonts, Admonitions = admonitions, Templates = templates };

        // Act
        styles["extra"] = body;
        fonts.Clear();
        admonitions["tip"] = AdmonitionStyle.Defaults["tip"];
        templates["late"] = new PageTemplate("late", new PageGeometry(1, 1), new Margins(Length.Zero, Length.Zero, Length.Zero, Length.Zero, Length.Zero, false), new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, []);

        // Assert: the variant still has what was assigned
        Assert.Equal(["note"], variant.Styles.Keys);
        Assert.Equal(["Custom"], variant.Fonts.Keys);
        Assert.Equal(["note"], variant.Admonitions.Keys);
        Assert.Empty(variant.Templates);

        // Assert: the exposed dictionaries cannot be changed through their dictionary interface
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, BlockStyle>)variant.Styles)["x"] = body);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, FontSpec>)variant.Fonts).Clear());
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, AdmonitionStyle>)variant.Admonitions).Remove("note"));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, PageTemplate>)variant.Templates).Add("y", templates["late"]));

        // Assert: the original theme was not touched, and a missing dictionary is rejected
        Assert.Empty(theme.Styles);
        Assert.Empty(theme.Fonts);
        Assert.Equal(AdmonitionStyle.Defaults.Keys.Order(), theme.Admonitions.Keys.Order());
        Assert.Throws<ArgumentNullException>(() => theme with { Styles = null! });
    }

    /// <summary>
    ///     Proves that the shared default admonition styles and aliases are immutable, so that no caller can change what
    ///     every theme starts from, and that a dictionary supplied with its own key comparison keeps it.
    /// </summary>
    [Fact]
    public void Theme_AdmonitionDefaults_Shared_CannotBeChanged()
    {
        // Arrange
        var defaults = (IDictionary<string, AdmonitionStyle>)AdmonitionStyle.Defaults;
        var aliases = (IDictionary<string, string>)AdmonitionStyle.Aliases;
        var ignoreCase = new Dictionary<string, FontSpec>(StringComparer.OrdinalIgnoreCase) { ["Custom"] = new("Custom", "c.ttf", null, null, null) };

        // Act
        var theme = MakeTheme() with { Fonts = ignoreCase };

        // Assert
        Assert.Throws<NotSupportedException>(() => defaults.Remove("note"));
        Assert.Throws<NotSupportedException>(() => aliases["info"] = "tip");
        Assert.True(theme.Fonts.ContainsKey("CUSTOM"));
    }

    /// <summary>
    ///     Proves that the revision and signatory styles, including the shared defaults, keep their own read-only
    ///     copies of their lists: changing the source list afterwards or the exposed list does not reach the style,
    ///     and a variant does not share the default list.
    /// </summary>
    [Fact]
    public void Theme_SignatoryAndRevisionLists_SourceChangedAfterwards_StyleIsUnchanged()
    {
        // Arrange
        var groups = new List<SignatoryGroup> { new("g", "m", "Group", "N/A", true) };
        var columns = new List<SignatoryColumn> { new("name", "Name", 10) };
        var revisions = new List<RevisionColumn> { new("version", "Version", 10) };
        var signatories = SignatoryStyle.Default with { Groups = groups, Columns = columns };
        var history = RevisionStyle.Default with { Columns = revisions };

        // Act
        groups.Add(new SignatoryGroup("h", "n", "Other", "N/A", false));
        columns.Clear();
        revisions.Add(new RevisionColumn("date", "Date", 10));

        // Assert: the styles keep what was assigned
        Assert.Single(signatories.Groups);
        Assert.Single(signatories.Columns);
        Assert.Single(history.Columns);

        // Assert: the exposed lists, and the shared defaults, cannot be changed
        Assert.Throws<NotSupportedException>(() => ((IList<SignatoryGroup>)signatories.Groups).Add(groups[1]));
        Assert.Throws<NotSupportedException>(() => ((IList<SignatoryGroup>)SignatoryStyle.Default.Groups)[0] = groups[0]);
        Assert.Throws<NotSupportedException>(() => ((IList<SignatoryColumn>)SignatoryStyle.Default.Columns).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<RevisionColumn>)RevisionStyle.Default.Columns).Clear());
        Assert.Equal(3, SignatoryStyle.Default.Groups.Count);
        Assert.Equal(5, SignatoryStyle.Default.Columns.Count);
        Assert.Equal(4, RevisionStyle.Default.Columns.Count);
        Assert.Throws<ArgumentNullException>(() => SignatoryStyle.Default with { Groups = null! });
    }

    /// <summary>
    ///     Proves that text that is not a number with an optional known unit is not a length.
    /// </summary>
    /// <param name="text">Text that is not a length.</param>
    [Theory]
    [InlineData("")]
    [InlineData("wide")]
    [InlineData("in")]
    [InlineData("pt")]
    [InlineData("12 parsecs")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void Theme_Length_TryParse_InvalidText_ReturnsFalse(string text)
    {
        // Act
        var parsed = Length.TryParse(text, out var length);

        // Assert: no length is returned and the result is zero points
        Assert.False(parsed);
        Assert.Equal(Length.Zero, length);
    }

    /// <summary>
    ///     Proves that a length keeps the unit it was written in and that percentages and multiples of the font size are
    ///     resolved against the reference that the caller gives.
    /// </summary>
    [Fact]
    public void Theme_Length_ToPoints_PercentAndEm_UseTheirReferences()
    {
        // Arrange: lengths written in inches, percent, and em
        Assert.True(Length.TryParse("0.5in", out var inches));
        Assert.True(Length.TryParse("25%", out var percent));
        Assert.True(Length.TryParse("1.5em", out var em));

        // Assert: the unit is kept and not converted when the text is read
        Assert.Equal(new Length(0.5, LengthUnit.Inch), inches);
        Assert.Equal(new Length(25, LengthUnit.Percent), percent);
        Assert.Equal(new Length(1.5, LengthUnit.Em), em);

        // Assert: a percentage is of the reference, an em is of the font size (11 points when none is given)
        Assert.Equal(36, inches.ToPoints(1000), 6);
        Assert.Equal(150, percent.ToPoints(600), 6);
        Assert.Equal(300, percent.ToPoints(1200), 6);
        Assert.Equal(16.5, em.ToPoints(600), 6);
        Assert.Equal(15, em.ToPoints(600, 10), 6);
        Assert.Equal(new Length(7, LengthUnit.Point), Length.Points(7));
        Assert.Equal(0, Length.Zero.ToPoints(600), 6);
    }

    /// <summary>
    ///     Proves that a theme that sets no table style or caption style gets the defaults that follow its body text, and
    ///     that a style the theme sets is used as it is.
    /// </summary>
    [Fact]
    public void Theme_EffectiveTable_NoTableStyle_FollowsBodyText()
    {
        // Arrange: a theme without a table style and caption style
        var theme = MakeTheme();

        // Act
        var table = theme.EffectiveTable;
        var caption = theme.EffectiveCaption;

        // Assert: the table text follows the body family and color; header, lines, and caption have defaults
        Assert.Null(theme.Table);
        Assert.Null(theme.Caption);
        Assert.Equal(("Family", new Rgb(0, 0, 0)), (table.Text.Family, table.Text.Color));
        Assert.Equal(9.5, table.Text.Size);
        Assert.True(table.HeaderBold);
        Assert.NotNull(table.HeaderFill);
        Assert.Equal(TableBorders.Horizontal, table.Borders);
        Assert.True(table.FullWidth);
        Assert.True(table.RepeatHeader);
        Assert.Equal(CaptionPosition.Above, table.CaptionPosition);
        Assert.True(table.Number);
        Assert.Equal("Table {n}: ", table.Label);
        Assert.Equal("Family", caption.Block.Text.Family);
        Assert.True(caption.LabelBold);
        Assert.False(caption.AlignGiven);

        // Assert: a style that the theme sets is the one in effect
        var own = table with { Borders = TableBorders.Grid, Label = "Tab. {n}: " };
        var ownCaption = caption with { LabelBold = false };
        var variant = theme with { Table = own, Caption = ownCaption };
        Assert.Equal(own, variant.EffectiveTable);
        Assert.Equal(ownCaption, variant.EffectiveCaption);
    }

    /// <summary>
    ///     Proves that the table options added later default to what a table always did (frame in the line color, text at the
    ///     top, stripes from the second row, symmetric padding, the whole width), and that the sides of the padding read
    ///     from the symmetric values until a value of its own is set.
    /// </summary>
    [Fact]
    public void Theme_TableStyle_NewOptions_DefaultToCurrentBehavior()
    {
        // Arrange
        var style = TableStyle.For(new TextStyle("Family", 10, FontWeight.Regular, false, new Rgb(0, 0, 0), 1.3));

        // Assert: nothing is set, so the old members decide
        Assert.Null(style.OuterBorderColor);
        Assert.Equal(style.BorderColor, style.OuterColor);
        Assert.Equal((ContentValign.Top, StripeStart.Even, null, null), (style.CellValign, style.StripeStart, style.CellPadding, style.WidthFraction));
        Assert.Equal((style.PaddingVertical, style.PaddingHorizontal, style.PaddingVertical, style.PaddingHorizontal), (style.PadTop, style.PadRight, style.PadBottom, style.PadLeft));
        Assert.Equal((3.0, 5.0), (style.PadTop, style.PadRight));

        // Assert: a value of its own wins for its side only
        var own = style with { CellPadding = new Insets(1, 2, 3, 4), OuterBorderColor = new Rgb(9, 9, 9) };
        Assert.Equal((1.0, 2.0, 3.0, 4.0), (own.PadTop, own.PadRight, own.PadBottom, own.PadLeft));
        Assert.Equal(new Rgb(9, 9, 9), own.OuterColor);
        Assert.Equal(style.BorderColor, own.BorderColor);
    }

    /// <summary>
    ///     Proves that the default table and caption styles need a body text style to follow.
    /// </summary>
    [Fact]
    public void Theme_TableStyle_For_NullBodyText_ThrowsArgumentNullException()
    {
        // Act / Assert: without a body text style there is nothing to follow
        Assert.Throws<ArgumentNullException>(() => TableStyle.For(null!));
        Assert.Throws<ArgumentNullException>(() => CaptionStyle.For(null!));
    }

    /// <summary>
    ///     Proves the figure style that a theme has when it says nothing about figures.
    /// </summary>
    [Fact]
    public void Theme_Figure_Default_CentersNumberedFiguresWithCaptionBelow()
    {
        // Arrange
        var figure = MakeTheme().Figure;

        // Assert: centered, at most 80 percent of the content height, numbered caption below, drawn at 300 dpi
        Assert.Equal(TextAlignment.Center, figure.Align);
        Assert.Equal(new Length(80, LengthUnit.Percent), figure.MaxHeight);
        Assert.Equal(CaptionPosition.Below, figure.CaptionPosition);
        Assert.True(figure.Number);
        Assert.Equal("Figure {n}: ", figure.Label);
        Assert.Equal((8.0, 12.0), (figure.SpaceBefore, figure.SpaceAfter));
        Assert.Equal((300.0, 3600), (figure.Dpi, figure.MaxPixelWidth));
    }

    /// <summary>
    ///     Proves the navigation style that a theme has when it says nothing about the outline and the table of contents.
    /// </summary>
    [Fact]
    public void Theme_Navigation_Default_HasOutlineAndDottedContents()
    {
        // Arrange
        var navigation = MakeTheme().Navigation;

        // Assert: bookmarks for every level with the top level open, and a dotted table of contents three levels deep
        Assert.Equal(new BookmarkStyle(true, 6, 1), navigation.Bookmarks);
        Assert.Equal(3, navigation.Toc.Depth);
        Assert.Equal(".", navigation.Toc.Leader);
        Assert.Equal((14.0, 6.0), (navigation.Toc.Indent, navigation.Toc.PageGap));
        Assert.Null(navigation.Toc.Title);
    }

    /// <summary>
    ///     Proves the signatory and revision styles that a theme has when it says nothing about them.
    /// </summary>
    [Fact]
    public void Theme_Signatories_Default_HasGroupsColumnsAndInvisibleAnchors()
    {
        // Arrange
        var theme = MakeTheme();
        var signatories = theme.Signatories;

        // Assert: authors, reviewers, and approvers with the empty reviewers group left out
        Assert.Equal("Signatures", signatories.Title);
        Assert.Equal(["authors", "reviewers", "approvers"], signatories.Groups.Select(group => group.Id));
        Assert.Equal(["author", "reviewer", "approver"], signatories.Groups.Select(group => group.Key));
        Assert.Equal([true, false, true], signatories.Groups.Select(group => group.ShowEmpty));

        // Assert: the columns, two of which are lines to write on, under a header row
        Assert.Equal(["name", "role", "company", "signature", "date"], signatories.Columns.Select(column => column.Field));
        Assert.Equal([false, false, false, true, true], signatories.Columns.Select(column => column.IsLine));
        Assert.True(signatories.ColumnHeaders);
        Assert.Equal(34, signatories.RowHeight);

        // Assert: white anchors for an e-signature service, and no PDF signature fields
        Assert.True(signatories.Anchors.Enabled);
        Assert.Equal(@"\s{n}\", signatories.Anchors.Signature);
        Assert.Equal(@"\d{n}\", signatories.Anchors.Date);
        Assert.Equal(Rgb.White, signatories.Anchors.Color);
        Assert.False(signatories.Fields.Enabled);
        Assert.Equal(SignatoryStyle.Default, signatories);
    }

    /// <summary>
    ///     Proves the revision history style that a theme has when it says nothing about it.
    /// </summary>
    [Fact]
    public void Theme_Revisions_Default_HasFourColumnsOldestFirst()
    {
        // Arrange
        var revisions = MakeTheme().Revisions;

        // Assert: the title, the metadata key, the four columns, the text for no revision, and the order
        Assert.Equal("Revision History", revisions.Title);
        Assert.Equal("revisions", revisions.Key);
        Assert.Equal(["version", "date", "description", "author"], revisions.Columns.Select(column => column.Field));
        Assert.Equal("No revisions recorded.", revisions.Empty);
        Assert.False(revisions.NewestFirst);
        Assert.Equal(RevisionStyle.Default, revisions);
    }

    /// <summary>
    ///     Proves that two signatory styles differ when a column differs, that lists are compared by content, and that a
    ///     theme with another signatory or revision style is not equal.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_Equals_ComparesListsByContent()
    {
        // Arrange: equal content in a separate list, and styles with one column fewer and another revision order
        var first = SignatoryStyle.Default;
        var same = SignatoryStyle.Default with { Columns = [.. SignatoryStyle.Default.Columns] };
        var other = SignatoryStyle.Default with { Columns = [.. SignatoryStyle.Default.Columns.Skip(1)] };
        var theme = MakeTheme();

        // Act / Assert: equal lists are equal with equal hash codes, and a difference in a list is a difference
        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, other);
        Assert.NotEqual(theme, theme with { Signatories = other });
        Assert.NotEqual(theme, theme with { Revisions = RevisionStyle.Default with { NewestFirst = true } });
        Assert.Equal(
            RevisionStyle.Default,
            RevisionStyle.Default with { Columns = [.. RevisionStyle.Default.Columns] });
    }

    /// <summary>
    ///     Proves that two themes are equal when every section is equal, including the named collections, and unequal
    ///     when any section differs.
    /// </summary>
    [Fact]
    public void Theme_Equality_AnyStyleSectionDiffers_IsNotEqual()
    {
        // Arrange: a theme, and a variant for each section that a theme carries
        var theme = MakeTheme();
        var body = theme.Body;
        var variants = new[]
        {
            theme with { Typography = Typography.Default with { Justify = true } },
            theme with { HeadingNumbers = HeadingNumbering.Default with { Enabled = true } },
            theme with { Defaults = ThemeDefaults.Default with { ContentTemplate = "other" } },
            theme with { Table = TableStyle.For(body.Text) },
            theme with { Caption = CaptionStyle.For(body.Text) },
            theme with { Figure = FigureStyle.Default with { Dpi = 150 } },
            theme with { Navigation = NavigationStyle.Default with { Toc = TocStyle.Default with { Depth = 2 } } },
            theme with { Styles = new Dictionary<string, BlockStyle> { ["note"] = body } },
            theme with { Fonts = new Dictionary<string, FontSpec> { ["Custom"] = new("Custom", "custom.ttf", null, null, null) } },
            theme with { Admonitions = new Dictionary<string, AdmonitionStyle>() }
        };

        // Act / Assert: each variant differs from the theme and from every other variant
        Assert.All(variants, variant => Assert.NotEqual(theme, variant));
        Assert.Equal(variants.Length, variants.Distinct().Count());

        // Assert: named collections with the same content in separate instances are equal
        var first = theme with { Styles = new Dictionary<string, BlockStyle> { ["note"] = body } };
        var second = theme with { Styles = new Dictionary<string, BlockStyle> { ["note"] = body } };
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    /// <summary>
    ///     Proves that every named collection of a theme (templates, admonitions, spans, constants, fonts, and styles)
    ///     takes part in equality by content, that themes with equal content in separate instances are equal and hash
    ///     alike, and that themes whose collections have the same number of entries but different keys or values are not
    ///     equal. Unequal themes are not required to hash differently.
    /// </summary>
    [Fact]
    public void Theme_GetHashCode_NamedCollections_EqualContentHashesAlikeAndDifferentContentIsNotEqual()
    {
        // Arrange: for every collection, two themes with equal content in separate instances and one with other content
        var theme = MakeTheme();
        var body = theme.Body;
        var changed = body with { Text = body.Text with { Size = 11 } };
        static PageTemplate Template(double width) =>
            new("late", new PageGeometry(width, 1), new Margins(Length.Zero, Length.Zero, Length.Zero, Length.Zero, Length.Zero, false), new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, []);
        (string Name, Func<Theme> Make, Theme Other)[] cases =
        [
            ("spans", () => theme with { Spans = new Dictionary<string, SpanStyle> {             ["label"] = new(Weight: 700) } }, theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new(Weight: 400) } }),
            ("spans key", () => theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new(Weight: 700) } }, theme with { Spans = new Dictionary<string, SpanStyle> { ["other"] = new(Weight: 700) } }),
            ("spans clear", () => theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new(ClearBackground: true) } }, theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new() } }),
            ("styles", () => theme with { Styles = new Dictionary<string, BlockStyle> { ["note"] = body } }, theme with { Styles = new Dictionary<string, BlockStyle> { ["note"] = changed } }),
            ("constants", () => theme with { Constants = new Dictionary<string, string> { ["pn"] = "X" } }, theme with { Constants = new Dictionary<string, string> { ["pn"] = "Y" } }),
            ("fonts", () => theme with { Fonts = new Dictionary<string, FontSpec> { ["Custom"] = new("Custom", "custom.ttf", null, null, null) } }, theme with { Fonts = new Dictionary<string, FontSpec> { ["Custom"] = new("Custom", "other.ttf", null, null, null) } }),
            ("admonitions", () => theme with { Admonitions = new Dictionary<string, AdmonitionStyle> { ["note"] = AdmonitionStyle.Defaults["note"] } }, theme with { Admonitions = new Dictionary<string, AdmonitionStyle> { ["note"] = AdmonitionStyle.Defaults["tip"] } }),
            ("templates", () => theme with { Templates = new Dictionary<string, PageTemplate> { ["late"] = Template(1) } }, theme with { Templates = new Dictionary<string, PageTemplate> { ["late"] = Template(2) } })
        ];

        // Act / Assert
        foreach (var (name, make, other) in cases)
        {
            var first = make();
            var second = make();
            Assert.True(first.Equals(second), name);
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
            Assert.False(first.Equals(other), name);
        }
    }

    /// <summary>
    ///     Proves that the signatory style continues a heading with the marker (continued) and names no continuation
    ///     template unless a theme says so.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_Continuation_DefaultsToTheMarkerAndNoTemplate()
    {
        // Act
        var plain = SignatoryStyle.Default;
        var themed = plain with { ContinuedMarker = string.Empty, ContinuationTemplate = "extra" };

        // Assert
        Assert.Equal(("(continued)", null), (plain.ContinuedMarker, plain.ContinuationTemplate));
        Assert.Equal((string.Empty, "extra"), (themed.ContinuedMarker, themed.ContinuationTemplate));
    }

    /// <summary>
    ///     Proves that every member of a signatory style takes part in equality and in the hash code: two styles that
    ///     differ in one member (also in the content of a list that keeps its length) are not equal, and two styles
    ///     with the same content in separate instances are equal and hash alike.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_EveryMember_TakesPartInEqualityAndHash()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        var group = plain.Groups[0];
        var column = plain.Columns[0];
        (string Name, Func<SignatoryStyle> Make)[] variants =
        [
            ("title", () => plain with { Title = "Sign-off" }),
            ("groups content", () => plain with { Groups = [group with { Heading = "Other" }, .. plain.Groups.Skip(1)] }),
            ("groups count", () => plain with { Groups = [group] }),
            ("columns content", () => plain with { Columns = [column with { Header = "Other" }, .. plain.Columns.Skip(1)] }),
            ("column headers", () => plain with { ColumnHeaders = !plain.ColumnHeaders }),
            ("row height", () => plain with { RowHeight = 50 }),
            ("group heading style", () => plain with { GroupHeadingStyle = "h2" }),
            ("group headings", () => plain with { GroupHeadings = !plain.GroupHeadings }),
            ("group show heading", () => plain with { Groups = [group with { ShowHeading = false }, .. plain.Groups.Skip(1)] }),
            ("empty style", () => plain with { EmptyStyle = "furn" }),
            ("line", () => plain with { Line = plain.Line with { Width = 2 } }),
            ("repeat headings", () => plain with { RepeatHeadings = !plain.RepeatHeadings }),
            ("anchors", () => plain with { Anchors = plain.Anchors with { Size = 5 } }),
            ("fields", () => plain with { Fields = plain.Fields with { Height = 40 } }),
            ("layout", () => plain with { Layout = SignatoryLayout.Stacked }),
            ("rows content", () => plain with { Rows = ["{name}", .. plain.Rows.Skip(1)] }),
            ("row style", () => plain with { RowStyle = "furn" }),
            ("signer gap", () => plain with { SignerGap = 20 }),
            ("row gap", () => plain with { RowGap = 6 }),
            ("empty text align", () => plain with { EmptyText = new SignatoryEmptyText(TextAlignment.Center) }),
            ("empty text columns", () => plain with { EmptyText = new SignatoryEmptyText(Columns: ["name", "role"]) }),
            ("continued marker", () => plain with { ContinuedMarker = "(cont.)" }),
            ("continuation template", () => plain with { ContinuationTemplate = "extra" })
        ];

        // Act / Assert
        foreach (var (name, make) in variants)
        {
            var first = make();
            var second = make();
            Assert.True(first.Equals(second), name);
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
            Assert.False(first.Equals(plain), name);
        }

        // Assert: a list of the same length with other content is another style
        Assert.False((plain with { Rows = ["{name}", "{a}", "{b}", "{c}"] }).Equals(plain with { Rows = ["{name}", "{a}", "{b}", "{d}"] }));
        Assert.False(new SignatoryEmptyText(Columns: ["name", "role"]).Equals(new SignatoryEmptyText(Columns: ["name", "date"])));
    }

    /// <summary>
    ///     Proves that a signatory style prints the group headings unless a theme turns them off, that a group that makes no
    ///     choice (the five-argument form of a group) follows the theme while a group with a choice wins over the theme in both
    ///     directions, and that the two switches take part in equality and in the hash code.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_GroupHeadings_DefaultToShownAndTheChoiceOfAGroupWins()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        var group = new SignatoryGroup("g", "g", "G", "N/A", true);
        var off = plain with { GroupHeadings = false };

        // Assert: the default and the choice of a group
        Assert.True(plain.GroupHeadings);
        Assert.Null(group.ShowHeading);
        Assert.True(plain.ShowsHeading(group));
        Assert.False(off.ShowsHeading(group));
        Assert.True(off.ShowsHeading(group with { ShowHeading = true }));
        Assert.False(plain.ShowsHeading(group with { ShowHeading = false }));
        Assert.Throws<ArgumentNullException>(() => plain.ShowsHeading(null!));

        // Assert: the switches are part of the value of the style
        Assert.NotEqual(plain, off);
        Assert.NotEqual(plain.GetHashCode(), off.GetHashCode());
        Assert.Equal(off, plain with { GroupHeadings = false });
        Assert.NotEqual(plain with { Groups = [group] }, plain with { Groups = [group with { ShowHeading = false }] });
    }

    /// <summary>
    ///     Proves the tolerance of the lengths of a signatory style and of its empty text: values that are equal after they
    ///     are rounded to millionths of a point are equal and hash alike, and values that differ by more are not equal.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_LengthsToTheMillionthOfAPoint_AreEqualAndHashAlike()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        var near = new SignatoryEmptyText(TextAlignment.Left, 4.0000001, 2, ["name", "role"]);
        var exact = new SignatoryEmptyText(TextAlignment.Left, 4, 2, ["name", "role"]);
        var far = new SignatoryEmptyText(TextAlignment.Left, 4.000002, 2, ["name", "role"]);

        // Act / Assert: the left and right inset of the empty text
        Assert.Equal(exact, near);
        Assert.Equal(exact.GetHashCode(), near.GetHashCode());
        Assert.NotEqual(exact, far);
        Assert.Equal(exact, new SignatoryEmptyText(TextAlignment.Left, 4, 2.0000002, ["name", "role"]));
        Assert.Equal(exact.GetHashCode(), new SignatoryEmptyText(TextAlignment.Left, 4, 2.0000002, ["name", "role"]).GetHashCode());

        // Act / Assert: the row height, the signer gap, and the empty text of a style
        Assert.Equal(plain, plain with { RowHeight = plain.RowHeight + 1e-7 });
        Assert.Equal(plain.GetHashCode(), (plain with { RowHeight = plain.RowHeight + 1e-7 }).GetHashCode());
        Assert.NotEqual(plain, plain with { RowHeight = plain.RowHeight + 2e-6 });
        Assert.Equal(plain, plain with { SignerGap = plain.SignerGap + 1e-7 });
        Assert.Equal(plain.GetHashCode(), (plain with { SignerGap = plain.SignerGap + 1e-7 }).GetHashCode());
        Assert.NotEqual(plain, plain with { SignerGap = plain.SignerGap + 2e-6 });
        Assert.Equal(plain with { EmptyText = exact }, plain with { EmptyText = near });
        Assert.Equal((plain with { EmptyText = exact }).GetHashCode(), (plain with { EmptyText = near }).GetHashCode());
        Assert.NotEqual(plain with { EmptyText = exact }, plain with { EmptyText = far });
    }

    /// <summary>
    ///     Proves the three states of the background of a character style: a color (a panel), <c>none</c> (a clear of the
    ///     panel of the surrounding text), and nothing stated (the panel of the surrounding text stays), that they are
    ///     different values of the style, and that applying the style replaces, clears, or keeps the panel of the text
    ///     around it.
    /// </summary>
    [Fact]
    public void Theme_SpanStyle_BackgroundStates_ReplaceClearOrKeepTheEnclosingPanel()
    {
        // Arrange: text with a panel, and the three kinds of class
        var fonts = FontLibrary.Default;
        var panel = new Rgb(1, 2, 3);
        var surrounding = new RunStyle(fonts.Resolve("Liberation Sans", false, false), 10, new Rgb(0, 0, 0), false, false, panel, null);
        var colored = new SpanStyle(Background: new Rgb(9, 9, 9));
        var cleared = new SpanStyle(ClearBackground: true);
        var absent = new SpanStyle(Weight: 700);

        // Act
        var replaced = BlockLayouter.ApplySpan(fonts, surrounding, colored);
        var cleaned = BlockLayouter.ApplySpan(fonts, surrounding, cleared);
        var kept = BlockLayouter.ApplySpan(fonts, surrounding, absent);

        // Assert: the three states are different styles
        Assert.NotEqual(cleared, new SpanStyle());
        Assert.NotEqual(cleared, colored);
        Assert.NotEqual(colored, new SpanStyle());
        Assert.False(new SpanStyle().ClearBackground);

        // Assert: the panel of the enclosing text is replaced, cleared, or kept
        Assert.Equal(new Rgb(9, 9, 9), replaced.Background);
        Assert.Null(cleaned.Background);
        Assert.Equal(panel, kept.Background);
    }

    /// <summary>
    ///     Proves that a block style asks for no page start and no keep-with-next by default, and carries them when they
    ///     are given.
    /// </summary>
    [Fact]
    public void Theme_BlockStyle_PagePlacement_DefaultsToNoneAndCarriesWhatIsGiven()
    {
        // Arrange
        var theme = MakeTheme();
        var plain = theme.GetHeading(1);

        // Act: a variant that starts on a right-hand page and one that stays with the next block
        var recto = plain with { StartsPage = true, StartSide = PageSide.Recto };
        var kept = plain with { KeepWithNext = true };

        // Assert
        Assert.False(plain.StartsPage);
        Assert.Null(plain.StartSide);
        Assert.Null(plain.KeepWithNext);
        Assert.True(recto.StartsPage);
        Assert.Equal(PageSide.Recto, recto.StartSide);
        Assert.True(kept.KeepWithNext);
        Assert.Null(plain.KeepWithNext);
    }

    /// <summary>
    ///     Proves that the text style of a style name is found for the built-in names and for custom styles, with custom
    ///     styles first, and that an unknown name has none.
    /// </summary>
    [Fact]
    public void Theme_FindText_BuiltInAndCustomNames_ReturnTheTextStyle()
    {
        // Arrange: a theme with a custom style, and one that also overrides the name body
        var theme = MakeTheme();
        var note = new BlockStyle(theme.Body.Text with { Size = 7 }, 0, 0, TextAlignment.Left);
        var custom = theme with { Styles = new Dictionary<string, BlockStyle> { ["note"] = note, ["body"] = note } };

        // Act / Assert: the built-in names give the text style of their part
        Assert.Equal(theme.Furniture.Text, theme.FindText("furn"));
        Assert.Equal(theme.Body.Text, theme.FindText("body"));
        Assert.Equal(theme.Code.Text, theme.FindText("code"));
        for (var level = 1; level <= 6; level++)
        {
            Assert.Equal(theme.GetHeading(level).Text, theme.FindText("h" + level));
        }

        // Assert: custom styles are found first, even under a built-in name; unknown names have no style
        Assert.Equal(note.Text, custom.FindText("note"));
        Assert.Equal(note.Text, custom.FindText("body"));
        Assert.Null(theme.FindText("note"));
        Assert.Null(theme.FindText("h7"));
        Assert.Null(theme.FindText("h0"));
        Assert.Null(theme.FindText("h"));
        Assert.Null(theme.FindText(string.Empty));
    }

    /// <summary>
    ///     Proves that the table of contents styles follow the first heading style and the body style unless the theme
    ///     names them, and that a level outside 1 through 6 uses the nearest level.
    /// </summary>
    [Fact]
    public void Theme_TocStyles_NotNamed_FollowHeadingAndBodyStyles()
    {
        // Arrange
        var theme = MakeTheme();

        // Act
        var title = theme.TocTitleStyle;
        var first = theme.GetTocEntryStyle(1);
        var second = theme.GetTocEntryStyle(2);

        // Assert: the title is the level-1 heading with room below and no page start
        Assert.Equal(theme.GetHeading(1).Text, title.Text);
        Assert.Equal(12, title.SpaceAfter);
        Assert.False(title.StartsPage);
        Assert.True(title.KeepWithNext);

        // Assert: level 1 entries are bold with room above, deeper entries are body text
        Assert.True(first.Text.Bold);
        Assert.Equal(6, first.SpaceBefore);
        Assert.Equal(theme.Body.Text, second.Text);
        Assert.Equal(0, second.SpaceBefore);
        Assert.Equal(first, theme.GetTocEntryStyle(0));
        Assert.Equal(theme.GetTocEntryStyle(6), theme.GetTocEntryStyle(99));
        Assert.Equal(title, theme.DefaultTocStyle("toc-title"));
        Assert.Equal(second, theme.DefaultTocStyle("toc-2"));

        // Assert: a named style is used instead
        var named = new BlockStyle(theme.Body.Text with { Size = 8 }, 3, 0, TextAlignment.Right);
        var custom = theme with { Styles = new Dictionary<string, BlockStyle> { ["toc-2"] = named, ["toc-title"] = named } };
        Assert.Equal(named, custom.GetTocEntryStyle(2));
        Assert.Equal(named, custom.TocTitleStyle);
    }

    /// <summary>
    ///     Proves that the style of an admonition is found by its name or by an alias, with the title to print.
    /// </summary>
    [Fact]
    public void Theme_FindAdmonition_NamesAndAliases_ReturnStyleAndTitle()
    {
        // Arrange
        var theme = MakeTheme();

        // Act / Assert: the five names have a style with their own title and bar color
        var bars = new List<Rgb>();
        foreach (var (name, title) in new[] { ("note", "Note"), ("tip", "Tip"), ("important", "Important"), ("warning", "Warning"), ("caution", "Caution") })
        {
            Assert.Equal(title, theme.FindAdmonition(name, out var style));
            Assert.Equal(AdmonitionStyle.Defaults[name], style);
            bars.Add(style.Bar);
        }

        Assert.Equal(5, bars.Distinct().Count());

        // Assert: an alias has the style and the title of the name it stands for
        foreach (var (alias, name) in new[] { ("info", "note"), ("hint", "tip"), ("danger", "caution"), ("error", "caution"), ("attention", "important") })
        {
            Assert.Equal(theme.FindAdmonition(name, out var expected), theme.FindAdmonition(alias, out var actual));
            Assert.Equal(expected, actual);
        }

        // Assert: the text of the default titles is readable on the fill of the box
        Assert.All(
            theme.Admonitions.Values,
            style => Assert.True(Rgb.ContrastRatio(style.TitleColor, style.Fill) >= 4.5));
    }

    /// <summary>
    ///     Proves that an admonition name without a style uses the note style with the name as title, and that a theme
    ///     that adds or changes a style is obeyed.
    /// </summary>
    [Fact]
    public void Theme_FindAdmonition_UnknownName_UsesNoteStyleWithCapitalizedName()
    {
        // Arrange: a theme with its own note style and a style for a new name
        var green = new Rgb(0, 128, 0);
        var theme = MakeTheme() with
        {
            Admonitions = new Dictionary<string, AdmonitionStyle>
            {
                ["note"] = new(green, green, green, "Remark", green),
                ["verdict"] = new(Rgb.White, Rgb.White, green, "Final Verdict", green)
            }
        };

        // Act / Assert: a name that has no style takes the theme's note style and a title made from the name
        Assert.Equal("My Custom Box", theme.FindAdmonition("my-custom-box", out var unknown));
        Assert.Equal(green, unknown.Fill);

        // Assert: the styles of the theme are used, and an alias of a name the theme lacks falls back to the note style
        Assert.Equal("Remark", theme.FindAdmonition("note", out _));
        Assert.Equal("Final Verdict", theme.FindAdmonition("verdict", out var verdict));
        Assert.Equal(Rgb.White, verdict.Fill);
        Assert.Equal("Hint", theme.FindAdmonition("hint", out var hint));
        Assert.Equal(green, hint.Fill);
    }

    /// <summary>
    ///     Proves that the colors of code tokens default to a palette that is readable on the light code panel, that code
    ///     without a palette uses it, and that a kind of token without a color is drawn in the code text color.
    /// </summary>
    [Fact]
    public void Theme_TokenColors_Default_IsReadableAndUsedWhenNoPaletteIsGiven()
    {
        // Arrange: the code background of the built-in theme, and code that has no palette
        var panel = BuiltInTheme.Create(PageSize.Letter).Code.Background;
        var code = MakeTheme().Code;

        // Act / Assert: no palette means the default palette
        Assert.Null(code.Tokens);
        Assert.Equal(TokenColors.Default, code.EffectiveTokens);

        // Assert: every colored kind of token has a contrast of at least 4.5 to 1 against the code background
        var colored = Enum.GetValues<TokenKind>().Select(kind => TokenColors.Default.Get(kind)).OfType<Rgb>().ToList();
        Assert.Equal(9, colored.Count);
        Assert.All(colored, color => Assert.True(Rgb.ContrastRatio(color, panel) >= 4.5));

        // Assert: plain text and punctuation have no color of their own, and neither has a value outside the kinds
        Assert.Null(TokenColors.Default.Get(TokenKind.Plain));
        Assert.Null(TokenColors.Default.Get(TokenKind.Punctuation));
        Assert.Null(TokenColors.Default.Get((TokenKind)99));
    }

    /// <summary>
    ///     Proves that the default token palette is readable against the background that a code style actually has, for
    ///     the built-in panel and for another light background (white), read from the code style and not assumed.
    /// </summary>
    [Theory]
    [InlineData("#F3F4F6")]
    [InlineData("#FFFFFF")]
    [InlineData("#FAFAFA")]
    public void Theme_TokenColors_Default_IsReadableOnTheCodeStyleBackground(string background)
    {
        // Arrange
        var code = MakeTheme().Code with { Background = Rgb.FromHex(background) };

        // Act
        var contrasts = Enum.GetValues<TokenKind>()
            .Select(kind => code.EffectiveTokens.Get(kind))
            .OfType<Rgb>()
            .Select(color => Rgb.ContrastRatio(color, code.Background))
            .ToList();

        // Assert
        Assert.Equal(9, contrasts.Count);
        Assert.All(contrasts, ratio => Assert.True(ratio >= 4.5));
    }

    /// <summary>
    ///     Proves that each kind of token returns the color given for it, that a code style uses the palette that it was
    ///     given, and that the highlight, line number, and caption defaults apply otherwise.
    /// </summary>
    [Fact]
    public void Theme_CodeStyle_TokenPaletteAndDefaults_AreReturned()
    {
        // Arrange: a palette with a different color for each of the ten kinds of token
        Rgb?[] colors = [.. Enumerable.Range(1, 10).Select(i => (Rgb?)new Rgb((byte)i, 0, 0))];
        var palette = new TokenColors(colors[0], colors[1], colors[2], colors[3], colors[4], colors[5], colors[6], colors[7], colors[8], colors[9]);
        TokenKind[] kinds =
        [
            TokenKind.Keyword, TokenKind.Type, TokenKind.String, TokenKind.Comment, TokenKind.Number,
            TokenKind.Preprocessor, TokenKind.Property, TokenKind.Tag, TokenKind.Variable, TokenKind.Punctuation
        ];
        var plain = MakeTheme().Code;
        var custom = plain with { Tokens = palette, HighlightFill = new Rgb(1, 2, 3), LineNumberColor = new Rgb(4, 5, 6), Number = false, Label = "Code {n}" };

        // Act / Assert: each kind returns its own color
        Assert.Equal(colors, kinds.Select(palette.Get));

        // Assert: the palette and values that were given are in effect
        Assert.Equal(palette, custom.EffectiveTokens);
        Assert.Equal(new Rgb(1, 2, 3), custom.EffectiveHighlight);
        Assert.Equal(new Rgb(4, 5, 6), custom.EffectiveLineNumberColor);
        Assert.False(custom.Number);
        Assert.Equal("Code {n}", custom.Label);

        // Assert: code that gives none has a pale highlight, readable line numbers, and a numbered "Listing" caption
        Assert.Equal(new Rgb(0xFF, 0xF3, 0xB8), plain.EffectiveHighlight);
        Assert.True(Rgb.ContrastRatio(plain.EffectiveLineNumberColor, Rgb.White) >= 4.5);
        Assert.True(plain.Number);
        Assert.Equal("Listing {n}: ", plain.Label);
    }

    /// <summary>
    ///     Proves that the constants of a theme are a private read-only copy, are empty by default, are part of equality
    ///     and the hash code, and that a missing dictionary is rejected.
    /// </summary>
    [Fact]
    public void Theme_Constants_AreASnapshotAndPartOfEquality()
    {
        // Arrange
        var theme = MakeTheme();
        var source = new Dictionary<string, string> { ["pn"] = "X" };
        var variant = theme with { Constants = source };

        // Act
        source["pn"] = "changed";
        source["late"] = "added";
        var same = theme with { Constants = new Dictionary<string, string> { ["pn"] = "X" } };
        var other = theme with { Constants = new Dictionary<string, string> { ["pn"] = "Y" } };

        // Assert: empty by default, a snapshot, and not changeable through the dictionary interface
        Assert.Empty(theme.Constants);
        Assert.Equal(["pn"], variant.Constants.Keys);
        Assert.Equal("X", variant.Constants["pn"]);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)variant.Constants)["x"] = "y");
        Assert.Throws<ArgumentNullException>(() => theme with { Constants = null! });

        // Assert: part of equality and of the hash code
        Assert.Equal(same, variant with { Constants = same.Constants });
        Assert.NotEqual(theme, variant);
        Assert.NotEqual(variant, other);
        Assert.Equal(variant.GetHashCode(), same.GetHashCode());
    }

    /// <summary>
    ///     Proves that a text style has no transform and a block style no level indent unless they are given, so that every
    ///     existing style draws as before, and that a transform is part of the equality of a style.
    /// </summary>
    [Fact]
    public void Theme_TextStyle_TransformDefaultsNone()
    {
        // Arrange
        var theme = MakeTheme();

        // Act
        var upper = theme.Body.Text with { Transform = TextTransform.Uppercase };

        // Assert
        Assert.Equal(TextTransform.None, theme.Body.Text.Transform);
        Assert.All(theme.Headings, heading => Assert.Equal(TextTransform.None, heading.Text.Transform));
        Assert.Equal(TextTransform.None, theme.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.None, theme.EffectiveCaption.Block.Text.Transform);
        Assert.Null(theme.GetTocEntryStyle(2).Indent);
        Assert.NotEqual(theme.Body.Text, upper);
    }

    /// <summary>
    ///     Proves that the table of contents style prints page numbers and has no connector by default, and that two
    ///     connectors with the same glyph, color, and levels are equal.
    /// </summary>
    [Fact]
    public void Theme_TocStyle_ConnectorDefaultsNull()
    {
        // Arrange
        var first = new TocConnector("└", Rgb.FromHex("#2F6B3A"), [2, 3]);
        var same = new TocConnector("└", Rgb.FromHex("#2F6B3A"), new List<int> { 2, 3 });

        // Assert
        Assert.True(TocStyle.Default.PageNumbers);
        Assert.Null(TocStyle.Default.Connector);
        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, new TocConnector("└", Rgb.FromHex("#2F6B3A"), [2]));
        Assert.Equal(TocStyle.Default with { Connector = first }, TocStyle.Default with { Connector = same });
    }

    /// <summary>
    ///     Proves that the levels of a connector are a read-only snapshot: a list that the caller changes later, a cast of
    ///     the levels (or of the default levels) to a list, and a mutation attempt do not change the connector, and the
    ///     equality and the hash code stay the same.
    /// </summary>
    [Fact]
    public void Theme_TocConnector_Levels_AreAnImmutableSnapshot()
    {
        // Arrange
        var source = new List<int> { 2, 3 };
        var connector = new TocConnector("└", null, source);
        var hash = connector.GetHashCode();

        // Act
        source.Add(4);
        source[0] = 5;

        // Assert: the connector kept the levels it was made with
        Assert.Equal([2, 3], connector.Levels);
        Assert.Equal(hash, connector.GetHashCode());
        Assert.Equal(new TocConnector("└", null, [2, 3]), connector);

        // Assert: neither the levels nor the default levels can be changed through the collection interface
        Assert.Throws<NotSupportedException>(() => ((IList<int>)connector.Levels).Add(9));
        Assert.Throws<NotSupportedException>(() => ((IList<int>)connector.Levels)[0] = 9);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)TocConnector.DefaultLevels).Add(1));
        Assert.Throws<NotSupportedException>(() => ((IList<int>)TocConnector.DefaultLevels)[0] = 1);
        Assert.Equal([2, 3, 4, 5, 6], TocConnector.DefaultLevels);
        Assert.Equal([2, 3], connector.Levels);
        Assert.Equal(TocConnector.DefaultLevels, new TocConnector("-", null, TocConnector.DefaultLevels).Levels);
    }

    /// <summary>
    ///     Proves that the default table and caption styles follow the whole body text style, the text transform included,
    ///     and that they have none when the body has none.
    /// </summary>
    [Fact]
    public void Theme_TableAndCaptionStyleFor_PreserveTheTransformOfTheBody()
    {
        // Arrange
        var theme = MakeTheme();
        var upper = theme with { Body = theme.Body with { Text = theme.Body.Text with { Transform = TextTransform.Uppercase } } };
        var lower = theme.Body.Text with { Transform = TextTransform.Lowercase };

        // Assert: the derived styles take the transform of the body, and only that changes against the plain styles
        Assert.Equal(TextTransform.Uppercase, upper.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.Uppercase, upper.EffectiveCaption.Block.Text.Transform);
        Assert.Equal(TextTransform.Lowercase, TableStyle.For(lower).Text.Transform);
        Assert.Equal(TextTransform.Lowercase, CaptionStyle.For(lower).Block.Text.Transform);
        Assert.Equal(TableStyle.For(theme.Body.Text).Text, upper.EffectiveTable.Text with { Transform = TextTransform.None });
        Assert.Equal(TextTransform.None, theme.EffectiveTable.Text.Transform);
        Assert.Equal(TextTransform.None, theme.EffectiveCaption.Block.Text.Transform);
    }

    /// <summary>
    ///     Proves that a text style has no letter spacing unless one is given, that the spacing is a member of its value, and
    ///     that the default table and caption styles follow the letter spacing of the body style as they follow its transform.
    /// </summary>
    [Fact]
    public void Theme_TextStyle_LetterSpacing_DefaultsToZeroAndTablesFollowTheBody()
    {
        // Arrange
        var theme = MakeTheme();
        var spaced = theme with { Body = theme.Body with { Text = theme.Body.Text with { LetterSpacing = 0.5 } } };

        // Act / Assert: nothing is added unless the style says so
        Assert.Equal(0, theme.Body.Text.LetterSpacing);
        Assert.Equal(0, new TextStyle("Family", 10, FontWeight.Regular, false, new Rgb(0, 0, 0), 1.2).LetterSpacing);
        Assert.NotEqual(theme.Body.Text, spaced.Body.Text);
        Assert.Equal(0, theme.EffectiveTable.Text.LetterSpacing);
        Assert.Equal(0, theme.EffectiveCaption.Block.Text.LetterSpacing);

        // Assert: the derived styles follow the body, and nothing else of them changes
        Assert.Equal(0.5, spaced.EffectiveTable.Text.LetterSpacing);
        Assert.Equal(0.5, spaced.EffectiveCaption.Block.Text.LetterSpacing);
        Assert.Equal(theme.EffectiveTable.Text, spaced.EffectiveTable.Text with { LetterSpacing = 0 });
        Assert.Equal(0.5, spaced.DefaultTocStyle("toc-1").Text.LetterSpacing);
    }

    /// <summary>
    ///     Proves that the table of contents style has no number gap unless the theme gives one, that a gap is a distance per
    ///     level, and that it takes part in the equality of the style.
    /// </summary>
    [Fact]
    public void Theme_TocStyle_NumberGap_DefaultsNullAndTakesPartInEquality()
    {
        // Arrange
        var plain = TocStyle.Default;
        var gapped = plain with { NumberGap = new LevelGaps([30, 40]) };

        // Assert
        Assert.Null(plain.NumberGap);
        Assert.Equal(30, gapped.NumberGap.For(1));
        Assert.Equal(40, gapped.NumberGap.For(3));
        Assert.NotEqual(plain, gapped);
        Assert.Equal(gapped, plain with { NumberGap = new LevelGaps([30, 40]) });
        Assert.Null(NavigationStyle.Default.Toc.NumberGap);
    }

    /// <summary>
    ///     Proves that a connector is a glyph of 0.5 points width and the default length unless it is told otherwise, that
    ///     the style, width, and length take part in the equality and the hash code of the connector (a width and a length
    ///     compare to the millionth of a point, and no length differs from every length), and that a drawn connector has no glyph.
    /// </summary>
    [Fact]
    public void Theme_TocConnector_LineStyle_DefaultsAndTakesPartInEqualityAndHash()
    {
        // Arrange
        var glyph = new TocConnector("└", Rgb.FromHex("#2F6B3A"), [2, 3]);
        var line = new TocConnector(string.Empty, null, [2, 3], TocConnectorStyle.Line, 1, 8);

        // Assert: the defaults are the glyph connector of before
        Assert.Equal((TocConnectorStyle.Glyph, 0.5, (double?)null), (glyph.Style, glyph.Width, glyph.Length));
        Assert.Equal(0.5, TocConnector.DefaultWidth);
        Assert.Equal(glyph, new TocConnector("└", Rgb.FromHex("#2F6B3A"), [2, 3], TocConnectorStyle.Glyph, 0.5, null));
        Assert.Equal(string.Empty, line.Glyph);

        // Assert: equal members are equal and hash alike, in separate instances
        var same = new TocConnector(string.Empty, null, new List<int> { 2, 3 }, TocConnectorStyle.Line, 1, 8);
        Assert.Equal(line, same);
        Assert.Equal(line.GetHashCode(), same.GetHashCode());
        Assert.Equal(TocStyle.Default with { Connector = line }, TocStyle.Default with { Connector = same });

        // Assert: every member makes a connector another one
        var plainLine = new TocConnector("-", null, [2], TocConnectorStyle.Line);
        Assert.NotEqual(new TocConnector("-", null, [2]), plainLine);
        Assert.NotEqual(line, line with { Width = 2 });
        Assert.NotEqual(line, line with { Length = 9 });
        Assert.NotEqual(line, line with { Length = null });
        Assert.NotEqual(line with { Length = 0 }, line with { Length = null });
        Assert.NotEqual(line, new TocConnector(string.Empty, null, [2], TocConnectorStyle.Line, 1, 8));
        Assert.NotEqual(line.GetHashCode(), (line with { Width = 2 }).GetHashCode());
        Assert.NotEqual(line.GetHashCode(), (line with { Length = null }).GetHashCode());

        // Assert: lengths that differ by less than a millionth of a point are equal and hash alike
        Assert.Equal(line, line with { Width = 1.0000001, Length = 8.0000001 });
        Assert.Equal(line.GetHashCode(), (line with { Width = 1.0000001, Length = 8.0000001 }).GetHashCode());
        Assert.NotEqual(line, line with { Width = 1.000002 });
        Assert.NotEqual(line, line with { Length = 8.000002 });
    }

    /// <summary>
    ///     Proves that the table of contents style has no leader spacing unless the theme gives one, that a spacing of zero
    ///     is a spacing (not the default), and that it takes part in the equality of the style.
    /// </summary>
    [Fact]
    public void Theme_TocStyle_LeaderSpacing_DefaultsNullAndTakesPartInEquality()
    {
        // Arrange
        var plain = TocStyle.Default;
        var tight = plain with { LeaderSpacing = 0 };
        var spaced = plain with { LeaderSpacing = 3 };

        // Assert
        Assert.Null(plain.LeaderSpacing);
        Assert.Null(NavigationStyle.Default.Toc.LeaderSpacing);
        Assert.Equal(".", plain.Leader);
        Assert.NotEqual(plain, tight);
        Assert.NotEqual(tight, spaced);
        Assert.Equal(spaced, plain with { LeaderSpacing = 3 });
        Assert.Equal(spaced.GetHashCode(), (plain with { LeaderSpacing = 3 }).GetHashCode());
    }

    /// <summary>
    ///     Proves that a signatory style has no gap between the row templates of a stacked block unless a theme gives one,
    ///     and that the row gap takes part in the equality and in the hash code of the style to the millionth of a point.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_RowGap_DefaultsToZeroAndTakesPartInEqualityAndHash()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        var gapped = plain with { RowGap = 6 };

        // Assert
        Assert.Equal(0, plain.RowGap);
        Assert.NotEqual(plain, gapped);
        Assert.Equal(gapped, plain with { RowGap = 6 });
        Assert.Equal(gapped.GetHashCode(), (plain with { RowGap = 6 }).GetHashCode());
        Assert.NotEqual(plain.GetHashCode(), gapped.GetHashCode());
        Assert.Equal(plain, plain with { RowGap = 1e-7 });
        Assert.Equal(plain.GetHashCode(), (plain with { RowGap = 1e-7 }).GetHashCode());
        Assert.NotEqual(plain, plain with { RowGap = 2e-6 });
        Assert.Equal(plain.SignerGap, gapped.SignerGap);
    }

    /// <summary>
    ///     Proves that a signatory style has no row templates for a group without signers unless a theme gives them, keeps its
    ///     own read-only copy of those it is given, rejects a null row, and counts them in the equality and the hash code.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_EmptyRows_DefaultToNullAreCopiedAndTakePartInEqualityAndHash()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        string[] source = ["{group}{empty}"];
        var set = plain with { EmptyRows = source };
        var same = plain with { EmptyRows = ["{group}{empty}"] };

        // Act
        source[0] = "changed";

        // Assert
        Assert.Null(plain.EmptyRows);
        Assert.Equal(["{group}{empty}"], set.EmptyRows);
        Assert.Equal(set, same);
        Assert.Equal(set.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(plain, set);
        Assert.NotEqual(set, plain with { EmptyRows = ["{empty}"] });
        Assert.Throws<NotSupportedException>(() => ((IList<string>)set.EmptyRows)[0] = "x");
        Assert.Throws<ArgumentException>(() => plain with { EmptyRows = [null!] });
        Assert.Null((plain with { EmptyRows = null }).EmptyRows);
    }

    /// <summary>
    ///     Proves that a text style has no small capitals unless one is given, with a size of 80 percent when it has them, that
    ///     the variant and the size are members of its value, that a character style leaves both unset, and that the default
    ///     table, caption, and contents styles follow the small capitals of the body style as they follow its transform.
    /// </summary>
    [Fact]
    public void Theme_TextStyle_SmallCaps_DefaultsOffAt80PercentAndTablesFollowTheBody()
    {
        // Arrange
        var theme = MakeTheme();
        var small = theme.Body.Text with { SmallCaps = true, SmallCapsSize = 0.7 };
        var capped = theme with { Body = theme.Body with { Text = small } };

        // Act / Assert: nothing is added unless the style says so
        Assert.Equal((false, 0.8), (theme.Body.Text.SmallCaps, theme.Body.Text.SmallCapsSize));
        Assert.Equal(0.8, TextStyle.DefaultSmallCapsSize);
        Assert.Equal((false, 0.8), (new TextStyle("Family", 10, FontWeight.Regular, false, new Rgb(0, 0, 0), 1.2).SmallCaps, new TextStyle("Family", 10, FontWeight.Regular, false, new Rgb(0, 0, 0), 1.2).SmallCapsSize));
        Assert.All(theme.Headings, heading => Assert.False(heading.Text.SmallCaps));
        Assert.False(theme.EffectiveTable.Text.SmallCaps);
        Assert.False(theme.EffectiveCaption.Block.Text.SmallCaps);

        // Assert: both are members of the value of a style
        Assert.NotEqual(theme.Body.Text, small);
        Assert.NotEqual(small, small with { SmallCapsSize = 0.75 });
        Assert.NotEqual(small, small with { SmallCaps = false });
        Assert.Equal(small, theme.Body.Text with { SmallCaps = true, SmallCapsSize = 0.7 });

        // Assert: the derived styles follow the body, and nothing else of them changes
        Assert.Equal((true, 0.7), (capped.EffectiveTable.Text.SmallCaps, capped.EffectiveTable.Text.SmallCapsSize));
        Assert.Equal((true, 0.7), (capped.EffectiveCaption.Block.Text.SmallCaps, capped.EffectiveCaption.Block.Text.SmallCapsSize));
        Assert.Equal((true, 0.7), (TableStyle.For(small).Text.SmallCaps, TableStyle.For(small).Text.SmallCapsSize));
        Assert.Equal((true, 0.7), (CaptionStyle.For(small).Block.Text.SmallCaps, CaptionStyle.For(small).Block.Text.SmallCapsSize));
        Assert.Equal(theme.EffectiveTable.Text, capped.EffectiveTable.Text with { SmallCaps = false, SmallCapsSize = 0.8 });
        Assert.Equal((true, 0.7), (capped.DefaultTocStyle("toc-1").Text.SmallCaps, capped.DefaultTocStyle("toc-1").Text.SmallCapsSize));

        // Assert: a character style says nothing about small capitals unless it is told to
        Assert.Null(new SpanStyle().SmallCaps);
        Assert.Null(new SpanStyle().SmallCapsSize);
        Assert.NotEqual(new SpanStyle(), new SpanStyle(SmallCaps: true));
        Assert.NotEqual(new SpanStyle(SmallCaps: true), new SpanStyle(SmallCaps: false));
        Assert.NotEqual(new SpanStyle(SmallCapsSize: 0.7), new SpanStyle(SmallCapsSize: 0.75));
        Assert.Equal(new SpanStyle(SmallCaps: true, SmallCapsSize: 0.7), new SpanStyle(SmallCaps: true, SmallCapsSize: 0.7));
    }

    /// <summary>
    ///     Proves that the small capitals of a style in the scoped theme of a page template take part in the equality of the
    ///     theme: two themes whose templates differ only in the variant or the size of one style are not equal, and equal
    ///     templates give equal themes with equal hash codes.
    /// </summary>
    [Fact]
    public void Theme_TextStyle_SmallCaps_PageTemplateScopedTheme_TakesPartInEquality()
    {
        // Arrange
        var theme = MakeTheme();
        var margins = new Margins(Length.Zero, Length.Zero, Length.Zero, Length.Zero, Length.Zero, false);
        var template = new PageTemplate("wide", new PageGeometry(612, 792), margins, new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, []);
        Theme Scoped(TextStyle text) => theme with { Headings = [theme.Headings[0] with { Text = text }, .. theme.Headings.Skip(1)] };
        Theme WithTemplate(Theme scoped) => theme with { Templates = new Dictionary<string, PageTemplate> { ["wide"] = template with { ScopedTheme = scoped } } };
        var text = theme.Headings[0].Text;

        // Act
        var plain = WithTemplate(Scoped(text));
        var small = WithTemplate(Scoped(text with { SmallCaps = true }));
        var sized = WithTemplate(Scoped(text with { SmallCaps = true, SmallCapsSize = 0.6 }));

        // Assert
        Assert.NotEqual(plain, small);
        Assert.NotEqual(small, sized);
        Assert.Equal(small, WithTemplate(Scoped(text with { SmallCaps = true })));
        Assert.Equal(small.GetHashCode(), WithTemplate(Scoped(text with { SmallCaps = true })).GetHashCode());
        Assert.Equal(plain, WithTemplate(Scoped(text)));
    }

    /// <summary>
    ///     Proves that a block style drops its space at the top of a page unless a theme asks to keep it, that the setting is
    ///     a member of the value of the style, and that the title of a contents follows the setting of the first heading
    ///     style while an entry of a contents does not.
    /// </summary>
    [Fact]
    public void Theme_BlockStyle_KeepSpaceAtTop_DefaultsFalseAndTocTitleFollowsTheFirstHeading()
    {
        // Arrange
        var theme = MakeTheme();
        var kept = theme with { Headings = [theme.Headings[0] with { KeepSpaceAtTop = true }, .. theme.Headings.Skip(1)] };

        // Assert: nothing is kept unless a style says so
        Assert.False(theme.Body.KeepSpaceAtTop);
        Assert.All(theme.Headings, heading => Assert.False(heading.KeepSpaceAtTop));
        Assert.False(theme.TocTitleStyle.KeepSpaceAtTop);
        Assert.False(new BlockStyle(theme.Body.Text, 0, 0, TextAlignment.Left).KeepSpaceAtTop);

        // Assert: the setting is part of the value of a style
        Assert.NotEqual(theme.Headings[0], kept.Headings[0]);
        Assert.Equal(kept.Headings[0], theme.Headings[0] with { KeepSpaceAtTop = true });
        Assert.NotEqual(theme, kept);

        // Assert: the contents title follows the first heading, the entries do not
        Assert.True(kept.TocTitleStyle.KeepSpaceAtTop);
        Assert.True(kept.DefaultTocStyle("toc-title").KeepSpaceAtTop);
        Assert.All(Enumerable.Range(1, 6), level => Assert.False(kept.GetTocEntryStyle(level).KeepSpaceAtTop));
        Assert.False(kept.DefaultTocStyle("toc-2").KeepSpaceAtTop);
    }

    /// <summary>
    ///     Proves that the setting that keeps the space of a block at the top of a page in the scoped theme of a page template
    ///     takes part in the equality of the theme: two themes whose templates differ only in the setting of one style are not
    ///     equal, and equal templates give equal themes with equal hash codes.
    /// </summary>
    [Fact]
    public void Theme_BlockStyle_KeepSpaceAtTop_PageTemplateScopedTheme_TakesPartInEquality()
    {
        // Arrange
        var theme = MakeTheme();
        var margins = new Margins(Length.Zero, Length.Zero, Length.Zero, Length.Zero, Length.Zero, false);
        var template = new PageTemplate("wide", new PageGeometry(612, 792), margins, new ContentSpec(ContentValign.Top), null, null, "furn", 0, 0, []);
        Theme Scoped(bool keep) => theme with { Body = theme.Body with { KeepSpaceAtTop = keep } };
        Theme WithTemplate(Theme scoped) => theme with { Templates = new Dictionary<string, PageTemplate> { ["wide"] = template with { ScopedTheme = scoped } } };

        // Assert
        Assert.NotEqual(WithTemplate(Scoped(false)), WithTemplate(Scoped(true)));
        Assert.Equal(WithTemplate(Scoped(true)), WithTemplate(Scoped(true)));
        Assert.Equal(WithTemplate(Scoped(true)).GetHashCode(), WithTemplate(Scoped(true)).GetHashCode());
    }

    /// <summary>
    ///     Proves that inline code has no absolute size and no color unless the theme gives them, so that it scales with the
    ///     surrounding text as before.
    /// </summary>
    [Fact]
    public void Theme_InlineCodeStyle_SizeAndColor_DefaultToNull()
    {
        // Arrange
        var theme = MakeTheme();
        var absolute = theme.InlineCode with { Size = 9.5, Color = new Rgb(1, 2, 3) };

        // Assert
        Assert.Null(theme.InlineCode.Size);
        Assert.Null(theme.InlineCode.Color);
        Assert.Equal(0.9, theme.InlineCode.SizeScale);
        Assert.Equal((9.5, new Rgb(1, 2, 3)), (absolute.Size, absolute.Color));
        Assert.NotEqual(theme.InlineCode, absolute);
        Assert.Equal(new InlineCodeStyle("Mono", 0.9, null), theme.InlineCode);
    }

    /// <summary>
    ///     Proves that a list style has no line height of its own unless one is given, and that the line height takes part in
    ///     the equality and the hash code of the style, which compare the bullets by content.
    /// </summary>
    [Fact]
    public void Theme_ListStyle_LineHeight_DefaultsToNullAndTakesPartInEquality()
    {
        // Arrange
        var plain = new ListStyle(20, ["*"], 2, 8, 0, 8);
        var same = new ListStyle(20, ["*"], 2, 8, 0, 8);
        var tall = plain with { LineHeight = 1.15 };

        // Assert
        Assert.Null(plain.LineHeight);
        Assert.Equal(plain, same);
        Assert.Equal(plain.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(plain, tall);
        Assert.Equal(tall, plain with { LineHeight = 1.15 });
        Assert.Equal(tall.GetHashCode(), (plain with { LineHeight = 1.15 }).GetHashCode());
    }

    /// <summary>
    ///     Proves that a signatory style is a table of the built-in rows unless it is told otherwise, that the stacked members
    ///     (layout, rows, row style, signer gap, empty text, and the line style, length, and drop) take part in equality and
    ///     in the hash code, that the rows are copied, and that the empty text compares its columns by content.
    /// </summary>
    [Fact]
    public void Theme_SignatoryStyle_StackedMembers_DefaultAndTakePartInEquality()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        var rows = new List<string> { "{name}", "{signature-line}" };
        var stacked = plain with { Layout = SignatoryLayout.Stacked, Rows = rows };
        rows.Add("changed after the copy");

        // Assert: the defaults
        Assert.Equal(SignatoryLayout.Table, plain.Layout);
        Assert.Equal(["{signature-line} {date-line}", "{name}", "{role}", "{company}"], plain.Rows);
        Assert.Equal(("body", 14d), (plain.RowStyle, plain.SignerGap));
        Assert.Equal(SignatoryEmptyText.Default, plain.EmptyText);
        Assert.Equal((SignatoryLineStyle.Rule, 160d, 1.5), (plain.Line.Style, plain.Line.Length, plain.Line.Drop));

        // Assert: the rows were copied, and every member takes part in equality
        Assert.Equal(["{name}", "{signature-line}"], stacked.Rows);
        Assert.Equal(stacked, plain with { Layout = SignatoryLayout.Stacked, Rows = ["{name}", "{signature-line}"] });
        Assert.NotEqual(plain, stacked);
        Assert.Equal(stacked.GetHashCode(), (plain with { Layout = SignatoryLayout.Stacked, Rows = ["{name}", "{signature-line}"] }).GetHashCode());
        Assert.NotEqual(plain, plain with { Rows = ["{name}"] });
        Assert.NotEqual(plain, plain with { RowStyle = "furn" });
        Assert.NotEqual(plain, plain with { SignerGap = 20 });
        Assert.NotEqual(plain, plain with { EmptyText = new SignatoryEmptyText(TextAlignment.Right) });
        Assert.NotEqual(plain, plain with { Line = plain.Line with { Style = SignatoryLineStyle.Underscore } });
        Assert.NotEqual(plain, plain with { Line = plain.Line with { Length = 100 } });
        Assert.NotEqual(plain, plain with { Line = plain.Line with { Drop = 3 } });
        Assert.Throws<ArgumentNullException>(() => plain with { Rows = null! });

        // Assert: the columns of the empty text are copied and compared by content
        var names = new List<string> { "name", "role" };
        var first = new SignatoryEmptyText(TextAlignment.Left, 4, 2, names);
        names[0] = "changed";
        Assert.Equal(["name", "role"], first.Columns);
        Assert.Equal(first, new SignatoryEmptyText(TextAlignment.Left, 4, 2, ["name", "role"]));
        Assert.Equal(first.GetHashCode(), new SignatoryEmptyText(TextAlignment.Left, 4, 2, ["name", "role"]).GetHashCode());
        Assert.NotEqual(first, new SignatoryEmptyText(TextAlignment.Left, 4, 2, ["name", "date"]));
        Assert.NotEqual(first, new SignatoryEmptyText(TextAlignment.Left, 4, 2));
        Assert.NotEqual(first, new SignatoryEmptyText(TextAlignment.Left, 5, 2, ["name", "role"]));
    }

    /// <summary>
    ///     Proves how a line token of a row template is read: both names, no length, a length in characters, and a length in
    ///     points, millimeters, centimeters, or inches; that a name that is not a line is not a token; and that a wrong length
    ///     gives a problem instead of a token.
    /// </summary>
    [Theory]
    [InlineData("signature-line", "Signature", null, null)]
    [InlineData("date-line", "Date", null, null)]
    [InlineData("signature-line:44ch", "Signature", 44, null)]
    [InlineData("date-line: 16 ch", "Date", 16, null)]
    [InlineData("signature-line:120pt", "Signature", null, 120d)]
    [InlineData("signature-line:90", "Signature", null, 90d)]
    [InlineData("date-line:2.54cm", "Date", null, 72d)]
    [InlineData("date-line:1in", "Date", null, 72d)]
    public void Theme_SignatoryLineToken_TryParse_ReadsNameAndLength(string expression, string kind, int? characters, double? points)
    {
        // Act
        var recognized = SignatoryLineToken.TryParse(expression, out var token, out var problem);

        // Assert
        Assert.True(recognized);
        Assert.Null(problem);
        Assert.Equal(kind, token!.Kind.ToString());
        Assert.Equal(characters, token.Characters);
        if (points is { } expected)
        {
            Assert.Equal(expected, token.Points!.Value, 6);
        }
        else
        {
            Assert.Null(token.Points);
        }
    }

    /// <summary>
    ///     Proves that other field names are not line tokens, also with a colon and a length behind them.
    /// </summary>
    [Theory]
    [InlineData("name")]
    [InlineData("signature")]
    [InlineData("name:44ch")]
    public void Theme_SignatoryLineToken_TryParse_OtherNames_AreNotLines(string expression)
    {
        // Act
        var recognized = SignatoryLineToken.TryParse(expression, out var token, out var problem);

        // Assert
        Assert.False(recognized);
        Assert.Null(token);
        Assert.Null(problem);
    }

    /// <summary>
    ///     Proves that a recognized name with a wrong length is reported as a problem with the text of the length: zero, too
    ///     long, a percentage, an <c>em</c>, a fraction of characters, a word, and nothing.
    /// </summary>
    [Theory]
    [InlineData("signature-line:0ch")]
    [InlineData("signature-line:201ch")]
    [InlineData("signature-line:1.5ch")]
    [InlineData("date-line:0pt")]
    [InlineData("date-line:3000pt")]
    [InlineData("date-line:50%")]
    [InlineData("date-line:2em")]
    [InlineData("date-line:long")]
    [InlineData("date-line:")]
    public void Theme_SignatoryLineToken_TryParse_WrongLength_IsAProblem(string expression)
    {
        // Act
        var recognized = SignatoryLineToken.TryParse(expression, out var token, out var problem);

        // Assert
        Assert.True(recognized);
        Assert.Null(token);
        Assert.Contains(expression[(expression.IndexOf(':', StringComparison.Ordinal) + 1)..], problem!, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => SignatoryLineToken.TryParse(null!, out _, out _));
    }

    /// <summary>
    ///     Proves how the width of a field or a gap of a stacked row is read: points with and without the unit, millimeters,
    ///     centimeters, inches, a whole number of characters, white space around the number, the smallest and the greatest
    ///     width, and how a width becomes points (a character is the width of "0" of the row font).
    /// </summary>
    [Theory]
    [InlineData("60pt", 60d, null)]
    [InlineData("60", 60d, null)]
    [InlineData(" 12.5 pt ", 12.5, null)]
    [InlineData("25.4mm", 72d, null)]
    [InlineData("2.54cm", 72d, null)]
    [InlineData("1in", 72d, null)]
    [InlineData("0.1pt", 0.1, null)]
    [InlineData("2000pt", 2000d, null)]
    [InlineData("12ch", null, 12)]
    [InlineData(" 1 ch", null, 1)]
    [InlineData("200ch", null, 200)]
    public void Theme_SignatoryRowWidth_TryParse_ReadsEveryUnit(string text, double? points, int? characters)
    {
        // Act
        var parsed = SignatoryRowWidth.TryParse(text, out var width, out var problem);

        // Assert
        Assert.True(parsed);
        Assert.Null(problem);
        Assert.Equal(characters, width.Characters);
        Assert.Equal(points is null, width.Points is null);
        var expected = points ?? (characters * 6.5);
        Assert.Equal(expected!.Value, width.ToPoints(6.5), 6);
    }

    /// <summary>
    ///     Proves that a malformed width is not a width and has a problem to report: an unknown unit, zero, a negative number,
    ///     a word, nothing, <c>em</c> and a percentage, more than the greatest width, and characters that are zero, too many, or
    ///     not whole.
    /// </summary>
    [Theory]
    [InlineData("60xx")]
    [InlineData("0pt")]
    [InlineData("0")]
    [InlineData("-5pt")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("pt")]
    [InlineData("2em")]
    [InlineData("10%")]
    [InlineData("2000.1pt")]
    [InlineData("0ch")]
    [InlineData("201ch")]
    [InlineData("1.5ch")]
    [InlineData("-3ch")]
    [InlineData("ch")]
    public void Theme_SignatoryRowWidth_TryParse_Malformed_IsAProblem(string text)
    {
        // Act
        var parsed = SignatoryRowWidth.TryParse(text, out var width, out var problem);

        // Assert
        Assert.False(parsed);
        Assert.Equal(default, width);
        Assert.Contains("must be more than 0", problem!, StringComparison.Ordinal);
        Assert.False(SignatoryRowWidth.TryParse(null, out _, out var nullProblem));
        Assert.NotNull(nullProblem);
    }

    /// <summary>
    ///     Proves that the alignment word after a row width is read: <c>left</c>, <c>center</c>, <c>right</c>, with white space
    ///     around it ignored, and no word at all as left without a problem.
    /// </summary>
    /// <param name="text">The alignment text, or null for none.</param>
    /// <param name="expected">The expected alignment.</param>
    [Theory]
    [InlineData(null, "Left")]
    [InlineData("left", "Left")]
    [InlineData("center", "Center")]
    [InlineData("right", "Right")]
    [InlineData(" right ", "Right")]
    public void Theme_SignatoryRowAlign_TryParse_ReadsLeftCenterRight(string? text, string expected)
    {
        // Act
        var parsed = SignatoryRowAlign.TryParse(text, out var align, out var problem);

        // Assert
        Assert.True(parsed);
        Assert.Equal(expected, align.ToString());
        Assert.Null(problem);
    }

    /// <summary>
    ///     Proves that any other word is a problem that names the three words and leaves the alignment at left: an empty
    ///     word, another case, <c>justify</c>, and a misspelling.
    /// </summary>
    /// <param name="text">The malformed alignment text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Right")]
    [InlineData("CENTER")]
    [InlineData("justify")]
    [InlineData("middle")]
    [InlineData("80pt")]
    public void Theme_SignatoryRowAlign_TryParse_Malformed_IsAProblem(string text)
    {
        // Act
        var parsed = SignatoryRowAlign.TryParse(text, out var align, out var problem);

        // Assert
        Assert.False(parsed);
        Assert.Equal("Left", align.ToString());
        Assert.Equal("must be left, center, or right", problem);
    }

    /// <summary>
    ///     Proves how the brace expressions of a row that are not fields are told apart: a gap needs the name <c>gap</c> and a
    ///     colon (a bare <c>{gap}</c> is a field), a line token (also with a length) is not a field, and an ordinary name with
    ///     a width is a field.
    /// </summary>
    [Theory]
    [InlineData("gap:60pt", true, "60pt")]
    [InlineData(" gap : 5mm ", true, "5mm")]
    [InlineData("gap:", true, "")]
    [InlineData("gap:bad", true, "bad")]
    [InlineData("gap", false, null)]
    [InlineData("gaps:60pt", false, null)]
    [InlineData("name:60pt", false, null)]
    public void Theme_SignatoryRowToken_IsGap_NeedsTheNameAndAColon(string expression, bool gap, string? widthText)
    {
        // Act
        var isGap = SignatoryRowToken.IsGap(expression, out var text);

        // Assert
        Assert.Equal(gap, isGap);
        Assert.Equal(widthText, text);
        Assert.Equal(gap || expression.StartsWith("signature", StringComparison.Ordinal), SignatoryRowToken.IsNotAField(expression));
        Assert.True(SignatoryRowToken.IsNotAField("signature-line:200pt"));
        Assert.True(SignatoryRowToken.IsNotAField("date-line"));
        Assert.False(SignatoryRowToken.IsNotAField("group:60pt"));
        Assert.Throws<ArgumentNullException>(() => SignatoryRowToken.IsGap(null!, out _));
    }

    /// <summary>
    ///     Proves that a theme has no character styles unless it is given some, that it holds its own copy of the dictionary
    ///     that was supplied, that the styles take part in equality, and that a character style inherits every value it does
    ///     not state.
    /// </summary>
    [Fact]
    public void Theme_Spans_DefaultEmptyAndSnapshotAndEquality()
    {
        // Arrange
        var theme = MakeTheme();
        var source = new Dictionary<string, SpanStyle> { ["label"] = new(Weight: 700) };

        // Act
        var withSpans = theme with { Spans = source };
        source["extra"] = new SpanStyle(Italic: true);

        // Assert: the default is empty and the supplied dictionary was copied
        Assert.Empty(theme.Spans);
        Assert.Single(withSpans.Spans);
        Assert.Equal(700, withSpans.Spans["label"].Weight);

        // Assert: equality and hash follow the classes and their values
        Assert.NotEqual(theme, withSpans);
        Assert.Equal(withSpans, theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new(Weight: 700) } });
        Assert.NotEqual(withSpans, theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new(Weight: 400) } });
        Assert.Equal(
            withSpans.GetHashCode(),
            (theme with { Spans = new Dictionary<string, SpanStyle> { ["label"] = new(Weight: 700) } }).GetHashCode());
        Assert.Throws<ArgumentNullException>(() => theme with { Spans = null! });

        // Assert: a style states nothing unless it is told to
        var empty = new SpanStyle();
        Assert.Null(empty.Family);
        Assert.Null(empty.Size);
        Assert.Null(empty.Weight);
        Assert.Null(empty.Italic);
        Assert.Null(empty.Color);
        Assert.Null(empty.Background);
        Assert.Null(empty.Transform);
        Assert.Null(empty.LetterSpacing);
    }

    /// <summary>
    ///     Proves that an absolute length is the same whatever its reference and that a relative one is a multiple of it.
    /// </summary>
    [Fact]
    public void Theme_SizeSpec_Resolve_AbsoluteIgnoresTheReferenceAndRelativeScalesIt()
    {
        // Act / Assert
        Assert.Equal(9, new SizeSpec(9, false).Resolve(20));
        Assert.Equal(17, new SizeSpec(0.85, true).Resolve(20));
        Assert.Equal(-0.8, new SizeSpec(-0.08, true).Resolve(10), 12);
    }

    /// <summary>
    ///     Proves how a text transform changes a text: capitals, lower case, nothing, and only the letters of the text.
    /// </summary>
    [Theory]
    [InlineData("none", "Orchard Lane 12", "Orchard Lane 12")]
    [InlineData("uppercase", "Orchard Lane 12", "ORCHARD LANE 12")]
    [InlineData("lowercase", "Orchard Lane 12", "orchard lane 12")]
    [InlineData("uppercase", "", "")]
    public void Theme_TextTransforms_Apply_ChangesOnlyTheLetters(string name, string text, string expected)
    {
        // Arrange
        var transform = Enum.Parse<TextTransform>(name, ignoreCase: true);

        // Act
        var result = TextTransforms.Apply(text, transform);

        // Assert
        Assert.Equal(expected, result);
    }
}
