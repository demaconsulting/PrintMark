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

using DemaConsulting.PrintMark.Tool.Utilities;

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private init; }

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private init; }

    /// <summary>
    ///     Gets the heading depth for markdown output (default is 1).
    /// </summary>
    public int HeadingDepth { get; private init; } = 1;

    /// <summary>
    ///     Gets the paths of the Markdown files to compile, in the order given on the command line.
    /// </summary>
    public IReadOnlyList<string> InputFiles { get; private init; } = [];

    /// <summary>
    ///     Gets the path of the PDF file to write, or <see langword="null"/> when none was given.
    /// </summary>
    public string? OutputFile { get; private init; }

    /// <summary>
    ///     Gets the document title, or <see langword="null"/> to let the compiler choose one.
    /// </summary>
    public string? Title { get; private init; }

    /// <summary>
    ///     Gets the document author, or <see langword="null"/> when none was given.
    /// </summary>
    public string? Author { get; private init; }

    /// <summary>
    ///     Gets the document subject, or <see langword="null"/> when none was given.
    /// </summary>
    public string? Subject { get; private init; }

    /// <summary>
    ///     Gets the document keywords (empty when none were given).
    /// </summary>
    public IReadOnlyList<string> Keywords { get; private init; } = [];

    /// <summary>
    ///     Gets the document language tag, or <see langword="null"/> for the default of the compiler.
    /// </summary>
    public string? Language { get; private init; }

    /// <summary>
    ///     Gets the page size (default is Letter).
    /// </summary>
    public PageSize PageSize { get; private init; } = PageSize.Letter;

    /// <summary>
    ///     Gets a value indicating whether the body text is justified.
    /// </summary>
    public bool Justify { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the headings are numbered.
    /// </summary>
    public bool NumberHeadings { get; private init; }

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    /// <remarks>
    ///     Warnings written with <see cref="WriteWarning"/> never change the exit code.
    /// </remarks>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="args"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when arguments are invalid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the specified log file cannot be opened.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        var result = new Context
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            ResultsFile = parser.ResultsFile,
            HeadingDepth = parser.HeadingDepth,
            InputFiles = [.. parser.InputFiles],
            OutputFile = parser.OutputFile,
            Title = parser.Title,
            Author = parser.Author,
            Subject = parser.Subject,
            Keywords = [.. parser.Keywords],
            Language = parser.Language,
            PageSize = parser.PageSize,
            Justify = parser.Justify,
            NumberHeadings = parser.NumberHeadings
        };

        // Open log file if specified
        if (parser.LogFile != null)
        {
            result.OpenLogFile(parser.LogFile);
        }

        return result;
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     The folder of the log file is created when it does not exist. Opening a file for writing truncates it, so
    ///     a log file that is the same file as an input file or as the output file is refused before anything is
    ///     opened or created. The check needs only the parsed arguments, so it is made here, before the open, and the
    ///     open is not deferred until the inputs and the output are validated.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the log file is an input file or the output file, when the folder cannot be created, or when
    ///     the file cannot be opened.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Refuse a log file that would truncate an input file or collide with the output file
            if (InputFiles.Any(input => FileIdentity.IsSameFile(logFile, input)))
            {
                throw new InvalidOperationException("the file is also an input file");
            }

            if (OutputFile is not null && FileIdentity.IsSameFile(logFile, OutputFile))
            {
                throw new InvalidOperationException("the file is also the output file");
            }

            // Create the folder of the log file when it does not exist
            PathHelpers.CreateParentDirectory(logFile);

            // Open with AutoFlush enabled so log entries are immediately written to disk
            // even if the application terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(logFile, append: false) { AutoFlush = true };
        }
        // Generic catch is justified here to wrap any file system exception with context, which Main
        // then reports as an expected 'Error:' line with exit code 1. Expected exceptions from
        // FileIdentity.IsSameFile, PathHelpers.CreateParentDirectory and the open are IOException,
        // UnauthorizedAccessException, NotSupportedException, and ArgumentException (a malformed path, such as one
        // with a NUL character).
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Helper class for parsing command-line arguments
    /// </summary>
    private sealed class ArgumentParser
    {
        /// <summary>
        ///     Every option name the parser accepts; keep in step with <see cref="ParseArgument"/>.
        /// </summary>
        /// <remarks>
        ///     An option that takes a value must not swallow another option of the tool as that value
        ///     (for example <c>--log --silent</c>), so the next token is checked against this exact list.
        ///     Other values that start with <c>-</c> are still accepted.
        /// </remarks>
        private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
        {
            "-v", "--version",
            "-?", "-h", "--help",
            "--silent",
            "--validate",
            "--log",
            "--results", "--result",
            "--depth",
            "-o", "--output",
            "--title",
            "--author",
            "--subject",
            "--keywords",
            "--language",
            "--page-size",
            "--justify",
            "--number-headings"
        };

        /// <summary>
        ///     Gets a value indicating whether the version flag was specified.
        /// </summary>
        public bool Version { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the help flag was specified.
        /// </summary>
        public bool Help { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the silent flag was specified.
        /// </summary>
        public bool Silent { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the validate flag was specified.
        /// </summary>
        public bool Validate { get; private set; }

        /// <summary>
        ///     Gets the log file path.
        /// </summary>
        public string? LogFile { get; private set; }

        /// <summary>
        ///     Gets the validation results file path.
        /// </summary>
        public string? ResultsFile { get; private set; }

        /// <summary>
        ///     Gets the heading depth for markdown output.
        /// </summary>
        public int HeadingDepth { get; private set; } = 1;

        /// <summary>
        ///     Gets the Markdown input files, in command-line order.
        /// </summary>
        public List<string> InputFiles { get; } = [];

        /// <summary>
        ///     Gets the output file path.
        /// </summary>
        public string? OutputFile { get; private set; }

        /// <summary>
        ///     Gets the document title.
        /// </summary>
        public string? Title { get; private set; }

        /// <summary>
        ///     Gets the document author.
        /// </summary>
        public string? Author { get; private set; }

        /// <summary>
        ///     Gets the document subject.
        /// </summary>
        public string? Subject { get; private set; }

        /// <summary>
        ///     Gets the document keywords; every <c>--keywords</c> option adds its comma-separated entries.
        /// </summary>
        public List<string> Keywords { get; } = [];

        /// <summary>
        ///     Gets the document language tag.
        /// </summary>
        public string? Language { get; private set; }

        /// <summary>
        ///     Gets the page size.
        /// </summary>
        public PageSize PageSize { get; private set; } = PageSize.Letter;

        /// <summary>
        ///     Gets a value indicating whether the body text is justified.
        /// </summary>
        public bool Justify { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the headings are numbered.
        /// </summary>
        public bool NumberHeadings { get; private set; }

        /// <summary>
        ///     Parses command-line arguments
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        public void ParseArguments(string[] args)
        {
            // Validate input
            ArgumentNullException.ThrowIfNull(args);

            int i = 0;
            while (i < args.Length)
            {
                var arg = args[i++];
                i = ParseArgument(arg, args, i);
            }
        }

        /// <summary>
        ///     Parses a single argument
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        private int ParseArgument(string arg, string[] args, int index)
        {
            switch (arg)
            {
                case "-v":
                case "--version":
                    Version = true;
                    return index;

                case "-?":
                case "-h":
                case "--help":
                    Help = true;
                    return index;

                case "--silent":
                    Silent = true;
                    return index;

                case "--validate":
                    Validate = true;
                    return index;

                case "--log":
                    LogFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    return index + 1;

                case "--results":
                case "--result":
                    ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                    return index + 1;

                case "--depth":
                    HeadingDepth = GetRequiredIntArgument(arg, args, index, "a heading depth argument", 1, 6);
                    return index + 1;

                case "-o":
                case "--output":
                    OutputFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    return index + 1;

                case "--title":
                    Title = GetRequiredStringArgument(arg, args, index, "a title argument");
                    return index + 1;

                case "--author":
                    Author = GetRequiredStringArgument(arg, args, index, "an author argument");
                    return index + 1;

                case "--subject":
                    Subject = GetRequiredStringArgument(arg, args, index, "a subject argument");
                    return index + 1;

                case "--keywords":
                    Keywords.AddRange(SplitKeywords(GetRequiredStringArgument(arg, args, index, "a comma-separated keywords argument")));
                    return index + 1;

                case "--language":
                    Language = GetRequiredStringArgument(arg, args, index, "a language tag argument");
                    return index + 1;

                case "--page-size":
                    PageSize = ParsePageSize(arg, GetRequiredStringArgument(arg, args, index, "a page size argument"));
                    return index + 1;

                case "--justify":
                    Justify = true;
                    return index;

                case "--number-headings":
                    NumberHeadings = true;
                    return index;

                default:
                    // An argument that starts with a dash is an option the tool does not know; anything else is
                    // a Markdown input file. No parameter name: Program prints the message, which must not end
                    // in "(Parameter 'args')"
                    if (arg.StartsWith('-') && arg.Length > 1)
                    {
                        throw new ArgumentException($"Unsupported argument '{arg}'");
                    }

                    InputFiles.Add(arg);
                    return index;
            }
        }

        /// <summary>
        ///     Splits a comma-separated list of keywords.
        /// </summary>
        /// <param name="value">The option value.</param>
        /// <returns>The trimmed entries that are not empty.</returns>
        private static IEnumerable<string> SplitKeywords(string value) =>
            value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        ///     Converts the value of <c>--page-size</c> to a page size.
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="value">The option value.</param>
        /// <returns>The page size.</returns>
        /// <exception cref="ArgumentException">Thrown when the value is neither <c>letter</c> nor <c>a4</c>.</exception>
        private static PageSize ParsePageSize(string arg, string value) =>
            value.ToLowerInvariant() switch
            {
                "letter" => PageSize.Letter,
                "a4" => PageSize.A4,
                _ => throw new ArgumentException($"{arg} requires 'letter' or 'a4', not '{value}'")
            };

        /// <summary>
        ///     Gets a required string argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <returns>Argument value</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when the value is missing or is one of the tool's own option names.
        /// </exception>
        private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
        {
            // A missing value, or another option of the tool in its place, is a missing value
            if (index >= args.Length || KnownOptions.Contains(args[index]))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return args[index];
        }

        /// <summary>
        ///     Gets a required integer argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <param name="min">Minimum valid value (inclusive)</param>
        /// <param name="max">Maximum valid value (inclusive)</param>
        /// <returns>Argument value as an integer in [min, max]</returns>
        private static int GetRequiredIntArgument(string arg, string[] args, int index, string description, int min = 1, int max = int.MaxValue)
        {
            var value = GetRequiredStringArgument(arg, args, index, description);
            if (!int.TryParse(value, out var result) || result < min || result > max)
            {
                throw new ArgumentException($"{arg} requires an integer between {min} and {max} for {description}");
            }

            return result;
        }
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <remarks>
    ///     Output is written to stdout. When <see cref="Silent"/> is <c>true</c>, stdout output is
    ///     suppressed, but the message is still written to the log file when one is open. A failure to write
    ///     the log file propagates as an <see cref="IOException"/> (also from <see cref="WriteError"/> and
    ///     <see cref="WriteWarning"/>), so that log evidence is never lost silently; <c>Program.Main</c>
    ///     reports it as an expected error.
    /// </remarks>
    public void WriteLine(string message)
    {
        // Write to console unless silent mode is enabled
        if (!Silent)
        {
            Console.WriteLine(message);
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    /// <remarks>
    ///     <c>_hasErrors</c> is set to <c>true</c> unconditionally, so <see cref="ExitCode"/> will
    ///     return 1 regardless of whether <see cref="Silent"/> suppresses the console output.
    ///     Stderr output is suppressed when <see cref="Silent"/> is <c>true</c>, but the message
    ///     is still written to the log file when one is open.
    /// </remarks>
    public void WriteError(string message)
    {
        // Mark that we have encountered errors
        _hasErrors = true;

        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes a warning message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The warning message to write.</param>
    /// <remarks>
    ///     A warning never sets the error state, so <see cref="ExitCode"/> is unchanged. Stderr output is
    ///     suppressed when <see cref="Silent"/> is <c>true</c>, but the message is still written to the log
    ///     file when one is open.
    /// </remarks>
    public void WriteWarning(string message)
    {
        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    /// <remarks>
    ///     Never throws and may be called more than once. Every log entry is flushed when it is written
    ///     (<c>AutoFlush</c>), so nothing is pending when the log file is closed, and a failure while closing
    ///     it loses no entry; such a failure is ignored.
    /// </remarks>
    public void Dispose()
    {
        // Close and dispose the log file writer if it exists
        var writer = _logWriter;
        _logWriter = null;
        try
        {
            writer?.Dispose();
        }
        catch (IOException)
        {
            // Every entry was flushed when it was written, so a failure to close the file loses nothing
        }
        catch (UnauthorizedAccessException)
        {
            // Every entry was flushed when it was written, so a failure to close the file loses nothing
        }
    }
}
