using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for the footnote style of a theme (the <c>footnotes</c> section): the defaults, what the binder reads and
///     reports, how the text of the notes follows the body, and how themes with footnote styles compare.
/// </summary>
public class FootnoteStyleTests
{
    /// <summary>
    ///     Binds a theme from YAML text.
    /// </summary>
    /// <param name="yaml">The YAML of the theme without the version line.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The theme.</returns>
    private static Theme Bind(string yaml, out List<Diagnostic> diagnostics) => TableTestSupport.BindTheme(yaml, out diagnostics);

    /// <summary>
    ///     Proves that the built-in theme has the documented defaults: one run of numbers, a raised number in the link color,
    ///     notes at 85 percent of the body size under a third-width rule, and two fifths of a page for notes.
    /// </summary>
    [Fact]
    public void FootnoteStyle_Defaults_AreTheDocumentedValues()
    {
        // Act
        var theme = BuiltInTheme.Create(PageSize.Letter);
        var style = theme.Markdown.Footnotes;

        // Assert
        Assert.Equal(FootnoteStyle.Default, style);
        Assert.Equal(FootnoteNumbering.Document, style.Numbering);
        Assert.Equal((0.7, 0.35, null, false, true), (style.Reference.Scale, style.Reference.Rise, style.Reference.Color, style.Reference.Bold, style.Reference.Link));
        Assert.Null(style.Text);
        Assert.Equal(theme.Body.Text with { Size = theme.Body.Text.Size * 0.85 }, theme.GetFootnoteText());
        Assert.Equal(("{n}", 0.7, 0.35, 2.0), (style.Label.Format, style.Label.Scale, style.Label.Rise, style.Label.Gap));
        Assert.Equal((0.5, 6.0, 4.0), (style.Rule.Width, style.Rule.SpaceBefore, style.Rule.SpaceAfter));
        Assert.Equal(new Length(33, LengthUnit.Percent), style.Rule.Length);
        Assert.Equal((2.0, 0.4, 0.0), (style.Gap, style.MaxHeight, style.Indent));
    }

