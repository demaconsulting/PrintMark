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
using DemaConsulting.FileScope;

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
    ///     The path of the log file as given on the command line, or <see langword="null"/> when logging is off.
    /// </summary>
    private string? _logFile;

    /// <summary>
    ///     The real path of the log file, found before it was opened, or <see langword="null"/> when logging is off.
    /// </summary>
    /// <remarks>
    ///     On Windows the open log cannot be queried through its path (the handle of the log allows no other open that
    ///     does not share deletion), so the real path is found once, before the log is opened.
    /// </remarks>
    private string? _logRealPath;

    /// <summary>
    ///     The path of a log file whose opening is deferred until the files of a project are known, or
    ///     <see langword="null"/> when no opening is pending.
    /// </summary>
    /// <remarks>
    ///     Opening a log replaces whatever is at its path, and the files that a project lists, and the files that a theme
    ///     file extends, are known only after the project or the themes are loaded, so a run with a project file or a
    ///     theme file defers the opening until <see cref="OpenPendingLog"/> has compared the log path with those files.
    /// </remarks>
    private string? _pendingLogFile;

    /// <summary>
    ///     The entries written while the opening of the log is pending, in order; they are the first entries of the log.
    /// </summary>
    private readonly List<string> _pendingLogEntries = [];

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
    ///     This is the content scope that <c>--file-access</c> and <c>--allow-root</c> configure. The files that the
    ///     invoker chose (<c>--theme</c>, <c>--output</c>, <c>--project</c>, <c>--log</c>, and <c>--results</c>) are
    ///     read and written through <see cref="Host"/> instead.
    ///     Without <c>--file-access</c> and <c>--allow-root</c> the scope is trusted (<see cref="Scope.Trusted()"/>:
    ///     links are followed and no roots are enforced, which is how the tool behaves for the person who runs it).
    ///     <c>--file-access within</c> or <c>block</c>, or <c>--allow-root</c>, makes it a contained scope over the
    ///     allowed roots (by default the working directory). The base folder is the working directory at the time the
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
    ///     is reported before any input is read.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the specified log file cannot be opened.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        var files = CreateScope(parser);
        Scope host;
        try
        {
            // The host scope has the base folder of the content scope, so a relative path names one file for both
            host = Scope.Trusted(files.BaseDirectory);
        }
        catch
        {
            files.Dispose();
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

        // Open log file if specified; a context that is never returned must not leak its scope
        if (parser.LogFile != null)
        {
            var opened = false;
            try
            {
                // A project names its files itself, and a theme file names the files it extends, so the opening waits until
                // they are known and compared; a run that loads no project (version, help, validation) has nothing to wait for
                var loadsProject = !result.Version && !result.Help && !result.Validate;
                if (loadsProject && (result.ProjectFiles.Count > 0 || result.ThemeFiles.Count > 0))
                {
                    result.DeferLogFile(parser.LogFile);
                }
                else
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
        }

        return result;
    }

    /// <summary>
    ///     Creates the file scope of the run from the <c>--file-access</c> and <c>--allow-root</c> options.
    /// </summary>
    /// <param name="parser">The parsed arguments.</param>
    /// <returns>The scope: trusted for <c>follow</c> (the default), contained for <c>within</c> and <c>block</c>.</returns>
    /// <remarks>
    ///     The options follow the command-line contract of FileScope. <c>--allow-root</c> alone implies <c>within</c>,
    ///     and it is refused with an explicit <c>--file-access follow</c>. A relative root is resolved against the
    ///     working directory, and without a root the one root of a contained scope is the working directory.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when <c>--allow-root</c> is combined with <c>--file-access follow</c>, or when FileScope refuses a
    ///     root (<see cref="PathException"/>, for example a root that does not exist).
    /// </exception>
    private static Scope CreateScope(ArgumentParser parser)
    {
        // The roots only mean something to a contained scope
        if (parser.FileAccess == LinkMode.Follow && parser.AllowRoots.Count > 0)
        {
            throw new ArgumentException(
                "Option value '--allow-root' is not valid; it cannot be used with --file-access follow.");
        }

        // A trusted scope reads the working directory once; a contained scope takes the same base folder from it
        var trusted = Scope.Trusted();
        var mode = parser.FileAccess ?? (parser.AllowRoots.Count > 0 ? LinkMode.Within : LinkMode.Follow);
        if (mode == LinkMode.Follow)
        {
            return trusted;
        }

        try
        {
            return Scope.Create(new ScopeOptions
            {
                BaseDirectory = trusted.BaseDirectory,
                LinkMode = mode,
                Roots = parser.AllowRoots.Count > 0 ? [.. parser.AllowRoots] : ["."]
            });
        }
        finally
        {
            trusted.Dispose();
        }
    }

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
    ///     Finds out why a file must not be overwritten by a report of the run (the log file or the results file).
    /// </summary>
    /// <param name="path">The path of the report file as the user wrote it.</param>
    /// <returns>
    ///     The reason as a phrase (for example <c>the file is also an input file</c>), or <see langword="null"/> when
    ///     the file collides with nothing.
    /// </returns>
    /// <remarks>
    ///     A report file replaces whatever is at its path, so a path that is the same file as an input file, a project
    ///     file, a theme file, the output file, or the log file would destroy that file. The check needs only the
    ///     parsed arguments; the files that a project lists are compared when the log is opened
    ///     (<see cref="OpenPendingLog"/>).
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when a path is malformed (<see cref="PathException"/>).</exception>
    public string? FindCollision(string path)
    {
        // The open log cannot be queried on Windows, so the same spelling of its path is decided without a query
        if (_logFile is not null && PathIdentity.Comparer.Equals(Host.Resolve(path), Host.Resolve(_logFile)))
        {
            return "the file is also the log file";
        }

        var argumentCollision = FindArgumentCollision(path);
        if (argumentCollision is not null)
        {
            return argumentCollision;
        }

        return _logRealPath is not null && PathIdentity.Comparer.Equals(RealPath(path), _logRealPath)
            ? "the file is also the log file"
            : null;
    }

    /// <summary>
    ///     Finds out whether a path is the same file as one that the command line names as a source or as the output.
    /// </summary>
    /// <param name="path">The path as the user wrote it.</param>
    /// <returns>The reason as a phrase, or <see langword="null"/> when the path collides with none of them.</returns>
    /// <exception cref="ArgumentException">Thrown when a path is malformed (<see cref="PathException"/>).</exception>
    private string? FindArgumentCollision(string path)
    {
        if (InputFiles.Any(input => IsSameFile(path, input)))
        {
            return "the file is also an input file";
        }

        if (ProjectFiles.Any(project => IsSameFile(path, project)))
        {
            return "the file is also a project file";
        }

        if (ThemeFiles.Any(theme => IsSameFile(path, theme)))
        {
            return "the file is also a theme file";
        }

        return OutputFile is not null && IsSameFile(path, OutputFile)
            ? "the file is also the output file"
            : null;
    }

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
    ///     Finds the real path that a log file has after it was opened: the real path of its folder and its own name.
    /// </summary>
    /// <param name="logFile">The log path as the user wrote it.</param>
    /// <returns>The real path of the log file that now exists.</returns>
    /// <remarks>
    ///     Opening the log replaces a link at its path by a new regular file, so the real path of the link before the
    ///     open (the target) is not the path of the log. The name is therefore taken as written and only the folder is
    ///     resolved, which also works on Windows, where the open log cannot be queried through its own path.
    /// </remarks>
    private string LogRealPath(string logFile)
    {
        var resolved = Host.Resolve(logFile);
        var folder = Path.GetDirectoryName(resolved);
        return folder is null ? resolved : FsPath.Join(RealPath(folder), Path.GetFileName(resolved));
    }

    /// <summary>
    ///     Records the log file whose opening waits until the files of a project are known.
    /// </summary>
    /// <param name="logFile">Log file path.</param>
    /// <remarks>
    ///     The log is compared with the arguments at once, exactly as <see cref="OpenLogFile"/> does, so that a log
    ///     that names an input, a project file, a theme file, or the output is refused before the run starts; nothing is
    ///     created. Entries written before <see cref="OpenPendingLog"/> are kept and become the first entries of the log.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when the log file collides with a file of the arguments.</exception>
    private void DeferLogFile(string logFile)
    {
        try
        {
            var collision = FindCollision(logFile);
            if (collision is not null)
            {
                throw new InvalidOperationException(collision);
            }

            _logFile = logFile;
            _logRealPath = RealPath(logFile);
            _pendingLogFile = logFile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException or InvalidOperationException)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Opens the log file whose opening was deferred, after comparing it with the files of the loaded project.
    /// </summary>
    /// <param name="protectedFiles">The files that the log must not replace: the project file, every input the project
    ///     lists, and the output file; entries that are null or empty are ignored.</param>
    /// <returns>
    ///     <see langword="null"/> when the log was opened or no opening was pending; otherwise the reason (for example
    ///     <c>the file is also an input file of the project</c>), in which case no log is created and the entries that
    ///     were written so far are not logged.
    /// </returns>
    /// <remarks>
    ///     The log replaces whatever is at its path, so a path that names a file of the project is refused here, before
    ///     any file is replaced. A failure to open the log is thrown, like at the start of a run without a project.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when the log file cannot be opened.</exception>
    internal string? OpenPendingLog(IEnumerable<string?> protectedFiles)
    {
        ArgumentNullException.ThrowIfNull(protectedFiles);

        var logFile = _pendingLogFile;
        if (logFile is null)
        {
            return null;
        }

        _pendingLogFile = null;
        string? collision = null;
        try
        {
            collision = protectedFiles.Any(file => !string.IsNullOrWhiteSpace(file) && IsSameFile(logFile, file))
                ? "the file is also a file of the project"
                : null;
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }

        if (collision is not null)
        {
            _pendingLogEntries.Clear();
            return collision;
        }

        OpenLogFile(logFile);
        return null;
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     A log file that is the same file as an input file or as the output file is refused before anything is
    ///     opened or created, because opening the log replaces whatever is at its path. The log is created with
    ///     <see cref="Scope.CreateOrReplace"/>, which creates the missing folder and replaces an existing log file when
    ///     the new one is opened, so the previous log is kept when the open fails, and a link or hard link at the log
    ///     path is replaced as a name and never written through. The stream is an ordinary write stream, so every
    ///     entry that was flushed survives a crash. The check against the arguments needs only the parsed arguments, so
    ///     it is made here, before the open. Entries that were written while the opening was pending are written first.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the log file is an input file, a project file, a theme file, or the output file, when the scope
    ///     refuses the path (<see cref="PathException"/> and <see cref="UnauthorizedAccessException"/>), when the folder
    ///     cannot be created, or when the file cannot be opened; the original exception is the inner exception.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Refuse a log file that would replace an input file or collide with the output file
            var collision = _logFile is null ? FindCollision(logFile) : FindArgumentCollision(logFile);
            if (collision is not null)
            {
                throw new InvalidOperationException(collision);
            }

            // Open with AutoFlush enabled so log entries are immediately written to disk even if the application
            // terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(Host.CreateOrReplace(logFile), new UTF8Encoding(false)) { AutoFlush = true };
            _logFile = logFile;

            // The log is a new file now (a link at its path was replaced), so its identity is found after the open
            _logRealPath = LogRealPath(logFile);
            foreach (var entry in _pendingLogEntries)
            {
                _logWriter.WriteLine(entry);
            }

            _pendingLogEntries.Clear();
        }
        // Only the exceptions that FileScope and the open stream document are wrapped with context, which Main then
        // reports as an expected 'Error:' line with exit code 1; a malformed path, such as one with a NUL character,
        // raises PathException (an ArgumentException). Anything else is a defect and must not be disguised.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or ArgumentException or InvalidOperationException)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Writes a line to the log: to the open log file, or to the pending entries while the opening is deferred.
    /// </summary>
    /// <param name="message">The line to write.</param>
    private void WriteToLog(string message)
    {
        if (_logWriter is not null)
        {
            _logWriter.WriteLine(message);
        }
        else if (_pendingLogFile is not null)
        {
            _pendingLogEntries.Add(message);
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
            "--pandoc-base",
            "--theme",
            "--file-access",
            "--allow-root"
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
        ///     Gets the link mode given with <c>--file-access</c>, or <see langword="null"/> when none was given.
        /// </summary>
        public LinkMode? FileAccess { get; private set; }

        /// <summary>
        ///     Gets the roots given with <c>--allow-root</c>, in command-line order.
        /// </summary>
        public List<string> AllowRoots { get; } = [];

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

                case "--pandoc-base":
                    PandocBaseDefaultsFile = ParsePandocBase(arg, GetRequiredStringArgument(arg, args, index, "a base argument"));
                    return index + 1;

                case "--theme":
                    ThemeFiles.Add(GetRequiredStringArgument(arg, args, index, "a theme file argument"));
                    return index + 1;

                case "--file-access":
                    FileAccess = ParseFileAccess(GetRequiredStringArgument(arg, args, index, "a mode argument"));
                    return index + 1;

                case "--allow-root":
                    AllowRoots.Add(GetRequiredStringArgument(arg, args, index, "a folder argument"));
                    return index + 1;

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
        ///     Converts the value of <c>--file-access</c> to a link mode.
        /// </summary>
        /// <param name="value">The option value; the case does not matter.</param>
        /// <returns>The link mode.</returns>
        /// <exception cref="ArgumentException">Thrown when the value is not <c>follow</c>, <c>within</c>, or <c>block</c>.</exception>
        private static LinkMode ParseFileAccess(string value) =>
            value.ToLowerInvariant() switch
            {
                "follow" => LinkMode.Follow,
                "within" => LinkMode.Within,
                "block" => LinkMode.Block,
                _ => throw new ArgumentException(
                    $"Option value '{value}' is not valid; --file-access takes follow, within, or block.")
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
    ///     Never throws and may be called more than once. A log whose opening is still pending (a run with a project or a
    ///     theme file that ended before the files of the project were known: a usage error, or a failure to load) is
    ///     <b>not</b> opened: the log replaces whatever is at its path, and until every file that the run reads is known
    ///     it could be one of them (a project that the defaults file imports, a theme that another one extends), so the
    ///     entries of such a run stay on the console only. Every log entry of an open log is flushed when it is written
    ///     (<c>AutoFlush</c>), so nothing is pending when the log file is closed, and a failure while closing
    ///     it loses no entry; such a failure is ignored. The file scope is released even when closing the log fails, and
    ///     a file-system failure while releasing the scope is ignored.
    /// </remarks>
    public void Dispose()
    {
        // A pending log is dropped, never opened: its path was not yet compared with every file of the project
        _pendingLogFile = null;
        _pendingLogEntries.Clear();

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
