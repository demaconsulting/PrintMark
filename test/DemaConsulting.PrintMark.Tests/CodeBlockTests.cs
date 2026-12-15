using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests of code blocks (fence attributes, line numbers, highlighted lines, wrapping, captions, token colors) and of
///     admonition boxes, from the Markdown text to the PDF file.
/// </summary>
public class CodeBlockTests
{
    private static ParseResult Parse(string text) => MarkdownParser.Parse([new MarkdownSource("test.md", text)]);

    private static CodeBlock OnlyCode(string markdown) => Assert.IsType<CodeBlock>(Assert.Single(Parse(markdown).Document.Blocks));

    private static (IReadOnlyList<FlowRow> Rows, BlockLayouter Layouter) Lay(Document document, Theme? theme = null)
    {
        var layouter = new BlockLayouter(theme ?? DefaultTheme(), FontLibrary.Default);
        return (layouter.Layout(document), layouter);
    }

    private static List<RowText> TextsOf(IEnumerable<FlowRow> rows) => rows.SelectMany(row => row.Items).OfType<RowText>().ToList();

    /// <summary>
    ///     Proves that a plain fence keeps its language and has no options, and that the attributes of a Pandoc attribute
    ///     block are read: the first class is the language, the rest are the options of the block.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_FenceAttributes_AreReadAsOptions()
    {
        // Act
        var plain = OnlyCode("```csharp\nx\n```");
        var block = OnlyCode("```{.cs font-size=8pt line-numbers highlight=\"1,3-5\" wrap=false caption=\"A .NET listing\" start=10}\nx\n```");
        var word = OnlyCode("```yaml {font-size=7}\nx\n```");

        // Assert
        Assert.Equal("csharp", plain.Language);
        Assert.Null(plain.Options);
        Assert.Equal("cs", block.Language);
        Assert.NotNull(block.Options);
        Assert.Equal(8, block.Options.FontSize);
        Assert.True(block.Options.LineNumbers);
        Assert.Equal(10, block.Options.FirstLine);
        Assert.Equal([new LineRange(1, 1), new LineRange(3, 5)], block.Options.Highlight);
        Assert.False(block.Options.Wrap);
        Assert.Equal("A .NET listing", block.Options.Caption);
        Assert.Equal("yaml", word.Language);
        Assert.Equal(7, word.Options!.FontSize);
    }

    /// <summary>
    ///     Proves that a diagram fence still takes its attributes as figure attributes and keeps a plain code block as fallback.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_DiagramFence_FallbackHasNoCodeOptions()
    {
        // Act
        var figure = Assert.IsType<FigureBlock>(Assert.Single(Parse("```mermaid {caption=\"Flow\"}\ngraph LR\n```").Document.Blocks));

        // Assert
        Assert.Null(figure.Fallback!.Options);
    }

    /// <summary>
    ///     Proves that a fenced div becomes an admonition named by its first word, its custom style, or its class, with
    ///     the blocks inside it and an optional title.
    /// </summary>
    [Theory]
    [InlineData("::: note\nText\n:::", "note", null)]
    [InlineData("::: {custom-style=\"Warning\"}\nText\n:::", "warning", null)]
    [InlineData("::: {.tip title=\"Handy\"}\nText\n:::", "tip", "Handy")]
    [InlineData("::: {custom-style=\"Very Bad\"}\nText\n:::", "very-bad", null)]
    public void MarkdownParser_Parse_FencedDiv_BecomesAdmonition(string markdown, string kind, string? title)
    {
        // Act
        var box = Assert.IsType<Admonition>(Assert.Single(Parse(markdown).Document.Blocks));

        // Assert
        Assert.Equal(kind, box.Kind);
        Assert.Equal(title, box.Title);
        Assert.IsType<Paragraph>(Assert.Single(box.Blocks));
    }

    /// <summary>
    ///     Proves that the font size of a fence replaces the size of the theme, and that line numbers are decoration at the
    ///     left of the panel text, numbered from the start line, once per source line even when a line wraps.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CodeOptions_SizeAndLineNumbers()
    {
        // Arrange
        var options = new CodeOptions(8, true, 9, [], null, null);
        var code = new CodeBlock("a\nb\nc", null, Source, 1, options);

        // Act
        var (rows, _) = Lay(Doc(code));

        // Assert
        var texts = TextsOf(rows);
        var numbers = texts.Where(text => text.Decoration).ToList();
        var body = texts.Where(text => !text.Decoration).ToList();
        Assert.Equal(["9", "10", "11"], numbers.Select(text => text.Line.Text));
        Assert.All(texts, text => Assert.Equal(8, text.Line.Segments[0].Style.Size));
        Assert.All(body, text => Assert.True(text.X > numbers[0].X + numbers[0].Line.Width));
        Assert.Equal(DefaultTheme().Code.EffectiveLineNumberColor, numbers[0].Line.Segments[0].Style.Color);
    }