    /// <summary>
    ///     Proves that the built-in theme file binds to the built-in footnote style, so that a theme that says nothing about
    ///     footnotes has the defaults.
    /// </summary>
    [Fact]
    public void FootnoteStyle_BuiltInThemeFile_BindsToTheDefaults()
    {
        // Act
        var bound = Bind(string.Empty, out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(FootnoteStyle.Default, bound.Markdown.Footnotes);
    }

    /// <summary>
    ///     Proves that every key of the section is read.
    /// </summary>
    [Fact]
    public void FootnoteStyle_Binder_EveryKey_IsRead()
    {
        // Act
        var theme = Bind(
            "palette: {accent: \"#2F6B3A\"}\nfootnotes:\n  numbering: part\n  reference: {scale: 0.5, rise: 0.4, color: $accent, bold: true, link: false}\n"
            + "  text: {font: Liberation Serif, size: 8, color: \"#112233\", line-height: 1.2, bold: true, italic: true, letter-spacing: 1, text-transform: uppercase, font-variant: small-caps, small-caps-size: 70%, indent: 9}\n"
            + "  label: {format: \"[{n}]\", scale: 1, rise: 0.1, gap: 5}\n  rule: {color: $accent, width: 2, length: 4cm, space-before: 10, space-after: 3}\n  gap: 6\n  max-height: 0.25\n",
            out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var style = theme.Markdown.Footnotes;
        Assert.Equal(FootnoteNumbering.Part, style.Numbering);
        Assert.Equal(new FootnoteReferenceStyle(0.5, 0.4, Rgb.FromHex("#2F6B3A"), true, false), style.Reference);
        var text = style.Text!;
        Assert.Equal(("Liberation Serif", 8.0, true, true, Rgb.FromHex("#112233"), 1.2), (text.Family, text.Size, text.Bold, text.Italic, text.Color, text.LineHeight));
        Assert.Equal((TextTransform.Uppercase, 1.0, true, 0.7), (text.Transform, text.LetterSpacing, text.SmallCaps, text.SmallCapsSize));
        Assert.Equal(9, style.Indent);
        Assert.Equal(new FootnoteLabelStyle("[{n}]", 1, 0.1, 5), style.Label);
        Assert.Equal(new FootnoteRuleStyle(Rgb.FromHex("#2F6B3A"), 2, new Length(4, LengthUnit.Centimeter), 10, 3), style.Rule);
        Assert.Equal((6.0, 0.25), (style.Gap, style.MaxHeight));
        Assert.Equal(text, theme.GetFootnoteText());
    }

    /// <summary>
    ///     Proves that a key that the section leaves out keeps its default, and that the text of the notes follows the body
    ///     text wherever the body is set in the file.
    /// </summary>
    [Fact]
    public void FootnoteStyle_Binder_PartialSection_KeepsDefaultsAndTextFollowsBody()
    {
        // Act: only the gap, and a body that comes after the footnotes in the file
        var theme = Bind("footnotes: {gap: 5}\nstyles:\n  body: {size: 12}\n", out var diagnostics);
        var onlyColor = Bind("footnotes:\n  text: {color: \"#445566\"}\nstyles:\n  body: {size: 12}\n", out var colorDiagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Empty(colorDiagnostics);
        Assert.Equal(FootnoteStyle.Default with { Gap = 5 }, theme.Markdown.Footnotes);
        Assert.Equal(12 * 0.85, theme.GetFootnoteText().Size, 6);
        Assert.Equal(12 * 0.85, onlyColor.GetFootnoteText().Size, 6);
        Assert.Equal(Rgb.FromHex("#445566"), onlyColor.GetFootnoteText().Color);
    }

    /// <summary>
    ///     Proves that a wrong value is reported with the key it belongs to and leaves the default in place.
    /// </summary>
    [Theory]
    [InlineData("footnotes: {numbering: chapter}", "'numbering' of 'footnotes' must be document or part")]
    [InlineData("footnotes: {max-height: 0.95}", "'max-height' must be a number from 0.1 to 0.9")]
    [InlineData("footnotes: {max-height: 0}", "'max-height' must be a number from 0.1 to 0.9")]
    [InlineData("footnotes: {gap: -1}", "'gap' must be a number from 0 to 200")]
    [InlineData("footnotes: {label: {format: \"x\"}}", "must contain {n}")]
    [InlineData("footnotes: {label: {gap: 500}}", "'gap' must be a number from 0 to 100")]
    [InlineData("footnotes: {reference: {scale: 5}}", "'scale' must be a number from 0.3 to 1.5")]
    [InlineData("footnotes: {reference: {color: red}}", "'color' must be a color")]
    [InlineData("footnotes: {reference: {link: maybe}}", "'link'")]
    [InlineData("footnotes: {rule: {length: -5}}", "must not be negative")]
    [InlineData("footnotes: {rule: {length: 150%}}", "not be more than 100%")]
    [InlineData("footnotes: {rule: {length: wide}}", "'length' of 'footnotes.rule' must be a length")]
    [InlineData("footnotes: {rule: {width: 99}}", "'width' must be a number from 0 to 20")]
    [InlineData("footnotes: {text: {indent: 500}}", "'indent' must be a number from 0 to 200")]
    [InlineData("footnotes: {text: {size: 0}}", "'size'")]
    [InlineData("footnotes: {bogus: 1}", "bogus")]
    [InlineData("footnotes: {rule: {bogus: 1}}", "bogus")]
    [InlineData("footnotes: 5", "'footnotes'")]
    public void FootnoteStyle_Binder_WrongValue_IsReportedAndKeepsTheDefault(string yaml, string message)
    {
        // Act
        var theme = Bind(yaml, out var diagnostics);

        // Assert: one report that names the problem, and the style is still usable
        Assert.Contains(diagnostics, d => d.Message.Contains(message, StringComparison.Ordinal));
        Assert.Equal(FootnoteStyle.Default.Numbering, theme.Markdown.Footnotes.Numbering);
        Assert.Equal(FootnoteStyle.Default.MaxHeight, theme.Markdown.Footnotes.MaxHeight);
        Assert.Equal(FootnoteStyle.Default.Label.Format, theme.Markdown.Footnotes.Label.Format);
    }

    /// <summary>
    ///     Proves that two themes that differ in a footnote value are not equal and that equal themes have the same hash code.
    /// </summary>
    [Fact]
    public void FootnoteStyle_Equality_DiffersInEveryValueAndHashesTheSame()
    {
        // Arrange
        var baseline = BuiltInTheme.Create(PageSize.Letter);
        var same = BuiltInTheme.Create(PageSize.Letter);
        var style = baseline.Markdown.Footnotes;

        // Act
        var variants = new[]
        {
            style with { Numbering = FootnoteNumbering.Part },
            style with { Reference = style.Reference with { Scale = 0.5 } },
            style with { Reference = style.Reference with { Rise = 0.5 } },
            style with { Reference = style.Reference with { Color = new Rgb(1, 2, 3) } },
            style with { Reference = style.Reference with { Bold = true } },
            style with { Reference = style.Reference with { Link = false } },
            style with { Text = baseline.Body.Text },
            style with { Indent = 4 },
            style with { Label = style.Label with { Format = "{n}." } },
            style with { Label = style.Label with { Gap = 9 } },
            style with { Rule = style.Rule with { Width = 3 } },
            style with { Rule = style.Rule with { Length = Length.Points(50) } },
            style with { Gap = 7 },
            style with { MaxHeight = 0.5 }
        };

        // Assert
        Assert.Equal(baseline, same);
        Assert.Equal(baseline.GetHashCode(), same.GetHashCode());
        Assert.All(variants, variant => Assert.NotEqual(baseline, baseline with { Markdown = baseline.Markdown with { Footnotes = variant } }));
        Assert.Equal(variants.Length, variants.Distinct().Count());
        Assert.NotEqual(baseline.GetHashCode(), (baseline with { Markdown = baseline.Markdown with { Footnotes = variants[0] } }).GetHashCode());
    }
}
