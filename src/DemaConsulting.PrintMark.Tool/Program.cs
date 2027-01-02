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

using System.Reflection;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Tool.Cli;
using DemaConsulting.PrintMark.Tool.SelfTest;

namespace DemaConsulting.PrintMark.Tool;

/// <summary>
///     Main program entry point for the PrintMark tool, which compiles Markdown files into a tagged PDF file.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Gets the application version string.
    /// </summary>
    /// <remarks>
    ///     The version is read from the <see cref="AssemblyInformationalVersionAttribute"/> via
    ///     reflection on every access. There is no caching; callers that need the value more than
    ///     once should store the result locally.
    /// </remarks>
    public static string Version
    {
        get
        {
            // Get the assembly containing this program
            var assembly = typeof(Program).Assembly;

            // Try to get version from assembly attributes, fallback to AssemblyVersion, or default to 0.0.0
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString()
                   ?? "0.0.0";
        }
    }

    /// <summary>
    ///     Main entry point for the PrintMark tool.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Exit code: 0 for success, 1 for any failure.</returns>
    /// <exception cref="Exception">Thrown when an unexpected error occurs; re-thrown after writing to stderr.</exception>
    /// <remarks>
    ///     The exit code of the tool is 0 for success and 1 for every failure, including a <c>help</c> command
    ///     that fails. An unexpected exception is the one exception to the rule: it is re-thrown, so the exit
    ///     code is the crash code of the runtime. See <see cref="Execute"/> for the handling.
    /// </remarks>
    public static int Main(string[] args) => Execute(args, Run);

    /// <summary>
    ///     Runs the tool with a given action in place of <see cref="Run"/>, and reports failures.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="run">The action that runs the program logic on the context.</param>
    /// <returns>Exit code: 0 for success, 1 for any failure.</returns>
    /// <exception cref="Exception">Thrown when an unexpected error occurs; re-thrown after writing to stderr.</exception>
    /// <remarks>
    ///     <para>
    ///         The <c>help</c> command is answered first, by <see cref="HelpCommand"/>, before the
    ///         command-line options are parsed: <c>help</c> is a command and not an option, so
    ///         <see cref="Context.Create"/> would reject it. Its exit code is returned as is (0 or 1).
    ///     </para>
    ///     <para>
    ///         Expected failures (an argument or operation error, a file-system error, an unsupported path
    ///         format, or bad data) have their messages written to stderr as <c>Error: {message}</c>, and exit
    ///         code 1 is returned without a stack trace. Any other exception is written to stderr as
    ///         <c>Unexpected error: {message}</c> and then re-thrown so that the runtime can record it in event
    ///         logs. The action is a seam for tests, which raise each kind of failure through it;
    ///         <see cref="Main"/> passes <see cref="Run"/>.
    ///     </para>
    /// </remarks>
    internal static int Execute(string[] args, Action<Context> run)
    {
        try
        {
            // Answer the help command before the options are parsed
            if (HelpCommand.Default.TryRun(args, out var helpExitCode))
            {
                return helpExitCode;
            }

            // Create context from command-line arguments
            using var context = Context.Create(args);

            // Run the program logic, then end the outputs: the log replaces its path here (or is refused when the path is a
            // file that the run read), which decides the exit code
            run(context);
            context.Finish();

            // Return the exit code from the context
            return context.ExitCode;
        }
        catch (Exception ex) when (IsExpectedError(ex))
        {
            // Print expected failures (bad arguments, file or data problems) and return error code
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            // Print unexpected exceptions and re-throw to generate event logs
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    ///     Determines whether an exception is an expected failure that is reported as a plain error.
    /// </summary>
    /// <param name="ex">The exception that reached <see cref="Execute"/>. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> for argument and operation errors, file-system errors
    ///     (<see cref="IOException"/> and its subclasses, <see cref="UnauthorizedAccessException"/>,
    ///     <see cref="NotSupportedException"/> for an unsupported path format), and bad-data errors
    ///     (<see cref="FormatException"/>, <see cref="InvalidDataException"/>); otherwise
    ///     <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     These failures come from what the user supplied (arguments, files, data), so a one-line
    ///     <c>Error:</c> message and exit code 1 serve the user better than a stack trace and a runtime
    ///     crash code. Malformed YAML (a project or theme file) never reaches this method as a parser
    ///     exception: the library converts it into a diagnostic, which the compile command reports. The list
    ///     therefore holds no YAML, JSON, or XML parser exceptions; a future feature that parses another
    ///     format directly, or uses the network, adds the exceptions it uses to this list. Stateless and
    ///     thread-safe.
    /// </remarks>
    private static bool IsExpectedError(Exception ex) =>
        ex is ArgumentException
            or InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or FormatException
            or InvalidDataException;

    /// <summary>
    ///     Runs the program logic based on the provided context.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <remarks>
    ///     Dispatch is priority-ordered: version check first, then help, then self-validation,
    ///     then compiling the Markdown files. Only the highest-priority matching action is executed per
    ///     invocation.
    /// </remarks>
    public static void Run(Context context)
    {
        // Priority 1: Version query
        if (context.Version)
        {
            context.WriteLine(Version);
            return;
        }

        // Print application banner
        PrintBanner(context);

        // Priority 2: Help
        if (context.Help)
        {
            PrintHelp(context);
            return;
        }

        // Priority 3: Self-Validation
        if (context.Validate)
        {
            Validation.Run(context);
            return;
        }

        // Priority 4: Main tool functionality
        CompileCommand.Run(context);
    }

    /// <summary>
    ///     Prints the application banner.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintBanner(Context context)
    {
        context.WriteLine($"PrintMark version {Version}");
        context.WriteLine("Copyright (c) DEMA Consulting");
        context.WriteLine("");
    }

    /// <summary>
    ///     Prints usage information, ending with a pointer to the built-in help topics.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintHelp(Context context)
    {
        context.WriteLine($"Usage: {HelpCommand.ToolName} <input.md>... --output <file.pdf> [options]");
        context.WriteLine($"       {HelpCommand.ToolName} <project.yaml> [--output <file.pdf> | --output-dir <folder>] [options]");
        context.WriteLine($"       {HelpCommand.ToolName} help [topic]");
        context.WriteLine("");
        context.WriteLine("Compile options:");
        PrintOption(context, "<input.md>...", "Markdown files, in document order (one or more)");
        PrintOption(context, "<project.yaml>", "A printmark.yaml project or a Pandoc defaults file (replaces the Markdown files)");
        PrintOption(context, "--project <file>", "The same as a positional project file");
        PrintOption(context, "-o, --output <file>", "PDF file to write, used as written (required unless the project sets 'output')");
        PrintOption(context, "--output-dir <folder>", "Folder for the PDF file, named by the project's 'output' with its fields",
            "expanded (the project must set 'output'); created if missing; not with --output");
        PrintOption(context, "--title <text>", "Document title (default: first heading or file name)");
        PrintOption(context, "--author <text>", "Document author");
        PrintOption(context, "--subject <text>", "Document subject");
        PrintOption(context, "--keywords <list>", "Comma-separated keywords");
        PrintOption(context, "--language <tag>", "Document language tag (default: en-US)");
        PrintOption(context, "--meta <key=value>", "Set a metadata value, key may be a path such as author.0.name (repeatable)");
        PrintOption(context, "--strict", "Broken links, missing images, project and theme warnings, PDF/A findings become errors");
        PrintOption(context, "--severity <CODE=level>", "Set the level of one diagnostic code: info, warning, or error (repeatable);",
            "beats --strict for that code, so PM0035=warning keeps it a warning");
        PrintOption(context, "--pandoc-base <base>", "Paths of a Pandoc defaults file: working (the default) or defaults-file;",
            "beats x-printmark.base");
        PrintOption(context, "--theme <file>", "A theme file, applied after the project themes (repeatable)");
        PrintOption(context, "--page-size <size>", "Page size: letter or a4; overrides every theme (default: the theme, letter)");
        PrintOption(context, "--justify", "Justify body text; overrides every theme");
        PrintOption(context, "--number-headings", "Number the headings (1, 1.1, 1.1.1, ...); overrides the project and themes");
        PrintOption(context, "--pdfa <level>", "PDF/A-3 level: a3a, a3b, a3u, or none; overrides the project",
            "(default: the project, none)");
        PrintOption(context, "--attach-sources", "Embed the Markdown sources in the PDF as associated files; overrides the project");
        PrintOption(context, "--system-fonts", "Draw characters that no bundled or theme font has with an installed font that",
            "may be embedded; the output then depends on this machine (default: off)");
        PrintOption(context, "--creation-date <date>", "Creation date: 2026-03-01T12:00:00Z, with an offset, or 2026-03-01 (UTC);",
            "beats SOURCE_DATE_EPOCH (default: none)");
        PrintOption(context, "--modification-date <date>", "Modification date, same forms (default: the creation date)");
        PrintOption(context, "--document-id <hex>", "The 32 hexadecimal digits of the permanent file identifier (default: from content)");
        context.WriteLine("");
        context.WriteLine("General options:");
        PrintOption(context, "-v, --version", "Display version information");
        PrintOption(context, "-?, -h, --help", "Display this help message");
        PrintOption(context, "--silent", "Suppress console output");
        PrintOption(context, "--validate", "Run self-validation");
        PrintOption(context, "--results <file>", "Write validation results to file (.trx or .xml)");
        PrintOption(context, "--result <file>", "Legacy alias for --results");
        PrintOption(context, "--depth <#>", "Set heading depth for markdown output, 1 to 6 (default: 1)");
        PrintOption(context, "--log <file>", "Write output to a log file; it appears when the run ends, never over a file",
            "the run read");

        // The two file access options are described by FileScope, so every tool of the program words them alike
        foreach (var (usage, description) in FileAccessCommandLine.HelpLines)
        {
            PrintOption(context, usage, description);
        }

        PrintOption(context, string.Empty, "--theme, --project, --output, --output-dir, --log, and --results files are not confined");
        context.WriteLine("");
        context.WriteLine(HelpCommand.Default.Footer);
    }

    /// <summary>
    ///     Prints one line of the option table: the usage in a column of its own, then the description, which may continue
    ///     on following lines.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="usage">The usage of the option (empty for a continuation).</param>
    /// <param name="description">The description.</param>
    /// <param name="continuation">Further lines of the description, each printed under the first.</param>
    private static void PrintOption(Context context, string usage, string description, params string[] continuation)
    {
        // The column is as wide as the longest usage of FileScope's lines (29 characters) plus one space
        context.WriteLine($"  {usage,-30} {description}");
        foreach (var line in continuation)
        {
            context.WriteLine($"  {string.Empty,-30} {line}");
        }
    }
}
