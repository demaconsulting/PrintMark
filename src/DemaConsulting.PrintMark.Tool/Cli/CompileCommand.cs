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

using System.Globalization;
using DemaConsulting.PrintMark.Tool.Utilities;

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     Compiles the Markdown files named on the command line into one PDF file with the PrintMark library.
/// </summary>
/// <remarks>
///     The unit between the command line and the library: it checks the inputs, builds the compile options from
///     the <see cref="Context"/> and the <c>SOURCE_DATE_EPOCH</c> environment variable, runs the compilation, reports
///     every diagnostic, and writes the PDF file only when there is no error. All problems that the user can fix
///     are reported through the context, so <c>--silent</c> and <c>--log</c> apply to them and the exit code is 1.
/// </remarks>
internal static class CompileCommand
{
    /// <summary>
    ///     The name of the environment variable that fixes the creation date of the PDF file, as defined by the
    ///     Reproducible Builds project: a whole number of seconds since 1970-01-01T00:00:00Z.
    /// </summary>
    internal const string SourceDateEpochVariable = "SOURCE_DATE_EPOCH";

    /// <summary>
    ///     Compiles the input files of the context into the output file of the context.
    /// </summary>
    /// <param name="context">The context with the command-line arguments and the output channels. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <remarks>
    ///     A missing input file, a missing option, a bad <c>SOURCE_DATE_EPOCH</c>, an option value the library
    ///     rejects, and a compilation with an error diagnostic are written with
    ///     <see cref="Context.WriteError"/>; warnings are written with <see cref="Context.WriteWarning"/> and
    ///     notes with <see cref="Context.WriteLine"/>. No output file is written after an error, and a failure while
    ///     writing leaves an output file that existed before untouched (the file is written to a temporary file in
    ///     the folder of the output file, which then replaces it). File-system exceptions while reading or writing
    ///     propagate to <see cref="Program.Main"/>, which reports them.
    /// </remarks>
    public static void Run(Context context) => Run(context, CompileWithLibrary);

    /// <summary>
    ///     Compiles the Markdown sources into the bytes of a PDF file; the seam through which tests replace the library.
    /// </summary>
    /// <param name="sources">The Markdown sources, in command-line order.</param>
    /// <param name="options">The compile options.</param>
    /// <param name="result">Receives the diagnostics and the page count.</param>
    /// <returns>The bytes of the PDF file.</returns>
    internal delegate byte[] CompileFunction(
        IReadOnlyList<MarkdownSource> sources,
        CompileOptions options,
        out CompileResult result);

    /// <summary>
    ///     Compiles the sources with the PrintMark library.
    /// </summary>
    /// <param name="sources">The Markdown sources, in command-line order.</param>
    /// <param name="options">The compile options.</param>
    /// <param name="result">Receives the diagnostics and the page count.</param>
    /// <returns>The bytes of the PDF file.</returns>
    private static byte[] CompileWithLibrary(
        IReadOnlyList<MarkdownSource> sources,
        CompileOptions options,
        out CompileResult result) =>
        new PrintMarkCompiler(options).Compile(sources, out result);

    /// <summary>
    ///     Compiles the input files of the context into the output file of the context with a given compile function.
    /// </summary>
    /// <param name="context">The context with the command-line arguments and the output channels. Must not be null.</param>
    /// <param name="compile">The function that compiles the sources; <see cref="Run(Context)"/> passes the library.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <remarks>
    ///     The library reports no error diagnostic for any Markdown today, so a test passes a function that does,
    ///     to verify the handling of an error diagnostic.
    /// </remarks>
    internal static void Run(Context context, CompileFunction compile)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(context);

        // Check the command line and the environment before any file is read
        if (!CheckArguments(context) || !TryGetCreationDate(context, out var creationDate))
        {
            return;
        }

        // Read every input file, in command-line order
        var sources = context.InputFiles.Select(MarkdownSource.FromFile).ToList();

        // Compile; options the library rejects (such as a bad language tag) are reported like any other error
        byte[] pdf;
        CompileResult result;
        try
        {
            pdf = compile(sources, CreateOptions(context, creationDate), out result);
        }
        catch (ArgumentException ex)
        {
            context.WriteError($"Error: {RemoveParameterName(ex.Message)}");
            return;
        }

        // Report what the compiler found, then write the file when nothing failed
        ReportDiagnostics(context, result.Diagnostics);
        if (!result.Success)
        {
            context.WriteError($"Error: '{context.OutputFile}' was not written because the compilation failed");
            return;
        }

