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
///     Unit tests for the <c>--severity</c> option of the Program class: its line in the usage text and the way Main
///     reports a bad value.
/// </summary>
[Collection("Sequential")]
public class ProgramSeverityTests
{
    /// <summary>
    ///     Test that Main reports a code that no release defines, a bad level, and a value without an equals sign as an
    ///     error before any file is read, with exit code 1 and no parameter name in the message.
    /// </summary>
    /// <param name="value">The value of the option.</param>
    /// <param name="message">The message that is printed.</param>
    [Theory]
    [InlineData("PM9999=error", "Error: Unknown diagnostic code 'PM9999'; see help errors/codes")]
    [InlineData("PM0003=fatal", "Error: --severity level must be info, warning, or error, not 'fatal'")]
    [InlineData("PM0003", "Error: --severity requires CODE=level, not 'PM0003'")]
    public void Program_Main_SeverityBadValue_ReportsTheErrorAndExitsOne(string value, string message)
    {
        // Arrange: capture stderr
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act
            var result = Program.Main(["--severity", value, "page.md", "-o", "page.pdf"]);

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
    ///     Test that the short usage text lists the option and how it combines with --strict.
    /// </summary>
    [Fact]
    public void Program_Main_Help_ListsTheSeverityOption()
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
            Assert.Equal(0, result);
            Assert.Contains("--severity <CODE=level>", writer.ToString(), StringComparison.Ordinal);
            Assert.Contains("beats --strict for that code", writer.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}
