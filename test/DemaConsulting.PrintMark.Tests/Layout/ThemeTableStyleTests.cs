using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the table and caption keys of a theme: defaults, every key, palette colors, <c>none</c> fills, bad
///     values and their diagnostics, unknown keys, template-scoped styles, and equality.
/// </summary>
public class ThemeTableStyleTests
{
    private static Theme Bind(string yaml, out List<Diagnostic> diagnostics) => TableTestSupport.BindTheme(yaml, out diagnostics);

    private static IEnumerable<Diagnostic> Errors(IEnumerable<Diagnostic> diagnostics) => diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>
    ///     Proves the defaults: the theme sets no table style, and the effective one has the documented values.
    /// </summary>
    [Fact]
    public void ThemeTable_Defaults_AreTheDocumentedOnes()
    {
        // Act
        var theme = LayoutTestSupport.DefaultTheme();
        var table = theme.EffectiveTable;
        var caption = theme.EffectiveCaption;

        // Assert
        Assert.Null(theme.Table);
        Assert.Null(theme.Caption);
        Assert.Equal(9.5, table.Text.Size);
        Assert.Equal(1.3, table.Text.LineHeight);
        Assert.Equal(theme.Body.Text.Family, table.Text.Family);
        Assert.Equal(theme.Body.Text.Color, table.Text.Color);
        Assert.Equal(Rgb.FromHex("#E8ECF1"), table.HeaderFill);
        Assert.True(table.HeaderBold);
        Assert.Null(table.HeaderSize);
        Assert.Equal(Rgb.FromHex("#F6F7F9"), table.StripeFill);
        Assert.Equal(Rgb.FromHex("#C9CED6"), table.BorderColor);
        Assert.Equal(0.5, table.BorderWidth);
        Assert.Equal(0.75, table.OuterBorderWidth);
        Assert.Equal(1.0, table.HeaderRuleWidth);
        Assert.Equal(Rgb.FromHex("#1F2328"), table.HeaderRuleColor);
        Assert.Equal(TableBorders.Horizontal, table.Borders);
        Assert.Equal((3, 5), (table.PaddingVertical, table.PaddingHorizontal));
        Assert.True(table.FullWidth);
        Assert.Equal((8, 12), (table.SpaceBefore, table.SpaceAfter));
        Assert.True(table.RepeatHeader);
        Assert.Equal(CaptionPosition.Above, table.CaptionPosition);
        Assert.True(table.Number);
        Assert.Equal("Table {n}: ", table.Label);
        Assert.Equal(9.5, caption.Block.Text.Size);
        Assert.Equal(Rgb.FromHex("#3F4752"), caption.Block.Text.Color);
        Assert.Equal((4, 6), (caption.Block.SpaceBefore, caption.Block.SpaceAfter));
        Assert.Equal(TextAlignment.Left, caption.Block.Alignment);
        Assert.True(caption.LabelBold);
    }

    /// <summary>
    ///     Proves that every key of the table style binds.
    /// </summary>
    [Fact]
    public void ThemeTable_EveryKey_Binds()
    {
        // Arrange
        const string yaml = """
            styles:
              table:
                font: Liberation Serif
                size: 8
                color: "#010203"
                line-height: 1.5
                bold: true
                italic: true
                header-fill: "#111111"
                header-color: "#222222"
                header-bold: false
                header-size: 10
                stripe-fill: "#333333"
                border-color: "#444444"
                border-width: 0.25
                outer-border-width: 2
                header-rule-width: 3
                header-rule-color: "#555555"
                borders: grid
                padding: [2, 7]
                width: auto
                space-before: 1
                space-after: 2
                repeat-header: false
                caption: below
                number: false
                label: "Tab. {n}. "
            """;

        // Act
        var theme = Bind(yaml, out var diagnostics);
        var table = theme.Table!;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal("Liberation Serif", table.Text.Family);
        Assert.Equal(8, table.Text.Size);
        Assert.Equal(new Rgb(1, 2, 3), table.Text.Color);
        Assert.Equal(1.5, table.Text.LineHeight);
        Assert.True(table.Text.Bold);
        Assert.True(table.Text.Italic);
        Assert.Equal(new Rgb(0x11, 0x11, 0x11), table.HeaderFill);
        Assert.Equal(new Rgb(0x22, 0x22, 0x22), table.HeaderColor);
        Assert.False(table.HeaderBold);
        Assert.Equal(10, table.HeaderSize);
        Assert.Equal(new Rgb(0x33, 0x33, 0x33), table.StripeFill);
        Assert.Equal(new Rgb(0x44, 0x44, 0x44), table.BorderColor);
        Assert.Equal(0.25, table.BorderWidth);
        Assert.Equal(2, table.OuterBorderWidth);
        Assert.Equal(3, table.HeaderRuleWidth);
        Assert.Equal(new Rgb(0x55, 0x55, 0x55), table.HeaderRuleColor);
        Assert.Equal(TableBorders.Grid, table.Borders);
        Assert.Equal((2, 7), (table.PaddingVertical, table.PaddingHorizontal));
        Assert.False(table.FullWidth);
        Assert.Equal((1, 2), (table.SpaceBefore, table.SpaceAfter));
        Assert.False(table.RepeatHeader);
        Assert.Equal(CaptionPosition.Below, table.CaptionPosition);
        Assert.False(table.Number);
        Assert.Equal("Tab. {n}. ", table.Label);
    }