    /// <summary>
    ///     Proves that highlighted lines have the highlight background and the others the panel background.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_HighlightedLines_UseHighlightFill()
    {
        // Arrange
        var theme = DefaultTheme();
        var code = new CodeBlock("a\nb\nc\nd", null, Source, 1, new CodeOptions(null, false, 1, [new LineRange(2, 3)], null, null));

        // Act
        var (rows, _) = Lay(Doc(code), theme);

        // Assert
        var fills = rows.Select(row => row.Items.OfType<RowFill>().First().Color).ToList();
        Assert.Equal([theme.Code.Background, theme.Code.EffectiveHighlight, theme.Code.EffectiveHighlight, theme.Code.Background], fills);
    }

    /// <summary>
    ///     Proves that highlighted languages use the token colors of the theme while unknown languages stay in the code color.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Highlighting_UsesThemeTokenColors()
    {
        // Arrange
        var red = Rgb.FromHex("#FF0000");
        var theme = DefaultTheme();
        theme = theme with { Code = theme.Code with { Tokens = TokenColors.Default with { Keyword = red } } };

        // Act
        var (colored, _) = Lay(Doc(new CodeBlock("return 1;", "cs", Source, 1)), theme);
        var (plain, _) = Lay(Doc(new CodeBlock("return 1;", "text", Source, 1)), theme);

        // Assert
        var segments = TextsOf(colored).Single().Line.Segments;
        Assert.Equal(red, segments[0].Style.Color);
        Assert.Equal("return", segments[0].Text);
        Assert.Equal(TokenColors.Default.Number, segments.Single(s => s.Text == "1").Style.Color);
        Assert.Single(TextsOf(plain).Single().Line.Segments);
        Assert.Equal(theme.Code.Text.Color, TextsOf(plain).Single().Line.Segments[0].Style.Color);
    }

