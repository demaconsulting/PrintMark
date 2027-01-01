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
using System.Text;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     The staged log file (a temporary file beside the log path), or <see langword="null"/> when logging is off or the
    ///     log was committed or discarded.
    /// </summary>
    private StagedOutput? _log;

    /// <summary>
    ///     Log file stream writer over <see cref="_log"/> (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     The path of the log file as given on the command line, or <see langword="null"/> when logging is off.
    /// </summary>
    private string? _logFile;

    /// <summary>
    ///     Indicates whether every file that the run reads is known: <see langword="false"/> for a run with a project or a
    ///     theme file until <see cref="MarkReadsComplete"/> says that the load is over.
    /// </summary>
    /// <remarks>
    ///     A project lists files and a theme names the files it extends, and none of them is read (so none is in
    ///     <see cref="Reads"/>) before the load. A run that ends before that cannot prove that an existing log path is not
    ///     one of them, so <see cref="Finish"/> does not replace an existing file with the log while this is
    ///     <see langword="false"/>. It is the one case where the read set does not know the files that the run would have read.
    /// </remarks>
    private bool _readsComplete = true;

    /// <summary>
    ///     Indicates whether <see cref="Finish"/> has run.
    /// </summary>
    private bool _finished;

    /// <summary>
    ///     The path of the PDF file as given on the command line or in the project, once <see cref="MarkPdfWritten"/> said it
    ///     was written; otherwise <see langword="null"/>.
    /// </summary>
    /// <remarks>
    ///     It only lets <see cref="Finish"/> tell a user that the PDF file succeeded when the log is refused; no decision
    ///     about a file is made from its text.
    /// </remarks>
    private string? _pdfWritten;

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
    ///     Gets the project files (<c>--project</c> and positional <c>.yaml</c> or <c>.yml</c> arguments), in the order
    ///     given on the command line; a native <c>printmark.yaml</c> and a Pandoc defaults file are told apart when loaded.
    /// </summary>
    public IReadOnlyList<string> ProjectFiles { get; private init; } = [];

    /// <summary>
    ///     Gets the <c>--meta</c> values as key and value, in the order given; keys are dotted paths into the metadata.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Meta { get; private init; } = [];

    /// <summary>
    ///     Gets a value indicating whether <c>--strict</c> was given: warnings are errors.
    /// </summary>
    public bool Strict { get; private init; }

    /// <summary>
    ///     Gets the <c>--severity</c> overrides by diagnostic code, or an empty map when none was given.
    /// </summary>
    /// <remarks>
    ///     Every entry was checked when the command line was parsed: the code is defined in <see cref="DiagnosticCatalog"/>
    ///     (written in upper case here whatever the case on the command line) and the level is <c>info</c>,
    ///     <c>warning</c>, or <c>error</c>. An option that repeats a code replaces the earlier one. An override beats
    ///     <see cref="Strict"/> for its code in both directions; the other codes follow strict mode.
    /// </remarks>
    public IReadOnlyDictionary<string, DiagnosticSeverity> SeverityOverrides { get; private init; } = new Dictionary<string, DiagnosticSeverity>();

    /// <summary>
    ///     Gets the <c>--creation-date</c> value, or <see langword="null"/> when it was not given.
    /// </summary>
    /// <remarks>
    ///     The value was checked when the command line was parsed: whole seconds, with an offset or <c>Z</c>, or a plain
    ///     date that means midnight UTC. It takes precedence over the <c>SOURCE_DATE_EPOCH</c> environment variable.
    /// </remarks>
    public DateTimeOffset? CreationDate { get; private init; }

    /// <summary>
    ///     Gets the <c>--modification-date</c> value, or <see langword="null"/> when it was not given (the PDF file then
    ///     carries its creation date as the modification date).
    /// </summary>
    public DateTimeOffset? ModificationDate { get; private init; }

    /// <summary>
    ///     Gets the <c>--document-id</c> value (32 hexadecimal digits), or <see langword="null"/> when it was not given.
    /// </summary>
    public string? DocumentId { get; private init; }

    /// <summary>
    ///     Gets the folder that the relative paths of a Pandoc defaults file are relative to when <c>--pandoc-base</c> was
    ///     given: <see langword="true"/> for the folder of the defaults file (<c>defaults-file</c>), <see langword="false"/>
    ///     for the working folder (<c>working</c>), or <see langword="null"/> when it was not given (the file decides).
    /// </summary>
    public bool? PandocBaseDefaultsFile { get; private init; }

    /// <summary>
    ///     Gets the <c>--theme</c> files in the order given; they apply after the theme files of a project and below its
    ///     <c>overrides</c>.
    /// </summary>
    public IReadOnlyList<string> ThemeFiles { get; private init; } = [];

    /// <summary>
    ///     Gets the path of the PDF file to write, or <see langword="null"/> when none was given.
    /// </summary>
    public string? OutputFile { get; private init; }

    /// <summary>
    ///     Gets the folder that the PDF file is written in (<c>--output-dir</c>), or <see langword="null"/> when none was
    ///     given.
    /// </summary>
    /// <remarks>
    ///     The file name comes from the <c>output</c> template of the project, expanded from the metadata; a project without
    ///     one has no name for the folder to hold, which is an error. Like <see cref="OutputFile"/> the folder is chosen by the person who
    ///     runs the tool, so it is a host path that <c>--file-access</c> and <c>--allow-root</c> do not confine, and it
    ///     cannot be combined with <see cref="OutputFile"/>.
    /// </remarks>
    public string? OutputDirectory { get; private init; }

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
    ///     Gets the page size, or <see langword="null"/> when <c>--page-size</c> was not given (the theme decides).
    /// </summary>
    public PageSize? PageSize { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the body text is justified, or <see langword="null"/> when <c>--justify</c> was
    ///     not given (the theme decides).
    /// </summary>
    public bool? Justify { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the headings are numbered, or <see langword="null"/> when
    ///     <c>--number-headings</c> was not given (the project and theme decide).
    /// </summary>
    public bool? NumberHeadings { get; private init; }

    /// <summary>
    ///     Gets the PDF/A level given with <c>--pdfa</c>, or <see langword="null"/> when it was not given (the project decides).
    /// </summary>
    public PdfALevel? PdfA { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether <c>--attach-sources</c> was given, or <see langword="null"/> when it was not (the
    ///     project decides).
    /// </summary>
    public bool? AttachSources { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether <c>--system-fonts</c> was given: the fonts installed on this machine draw the
    ///     characters that no bundled and no theme font has (the document then depends on the machine).
    /// </summary>
    public bool SystemFonts { get; private init; }

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    /// <remarks>
    ///     Warnings written with <see cref="WriteWarning"/> never change the exit code.
    /// </remarks>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     Gets the file scope through which the run reads the files that a document names (its Markdown files, metadata
    ///     files, attachments, pictures, and diagram data) and the Markdown files given on the command line.
    /// </summary>
    /// <remarks>
    ///     This is the content scope that <c>--file-access</c> and <c>--allow-root</c> configure, created by the
    ///     <see cref="FileAccessCommandLine"/> of FileScope. The files that the
    ///     invoker chose (<c>--theme</c>, <c>--output</c>, <c>--project</c>, <c>--log</c>, and <c>--results</c>) are
    ///     read and written through <see cref="Host"/> instead.
    ///     Without <c>--file-access</c> and <c>--allow-root</c> the scope is trusted (<see cref="Scope.Trusted(string)"/>:
    ///     links are followed and no roots are enforced, which is how the tool behaves for the person who runs it).
    ///     <c>--file-access within</c> or <c>block</c>, or <c>--allow-root</c>, makes it a contained scope over the
    ///     allowed roots: the roots that were given (folders or single files), or by default the working directory and
    ///     the folder of each project file and Markdown input of the command line. The base folder is the working
    ///     directory at the time the
    ///     context was created (<see cref="Scope.Trusted()"/> is the one place the tool reads it), so every relative
    ///     path of the command line is resolved against that folder and never against hidden process state. The
    ///     context owns the scope and disposes it.
    /// </remarks>
    public Scope Files { get; }

    /// <summary>
    ///     Gets the trusted file scope through which the run reads and writes what the person who runs the tool chose:
    ///     the <c>--theme</c> files and their assets, the <c>--output</c> file, the root project file (<c>--project</c>),
    ///     the log file, and the results file.
    /// </summary>
    /// <remarks>
    ///     These are host inputs and outputs: they are chosen by the invoker, not named by the content of a document, so the
    ///     <c>--file-access</c> and <c>--allow-root</c> options, which confine what a document may reach (<see cref="Files"/>),
    ///     do not apply to them. It is a trusted scope (<see cref="Scope.Trusted(string)"/>) with the same base folder as
    ///     <see cref="Files"/>, so a relative path means the same file for both. A document still cannot reach a host input
    ///     through <see cref="Files"/>. The context owns the scope and disposes it with <see cref="Files"/>.
    /// </remarks>
    public Scope Host { get; }

    /// <summary>
    ///     Gets the files that the run reads, by file identity: the files that the command line names from the start, and
    ///     every file that the library reads while it loads and compiles.
    /// </summary>
    /// <remarks>
    ///     This is the one set that every output is compared with just before it replaces its target
    ///     (<see cref="WriteOutputFile"/>, <see cref="Finish"/>), so an output never replaces a file that the run read.
    ///     The context fills it with the Markdown files, the project files, and the theme files of the command line
    ///     when it is created (the files that the run is certain to read), the library adds the rest
    ///     (<see cref="CompileOptions.ReadLog"/> and <see cref="ProjectOverrides.ReadLog"/>), and a committed output joins
    ///     it so that a later output cannot replace an earlier one.
    /// </remarks>
    public FileReadLog Reads { get; } = new();

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    /// <param name="files">The content file scope of the run, which the context owns.</param>
    /// <param name="host">The trusted host scope of the run, which the context owns.</param>
    private Context(Scope files, Scope host)
    {
        Files = files;
        Host = host;
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="args"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when arguments are invalid, including a mistake in <c>--file-access</c> or <c>--allow-root</c>, which
    ///     is reported before any input is read with the message of FileScope (<see cref="PathException"/>).
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Thrown when FileScope refuses the roots (<see cref="PathAccessException"/>, for example a root on a network
    ///     share or a nested root that is reached through a link).
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the specified log file cannot be opened.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        // The host scope reads the working directory once; the content scope takes that base folder, so a relative path
        // names one file for both. The content scope is created from the command line before anything is read
        var host = Scope.Trusted();
        Scope files;
        try
        {
            files = parser.Access.CreateContentScope(host.BaseDirectory, SourceFiles(parser));
        }
        catch
        {
            host.Dispose();
            throw;
        }

        var result = new Context(files, host)
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            ResultsFile = parser.ResultsFile,
            HeadingDepth = parser.HeadingDepth,
            InputFiles = [.. parser.InputFiles],
            ProjectFiles = [.. parser.ProjectFiles],
            Meta = [.. parser.Meta],
            Strict = parser.Strict,
            SeverityOverrides = new Dictionary<string, DiagnosticSeverity>(parser.SeverityOverrides, StringComparer.Ordinal),
            CreationDate = parser.CreationDate,
            ModificationDate = parser.ModificationDate,
            DocumentId = parser.DocumentId,
            PandocBaseDefaultsFile = parser.PandocBaseDefaultsFile,
            ThemeFiles = [.. parser.ThemeFiles],
            OutputFile = parser.OutputFile,
            OutputDirectory = parser.OutputDirectory,
            Title = parser.Title,
            Author = parser.Author,
            Subject = parser.Subject,
            Keywords = [.. parser.Keywords],
            Language = parser.Language,
            PageSize = parser.PageSize,
            Justify = parser.Justify,
            NumberHeadings = parser.NumberHeadings,
            PdfA = parser.PdfA,
            AttachSources = parser.AttachSources,
            SystemFonts = parser.SystemFonts
        };

        // Register what the command line names (the preflight set), then open the staged log; a context that is never
        // returned must not leak its scope or leave a temporary log behind
        var opened = false;
        try
        {
            result.RegisterNamedInputs();

            // A project names its files itself, and a theme file names the files it extends: they are read, and so known,
            // only when the load is over (a run that loads no project has nothing to wait for)
            var loadsProject = !result.Version && !result.Help && !result.Validate;
            result._readsComplete = !(loadsProject && (result.ProjectFiles.Count > 0 || result.ThemeFiles.Count > 0));

            if (parser.LogFile != null)
            {
                result.OpenLogFile(parser.LogFile);
            }

            opened = true;
        }
        finally
        {
            if (!opened)
            {
                result.Dispose();
            }
        }

        return result;
    }

    /// <summary>
    ///     Lists the documents and configuration files that the command line names: the project or Pandoc defaults files
    ///     (given with <c>--project</c> or as an argument) and the Markdown input files.
    /// </summary>
    /// <param name="parser">The parsed arguments.</param>
    /// <returns>
    ///     The files whose folders are the default roots of a contained run, as written (no path is compared or
    ///     de-duplicated here). The theme files, the outputs, the log, and the results file are not among them. An
    ///     empty argument is left out: it keeps its own diagnostic when the file is read.
    /// </returns>
    private static List<string> SourceFiles(ArgumentParser parser) =>
        [.. parser.ProjectFiles.Concat(parser.InputFiles).Where(file => file.Length > 0)];

    /// <summary>
    ///     Decides whether two paths name the same file, also through links, hard links, and letter-case variants.
    /// </summary>
    /// <param name="first">The first path as the user wrote it.</param>
    /// <param name="second">The second path as the user wrote it.</param>
    /// <returns><see langword="true"/> when both paths name one file.</returns>
    /// <remarks>
    ///     The paths name one file when their real paths are equal under the comparison of the platform
    ///     (<see cref="Scope.TryGetRealPath"/> resolves links, junctions, and the on-disk spelling, also for a file that
    ///     does not exist yet), or when both exist and have the same file identity (<see cref="Scope.TryIsSameFile"/>),
    ///     which also recognizes two hard links of one file. A path that the scope refuses is not the same file as
    ///     anything; the operation that uses the path reports the refusal.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when a path is malformed (<see cref="PathException"/>).</exception>
    public bool IsSameFile(string first, string second) =>
        PathIdentity.Comparer.Equals(RealPath(first), RealPath(second)) ||
        (Host.TryIsSameFile(first, second, out var same, out _) && same);

    /// <summary>
    ///     Finds the real path of a path, so that two spellings of one file compare equal.
    /// </summary>
    /// <param name="path">The path as the user wrote it.</param>
    /// <returns>The real path.</returns>
    /// <exception cref="IOException">
    ///     Thrown when the real path cannot be determined: a decision about a file is never made from the text of its path,
    ///     so a run that cannot tell whether two paths name one file stops instead of guessing.
    /// </exception>
    private string RealPath(string path)
    {
        if (Host.TryGetRealPath(path, out var real, out _) && real is not null)
        {
            return real;
        }

        // A malformed path is reported as such (PathException); any other path that cannot be resolved stops the run
        _ = Host.Resolve(path);
        throw new IOException($"The real path of '{path}' cannot be determined, so it cannot be compared with the other files of the run");
    }

    /// <summary>
    ///     The outputs of the run that a path can be checked against: each is compared with the others and with the files
    ///     that the command line names.
    /// </summary>
    public enum OutputTarget
    {
        /// <summary>The log file (<c>--log</c>).</summary>
        Log,

        /// <summary>The PDF file (<c>--output</c>).</summary>
        Output,

        /// <summary>The validation results file (<c>--results</c>).</summary>
        Results
    }

    /// <summary>
    ///     Finds out before anything is read why a path that the command line names as an output cannot be used: it is a
    ///     file that the command line names as an input, or another output.
    /// </summary>
    /// <param name="path">The path of the output as the user wrote it.</param>
    /// <param name="target">Which output the path is, so that it is not compared with itself.</param>
    /// <returns>The reason as a phrase that follows a subject (for example <c>is also the output file</c>), or <see langword="null"/>.</returns>
    /// <remarks>
    ///     This is the preflight: the inputs that the command line names (the Markdown files, the project files, and the
    ///     theme files) are in <see cref="Reads"/> from the start, so one question covers all of them, by file identity
    ///     (a link, a hard link, and a letter-case variant are the same file). The literal outputs are compared with each
    ///     other by real path and identity. Everything that the run reads later (the files a project lists, the files a theme
    ///     extends, includes, pictures, diagram data, fonts) is caught when the output is committed, not here.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when a path is malformed (<see cref="PathException"/>).</exception>
    /// <exception cref="IOException">Thrown when the identity of an existing file at <paramref name="path"/> cannot be found.</exception>
    public string? FindPreflightConflict(string path, OutputTarget target)
    {
        if (Reads.Contains(Host, path))
        {
            return "is also an input file named on the command line";
        }

        if (target != OutputTarget.Log && _logFile is not null && IsSameFile(path, _logFile))
        {
            return "is also the log file";
        }

        // The log and the results file are each compared with the output; the results file is also compared with the log (a
        // log that names the results path is not refused up front: the results are, when they are written)
        return target != OutputTarget.Output && OutputFile is not null && IsSameFile(path, OutputFile)
            ? "is also the output file"
            : null;
    }

    /// <summary>
    ///     Puts the files that the command line names as inputs into the read set.
    /// </summary>
    /// <remarks>
    ///     The Markdown files, the project files, and the theme files are read by every run that compiles, so they are known
    ///     before anything is read; registering them is what lets the preflight and an early failure protect them. They are
    ///     looked up through the host scope, which sees every path of the command line (the content scope may refuse a
    ///     path that a contained scope does not allow, and a file that cannot be read cannot be replaced by a read either).
    /// </remarks>
    private void RegisterNamedInputs()
    {
        foreach (var path in InputFiles.Concat(ProjectFiles).Concat(ThemeFiles))
        {
            Reads.Add(Host, path);
        }
    }

    /// <summary>
    ///     Says that the load of the project is over, so every file that the run reads is known.
    /// </summary>
    /// <remarks>
    ///     Until then a log whose path already holds a file is not committed (see <see cref="Finish"/>): the project may list
    ///     that file, or a theme may extend it, and it is not in <see cref="Reads"/> until the load has read it.
    /// </remarks>
    public void MarkReadsComplete() => _readsComplete = true;

    /// <summary>
    ///     Says that the PDF file was written, so that a log that is refused afterwards can say that only the log failed.
    /// </summary>
    /// <param name="path">The path of the PDF file as it was written.</param>
    public void MarkPdfWritten(string path) => _pdfWritten = path;

    /// <summary>
    ///     Opens the log: a new temporary file beside the log path that <see cref="Finish"/> turns into the log.
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     A log path that is a file that the command line names, or another output, is refused before anything is created.
    ///     The temporary file is created new (the missing folder of the log is created with it), so opening the log never
    ///     replaces or truncates anything, whatever the path is. The log reaches its path only when the run ends and the
    ///     path is not a file that the run read (<see cref="Finish"/>); until then a flushed entry is in the temporary
    ///     file, which a killed run leaves beside the log path.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the log file is a file that the command line names or another output, when the scope refuses the path
    ///     (<see cref="PathException"/> and <see cref="UnauthorizedAccessException"/>), when the folder cannot be created,
    ///     or when the file cannot be opened; the original exception is the inner exception.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        StagedOutput? staged = null;
        try
        {
            // Refuse a log file that would replace a file that the command line names, or collide with another output
            var conflict = FindPreflightConflict(logFile, OutputTarget.Log);
            if (conflict is not null)
            {
                throw new InvalidOperationException($"the file {conflict}");
            }

            // Open with AutoFlush enabled so log entries are immediately written to the temporary file even if the
            // application terminates unexpectedly before Finish is called
            staged = StagedOutput.Open(Host, logFile);
            _logWriter = new StreamWriter(staged.Stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            _log = staged;
            _logFile = logFile;
            staged = null;
        }
        // Only the exceptions that FileScope and the open stream document are wrapped with context, which Main then
        // reports as an expected 'Error:' line with exit code 1; a malformed path, such as one with a NUL character,
        // raises PathException (an ArgumentException). Anything else is a defect and must not be disguised.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException or InvalidOperationException)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
        finally
        {
            // A temporary file that no log owns is removed
            staged?.Dispose();
        }
    }

    /// <summary>
    ///     Writes an output file of the run (the PDF file or the results file): to a temporary file beside the target, which
    ///     replaces the target only when the target is not a file that the run read.
    /// </summary>
    /// <param name="scope">The scope that writes the file: the host scope for a path of the command line.</param>
    /// <param name="path">The path of the output as written.</param>
    /// <param name="content">The content of the file.</param>
    /// <returns>
    ///     <see langword="true"/> when the file was written; <see langword="false"/> when the path is a file that the run
    ///     read, in which case nothing was written, the file is untouched, and an error was reported.
    /// </returns>
    /// <remarks>
    ///     The path is compared with <see cref="Reads"/> by file identity after the run has read everything it needs, which
    ///     is the only moment the answer is known. A file that was written joins the read set, so a later output (the log)
    ///     cannot replace it. The previous file is kept when anything fails before the replacement.
    /// </remarks>
    /// <exception cref="PathException">Thrown when the path is malformed.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the scope refuses the path.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written.</exception>
    public bool WriteOutputFile(Scope scope, string path, ReadOnlySpan<byte> content)
    {
        using var staged = StagedOutput.Open(scope, path);
        staged.Stream.Write(content);
        if (!staged.TryCommit(Reads))
        {
            WriteError($"Error: '{path}' was not written because it is a file that the run read");
            return false;
        }

        Reads.Add(scope, path);
        return true;
    }

    /// <summary>
    ///     Ends the run's output: replaces the log path with the log, unless the path is a file that the run read.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The log is written to a temporary file beside its path while the run goes on (the console is live), and
    ///         this is where it appears at its path. It is replaced in one step, so the previous log is never truncated and a
    ///         reader never sees a part of it. When the path is a file that the run read (an input, an include, a picture,
    ///         a theme, ...) nothing is replaced, the temporary file is removed, and an error is reported on the console
    ///         only (the log is closed) with exit code 1. When the PDF file was already written (see
    ///         <see cref="MarkPdfWritten"/>), the error says so: the PDF succeeded and only the log was refused. The
    ///         temporary file is not kept, because FileScope does not expose where it is; the entries are on the console.
    ///     </para>
    ///     <para>
    ///         A run with a project or a theme file that ended before the load is over cannot tell whether the path is one
    ///         of the files that the project lists, so it does not replace an existing file with the log (a new file is
    ///         created as usual); the entries stay on the console.
    ///     </para>
    ///     <para>
    ///         It may be called more than once (the later calls do nothing). <see cref="Dispose"/> calls it too, but the
    ///         exit code of a refusal is known only to a caller that calls it before reading <see cref="ExitCode"/>.
    ///         After it, further output reaches only the console.
    ///     </para>
    /// </remarks>
    /// <exception cref="IOException">Thrown when the log path cannot be replaced or its identity cannot be found.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the log path may not be replaced.</exception>
    public void Finish()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;

        // Close the log for writing first: whatever is reported from here on reaches the console only
        var writer = _logWriter;
        var log = _log;
        _logWriter = null;
        _log = null;
        if (log is null)
        {
            return;
        }

        try
        {
            writer?.Flush();
            writer?.Dispose();

            // The one case where the read set is incomplete: an existing file might be one that the project would have read
            if (!_readsComplete && Host.TryFileExists(log.Path, out var exists, out _) && exists)
            {
                log.Dispose();
                WriteError($"Error: The log file '{log.Path}' was not written: the run ended before every file of the project was known, and a file already exists there that the project might read");
                return;
            }

            if (!log.TryCommit(Reads))
            {
                // A log that names another file than the PDF only loses the log: the PDF file succeeded and is kept. FileScope
                // removes the temporary log and does not say where it was, so the entries are on the console only.
                if (_pdfWritten is not null && !IsPdfFile(log.Path))
                {
                    WriteError($"Error: The PDF file '{_pdfWritten}' was written, but the log file '{log.Path}' was not written because it is a file that the run read; the log entries are on the console, so choose another --log path");
                }
                else
                {
                    WriteError($"Error: The log file '{log.Path}' was not written because it is a file that the run read");
                }
            }
        }
        finally
        {
            log.Dispose();
        }
    }

    /// <summary>
    ///     Writes a line to the log, when the log is open.
    /// </summary>
    /// <param name="message">The line to write.</param>
    private void WriteToLog(string message) => _logWriter?.WriteLine(message);

    /// <summary>
    ///     Asks whether a path is the PDF file that was written, by file identity.
    /// </summary>
    /// <param name="path">The path to ask about.</param>
    /// <returns>
    ///     <see langword="true"/> when it is the PDF file; <see langword="false"/> when it is another file or when the
    ///     answer cannot be found (the message then names both files, which is also true).
    /// </returns>
    private bool IsPdfFile(string path)
    {
        try
        {
            return IsSameFile(path, _pdfWritten!);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return false;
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
            "--output-dir",
            "--title",
            "--author",
            "--subject",
            "--keywords",
            "--language",
            "--page-size",
            "--justify",
            "--number-headings",
            "--pdfa",
            "--attach-sources",
            "--system-fonts",
            "--meta",
            "--strict",
            "--severity",
            "--creation-date",
            "--modification-date",
            "--document-id",
            "--pandoc-base",
            "--theme",
            FileAccessCommandLine.ModeOption,
            FileAccessCommandLine.RootOption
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
        ///     Gets the output folder given with <c>--output-dir</c>.
        /// </summary>
        public string? OutputDirectory { get; private set; }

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
        ///     Gets the project files: <c>--project</c> values and positional YAML files.
        /// </summary>
        public List<string> ProjectFiles { get; } = [];

        /// <summary>
        ///     Gets the <c>--meta</c> values in the order given.
        /// </summary>
        public List<KeyValuePair<string, string>> Meta { get; } = [];

        /// <summary>
        ///     Gets a value indicating whether <c>--strict</c> was given.
        /// </summary>
        public bool Strict { get; private set; }

        /// <summary>
        ///     Gets the <c>--severity</c> overrides by code; a repeated code keeps the last level.
        /// </summary>
        public Dictionary<string, DiagnosticSeverity> SeverityOverrides { get; } = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets the date given with <c>--creation-date</c>, or <see langword="null"/>.
        /// </summary>
        public DateTimeOffset? CreationDate { get; private set; }

        /// <summary>
        ///     Gets the date given with <c>--modification-date</c>, or <see langword="null"/>.
        /// </summary>
        public DateTimeOffset? ModificationDate { get; private set; }

        /// <summary>
        ///     Gets the identifier given with <c>--document-id</c>, or <see langword="null"/>.
        /// </summary>
        public string? DocumentId { get; private set; }

        /// <summary>
        ///     Gets the base of the paths of a Pandoc defaults file given with <c>--pandoc-base</c>: <see langword="true"/>
        ///     for <c>defaults-file</c>, <see langword="false"/> for <c>working</c>, or <see langword="null"/> when not given.
        /// </summary>
        public bool? PandocBaseDefaultsFile { get; private set; }

        /// <summary>
        ///     Gets the <c>--theme</c> files in the order given.
        /// </summary>
        public List<string> ThemeFiles { get; } = [];

        /// <summary>
        ///     Gets the document language tag.
        /// </summary>
        public string? Language { get; private set; }

        /// <summary>
        ///     Gets the page size, or <see langword="null"/> when none was given.
        /// </summary>
        public PageSize? PageSize { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the body text is justified, or <see langword="null"/> when not given.
        /// </summary>
        public bool? Justify { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the headings are numbered, or <see langword="null"/> when not given.
        /// </summary>
        public bool? NumberHeadings { get; private set; }

        /// <summary>
        ///     Gets the PDF/A level, or <see langword="null"/> when not given.
        /// </summary>
        public PdfALevel? PdfA { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the sources are embedded, or <see langword="null"/> when not given.
        /// </summary>
        public bool? AttachSources { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether <c>--system-fonts</c> was given.
        /// </summary>
        public bool SystemFonts { get; private set; }

        /// <summary>
        ///     Gets the file access options of the command line (<c>--file-access</c> and <c>--allow-root</c>), which
        ///     FileScope parses and validates.
        /// </summary>
        public FileAccessCommandLine Access { get; } = new();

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

                case "--output-dir":
                    OutputDirectory = GetRequiredStringArgument(arg, args, index, "a folder argument");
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

                case "--pdfa":
                    PdfA = ParsePdfA(arg, GetRequiredStringArgument(arg, args, index, "a level argument"));
                    return index + 1;

                case "--attach-sources":
                    AttachSources = true;
                    return index;

                case "--system-fonts":
                    SystemFonts = true;
                    return index;

                case "--project":
                    ProjectFiles.Add(GetRequiredStringArgument(arg, args, index, "a project file argument"));
                    return index + 1;

                case "--meta":
                    Meta.Add(ParseMeta(arg, GetRequiredStringArgument(arg, args, index, "a key=value argument")));
                    return index + 1;

                case "--strict":
                    Strict = true;
                    return index;

                case "--severity":
                    {
                        var (code, severity) = ParseSeverity(arg, GetRequiredStringArgument(arg, args, index, "a CODE=level argument"));
                        SeverityOverrides[code] = severity;
                        return index + 1;
                    }

                case "--pandoc-base":
                    PandocBaseDefaultsFile = ParsePandocBase(arg, GetRequiredStringArgument(arg, args, index, "a base argument"));
                    return index + 1;

                case "--creation-date":
                    CreationDate = ParseDate(arg, GetRequiredStringArgument(arg, args, index, "a date argument"));
                    return index + 1;

                case "--modification-date":
                    ModificationDate = ParseDate(arg, GetRequiredStringArgument(arg, args, index, "a date argument"));
                    return index + 1;

                case "--document-id":
                    DocumentId = ParseDocumentId(arg, GetRequiredStringArgument(arg, args, index, "a 32-digit hexadecimal argument"));
                    return index + 1;

                case "--theme":
                    ThemeFiles.Add(GetRequiredStringArgument(arg, args, index, "a theme file argument"));
                    return index + 1;

                case FileAccessCommandLine.ModeOption:
                case FileAccessCommandLine.RootOption:
                    // FileScope owns the values, the messages, and the missing-value text of the two options; the value
                    // is the next argument as it was written, whatever it looks like (index already passed the option)
                    return Access.Consume(args, index - 1);

                default:
                    // An argument that starts with a dash is an option the tool does not know; anything else is
                    // a Markdown input file. No parameter name: Program prints the message, which must not end
                    // in "(Parameter 'args')"
                    if (arg.StartsWith('-') && arg.Length > 1)
                    {
                        throw new ArgumentException($"Unsupported argument '{arg}'");
                    }
                    if (IsProjectFile(arg))
                    {
                        ProjectFiles.Add(arg);
                        return index;
                    }

                    InputFiles.Add(arg);
                    return index;
            }
        }

        /// <summary>
        ///     Tests whether a positional argument names a project file: a YAML file, as opposed to a Markdown input.
        /// </summary>
        /// <param name="arg">The argument.</param>
        /// <returns><see langword="true"/> for a name that ends in <c>.yaml</c> or <c>.yml</c>.</returns>
        private static bool IsProjectFile(string arg) =>
            arg.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || arg.EndsWith(".yml", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        ///     Splits the value of <c>--meta</c> at the first equals sign.
        /// </summary>
        /// <param name="arg">Argument name.</param>
        /// <param name="value">The option value, <c>key=value</c>.</param>
        /// <returns>The key and the value.</returns>
        /// <exception cref="ArgumentException">Thrown when there is no equals sign or the trimmed key is empty.</exception>
        private static KeyValuePair<string, string> ParseMeta(string arg, string value)
        {
            // The key is trimmed before it is validated, so a key of only white space is as empty as no key
            var separator = value.IndexOf('=', StringComparison.Ordinal);
            var key = separator < 0 ? string.Empty : value[..separator].Trim();
            if (key.Length == 0)
            {
                throw new ArgumentException($"{arg} requires key=value, not '{value}'");
            }

            return new KeyValuePair<string, string>(key, value[(separator + 1)..]);
        }

        /// <summary>
        ///     Splits the value of <c>--severity</c> at the first equals sign and checks both halves.
        /// </summary>
        /// <remarks>
        ///     A code that is not defined is refused here, before any file is read, so that a typo does not silently do
        ///     nothing (a project file is more lenient, because it may be written for another version). The case of the
        ///     code and of the level does not matter, as for the other options that take a word.
        /// </remarks>
        /// <param name="arg">Argument name.</param>
        /// <param name="value">The option value, <c>CODE=level</c>.</param>
        /// <returns>The code in upper case and the severity.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when there is no equals sign or no code, the code is not defined in <see cref="DiagnosticCatalog"/>, or
        ///     the level is not <c>info</c>, <c>warning</c>, or <c>error</c>.
        /// </exception>
        private static (string Code, DiagnosticSeverity Severity) ParseSeverity(string arg, string value)
        {
            // The code is trimmed before it is validated, so a code of only white space is as empty as no code
            var separator = value.IndexOf('=', StringComparison.Ordinal);
            var written = separator < 0 ? string.Empty : value[..separator].Trim();
            if (written.Length == 0)
            {
                throw new ArgumentException($"{arg} requires CODE=level, not '{value}'");
            }

            // A code that no release defines is a typo; the catalog is the list of every code
            var code = written.ToUpperInvariant();
            if (!DiagnosticCatalog.Contains(code))
            {
                throw new ArgumentException($"Unknown diagnostic code '{written}'; see help errors/codes");
            }

            var level = value[(separator + 1)..].Trim();
            return level.ToLowerInvariant() switch
            {
                "info" => (code, DiagnosticSeverity.Info),
                "warning" => (code, DiagnosticSeverity.Warning),
                "error" => (code, DiagnosticSeverity.Error),
                _ => throw new ArgumentException($"{arg} level must be info, warning, or error, not '{level}'")
            };
        }

        /// <summary>
        ///     Splits a comma-separated list of keywords.
        /// </summary>
        /// <param name="value">The option value.</param>
        /// <returns>The trimmed entries that are not empty.</returns>
        private static IEnumerable<string> SplitKeywords(string value) =>
            value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        ///     Converts the value of <c>--creation-date</c> or <c>--modification-date</c> to a date.
        /// </summary>
        /// <param name="arg">Argument name.</param>
        /// <param name="value">
        ///     The option value: <c>yyyy-MM-ddTHH:mm:ssZ</c>, <c>yyyy-MM-ddTHH:mm:ss+hh:mm</c> (whole seconds, with the
        ///     offset from UTC), or <c>yyyy-MM-dd</c> for midnight UTC.
        /// </param>
        /// <returns>The date.</returns>
        /// <exception cref="ArgumentException">Thrown when the value is none of those forms or is not a real date.</exception>
        private static DateTimeOffset ParseDate(string arg, string value)
        {
            // Exact formats only: no culture, no fraction, no date without an offset (which would mean the local time zone)
            const string Seconds = "yyyy-MM-dd'T'HH:mm:ss";
            string[] formats = [Seconds + "'Z'", Seconds + "zzz", "yyyy-MM-dd"];
            if (DateTimeOffset.TryParseExact(
                    value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            {
                return date;
            }

            throw new ArgumentException(
                $"{arg} requires a date such as 2026-03-01T12:00:00Z, 2026-03-01T12:00:00+01:00, or 2026-03-01, not '{value}'");
        }

        /// <summary>
        ///     Checks the value of <c>--document-id</c>.
        /// </summary>
        /// <param name="arg">Argument name.</param>
        /// <param name="value">The option value: 32 hexadecimal digits.</param>
        /// <returns>The identifier as given, without surrounding white space.</returns>
        /// <exception cref="ArgumentException">Thrown when the value is not exactly 32 hexadecimal digits.</exception>
        private static string ParseDocumentId(string arg, string value)
        {
            var id = value.Trim();
            if (id.Length != 32 || !id.All(char.IsAsciiHexDigit))
            {
                throw new ArgumentException($"{arg} requires exactly 32 hexadecimal digits, not '{value}'");
            }

            return id;
        }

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
                "letter" => PrintMark.PageSize.Letter,
                "a4" => PrintMark.PageSize.A4,
                _ => throw new ArgumentException($"{arg} requires 'letter' or 'a4', not '{value}'")
            };

        /// <summary>
        ///     Converts the value of <c>--pdfa</c> to a PDF/A level.
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="value">The option value.</param>
        /// <returns>The level.</returns>
        /// <exception cref="ArgumentException">Thrown when the value is not <c>none</c>, <c>a3a</c>, <c>a3b</c>, or <c>a3u</c>.</exception>
        private static PdfALevel ParsePdfA(string arg, string value) =>
            value.ToLowerInvariant() switch
            {
                "none" => PdfALevel.None,
                "a3a" => PdfALevel.A3a,
                "a3b" => PdfALevel.A3b,
                "a3u" => PdfALevel.A3u,
                _ => throw new ArgumentException($"{arg} requires 'none', 'a3a', 'a3b', or 'a3u', not '{value}'")
            };

        /// <summary>
        ///     Converts the value of <c>--pandoc-base</c> to the choice of the base folder.
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="value">The option value; the case does not matter.</param>
        /// <returns><see langword="true"/> for <c>defaults-file</c>, <see langword="false"/> for <c>working</c>.</returns>
        /// <exception cref="ArgumentException">Thrown when the value is neither <c>working</c> nor <c>defaults-file</c>.</exception>
        private static bool ParsePandocBase(string arg, string value) =>
            value.ToLowerInvariant() switch
            {
                "working" => false,
                "defaults-file" => true,
                _ => throw new ArgumentException($"{arg} requires 'working' or 'defaults-file', not '{value}'")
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
        WriteToLog(message);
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
        WriteToLog(message);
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
        WriteToLog(message);
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    /// <remarks>
    ///     Never throws and may be called more than once. It ends the log like <see cref="Finish"/> does (the log replaces
    ///     its path unless the path is a file that the run read), so a caller that only disposes the context still gets its
    ///     log; a failure to replace the log is reported on the standard error stream and never thrown, and the previous
    ///     file is kept. Every log entry is flushed to the temporary file when it is written (<c>AutoFlush</c>), so a failure
    ///     loses no entry that was written. The file scopes are released even when ending the log fails, and a file-system
    ///     failure while releasing a scope is ignored.
    /// </remarks>
    public void Dispose()
    {
        try
        {
            Finish();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            // Dispose never throws: the previous log is untouched, and the reason reaches the person who runs the tool
            Console.Error.WriteLine($"Error: The log file '{_logFile}' was not written: {ex.Message}");
        }
        finally
        {
            // Release the file scopes, whatever happened to the log; a failure to release one changes nothing the
            // caller can still use, and the second is released even when the first fails
            try
            {
                Files.Dispose();
            }
            catch (IOException)
            {
                // Nothing is pending in the scope, so the failure loses nothing
            }
            catch (UnauthorizedAccessException)
            {
                // Nothing is pending in the scope, so the failure loses nothing
            }
            finally
            {
                try
                {
                    Host.Dispose();
                }
                catch (IOException)
                {
                    // Nothing is pending in the scope, so the failure loses nothing
                }
                catch (UnauthorizedAccessException)
                {
                    // Nothing is pending in the scope, so the failure loses nothing
                }
            }
        }
    }
}