        WriteAtomically(context.OutputFile!, pdf);
        context.WriteLine($"Wrote {context.OutputFile} ({result.PageCount} {(result.PageCount == 1 ? "page" : "pages")})");
    }

    /// <summary>
    ///     Checks the input files and the output file of the context.
    /// </summary>
    /// <param name="context">The context to check.</param>
    /// <returns><see langword="true"/> when the compilation can start; otherwise an error was reported.</returns>
    private static bool CheckArguments(Context context)
    {
        if (context.InputFiles.Count == 0)
        {
            context.WriteError($"Error: No input files. Usage: {HelpCommand.ToolName} <input.md>... --output <file.pdf>");
            return false;
        }

        if (string.IsNullOrWhiteSpace(context.OutputFile))
        {
            context.WriteError("Error: No output file. Use --output <file.pdf> to name the PDF file to write");
            return false;
        }

        // Report every missing file at once, so one run shows all of them
        var valid = true;
        foreach (var input in context.InputFiles.Where(input => !File.Exists(input)))
        {
            context.WriteError($"Error: Input file '{input}' was not found");
            valid = false;
        }

        // Two entries for one file would repeat its content, and the output must never replace an input; the
        // comparison asks whether two names reach the same file on this file system, not whether the text is equal
        var outputPath = GetCanonicalPath(context.OutputFile);
        var seen = new List<string>();
        foreach (var input in context.InputFiles.Where(File.Exists))
        {
            var inputPath = GetCanonicalPath(input);
            if (seen.Exists(other => IsSameFile(other, inputPath)))
            {
                context.WriteError($"Error: Input file '{input}' is listed more than once");
                valid = false;
            }
            else
            {
                seen.Add(inputPath);
                if (IsSameFile(inputPath, outputPath))
                {
                    context.WriteError($"Error: The output file '{context.OutputFile}' is also an input file");
                    valid = false;
                }
            }
        }

        return valid;
    }

    /// <summary>
    ///     Gets the full path of a file, following a symbolic link to its target.
    /// </summary>
    /// <param name="path">The path as typed.</param>
    /// <returns>The full path of the file, or of the file that the link points to.</returns>
    private static string GetCanonicalPath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        try
        {
            // A link that cannot be resolved (for example a broken one) is compared by its own path
            return new FileInfo(fullPath).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? fullPath;
        }
        catch (IOException)
        {
            return fullPath;
        }
        catch (UnauthorizedAccessException)
        {
            return fullPath;
        }
    }

    /// <summary>
    ///     Determines whether two full paths name the same file on this file system.
    /// </summary>
    /// <param name="first">The full path of the first file.</param>
    /// <param name="second">The full path of the second file; need not exist.</param>
    /// <returns>
    ///     <see langword="true"/> when the paths are equal, or differ only in letter case and the file system
    ///     treats them as one file; otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     Whether letter case matters is a property of the volume (Windows and the default macOS volumes ignore
    ///     it; Linux does not), so it is asked of the file system instead of the platform: when the two paths
    ///     differ only in case, they are the same file when both exist and carry the same size and time stamps.
    ///     On a case-sensitive volume a second file with a case-variant name does not exist, or is another file.
    /// </remarks>
    private static bool IsSameFile(string first, string second)
    {
        if (string.Equals(first, second, StringComparison.Ordinal))
        {
            return true;
        }

        if (!string.Equals(first, second, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(first)
            || !File.Exists(second))
        {
            return false;
        }

        var a = new FileInfo(first);
        var b = new FileInfo(second);
        return a.Length == b.Length
               && a.LastWriteTimeUtc == b.LastWriteTimeUtc
               && a.CreationTimeUtc == b.CreationTimeUtc;
    }

    /// <summary>
    ///     Writes the PDF file by writing a temporary file next to it and moving that over the output file.
    /// </summary>
    /// <param name="outputFile">The path of the output file; its folder is created when it does not exist.</param>
    /// <param name="pdf">The bytes of the PDF file.</param>
    /// <remarks>
    ///     The output file is replaced only when the whole content was written, so a failure leaves any output
    ///     file that existed before untouched, and a reader never sees a half-written file. The temporary file is
    ///     removed when the write or the move fails; the exception then propagates.
    /// </remarks>
    private static void WriteAtomically(string outputFile, byte[] pdf)
    {
        PathHelpers.CreateParentDirectory(outputFile);

        // The temporary file lies in the folder of the output file so that the move stays on one volume
        var fullPath = Path.GetFullPath(outputFile);
        var directory = Path.GetDirectoryName(fullPath) ?? Path.GetPathRoot(fullPath)!;
        var temporary = Path.Join(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        var moved = false;
        try
        {
            File.WriteAllBytes(temporary, pdf);
            File.Move(temporary, fullPath, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved)
            {
                DeleteQuietly(temporary);
            }
        }
    }

    /// <summary>
    ///     Deletes a file and ignores a failure, so that the original exception of the caller is the one reported.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Nothing more can be done; the exception that made the write fail is the one to report
        }
        catch (UnauthorizedAccessException)
        {
            // Nothing more can be done; the exception that made the write fail is the one to report
        }
    }

    /// <summary>
    ///     Reads the creation date from the <c>SOURCE_DATE_EPOCH</c> environment variable.
    /// </summary>
    /// <param name="context">The context for error output.</param>
    /// <param name="creationDate">Receives the date, or <see langword="null"/> when the variable is not set.</param>
    /// <returns><see langword="false"/> when the variable is set to something other than a date; an error was reported.</returns>
    private static bool TryGetCreationDate(Context context, out DateTimeOffset? creationDate)
    {
        creationDate = null;

        // An unset or empty variable asks for nothing: the file then carries no date at all
        var value = Environment.GetEnvironmentVariable(SourceDateEpochVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        // Digits only (NumberStyles.None allows no sign, fraction, or inner space), from 0 to the last second that
        // DateTimeOffset can represent
        const long maxSeconds = 253402300799; // 9999-12-31T23:59:59Z, DateTimeOffset.MaxValue
        if (long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds <= maxSeconds)
        {
            creationDate = DateTimeOffset.FromUnixTimeSeconds(seconds);
            return true;
        }

        context.WriteError(
            $"Error: {SourceDateEpochVariable} must be a whole number of seconds since 1970-01-01, from 0 to {maxSeconds}, not '{value}'");
        return false;
    }

    /// <summary>
    ///     Builds the compile options from the context.
    /// </summary>
    /// <param name="context">The context with the command-line values.</param>
    /// <param name="creationDate">The creation date, or <see langword="null"/> for none.</param>
    /// <returns>The options.</returns>
    private static CompileOptions CreateOptions(Context context, DateTimeOffset? creationDate) =>
        new()
        {
            Title = context.Title,
            Author = context.Author,
            Subject = context.Subject,
            Keywords = context.Keywords,
            Language = context.Language ?? new CompileOptions().Language,
            PageSize = context.PageSize,
            Justify = context.Justify,
            NumberHeadings = context.NumberHeadings,
            CreationDate = creationDate
        };

    /// <summary>
    ///     Writes each diagnostic to the context: errors as errors, warnings as warnings, and notes as output.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="diagnostics">The diagnostics of the compilation.</param>
    private static void ReportDiagnostics(Context context, IReadOnlyList<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            // Name the place first, as compilers do, so that editors and CI logs can link to it
            var text = $"{diagnostic.Severity}: {FormatLocation(diagnostic)}{diagnostic.Code}: {diagnostic.Message}";
            switch (diagnostic.Severity)
            {
                case DiagnosticSeverity.Error:
                    context.WriteError(text);
                    break;
                case DiagnosticSeverity.Warning:
                    context.WriteWarning(text);
                    break;
                default:
                    context.WriteLine(text);
                    break;
            }
        }
    }

    /// <summary>
    ///     Formats the place of a diagnostic as <c>file:line: </c>, <c>file: </c>, or nothing.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <returns>The text that precedes the code of the diagnostic.</returns>
    private static string FormatLocation(Diagnostic diagnostic)
    {
        if (diagnostic.Source is null)
        {
            return string.Empty;
        }

        if (diagnostic.Line is null)
        {
            return $"{diagnostic.Source}: ";
        }

        return $"{diagnostic.Source}:{diagnostic.Line.Value.ToString(CultureInfo.InvariantCulture)}: ";
    }

    /// <summary>
    ///     Removes the <c>(Parameter 'name')</c> suffix that the runtime adds to the message of an argument exception.
    /// </summary>
    /// <param name="message">The message of the exception.</param>
    /// <returns>The message without the suffix.</returns>
    private static string RemoveParameterName(string message)
    {
        var index = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return index < 0 ? message : message[..index];
    }
}
