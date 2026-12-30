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
  attach-sources choice, the system-fonts flag, the strict flag, the base of Pandoc paths, the file access options, and
  the general flags; an option that was not given is unset, so that a project or a theme can decide), creates the
  content scope of the run from `--file-access` and `--allow-root` and the trusted host scope with the same base folder,
  and opens the log file if `--log` is present (through the host scope, which creates the folder of the log file when it
  does not exist and replaces an existing log file); a log file that is the same file as an input file or as the output
  file is refused before it is opened. Returns a fully initialized `Context`. Accepts `--result` as a legacy alias for
  `--results`.
- *Constraints*: Throws `ArgumentNullException` when `args` is null; throws `ArgumentException` for unknown or
  malformed arguments (an option without its value, a `--depth` outside 1 to 6, a page size other than `letter` and
  `a4`, a `--pdfa` level other than `none`, `a3a`, `a3b`, and `a3u`, a `--meta` value without `key=value`, a
  `--file-access` value other than `follow`, `within`, and `block`, `--allow-root` with `--file-access
  follow`) and for a root that does not exist (`PathException`, an `ArgumentException`); throws
  `InvalidOperationException` when the log file is an input file or the output file, when the host scope refuses the log
  path, when the folder of the log file cannot be created, or when the log file cannot be opened.

**Context.Files**: The content file scope of the run.

- *Type*: In-process .NET property (a FileScope `Scope`).
- *Role*: Provider.
- *Contract*: A trusted scope (links followed, no roots, base folder the working directory taken once) by default, or a
  contained scope for `within` and `block` (roots from `--allow-root`, by default the working directory). The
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

**Context.FindCollision**: Finds out why a report file must not be written at a path.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Returns the reason (an input file, a project file, a theme file, the output file, or the log file) when
  the path is the same file as one of them, and `null` otherwise. Used for the log file when it is opened and for the
  results file by `Validation`.
- *Constraints*: Throws `ArgumentException` for a malformed path.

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

**Context.Dispose**: Releases the log file `StreamWriter` and the two file scopes.

- *Type*: In-process .NET method (`IDisposable`).
- *Role*: Provider.
- *Contract*: Opens a log whose opening is still pending (a run with a project file that ended before the project was
  loaded), disposes `_logWriter` and sets it to null, then disposes the content scope and the host scope, also when
  closing the log failed. Every log entry was flushed when it was written, so nothing is lost; a failure while opening,
  closing, or releasing is ignored. Callers must use a `using` statement to guarantee disposal.
- *Constraints*: Never throws; safe to call multiple times (idempotent after first call).

**CompileCommand.Run**: Compiles the input files or the project file of a context into its output file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts a `Context`. When the context has a project file, loads the project (the project file through the
  host scope, everything it names through the content scope) with the command-line values (output, title, author,
  metadata, themes, strict, the base of Pandoc paths) as its highest level; otherwise checks the input and output files.
  Checks the `SOURCE_DATE_EPOCH` variable, compiles with the PrintMark library (with the page size, layout flags, PDF/A
  level, and attach-sources choice only when the user gave them), reports the diagnostics, and, when there is no error,
  writes the PDF file (through the host scope for `--output` and for the file in the `--output-dir` folder, and through
  the content scope for the output that a project names; the scope replaces the output file only when the whole file was
  written) and reports it. With `--output-dir` the project must set `output` (a project without it, and Markdown files
  on the command line, which have no project, are errors; no file name is invented), and `--output` together with
  `--output-dir` is a usage error. Every problem that the user can fix is
  reported through the context, so `--silent` and `--log` apply to it and the exit code is 1.
- *Constraints*: Throws `ArgumentNullException` for a null context; file-system exceptions propagate to
  `Program.Main`.

**Context.OpenPendingLog**: Opens the deferred log file of a run with a project file.

- *Type*: In-process .NET instance method.
- *Role*: Provider (to `CompileCommand`).
- *Contract*: Compares the log path with the project file, every input of the loaded project, and the output file; when
  none is the same file, opens the log and writes the entries kept so far first, and returns `null`; otherwise creates
  nothing and returns the reason.
- *Constraints*: Throws `InvalidOperationException` when the log cannot be opened.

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
`--allow-root`, and the trusted host scope for the files that the user chose (the theme, the root project file, the
output, the log file, and the results file), which those options do not confine. That is the one deliberate relaxation
of confinement, and it is safe because only the invoker can name a host input (a document cannot), a theme reads only
the folder of its own file, and the content scope is unchanged. `Context` is the one place that decides whether two file
names reach the same file, with the real-path and file-identity decisions of the host scope (following links on every
folder of the path, recognizing hard links, and ignoring letter case where the volume does): `CompileCommand` asks it
whether an output is an input and whether an input is listed twice, `Context` asks it whether the log file is an input
or the output, and `Validation` asks it whether the results file collides with any of them. The log file is checked
against the command-line arguments when `Context.Create` opens it, because opening it replaces the file at its path and
`Context.Create` runs before `CompileCommand` validates anything. For Markdown files that check is complete. A project
file names its inputs itself, so for a run with a project file the open is deferred: `Context.Create` makes the same
check against the arguments (the log must not be the project file, an input, a theme file, or the output file named on
the command line), keeps the entries written meanwhile, and `CompileCommand` calls `Context.OpenPendingLog` after the
project is loaded, which compares the log with the project file, every input the project resolved, and the resolved
output before anything is replaced. A log, a results file, and an output file are therefore never the same file as a
file that the run reads.

`HelpCommand` writes its answers to the console itself. It is the one exception to `Context` owning all output,
because the `help` command is answered before a `Context` exists.

The subsystem depends on the library and on the Shared Package FileScope: `CompileCommand` calls the public API of
PrintMarkLibrary to do the compilation, and `Context`, `CompileCommand`, and (in `SelfTest`) `Validation` read and write
every file through the scopes of the context (see *FileScope*, the Shared Package integration design). Otherwise
`Context` uses only .NET BCL types (`Console`, `StreamWriter` over the stream that the scope opens); `HelpCommand` uses
the HelpCards OTS library and reads the tool version from `Program.Version`.

Error handling flows in two ways. Errors found while parsing the command line propagate from `Context.Create` to
`Program.Main` as `ArgumentException` (arguments and file access options) or `InvalidOperationException` (log file,
including a log file that is an input, a project file, a theme file, or the output), where they are written to
stderr with exit code 1. Errors found while compiling are written by `CompileCommand` with `Context.WriteError`, so
that `--silent` and `--log` apply to them. Warnings are written with `Context.WriteWarning` and never change the exit
code.

When `--log` is active, `Context` holds an open `StreamWriter` for the duration of the invocation. The `Program.Main`
call site wraps the `Context` in a `using` statement to ensure the file handle is released and buffered content is
flushed on exit.