    /// <summary>
    ///     Proves that a long line wraps at a space (keeping its words whole) and continues under a hanging indent.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_LongLine_WrapsAtSpacesWithHangingIndent()
    {
        // Arrange
        var code = new CodeBlock("  " + string.Join(' ', Enumerable.Repeat("alpha", 60)), null, Source, 1);

        // Act
        var (rows, _) = Lay(Doc(code));

        // Assert
        var texts = TextsOf(rows);
        Assert.True(texts.Count > 1);
        Assert.All(texts.Take(texts.Count - 1), text => Assert.EndsWith(" ", text.Line.Text, StringComparison.Ordinal));
        Assert.All(texts, text => Assert.All(text.Line.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries), word => Assert.Equal("alpha", word)));
        Assert.True(texts[1].X > texts[0].X);
    }

    /// <summary>
    ///     Proves that wrap=false shrinks the text so that the longest line fits on one row, and that a line that cannot fit
    ///     even at the smallest size wraps with a warning.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_NoWrap_ShrinksToFitOrWarns()
    {
        // Arrange
        var off = new CodeOptions(null, false, 1, [], false, null);
        var fits = new CodeBlock(new string('x', 100), null, Source, 1, off);
        var tooWide = new CodeBlock(new string('x', 400), null, Source, 2, off);

        // Act
        var (fitRows, fitLayouter) = Lay(Doc(fits));
        var (wideRows, wideLayouter) = Lay(Doc(tooWide));

        // Assert
        var fitText = Assert.Single(TextsOf(fitRows));
        Assert.True(fitText.Line.Segments[0].Style.Size < 10);
        Assert.True(fitText.Line.Width <= DefaultTheme().Page.ContentWidth);
        Assert.Empty(fitLayouter.Diagnostics);
        Assert.True(TextsOf(wideRows).Count > 1);
        var warning = Assert.Single(wideLayouter.Diagnostics);
        Assert.Equal(DiagnosticCodes.CodeTooWide, warning.Code);
    }

    /// <summary>
    ///     Proves that captions of code blocks are numbered "Listing n" in order, above the code, kept with it, and can be
    ///     relabeled or left unnumbered by the theme.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Caption_IsNumberedAboveTheCode()
    {
        // Arrange
        var first = new CodeBlock("a", null, Source, 1, new CodeOptions(null, false, 1, [], null, "One"));
        var second = new CodeBlock("b", null, Source, 2, new CodeOptions(null, false, 1, [], null, "Two"));
        var theme = DefaultTheme();

        // Act
        var (rows, _) = Lay(Doc(first, second));
        var (unnumbered, _) = Lay(Doc(first), theme with { Code = theme.Code with { Number = false } });

        // Assert
        var texts = TextsOf(rows);
        Assert.Equal(["Listing 1: One", "a", "Listing 2: Two", "b"], texts.Select(text => text.Line.Text));
        Assert.Equal(StructureKind.Caption, texts[0].Node.Kind);
        Assert.True(rows[0].KeepWithNext);
        Assert.Equal("One", TextsOf(unnumbered)[0].Line.Text);
    }

    /// <summary>
    ///     Proves that a theme file can set token colors, the highlight, line number color, caption label, and the
    ///     admonition styles (changing one color of a built-in style, adding a new style), and that an unknown token name is
    ///     reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_CodeTokensAndAdmonitions_AreRead()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        const string yaml = "printmark-theme: 1\nstyles:\n  code: {tokens: {keyword: \"#112233\"}, highlight: \"#FFFF00\", line-number-color: \"#444444\", number: false, label: \"Code {n}. \"}\n  admonitions:\n    note: {fill: \"#000000\"}\n    custom: {title: Mine, bar: \"#00FF00\"}\n";
        var layer = ThemeLayers.FromText(yaml, "t.yaml", diagnostics)!;

        // Act
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), layer]), diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(Rgb.FromHex("#112233"), theme.Code.EffectiveTokens.Keyword);
        Assert.Equal(TokenColors.Default.String, theme.Code.EffectiveTokens.String);
        Assert.Equal(Rgb.FromHex("#FFFF00"), theme.Code.EffectiveHighlight);
        Assert.Equal(Rgb.FromHex("#444444"), theme.Code.EffectiveLineNumberColor);
        Assert.False(theme.Code.Number);
        Assert.Equal("Code {n}. ", theme.Code.Label);
        Assert.Equal(Rgb.FromHex("#000000"), theme.Admonitions["note"].Fill);
        Assert.Equal("Note", theme.Admonitions["note"].Title);
        Assert.Equal("Mine", theme.FindAdmonition("custom", out var custom));
        Assert.Equal(Rgb.FromHex("#00FF00"), custom.Bar);

        // Act / Assert: an unknown token name is reported
        var problems = new List<Diagnostic>();
        var bad = ThemeLayers.FromText("printmark-theme: 1\nstyles:\n  code: {tokens: {bogus: \"#112233\"}}\n", "t.yaml", problems)!;
        ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), bad]), problems);
        Assert.Contains(problems, d => d.Code == DiagnosticCodes.UnknownKey);
    }

    /// <summary>
    ///     Proves that an admonition box is a box: spacer rows above and below, a bold title in the title color, the content
    ///     indented inside, and a border, a fill, and a bar behind every row.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Admonition_IsABoxWithTitleAndContent()
    {
        // Arrange
        var box = new Admonition("warning", null, [Para("Mind the gap.")], Source, 1);
        var theme = DefaultTheme();

        // Act
        var (rows, _) = Lay(Doc(box), theme);

        // Assert
        var texts = TextsOf(rows);
        Assert.Equal(["Warning", "Mind the gap."], texts.Select(text => text.Line.Text));
        Assert.True(texts[0].Line.Segments[0].Style.Face.Bold);
        Assert.Equal(theme.Admonitions["warning"].TitleColor, texts[0].Line.Segments[0].Style.Color);
        Assert.True(texts[1].X > 0);
        Assert.All(rows, row => Assert.Equal(3, row.Items.OfType<RowFill>().Count()));
        Assert.Equal(StructureKind.Division, texts[1].Node.Parent!.Kind);
    }

    /// <summary>
    ///     Proves that an unknown admonition name uses the note style with its own capitalized name as the title, and that a
    ///     title given by the author wins.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_Admonition_UnknownNameAndGivenTitle()
    {
        // Act
        var (unknown, _) = Lay(Doc(new Admonition("quick-fix", null, [Para("x")], Source, 1)));
        var (given, _) = Lay(Doc(new Admonition("note", "Read me", [Para("x")], Source, 1)));

        // Assert
        Assert.Equal("Quick Fix", TextsOf(unknown)[0].Line.Text);
        Assert.Equal("Read me", TextsOf(given)[0].Line.Text);
    }

    /// <summary>
    ///     Proves at the level of the layout that code and admonition blocks become rows with their text, that the
    ///     numbered caption is kept with its code, that line numbers are decoration outside the structure, and that
    ///     the content of an admonition lies inside a division element.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CodeAndAdmonitions_ProducesStructuredRows()
    {
        // Arrange
        const string markdown = "# Title\n\n```{.cs line-numbers highlight=2 caption=\"Demo\"}\nvar a = 1;\nreturn a;\n```\n\n::: warning\nCareful *now*.\n:::\n\n::: {.note}\n- one\n- two\n:::\n";
        var document = Parse(markdown).Document;

        // Act
        var (rows, layouter) = Lay(document);

        // Assert: the text is complete, only decoration (line numbers) is outside the structure, and nothing is reported
        var texts = TextsOf(rows);
        var content = texts.Where(text => !text.Decoration).Select(text => text.Line.Text).ToList();
        Assert.Contains("Listing 1: Demo", content);
        Assert.Contains("var a = 1;", content);
        Assert.Contains("return a;", content);
        Assert.Contains("Warning", content);
        Assert.Contains("one", content);
        Assert.Equal(["1", "2"], texts.Where(text => text.Decoration).Select(text => text.Line.Text));
        Assert.Equal(StructureKind.CodeBlock, texts.Single(text => text.Line.Text == "var a = 1;").Node.Kind);
        Assert.Equal(StructureKind.Division, texts.Single(text => text.Line.Text.StartsWith("Careful", StringComparison.Ordinal)).Node.Parent!.Kind);
        Assert.Empty(layouter.Diagnostics);
    }
}
