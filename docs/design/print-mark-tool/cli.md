## Cli

![Cli Structure](CliView.svg)

### Overview

The `Cli` subsystem is the boundary between the host environment's command-line invocation and the tool's internal
logic. It owns argument parsing, output channel management, exit-code tracking, the built-in `help` command, and the
compilation of the Markdown files or of a project file. All other subsystems receive a `Context` object from this
subsystem to read parsed flags, the file scopes of the run, and the output channels. The `Cli` subsystem contains three
units: `Context`, `HelpCommand`, and `CompileCommand`. The options of the command line fall into groups: the files to
compile (Markdown files, or a project file with `--project`), the document options (`--title`, `--author`, `--subject`,
`--keywords`, `--language`, `--meta`), the layout and look options (`--page-size`, `--justify`, `--number-headings`,
`--theme`), the archive options (`--pdfa`, `--attach-sources`), the use of installed fonts (`--system-fonts`),
`--strict`, the base of the paths of a Pandoc defaults file (`--pandoc-base`), the file access options (`--file-access`,
`--allow-root`), and the general options (`--version`, `--help`, `--silent`, `--validate`, `--results`, `--depth`,
`--log`).

### Interfaces

**Context.Create**: Factory method that constructs a `Context` from a command-line argument array.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Parses `string[] args` into properties (the input files in order, the project files, the output file, the
  document options and the `--meta` pairs, the page size, the layout flags, the theme files, the PDF/A level, the
  attach-sources choice, the system-fonts flag, the strict flag, the severity overrides, the creation and modification
  dates, the document identifier, the base of Pandoc paths, the
  file access options, and the general flags; an option that was not given is unset, so that a project or a theme can
  decide), creates the content scope of the run from `--file-access` and `--allow-root` (through the
  `FileAccessCommandLine` of FileScope, with the project files and the Markdown inputs as the source files of the
  default roots) and the trusted host scope with the same base folder, puts the files that the command line names as
  inputs (the Markdown files, the project files, and the theme files) into the read set, and opens the log file if
  `--log` is present as a staged output (through the host scope: a new temporary file beside the log path, which creates
  the folder of the log file when it does not exist and replaces or truncates nothing; the log reaches its path when the
  run ends); a log file that is a file that the command line names as an input or is the output file is refused before
  anything is created. Returns a fully initialized `Context`. Accepts `--result` as a legacy alias for `--results`.
- *Constraints*: Throws `ArgumentNullException` when `args` is null; throws `ArgumentException` for unknown or malformed
  arguments (an option without its value, a `--depth` outside 1 to 6, a page size other than `letter` and `a4`, a
  `--pdfa` level other than `none`, `a3a`, `a3b`, and `a3u`, a `--meta` value without `key=value`) and, with the message
  of FileScope, for a `--file-access` value other than `follow`, `within`, and `block` (also a value of the earlier
  tool), `--allow-root` with `--file-access follow`, and a root that is not an existing regular file or folder
  (`PathException`, an `ArgumentException`); throws `UnauthorizedAccessException` (`PathAccessException`) for a root
  that FileScope refuses (a network share, a nested root reached through a link); throws `InvalidOperationException`
  when the log file is a file that the command line names or the output file, when the host scope refuses the log path,
  when the folder of the log file cannot be created, or when the log file cannot be opened.

**Context.Files**: The content file scope of the run.

- *Type*: In-process .NET property (a FileScope `Scope`).
- *Role*: Provider.
- *Contract*: A trusted scope (links followed, no roots, base folder the working directory taken once) by default, or a
  contained scope for `within` and `block` (roots from `--allow-root`, folders or single files; by default the working
  directory and the folder of each project file and Markdown input). The
  Markdown files of the command line, every file that a project names, and the content resolver of the compilation (the
  pictures, the files that pictures name, and the attachments) read through it.
- *Constraints*: Owned by the `Context` and released by `Context.Dispose`.

**Context.Host**: The host file scope of the run.

- *Type*: In-process .NET property (a FileScope `Scope`).
- *Role*: Provider.
- *Contract*: A trusted scope (links followed, no roots) with the base folder of `Context.Files`, whatever
  `--file-access` and `--allow-root` say. The `--theme` files (with the assets next to them), the root project file,
  and the `--output` file, the `--output-dir` folder, and the `--log` and `--results` files are read and written through
  it: they are chosen by the
  invoker and cannot be named by a document, so the options that confine the content do not apply to them.
- *Constraints*: Owned by the `Context` and released by `Context.Dispose`.

**Context.IsSameFile**: Decides whether two paths name one file.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: True when the real paths of the two names are equal under the comparison of the platform, or when both
  exist and have the same file identity (two hard links of one file).
- *Constraints*: Throws `ArgumentException` for a malformed path.

