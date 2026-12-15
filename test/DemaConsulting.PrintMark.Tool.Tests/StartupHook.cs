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

using System.Text;

// The runtime finds a startup hook by the type name StartupHook in the global namespace, so the rules that ask for a
// named namespace cannot apply to this one type.
#pragma warning disable CA1050 // Declare types in namespaces
#pragma warning disable S3903 // Types should be defined in named namespaces

/// <summary>
///     The managed startup hook that the unexpected-error system test gives to the tool process through the
///     <c>DOTNET_STARTUP_HOOKS</c> environment variable. It is test infrastructure only: the tool has no hook and no code
///     path that exists for tests. The runtime loads this assembly into the tool process before <c>Main</c> runs and
///     calls <see cref="Initialize"/>, which makes the standard output fail with an exception that the tool does not
///     expect, so that the tool meets a defect that its input did not cause.
/// </summary>
internal sealed class StartupHook
{
    /// <summary>
    ///     Replaces standard output with a writer that fails on the first write. The runtime calls this method by name.
    /// </summary>
    public static void Initialize() => Console.SetOut(new FailingWriter());

    /// <summary>
    ///     A writer whose every write fails with an exception that is neither an argument, operation, file-system, nor
    ///     bad-data error, so it is not one of the expected failures of the tool.
    /// </summary>
    private sealed class FailingWriter : TextWriter
    {
        /// <summary>
        ///     Gets the encoding of the writer.
        /// </summary>
        public override Encoding Encoding => Encoding.UTF8;

        /// <summary>
        ///     Fails instead of writing a character.
        /// </summary>
        /// <param name="value">The character that would be written.</param>
        /// <exception cref="InvalidProgramException">Always thrown.</exception>
        public override void Write(char value) =>
            throw new InvalidProgramException("Injected fault of the system test.");

        /// <summary>
        ///     Fails instead of writing a line.
        /// </summary>
        /// <param name="value">The text that would be written.</param>
        /// <exception cref="InvalidProgramException">Always thrown.</exception>
        public override void WriteLine(string? value) =>
            throw new InvalidProgramException("Injected fault of the system test.");
    }
}
