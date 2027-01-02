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
using System.Text.RegularExpressions;

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     Compiles the Markdown files named on the command line into one PDF file with the PrintMark library.
/// </summary>
/// <remarks>
///     The unit between the command line and the library: it checks the inputs, builds the compile options from
///     the <see cref="Context"/> and the <c>SOURCE_DATE_EPOCH</c> environment variable, runs the compilation, reports
///     every diagnostic, and writes the PDF file only when there is no error. All problems that the user can fix
///     are reported through the context, so <c>--silent</c> and <c>--log</c> apply to them and the exit code is 1.
///     The files that a document names and the Markdown files of the command line are read through the content scope of
///     the context (<see cref="Context.Files"/>), so the link mode and roots that the user chose with
///     <c>--file-access</c> and <c>--allow-root</c> govern each of them. The files that the user chose for the run
///     (<c>--theme</c> and its assets, <c>--output</c>, <c>--output-dir</c>, <c>--project</c>, <c>--log</c>, <c>--results</c>) are host inputs
///     and outputs, read and written through the trusted host scope (<see cref="Context.Host"/>), which those options
///     do not confine. Every file that the run reads is recorded by identity in the read set of the context
///     (<see cref="Context.Reads"/>), and the PDF file is written to a temporary file that replaces the output only when
///     the output is not one of them (<see cref="Context.WriteOutputFile"/>).
/// </remarks>
internal static partial class CompileCommand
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
    ///     writing leaves an output file that existed before untouched (the PDF file is written to a temporary file in the
    ///     folder of the output file, which then replaces it, and replaces a link or hard link at the output
    ///     path instead of writing through it). An output that is a file that the run read is refused and left as it was.
    ///     File-system exceptions while reading or writing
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

        // The exact output file and the output folder are two ways to answer one question, so they are not combined
        if (!CheckOutputOptions(context))
        {
            return;
        }

        // A literal --output that looks like a field template is written as given; say so, and what to do instead. The
        // override of the command line applies to this diagnostic, so it can be silenced to Info or made an error.
        if (!ReportLiteralOutputHint(context))
        {
            return;
        }

        // A project file (--project, or a positional .yaml/.yml file) takes the whole job: it names the inputs itself
        if (context.ProjectFiles.Count > 0)
        {
            RunProject(context);
            return;
        }

        // Check the command line and the environment before any file is read
        if (!CheckArguments(context) || !TryGetCreationDate(context, out var creationDate))
        {
            return;
        }

        // Theme files, --strict, and --meta apply through a project, so the files are loaded as one (the output and
        // the checks are the same): the plain compile path has no theme layers, no strict mode, and no metadata tree
        if (context.ThemeFiles.Count > 0 || context.Strict || context.Meta.Count > 0)
        {
            RunThemedFiles(context, creationDate);
            return;
        }

        // Read every input file through the scope of the run, in command-line order
        var sources = context.InputFiles.Select(input => MarkdownSource.FromFile(context.Files, input)).ToList();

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

        // The output file is a host output (chosen by the invoker, not named by a document), so the host scope writes it: it
        // streams the file into a temporary file next to the output, which replaces the output in one step unless the
        // output is a file that the run read
        if (context.WriteOutputFile(context.Host, context.OutputFile!, pdf))
        {
            context.MarkPdfWritten(context.OutputFile!);
            context.WriteLine($"Wrote {context.OutputFile} ({result.PageCount} {(result.PageCount == 1 ? "page" : "pages")})");
        }
    }

    /// <summary>
    ///     Compiles the project that the context names: a native <c>printmark.yaml</c> or a Pandoc defaults file.
    /// </summary>
    /// <param name="context">The context with the command-line arguments and the output channels.</param>
    /// <remarks>
    ///     The project file is read through the host scope of the context, and every file it names is loaded through the
    ///     content scope, so it is subject to <c>--file-access</c>. A project with an error is reported and nothing is
    ///     written. The output file is the <c>--output</c> option when given (taken literally, written through the host
    ///     scope), else the <c>output</c> of the project expanded and joined to the <c>--output-dir</c> folder (written
    ///     through the host scope, which creates the folder), else the <c>output</c> of the project relative to the project
    ///     file (written through the content scope).
    /// </remarks>
    private static void RunProject(Context context)
    {
        // Check the command line and the environment before any file is read
        if (!CheckProjectArguments(context, out var projectFile) || !TryGetCreationDate(context, out var creationDate))
        {
            return;
        }

        var project = PrintMarkProject.Load(context.Host, context.Files, projectFile, CreateProjectOverrides(context));
        context.MarkReadsComplete();
        CompileLoaded(context, project, projectFile, creationDate);
    }

    /// <summary>
    ///     Compiles Markdown files that need the project machinery: <c>--theme</c> files (theme layering), <c>--strict</c>
    ///     (warnings of the load become errors), and <c>--meta</c> (metadata paths). The files are loaded as a project of
    ///     one content part, and then compiled like any project.
    /// </summary>
    /// <param name="context">The context with the command-line arguments and the output channels.</param>
    /// <param name="creationDate">The creation date, or <see langword="null"/> for none.</param>
    private static void RunThemedFiles(Context context, DateTimeOffset? creationDate)
    {
        var project = PrintMarkProject.LoadFiles(context.Files, context.InputFiles, CreateProjectOverrides(context));
        context.MarkReadsComplete();
        CompileLoaded(context, project, "the input files", creationDate);
    }

    /// <summary>
    ///     Compiles a loaded project and writes the PDF file.
    /// </summary>
    /// <param name="context">The context with the command-line arguments and the output channels.</param>
    /// <param name="project">The loaded project.</param>
    /// <param name="projectName">Names the project in messages.</param>
    /// <param name="creationDate">The creation date, or <see langword="null"/> for none.</param>
    /// <remarks>
    ///     The load and the compilation record every file they read in the read set of the context, and the PDF file is
    ///     written through <see cref="Context.WriteOutputFile"/>, which compares the output with that set when it replaces
    ///     it: an output that is the project file, an input, a theme or a file that a theme extends, a metadata file, an
    ///     attachment, an include, a picture, diagram data, or a font is refused and left as it was.
    /// </remarks>
    private static void CompileLoaded(Context context, PrintMarkProject project, string projectName, DateTimeOffset? creationDate)
    {
        // The output is the option, else the project (in the --output-dir folder when one was given); it must be named
        var output = context.OutputFile ?? project.ResolvedOutputPath;

        if (project.HasErrors)
        {
            ReportDiagnostics(context, project.Diagnostics);
            context.WriteError($"Error: The project '{projectName}' has errors and was not compiled");
            return;
        }

        if (string.IsNullOrWhiteSpace(output))
        {
            context.WriteError("Error: No output file. Use --output <file.pdf> or set 'output' in the project");
            return;
        }

        byte[] pdf;
        CompileResult result;
        try
        {
            pdf = new PrintMarkCompiler(CreateProjectOptions(context, creationDate)).Compile(project, out result);
        }
        catch (ArgumentException ex)
        {
            context.WriteError($"Error: {RemoveParameterName(ex.Message)}");
            return;
        }

        ReportDiagnostics(context, result.Diagnostics);
        if (!result.Success)
        {
            context.WriteError($"Error: '{output}' was not written because the compilation failed");
            return;
        }

        // The --output option and the --output-dir folder are host outputs, so the host scope writes them (it creates the
        // missing folders of the path); the output that a project names is content and is written through the scope that
        // confines the content
        var outputScope = context.OutputFile is not null || context.OutputDirectory is not null ? context.Host : context.Files;
        if (context.WriteOutputFile(outputScope, output, pdf))
        {
            context.MarkPdfWritten(output);
            context.WriteLine($"Wrote {output} ({result.PageCount} {(result.PageCount == 1 ? "page" : "pages")})");
        }
    }

    /// <summary>
    ///     Checks the project arguments: exactly one project file, no Markdown files next to it, and the file exists.
    /// </summary>
    /// <param name="context">The context to check.</param>
    /// <param name="projectFile">Receives the project file.</param>
    /// <returns><see langword="true"/> when the project can be loaded; otherwise an error was reported.</returns>
    private static bool CheckProjectArguments(Context context, out string projectFile)
    {
        projectFile = context.ProjectFiles[0];
        var valid = true;

        if (context.ProjectFiles.Count > 1)
        {
            context.WriteError("Error: Only one project file can be given");
            valid = false;
        }

        if (context.InputFiles.Count > 0)
        {
            context.WriteError("Error: Markdown files cannot be listed next to a project file; list them in the project");
            valid = false;
        }

        if (!context.Host.TryFileExists(projectFile, out var exists, out var decision))
        {
            context.WriteError($"Error: {decision.Message}");
            valid = false;
        }
        else if (!exists)
        {
            context.WriteError($"Error: Project file '{projectFile}' was not found");
            valid = false;
        }

        // The exact output file must not replace a file that the command line names; the files that the project lists and
        // the files that a theme extends are known only after the load and are checked when the output is written
        if (context.OutputFile is not null && context.FindPreflightConflict(context.OutputFile, Context.OutputTarget.Output) is { } conflict)
        {
            context.WriteError($"Error: The output file '{context.OutputFile}' {conflict}");
            valid = false;
        }

        return valid;
    }

    /// <summary>
    ///     Builds the project overrides from the command line: the highest level of the metadata and the strict flag.
    /// </summary>
    /// <param name="context">The context with the command-line values.</param>
    /// <returns>The overrides.</returns>
    private static ProjectOverrides CreateProjectOverrides(Context context)
    {
        // Metadata options set paths of the tree; --meta may repeat a key, and the last one wins
        var meta = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in context.Meta)
        {
            meta[key] = value;
        }

        if (context.Subject is not null)
        {
            meta["subject"] = context.Subject;
        }

        if (context.Language is not null)
        {
            meta["language"] = context.Language;
        }

        if (context.Keywords.Count > 0)
        {
            meta["keywords"] = string.Join(", ", context.Keywords);
        }

        return new ProjectOverrides
        {
            Title = context.Title,
            Author = context.Author,
            Meta = meta,
            Strict = context.Strict ? true : null,
            SeverityOverrides = context.SeverityOverrides,
            DefaultsFileBase = context.PandocBaseDefaultsFile,
            Output = context.OutputFile,
            OutputDirectory = context.OutputDirectory,
            ReadLog = context.Reads,
            Themes = [.. context.ThemeFiles.Select(theme => ThemeSource.FromHostFile(context.Host, theme))]
        };
    }

    /// <summary>
    ///     Checks the two options that choose the output: <c>--output</c> (the exact file) and <c>--output-dir</c> (the
    ///     folder of the file that the project names).
    /// </summary>
    /// <param name="context">The context to check.</param>
    /// <returns><see langword="true"/> when the options can be used; otherwise an error was reported.</returns>
    /// <remarks>
    ///     They are not combined, because <c>--output</c> is used as written (no fields are expanded) and leaves no file
    ///     name for a folder to hold, and the folder must name something. The check needs only the arguments, so it runs
    ///     before any file is read and nothing is written after it fails.
    /// </remarks>
    private static bool CheckOutputOptions(Context context)
    {
        if (context.OutputFile is not null && context.OutputDirectory is not null)
        {
            context.WriteError("Error: --output and --output-dir cannot be used together; use --output for the exact file or --output-dir for the folder of the file that the project names");
            return false;
        }

        if (context.OutputDirectory is not null && string.IsNullOrWhiteSpace(context.OutputDirectory))
        {
            context.WriteError("Error: --output-dir requires a folder");
            return false;
        }

        // A file at the path of the folder cannot hold the PDF file; the file system says so (the path text is not used)
        if (context.OutputDirectory is not null
            && context.Host.TryFileExists(context.OutputDirectory, out var isFile, out _)
            && isFile)
        {
            context.WriteError($"Error: --output-dir '{context.OutputDirectory}' must be a folder, but it is a file");
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Matches field syntax in a literal output path: <c>{name}</c> or <c>{name|filter}</c>, as the project's
    ///     <c>output</c> template expands it.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"\{[A-Za-z_][\w.-]*(\|[^}]*)?\}", RegexOptions.CultureInvariant)]
    private static partial Regex FieldSyntax();

    /// <summary>
    ///     Reports <see cref="DiagnosticCodes.OutputLooksLikeTemplate"/> when the <c>--output</c> path holds field syntax.
    /// </summary>
    /// <param name="context">The context with the output path and the severity overrides of the command line.</param>
    /// <returns><see langword="false"/> when the severity was raised to an error, so the run stops; otherwise <see langword="true"/>.</returns>
    /// <remarks>
    ///     The path is used as written, whatever it holds: this is a hint that only changes what the user is told, and no
    ///     decision about a file is made from the text. The command-line overrides (<c>--severity PM0054=...</c>) apply to
    ///     it like to any diagnostic; strict mode does not escalate it.
    /// </remarks>
    private static bool ReportLiteralOutputHint(Context context)
    {
        if (context.OutputFile is null || !FieldSyntax().IsMatch(context.OutputFile))
        {
            return true;
        }

        var severity = context.SeverityOverrides.TryGetValue(DiagnosticCodes.OutputLooksLikeTemplate, out var chosen)
            ? chosen
            : DiagnosticSeverity.Warning;
        var hint = new Diagnostic(
            severity,
            DiagnosticCodes.OutputLooksLikeTemplate,
            $"--output is used as written, and '{context.OutputFile}' looks like a field template; name the file with 'output' in the project and choose the folder with --output-dir",
            null,
            null);
        ReportDiagnostics(context, [hint]);
        return severity != DiagnosticSeverity.Error;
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

        if (context.OutputDirectory is not null)
        {
            // Markdown files on the command line have no project, so no 'output' template to name a file in the folder
            context.WriteError("Error: --output-dir holds the file that the 'output' of a project names, and Markdown files on the command line have no project; use --output <file.pdf> to name the file, or give a project file");
            return false;
        }

        if (string.IsNullOrWhiteSpace(context.OutputFile))
        {
            context.WriteError("Error: No output file. Use --output <file.pdf> to name the PDF file to write");
            return false;
        }

        // Report every missing or refused file at once, so one run shows all of them
        var valid = true;
        var existing = new List<string>();
        foreach (var input in context.InputFiles)
        {
            if (!context.Files.TryFileExists(input, out var exists, out var decision))
            {
                // The scope refuses the path (a link that --file-access does not allow, or a path outside the roots)
                context.WriteError($"Error: {decision.Message}");
                valid = false;
            }
            else if (!exists)
            {
                context.WriteError($"Error: Input file '{input}' was not found");
                valid = false;
            }
            else
            {
                existing.Add(input);
            }
        }

        // Two entries for one file would repeat its content; the comparison asks whether two names reach the same file on
        // this file system, not whether the text is equal
        var seen = new List<string>();
        foreach (var input in existing)
        {
            if (seen.Exists(other => context.IsSameFile(other, input)))
            {
                context.WriteError($"Error: Input file '{input}' is listed more than once");
                valid = false;
            }
            else
            {
                seen.Add(input);
            }
        }

        // The output must not replace a file that the command line names as an input: the preflight asks the read set, by
        // file identity, before anything is read (the rest of what the run reads is checked when the output is written)
        if (context.FindPreflightConflict(context.OutputFile, Context.OutputTarget.Output) is { } conflict)
        {
            context.WriteError($"Error: The output file '{context.OutputFile}' {conflict}");
            valid = false;
        }

        return valid;
    }

    /// <summary>
    ///     Reads the creation date: the <c>--creation-date</c> option when given, else the <c>SOURCE_DATE_EPOCH</c>
    ///     environment variable.
    /// </summary>
    /// <param name="context">The context for error output.</param>
    /// <param name="creationDate">Receives the date, or <see langword="null"/> when neither is given.</param>
    /// <returns><see langword="false"/> when the variable is set to something other than a date; an error was reported.</returns>
    /// <remarks>
    ///     The variable is checked even when the option overrides it, so a bad value of the environment is never hidden.
    /// </remarks>
    private static bool TryGetCreationDate(Context context, out DateTimeOffset? creationDate)
    {
        creationDate = null;

        // An unset or empty variable asks for nothing: the file then carries no date at all
        var value = Environment.GetEnvironmentVariable(SourceDateEpochVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            creationDate = context.CreationDate;
            return true;
        }

        // Digits only (NumberStyles.None allows no sign, fraction, or inner space), from 0 to the last second that
        // DateTimeOffset can represent
        const long maxSeconds = 253402300799; // 9999-12-31T23:59:59Z, DateTimeOffset.MaxValue
        if (long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds <= maxSeconds)
        {
            creationDate = context.CreationDate ?? DateTimeOffset.FromUnixTimeSeconds(seconds);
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
            PdfA = context.PdfA,
            AttachSources = context.AttachSources,
            CreationDate = creationDate,
            ModificationDate = context.ModificationDate,
            DocumentId = context.DocumentId,
            SeverityOverrides = context.SeverityOverrides,
            Resources = context.Files,
            UseSystemFonts = context.SystemFonts,
            ReadLog = context.Reads
        };

    /// <summary>
    ///     Builds the compile options for a loaded project from the context. The language and the keywords are left
    ///     unset (and so are the subject, title, and author given in the metadata of the project): the command-line values
    ///     already reached the metadata of the project as its highest level (<see cref="CreateProjectOverrides"/>),
    ///     and a value that is set here would take the place of the project's own value even when the command line gave none.
    /// </summary>
    /// <param name="context">The context with the command-line values.</param>
    /// <param name="creationDate">The creation date, or <see langword="null"/> for none.</param>
    /// <returns>The options.</returns>
    private static CompileOptions CreateProjectOptions(Context context, DateTimeOffset? creationDate) =>
        new()
        {
            PageSize = context.PageSize,
            Justify = context.Justify,
            NumberHeadings = context.NumberHeadings,
            PdfA = context.PdfA,
            AttachSources = context.AttachSources,
            CreationDate = creationDate,
            ModificationDate = context.ModificationDate,
            DocumentId = context.DocumentId,
            Resources = context.Files,
            UseSystemFonts = context.SystemFonts,
            ReadLog = context.Reads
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