**Context.FindPreflightConflict**: Finds out, before anything is read, why a path that the command line names as an
output cannot be used.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Returns the reason when the path is a file that the command line names as an input (the read set holds
  it, by file identity) or is another output (the output file for the log and the results file, the log file for the
  results file and the output), and `null` otherwise. Used for the log file when it is opened, for the output file by
  `CompileCommand`, and for the results file by `Validation`.
- *Constraints*: Throws `ArgumentException` for a malformed path and `IOException` when the identity of an existing file
  cannot be found.

**Context.WriteOutputFile**: Writes the PDF file or the results file to a staged output.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Writes the content to a new temporary file beside the target and replaces the target in one step only when
  the target is not a file that the run read; returns `false` (after reporting an error, with the target untouched and
  no temporary file left) when it is. A file that was written joins the read set.
- *Constraints*: Throws the exceptions of FileScope when the file cannot be written (the previous file is intact).

**Context.WriteLine**: Writes a message to stdout and to the log file.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Writes `message` to `Console.Out` and to the log file if one is open. Stdout output is suppressed when
  `Silent` is true; the log file always receives the message.
- *Constraints*: None.

**Context.WriteWarning**: Writes a warning message.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Writes `message` in yellow to `Console.Error` and to the log file if one is open. Stderr output is
  suppressed when `Silent` is true. The exit code is not changed.
- *Constraints*: None.

**Context.WriteError**: Writes an error message and sets the error exit code.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Sets `_hasErrors` to true, writes `message` in red to `Console.Error`, and writes to the log file if
  one is open. Stderr output is suppressed when `Silent` is true, but `ExitCode` is set to 1 regardless.
- *Constraints*: Once set, `ExitCode` cannot return to 0 within the same invocation.

**Context.ExitCode**: Derived property returning 0 or 1.

- *Type*: In-process .NET property.
- *Role*: Provider.
- *Contract*: Returns 1 if `WriteError` has been called at least once; returns 0 otherwise.
- *Constraints*: Read-only.

**Context.Finish**: Ends the outputs of the run: the log replaces its path.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Closes the log for writing and replaces the log path with the staged log in one step, unless the path is a
  file that the run read (then nothing is replaced, the temporary file is removed, and an error is reported with exit
  code 1), or a project or theme run ended before the load was over and a file exists at the path (then the file is kept
  and an error is reported). `Program.Execute` calls it before it reads the exit code; `Dispose` calls it too.
- *Constraints*: Idempotent; throws `IOException` or `UnauthorizedAccessException` when the replacement fails (the
  previous file is intact).

**Context.Dispose**: Ends the log like `Finish` and releases the two file scopes.

- *Type*: In-process .NET method (`IDisposable`).
- *Role*: Provider.
- *Contract*: Calls `Finish`, then disposes the content scope and the host scope, also when ending the log failed. Every
  log entry was flushed when it was written, so nothing is lost; a failure while ending the log is written to the
  standard error stream, and a failure while releasing is ignored. Callers must use a `using` statement to guarantee
  disposal.
- *Constraints*: Never throws; safe to call multiple times (idempotent after first call).

**CompileCommand.Run**: Compiles the input files or the project file of a context into its output file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts a `Context`. When the context has a project file, loads the project (the project file through the
  host scope, everything it names through the content scope) with the command-line values (output, title, author,
  metadata, themes, strict, the base of Pandoc paths) as its highest level; otherwise checks the input and output files.
  Checks the `--creation-date` option and the `SOURCE_DATE_EPOCH` variable, compiles with the PrintMark library (with
  the page size, layout flags, PDF/A level, and attach-sources choice only when the user gave them), reports the
  diagnostics, and, when there is no error, writes the PDF file (through the host scope for `--output` and for the file
  in the `--output-dir` folder, and through the content scope for the output that a project names; the file is staged
  and replaces the target only when the whole file was written and the target is not a file that the run read) and
  reports it. With `--output-dir` the project must set `output` (a project without it, and Markdown files on the command
  line, which have no project, are errors; no file name is invented), and `--output` together with `--output-dir` is a
  usage error. Every problem that the user can fix is reported through the context, so `--silent` and `--log` apply to
  it and the exit code is 1.
- *Constraints*: Throws `ArgumentNullException` for a null context; file-system exceptions propagate to
  `Program.Main`.

**Context.MarkReadsComplete**: Says that the load of a project is over.

- *Type*: In-process .NET instance method.
- *Role*: Provider (to `CompileCommand`).
- *Contract*: After it, every file that the run reads is in the read set, so the log of the run may replace an existing
  file that the run did not read.
- *Constraints*: None.

**HelpCommand.Create**: Creates a help command that writes to given writers (used by the tests, with a version to show).

- *Type*: In-process .NET static factory method.
- *Role*: Provider.
- *Contract*: Returns a `HelpCommand` that writes its answers to the given output and error writers and shows the given
  version (or the version of the tool when none is given), so that the answer can be captured instead of printed to the
  console. `HelpCommand.Default` is the instance of the tool, created with the console writers.
