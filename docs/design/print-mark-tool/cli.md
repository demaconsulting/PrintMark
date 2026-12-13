## Cli

![Cli Structure](CliView.svg)

### Overview

The `Cli` subsystem is the boundary between the host environment's command-line invocation and the tool's internal
logic. It owns argument parsing, output channel management, exit-code tracking, the built-in `help` command, and the
compilation of the Markdown files. All other subsystems receive a `Context` object from this subsystem to read parsed
flags and write output. The `Cli` subsystem contains four units: `Context`, `HelpCommand`, `CompileCommand`, and
`FileIdentity`.

### Interfaces

**Context.Create**: Factory method that constructs a `Context` from a command-line argument array.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Parses `string[] args` into properties (the input files in order, the output file, the document
  options, the page size, the layout flags, and the general flags) and opens the log file if `--log` is present,
  creating the folder of the log file when it does not exist; a log file that is the same file as an input file or as
  the output file is refused before it is opened. Returns a fully initialized `Context`. Accepts
  `--result` as a legacy alias for `--results`.
- *Constraints*: Throws `ArgumentNullException` when `args` is null; throws `ArgumentException` for unknown or
  malformed arguments (an option without its value, a `--depth` outside 1 to 6, a page size other than `letter` and
  `a4`); throws `InvalidOperationException` when the log file is an input file or the output file, when the folder of
  the log file cannot be created, or when the log file cannot be opened.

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

**Context.Dispose**: Releases the log file `StreamWriter`.

- *Type*: In-process .NET method (`IDisposable`).
- *Role*: Provider.
- *Contract*: Disposes `_logWriter` and sets it to null. Every log entry was flushed when it was written, so nothing
  is lost; a failure while closing is ignored. Callers must use a `using` statement to guarantee disposal.
- *Constraints*: Never throws; safe to call multiple times (idempotent after first call).

**CompileCommand.Run**: Compiles the input files of a context into its output file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts a `Context`. Checks the input and output files and the `SOURCE_DATE_EPOCH` variable, compiles
  the files with the PrintMark library, reports the diagnostics, and, when there is no error, writes the PDF file
  (to a temporary file that replaces the output file only when the whole file was written) and reports it. Every
  problem that the user can fix is reported through the context, so `--silent` and `--log` apply to it and the exit
  code is 1.
- *Constraints*: Throws `ArgumentNullException` for a null context; file-system exceptions propagate to
  `Program.Main`.

**HelpCommand.TryRun**: Answers the `help` command from the built-in help cards.

- *Type*: In-process .NET instance method (on the shared `HelpCommand.Default` instance).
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

The `Cli` subsystem has no subsystem-level code of its own; its behavior is provided by its four units.
`Program.Main` offers the arguments to `HelpCommand.TryRun` first. When the help command answers, the invocation ends
with its exit code and no `Context` is created. Otherwise `Program` creates a `Context` and passes it to the units
that produce output. `Context` and `HelpCommand` do not call each other. `CompileCommand` reads its inputs from a
`Context`, writes all its output through that `Context`, and reads the tool name for its usage message from
`HelpCommand`. `FileIdentity` is the one place that decides whether two file names reach the same file (following
links on every folder of the path, and letter case where the volume ignores it): `CompileCommand` asks it whether an
output is an input and whether an input is listed twice, and `Context` asks it whether the log file is an input or the
output. The log file is checked when it is opened in `Context.Create` (the check needs only the parsed arguments),
because opening it truncates it and `Context.Create` runs before `CompileCommand` validates anything; the open is
therefore not deferred.

`HelpCommand` writes its answers to the console itself. It is the one exception to `Context` owning all output,
because the `help` command is answered before a `Context` exists.

The subsystem depends on one other tool subsystem and on the library: `Context` and `CompileCommand` call
`PathHelpers.CreateParentDirectory` (see *Utilities*) to create the folder of an output file, and `CompileCommand`
calls the public API of PrintMarkLibrary to do the compilation. Otherwise `Context` uses only .NET BCL types
(`Console`, `StreamWriter`); `HelpCommand` uses the HelpCards OTS library and reads the tool version from
`Program.Version`; `FileIdentity` uses only .NET BCL file-system types.

Error handling flows in two ways. Errors found while parsing the command line propagate from `Context.Create` to
`Program.Main` as `ArgumentException` (arguments) or `InvalidOperationException` (log file, including a log file that
is an input or the output), where they are written to
stderr with exit code 1. Errors found while compiling are written by `CompileCommand` with `Context.WriteError`, so
that `--silent` and `--log` apply to them. Warnings are written with `Context.WriteWarning` and never change the exit
code.

When `--log` is active, `Context` holds an open `StreamWriter` for the duration of the invocation. The `Program.Main`
call site wraps the `Context` in a `using` statement to ensure the file handle is released and buffered content is
flushed on exit.
