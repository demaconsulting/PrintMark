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

namespace DemaConsulting.PrintMark.Tool.Tests;

/// <summary>
///     Unit tests for the <c>--creation-date</c>, <c>--modification-date</c>, and <c>--document-id</c> options of the
///     Program class: their lines in the usage text and the way Main reports a bad value.
/// </summary>
[Collection("Sequential")]
public class ProgramDeterminismTests
{
    /// <summary>
    ///     Test that Main reports a bad date and a bad identifier as an error before any file is read, with exit code 1 and
    ///     no parameter name in the message.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <param name="value">The value of the option.</param>
    /// <param name="message">The message that is printed.</param>
    [Theory]
    [InlineData("--creation-date", "tomorrow", "Error: --creation-date requires a date such as 2026-03-01T12:00:00Z, 2026-03-01T12:00:00+01:00, or 2026-03-01, not 'tomorrow'")]
    [InlineData("--modification-date", "2026-03-01T12:00:00", "Error: --modification-date requires a date such as 2026-03-01T12:00:00Z, 2026-03-01T12:00:00+01:00, or 2026-03-01, not '2026-03-01T12:00:00'")]
    [InlineData("--document-id", "1234", "Error: --document-id requires exactly 32 hexadecimal digits, not '1234'")]
    public void Program_Main_DeterminismBadValue_ReportsTheErrorAndExitsOne(string option, string value, string message)
    {
        // Arrange: capture stderr
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act
            var result = Program.Main([option, value, "page.md", "-o", "page.pdf"]);

            // Assert
            Assert.Equal(1, result);
            Assert.Equal(message, errWriter.ToString().Trim());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the short usage text lists the three options and says that the creation date beats SOURCE_DATE_EPOCH.
    /// </summary>
    [Fact]
    public void Program_Main_Help_ListsTheDeterminismOptions()
    {
        // Arrange: capture stdout
        var originalOut = Console.Out;
        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);

            // Act
            var result = Program.Main(["--help"]);

            // Assert
            var text = writer.ToString();
            Assert.Equal(0, result);
            Assert.Contains("--creation-date <date>", text, StringComparison.Ordinal);
            Assert.Contains("beats SOURCE_DATE_EPOCH", text, StringComparison.Ordinal);
            Assert.Contains("--modification-date <date>", text, StringComparison.Ordinal);
            Assert.Contains("--document-id <hex>", text, StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}
