using DemaConsulting.PrintMark.Tests.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for the <c>break-tokens</c> switches of a theme (the <c>typography</c>, <c>table</c>, and <c>inline-code</c>
///     keys): the defaults, what the binder reads, what it reports, and how themes that differ in a switch compare.
/// </summary>
public class BreakTokensThemeTests
{
    /// <summary>
    ///     Binds a theme from YAML text.
    /// </summary>
    /// <param name="yaml">The YAML of the theme without the version line.</param>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <returns>The theme.</returns>
    private static Theme Bind(string yaml, out List<Diagnostic> diagnostics) => TableTestSupport.BindTheme(yaml, out diagnostics);

    /// <summary>
    ///     Proves the defaults: ordinary text keeps its words whole, and table cells and inline code break long tokens.
    /// </summary>
    [Fact]
    public void ThemeBinder_BreakTokens_Defaults_AreOffForTextAndOnForCellsAndCode()
    {
        // Act
        var theme = BuiltInTheme.Create(PageSize.Letter);
        var bound = Bind(string.Empty, out var diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.False(theme.Typography.BreakTokens);
        Assert.True(theme.EffectiveTable.BreakTokens);
        Assert.True(theme.InlineCode.BreakTokens);
        Assert.False(bound.Typography.BreakTokens);
        Assert.True(bound.EffectiveTable.BreakTokens);
        Assert.True(bound.InlineCode.BreakTokens);
    }

    /// <summary>
    ///     Proves that each switch binds on its own and leaves the others alone, and that a later layer can switch it back.
    /// </summary>
    [Fact]
    public void ThemeBinder_BreakTokens_EachKey_BindsAndKeepsTheOthers()
    {
        // Act
        var text = Bind("typography: {break-tokens: true}\n", out var textDiagnostics);
        var table = Bind("styles:\n  table: {break-tokens: false}\n", out var tableDiagnostics);
        var code = Bind("styles:\n  inline-code: {break-tokens: false, scale: 0.8}\n", out var codeDiagnostics);

        // Assert
        Assert.Empty(textDiagnostics.Concat(tableDiagnostics).Concat(codeDiagnostics));
        Assert.True(text.Typography.BreakTokens);
        Assert.True(text.EffectiveTable.BreakTokens);
        Assert.True(text.InlineCode.BreakTokens);
        Assert.False(table.EffectiveTable.BreakTokens);
        Assert.False(table.Typography.BreakTokens);
        Assert.False(code.InlineCode.BreakTokens);
        Assert.Equal(0.8, code.InlineCode.SizeScale);
        Assert.True(code.EffectiveTable.BreakTokens);
    }

    /// <summary>
    ///     Proves that a value that is not a switch is reported as an error and keeps the default, that the key is known
    ///     (no unknown-key warning), and that themes that differ in a switch are not equal.
    /// </summary>
    [Fact]
    public void ThemeBinder_BreakTokens_WrongValue_IsReportedAndKeepsTheDefault()
    {
        // Act
        var wrong = Bind("typography: {break-tokens: maybe}\nstyles:\n  table: {break-tokens: 3}\n  inline-code: {break-tokens: sure}\n", out var diagnostics);
        var plain = Bind(string.Empty, out _);
        var on = Bind("typography: {break-tokens: true}\n", out _);
        var tableOff = Bind("styles:\n  table: {break-tokens: false}\n", out _);
        var codeOff = Bind("styles:\n  inline-code: {break-tokens: false}\n", out _);

        // Assert
        Assert.Equal(3, diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("'break-tokens'", StringComparison.Ordinal)));
        Assert.DoesNotContain(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
        Assert.False(wrong.Typography.BreakTokens);
        Assert.True(wrong.EffectiveTable.BreakTokens);
        Assert.True(wrong.InlineCode.BreakTokens);
        Assert.NotEqual(plain, on);
        Assert.NotEqual(plain, tableOff);
        Assert.NotEqual(plain, codeOff);
        Assert.NotEqual(plain.GetHashCode(), on.GetHashCode());
    }
}