- *Constraints*: Does not read the catalog; the catalog is built when the verb is first recognized.

**HelpCommand.TryRun**: Answers the `help` command from the help cards of the library and the tool.

- *Type*: In-process .NET instance method (on the shared `HelpCommand.Default` instance or on one from `Create`).
- *Role*: Provider.
- *Contract*: Returns `false`, writing nothing, when the first argument is not `help`. Otherwise writes the answer to
  the console, returns `true`, and sets the exit code: 0 for an answer and 1 for every failure (see *Help Command*
  in the system design).
- *Constraints*: Does not throw for user input; does not use `Context`.

**HelpCommand.Footer**: The sentence that points a reader of the usage text to the help command.

- *Type*: In-process .NET property.
- *Role*: Provider.
- *Contract*: Returns the one-line pointer that HelpCards supplies.
- *Constraints*: Reading it never builds the help catalog.

### Design

The `Cli` subsystem has no subsystem-level code of its own; its behavior is provided by its three units. `Program.Main`
offers the arguments to `HelpCommand.TryRun` first. When the help command answers, the invocation ends with its exit
code and no `Context` is created. Otherwise `Program` creates a `Context` and passes it to the units that produce
output. `Context` and `HelpCommand` do not call each other. `CompileCommand` reads its inputs from a `Context`, writes
all its output through that `Context`, and reads the tool name for its usage message from `HelpCommand`. The command
line is the highest level of a project: `CompileCommand` passes the options that the user gave (and only those) to the
library, which layers them over the project and its themes, so that an option that was not given never overrides a
project or a theme. `Context` owns the two file scopes of the run: the content scope, built from `--file-access` and
`--allow-root` by FileScope's `FileAccessCommandLine` (the command-line paths are trusted, and the files that the
documents name are confined), and the trusted host scope for the files that the user chose (the theme, the root project
file, the
output, the log file, and the results file), which those options do not confine. That is the one deliberate relaxation
of confinement, and it is safe because only the invoker can name a host input (a document cannot), a theme reads only
the folder of its own file, and the content scope is unchanged. `Context` is the one place that decides whether two file
names reach the same file, with the real-path and file-identity decisions of the host scope (following links on every
folder of the path, recognizing hard links, and ignoring letter case where the volume does): `CompileCommand` asks it
whether an input is listed twice, and the outputs are compared with each other. Files that the run reads are not listed
anywhere: the context keeps the read set, the identity of every file that the run read (the files that the command line
names from the start, and every file that the library reads while it loads and compiles, recorded through
`ProjectOverrides.ReadLog` and `CompileOptions.ReadLog`), and every output (the PDF file, the log, the results file) is
written to a temporary file beside its target and replaces the target only when the target is not in the read set. That
decision is made when the output would replace its target, because only then are all the files known: `Context.Create`
checks the log path against the files that the command line names (the preflight) and opens the log as a temporary file,
so that opening it replaces and truncates nothing; `CompileCommand` and `Validation` write their files through
`Context.WriteOutputFile`; `Program.Execute` calls `Context.Finish` after the run, which replaces the log path with the
log or refuses (a refusal is an error with exit code 1). A project run that ended before the load was over cannot prove
that an existing file at the log path is not one that the project lists, so it keeps that file
(`Context.MarkReadsComplete` is called after the load). A log, a results file, and an output file are therefore never
the same file as a file that the run read. The limits (fonts installed on the machine, a custom resolver that reports no
real path, a replacement by another process between the check and the rename, file systems without file identity) are in
the Context design.

`HelpCommand` writes its answers to the console itself. It is the one exception to `Context` owning all output,
because the `help` command is answered before a `Context` exists.

The subsystem depends on the library and on the Shared Package FileScope: `CompileCommand` calls the public API of
PrintMarkLibrary to do the compilation, and `Context`, `CompileCommand`, and (in `SelfTest`) `Validation` read and write
every file through the scopes of the context (see *FileScope*, the Shared Package integration design). Otherwise
`Context` uses only .NET BCL types (`Console`, `StreamWriter` over the stream that the scope opens); `HelpCommand` uses
the HelpCards OTS library and reads the tool version from `Program.Version`.

Error handling flows in two ways. Errors found while parsing the command line propagate from `Context.Create` to
`Program.Main` as `ArgumentException` (arguments and file access options) or `InvalidOperationException` (log file,
including a log file that is a file that the command line names or the output), where they are written to
stderr with exit code 1. Errors found while compiling are written by `CompileCommand` with `Context.WriteError`, so
that `--silent` and `--log` apply to them. Warnings are written with `Context.WriteWarning` and never change the exit
code.

When `--log` is active, `Context` holds an open `StreamWriter` over the staged log for the duration of the invocation.
The `Program.Main` call site wraps the `Context` in a `using` statement to ensure the temporary file is committed or
removed and the handle is released on exit.
