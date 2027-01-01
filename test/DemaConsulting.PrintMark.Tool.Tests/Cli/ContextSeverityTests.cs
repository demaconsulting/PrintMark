// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.PrintMark.Tool.Cli;

namespace DemaConsulting.PrintMark.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the <c>--severity</c> option of the Context class: the parsed overrides, the repeat rule, the
///     case rules, and the errors of a bad value.
/// </summary>
[Collection("Sequential")]
public class ContextSeverityTests
{
    /// <summary>
    ///     Test that no option gives an empty map of overrides.
    /// </summary>
    [Fact]
    public void Context_Create_NoSeverityOption_HasNoOverrides()
    {
        // Act
        using var context = Context.Create(["--strict"]);

        // Assert
        Assert.Empty(context.SeverityOverrides);
    }

    /// <summary>
    ///     Test that --severity takes CODE=level for the three levels, in any letter case of the code and the level, and
    ///     keeps the code in upper case.
    /// </summary>
    [Theory]
    [InlineData("PM0027=info", "PM0027", DiagnosticSeverity.Info)]
    [InlineData("PM0035=warning", "PM0035", DiagnosticSeverity.Warning)]
    [InlineData("PM0013=error", "PM0013", DiagnosticSeverity.Error)]
    [InlineData("pm0027=INFO", "PM0027", DiagnosticSeverity.Info)]
    [InlineData("Pm0035=Warning", "PM0035", DiagnosticSeverity.Warning)]
    [InlineData(" PM0013 = Error ", "PM0013", DiagnosticSeverity.Error)]
    public void Context_Create_SeverityOption_ParsesCodeAndLevel(string value, string code, DiagnosticSeverity severity)
    {
        // Act
        using var context = Context.Create(["--severity", value]);

        // Assert
        var entry = Assert.Single(context.SeverityOverrides);
        Assert.Equal((code, severity), (entry.Key, entry.Value));
    }

    /// <summary>
    ///     Test that the option repeats, that the entries of different codes are all kept, and that a later entry for the
    ///     same code wins.
    /// </summary>
    [Fact]
    public void Context_Create_SeverityOption_Repeated_KeepsEveryCodeAndTheLastLevelOfARepeatedOne()
    {
        // Act
        using var context = Context.Create(["--severity", "PM0027=info", "--severity", "PM0035=error", "--severity", "PM0027=error", "a.md"]);

        // Assert
        Assert.Equal(2, context.SeverityOverrides.Count);
        Assert.Equal(DiagnosticSeverity.Error, context.SeverityOverrides["PM0027"]);
        Assert.Equal(DiagnosticSeverity.Error, context.SeverityOverrides["PM0035"]);
        Assert.Equal(["a.md"], context.InputFiles);
    }

    /// <summary>
    ///     Test that a retired code that the catalog still defines is accepted.
    /// </summary>
    [Fact]
    public void Context_Create_SeverityOption_RetiredCode_IsAccepted()
    {
        // Act
        using var context = Context.Create(["--severity", "PM0008=info"]);

        // Assert
        Assert.Equal(DiagnosticSeverity.Info, context.SeverityOverrides["PM0008"]);
    }

    /// <summary>
    ///     Test that a value without a code, without an equals sign, with a code that no release defines, or with a level
    ///     that is none of the three words is rejected with a message that says what to write, and that a missing value
    ///     or another option in its place is a missing value.
    /// </summary>
    [Theory]
    [InlineData("PM0027", "--severity requires CODE=level, not 'PM0027'")]
    [InlineData("=info", "--severity requires CODE=level, not '=info'")]
    [InlineData("  =info", "--severity requires CODE=level, not '  =info'")]
    [InlineData("", "--severity requires CODE=level, not ''")]
    [InlineData("PM9999=info", "Unknown diagnostic code 'PM9999'; see help errors/codes")]
    [InlineData("PM0047=info", "Unknown diagnostic code 'PM0047'; see help errors/codes")]
    [InlineData("pm12=info", "Unknown diagnostic code 'pm12'; see help errors/codes")]
    [InlineData("nonsense=info", "Unknown diagnostic code 'nonsense'; see help errors/codes")]
    [InlineData("PM0027=none", "--severity level must be info, warning, or error, not 'none'")]
    [InlineData("PM0027=", "--severity level must be info, warning, or error, not ''")]
    [InlineData("PM0027=loud", "--severity level must be info, warning, or error, not 'loud'")]
    [InlineData("--strict", "--severity requires a CODE=level argument")]
    public void Context_Create_SeverityOption_BadValue_ThrowsArgumentException(string value, string message)
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--severity", value]));
        Assert.Equal(message, exception.Message);
    }

    /// <summary>
    ///     Test that --severity without its value is an error.
    /// </summary>
    [Fact]
    public void Context_Create_SeverityOption_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--severity"]));
        Assert.Equal("--severity requires a CODE=level argument", exception.Message);
    }
}
