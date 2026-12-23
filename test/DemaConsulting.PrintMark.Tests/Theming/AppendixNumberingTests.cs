using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for the numbering of appendices of a theme (<c>heading-numbers.appendix</c>): the letters, the defaults, what the
///     binder reads and reports, and how themes that differ in it compare.
/// </summary>
public class AppendixNumberingTests
{
    /// <summary>
    ///     Proves the letters of each style: the first, the last single letter, and the letters after it.
    /// </summary>
    [Theory]
    [InlineData("UpperAlpha", 1, "A")]
    [InlineData("UpperAlpha", 26, "Z")]
    [InlineData("UpperAlpha", 27, "AA")]
    [InlineData("UpperAlpha", 52, "AZ")]
    [InlineData("UpperAlpha", 53, "BA")]
    [InlineData("UpperAlpha", 703, "AAA")]
    [InlineData("UpperAlpha", 0, "A")]
    [InlineData("LowerAlpha", 28, "ab")]
    [InlineData("Decimal", 12, "12")]
    public void AppendixNumbering_Letter_Style_WritesTheCount(string style, int count, string expected) =>
        Assert.Equal(expected, new AppendixNumbering("Appendix ", Enum.Parse<AppendixNumberStyle>(style)).Letter(count));

    /// <summary>
    ///     Proves that the number of a heading takes the letter in place of the first counter and follows the format, and that
    ///     the number without a letter is as it was.
    /// </summary>
    [Fact]
    public void HeadingNumbering_FormatNumber_WithFirst_ReplacesTheFirstCounter()
    {
        // Arrange
        var numbering = HeadingNumbering.Default with { Enabled = true, Format = "{1}.{2}.{3}" };
        int[] counters = [2, 3, 4, 0, 0, 0];

        // Act and assert
        Assert.Equal("B.3.4", numbering.FormatNumber(counters, 3, "B"));
        Assert.Equal("B", numbering.FormatNumber(counters, 1, "B"));
        Assert.Equal("2.3.4", numbering.FormatNumber(counters, 3));
        Assert.Null((numbering with { Depth = 2 }).FormatNumber(counters, 3, "B"));

        // A format that does not name the depth joins the counters with dots
        var shortFormat = numbering with { Format = "{1}" };
        Assert.Equal("B.3", shortFormat.FormatNumber(counters, 2, "B"));
    }

    /// <summary>
    ///     Proves the defaults: the prefix <c>Appendix </c> and capital letters.
    /// </summary>
    [Fact]
    public void ThemeBinder_Appendix_Defaults_ArePrefixAndCapitals()
    {
        // Act
        var bound = TableTestSupport.BindTheme("heading-numbers: {enabled: true}\n", out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new AppendixNumbering("Appendix ", AppendixNumberStyle.UpperAlpha), HeadingNumbering.Default.Appendix);
        Assert.Equal(HeadingNumbering.Default.Appendix, bound.HeadingNumbers.Appendix);
        Assert.Equal(HeadingNumbering.Default.Appendix, BuiltInTheme.Create(PageSize.Letter).HeadingNumbers.Appendix);
    }

    /// <summary>
    ///     Proves that the keys are read, that one key keeps the other at its default, that an empty prefix is allowed, and
    ///     that the keys are known (no unknown-key report).
    /// </summary>
    [Fact]
    public void ThemeBinder_Appendix_Keys_AreBound()
    {
        // Act
        var both = TableTestSupport.BindTheme("heading-numbers:\n  enabled: true\n  appendix: {prefix: 'Annex ', style: lower-alpha}\n", out var bothDiagnostics);
        var onlyStyle = TableTestSupport.BindTheme("heading-numbers: {appendix: {style: decimal}}\n", out var styleDiagnostics);
        var empty = TableTestSupport.BindTheme("heading-numbers: {appendix: {prefix: ''}}\n", out var emptyDiagnostics);

        // Assert
        Assert.Empty(bothDiagnostics.Concat(styleDiagnostics).Concat(emptyDiagnostics));
        Assert.Equal(new AppendixNumbering("Annex ", AppendixNumberStyle.LowerAlpha), both.HeadingNumbers.Appendix);
        Assert.Equal(new AppendixNumbering("Appendix ", AppendixNumberStyle.Decimal), onlyStyle.HeadingNumbers.Appendix);
        Assert.Equal(new AppendixNumbering(string.Empty, AppendixNumberStyle.UpperAlpha), empty.HeadingNumbers.Appendix);
        Assert.NotEqual(both, onlyStyle);
        Assert.NotEqual(both.HeadingNumbers, onlyStyle.HeadingNumbers);
    }

    /// <summary>
    ///     Proves that a style that is none of the three is an error that names the key and keeps the default, that an unknown
    ///     key of the section is reported, and that a value that is not a map is reported.
    /// </summary>
    [Fact]
    public void ThemeBinder_Appendix_WrongValues_AreReported()
    {
        // Act
        var style = TableTestSupport.BindTheme("heading-numbers: {appendix: {style: roman}}\n", out var styleDiagnostics);
        var unknown = TableTestSupport.BindTheme("heading-numbers: {appendix: {suffix: ':'}}\n", out var unknownDiagnostics);
        var scalar = TableTestSupport.BindTheme("heading-numbers: {appendix: Annex}\n", out var scalarDiagnostics);

        // Assert
        var styleFinding = Assert.Single(styleDiagnostics);
        Assert.Equal(DiagnosticSeverity.Error, styleFinding.Severity);
        Assert.Contains("'style' of 'heading-numbers.appendix'", styleFinding.Message, StringComparison.Ordinal);
        Assert.Equal(AppendixNumbering.Default, style.HeadingNumbers.Appendix);
        Assert.Contains(unknownDiagnostics, d => d.Message.Contains("suffix", StringComparison.Ordinal));
        Assert.Equal(AppendixNumbering.Default, unknown.HeadingNumbers.Appendix);
        Assert.NotEmpty(scalarDiagnostics);
        Assert.Equal(AppendixNumbering.Default, scalar.HeadingNumbers.Appendix);
    }
}