    /// <summary>
    ///     Proves the three ways to write the padding and each of the border and caption words.
    /// </summary>
    [Theory]
    [InlineData("padding: 4", 4, 4)]
    [InlineData("padding: 3 9", 3, 9)]
    [InlineData("padding: [1, 2]", 1, 2)]
    public void ThemeTable_Padding_OneOrTwoValues(string key, double vertical, double horizontal)
    {
        // Act
        var theme = Bind($"styles: {{table: {{{key}}}}}", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((vertical, horizontal), (theme.Table!.PaddingVertical, theme.Table.PaddingHorizontal));
    }

    /// <summary>
    ///     Proves that every border mode binds.
    /// </summary>
    [Theory]
    [InlineData("horizontal", "Horizontal")]
    [InlineData("grid", "Grid")]
    [InlineData("box", "Box")]
    [InlineData("none", "None")]
    public void ThemeTable_Borders_AllModes(string word, string expected)
    {
        // Act
        var theme = Bind($"styles: {{table: {{borders: {word}}}}}", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(expected, theme.Table!.Borders.ToString());
    }

    /// <summary>
    ///     Proves that palette names work as colors and that <c>none</c> switches a fill off.
    /// </summary>
    [Fact]
    public void ThemeTable_PaletteAndNone_Colors()
    {
        // Act
        var theme = Bind("palette: {brand: '#102030'}\nstyles: {table: {header-fill: $brand, header-color: $brand, stripe-fill: none, border-color: $brand}}", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new Rgb(0x10, 0x20, 0x30), theme.Table!.HeaderFill);
        Assert.Equal(new Rgb(0x10, 0x20, 0x30), theme.Table.HeaderColor);
        Assert.Equal(new Rgb(0x10, 0x20, 0x30), theme.Table.BorderColor);
        Assert.Null(theme.Table.StripeFill);
    }

    /// <summary>
    ///     Proves that the table follows the font of the body unless it names its own, whatever the order of the keys.
    /// </summary>
    [Fact]
    public void ThemeTable_FollowsBodyFont_RegardlessOfOrder()
    {
        // Act
        var theme = Bind("styles:\n  table: {size: 8}\n  body: {font: Liberation Serif}\n", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal("Liberation Serif", theme.EffectiveTable.Text.Family);
        Assert.Equal(8, theme.EffectiveTable.Text.Size);
        Assert.Equal("Liberation Serif", theme.EffectiveCaption.Block.Text.Family);
    }

    /// <summary>
    ///     Proves that a wrong value is an error naming the key, and that the built-in value is kept for it.
    /// </summary>
    [Theory]
    [InlineData("borders: dotted", "borders")]
    [InlineData("padding: [1, 2, 3]", "padding")]
    [InlineData("padding: wide", "padding")]
    [InlineData("padding: -1", "padding")]
    [InlineData("size: big", "size")]
    [InlineData("caption: left", "caption")]
    [InlineData("width: wide", "width")]
    [InlineData("header-fill: red", "header-fill")]
    [InlineData("header-fill: $nope", "header-fill")]
    [InlineData("border-width: -2", "border-width")]
    [InlineData("repeat-header: maybe", "repeat-header")]
    [InlineData("number: 3", "number")]
    public void ThemeTable_BadValue_ReportsErrorAndKeepsDefault(string entry, string key)
    {
        // Act
        var theme = Bind($"styles: {{table: {{{entry}}}}}", out var diagnostics);

        // Assert
        var error = Assert.Single(Errors(diagnostics));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains($"'{key}'", error.Message, StringComparison.Ordinal);
        Assert.Equal(LayoutTestSupport.DefaultTheme().EffectiveTable, theme.EffectiveTable with { Text = LayoutTestSupport.DefaultTheme().EffectiveTable.Text });
    }

    /// <summary>
    ///     Proves that an unknown key is a warning with a suggestion, and that a caption key that only a block has is unknown too.
    /// </summary>
    [Fact]
    public void ThemeTable_UnknownKey_WarnsWithSuggestion()
    {
        // Act
        Bind("styles: {table: {stripe-fil: '#EEEEEE'}, caption: {start: next}}", out var diagnostics);

        // Assert
        var warnings = diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownKey).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.Contains(warnings, d => d.Message.Contains("stripe-fill", StringComparison.Ordinal));
        Assert.All(warnings, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
    }

    /// <summary>
    ///     Proves that every key of the caption style binds.
    /// </summary>
    [Fact]
    public void ThemeCaption_EveryKey_Binds()
    {
        // Act
        var theme = Bind("styles: {caption: {font: Liberation Serif, size: 8, color: '#102030', line-height: 1.1, bold: true, italic: true, space-before: 2, space-after: 3, align: center, label-bold: false}}", out var diagnostics);
        var caption = theme.Caption!;

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal("Liberation Serif", caption.Block.Text.Family);
        Assert.Equal(8, caption.Block.Text.Size);
        Assert.Equal(new Rgb(0x10, 0x20, 0x30), caption.Block.Text.Color);
        Assert.Equal(1.1, caption.Block.Text.LineHeight);
        Assert.True(caption.Block.Text.Bold);
        Assert.True(caption.Block.Text.Italic);
        Assert.Equal((2, 3), (caption.Block.SpaceBefore, caption.Block.SpaceAfter));
        Assert.Equal(TextAlignment.Center, caption.Block.Alignment);
        Assert.False(caption.LabelBold);
        Assert.True(caption.AlignGiven);
    }

    /// <summary>
    ///     Proves that a wrong caption value is an error.
    /// </summary>
    [Fact]
    public void ThemeCaption_BadValue_ReportsError()
    {
        // Act
        Bind("styles: {caption: {align: diagonal, label-bold: sometimes}}", out var diagnostics);

        // Assert
        Assert.Equal(2, Errors(diagnostics).Count());
    }

    /// <summary>
    ///     Proves that a page template can scope its own table style without changing the style of the theme.
    /// </summary>
    [Fact]
    public void ThemeTable_TemplateScoped_OverridesOnlyInTemplate()
    {
        // Act
        var theme = Bind("styles: {table: {header-fill: '#111111'}}\npage-templates:\n  wide:\n    styles: {table: {header-fill: '#FF0000', borders: grid}}\n", out var diagnostics);

        // Assert
        Assert.Empty(Errors(diagnostics));
        Assert.Equal(new Rgb(0x11, 0x11, 0x11), theme.Table!.HeaderFill);
        var scoped = theme.Templates["wide"].ScopedTheme!;
        Assert.Equal(new Rgb(0xFF, 0, 0), scoped.EffectiveTable.HeaderFill);
        Assert.Equal(TableBorders.Grid, scoped.EffectiveTable.Borders);
        Assert.Equal(TableBorders.Horizontal, theme.EffectiveTable.Borders);
    }

    /// <summary>
    ///     Proves that a theme with another table or caption style is not equal, and that equal styles give equal themes and hash codes.
    /// </summary>
    [Fact]
    public void ThemeTable_Equality_IncludesTableAndCaption()
    {
        // Arrange
        var basis = LayoutTestSupport.DefaultTheme();
        var table = basis.EffectiveTable with { Borders = TableBorders.Grid };
        var caption = basis.EffectiveCaption with { LabelBold = false };

        // Act
        var a = basis with { Table = table, Caption = caption };
        var b = basis with { Table = table with { }, Caption = caption with { } };
        var c = basis with { Table = table with { Borders = TableBorders.Box }, Caption = caption };
        var d = basis with { Table = table, Caption = caption with { LabelBold = true } };

        // Assert
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, c);
        Assert.NotEqual(a, d);
        Assert.NotEqual(a, basis);
    }

    /// <summary>
    ///     Proves that a theme with the table style set to the built-in values is a different theme value from one with none.
    /// </summary>
    [Fact]
    public void ThemeTable_With_ChangedStyle_LeavesOriginalUnchanged()
    {
        // Arrange
        var theme = LayoutTestSupport.DefaultTheme();

        // Act
        var changed = theme with { Table = theme.EffectiveTable with { Borders = TableBorders.None } };

        // Assert
        Assert.Null(theme.Table);
        Assert.Equal(TableBorders.None, changed.EffectiveTable.Borders);
        Assert.NotEqual(theme, changed);
    }

    /// <summary>
    ///     Proves that the table style defaults and the caption style defaults require a body style.
    /// </summary>
    [Fact]
    public void ThemeTable_Defaults_NullBodyIsRejected()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => TableStyle.For(null!));
        Assert.Throws<ArgumentNullException>(() => CaptionStyle.For(null!));
    }
}
