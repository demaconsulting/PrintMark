## Program

![PrintMarkTool Structure](PrintMarkToolView.svg)

### Purpose

`Program` is the entry point and execution orchestrator for the PrintMark tool. Its single responsibility is to hand
the `help` command to `HelpCommand`, otherwise create a `Context` from the command-line arguments, dispatch to the
appropriate handler based on the parsed flags (compiling Markdown files or a project file by default), and return the
exit code. It never looks at what the arguments name: whether the compile command compiles Markdown files or a project
is decided from the parsed `Context`.

### Data Model

**Version**: `string` (static property) — The tool version read from `AssemblyInformationalVersionAttribute` on every
access, falling back to `AssemblyVersion`, then `"0.0.0"`. No caching is applied; callers that need the value more than
once should store it locally.

### Key Methods

**Main**: Entry point for the tool process.

- *Parameters*: `string[] args` — command-line arguments from the host environment.
- *Returns*: `int` — exit code; 0 for success, 1 for any failure that the tool reports (including a failed `help`
  command, whose exit code `HelpCommand` already maps to 1); see *Command-Line Interface* in the system design for the
  one statement of the rule.
- *Preconditions*: None.
- *Postconditions*: Exit code reflects whether any errors were reported during execution.

Calls `Execute(args, Run)`.

**Execute**: Runs the tool with a given action in place of `Run`, and reports failures; the seam that lets tests raise
every kind of failure through the entry point.

- *Parameters*: `string[] args`; `Action<Context> run` — the action that runs the program logic on the context.
- *Returns*: `int` — as `Main`.

First calls `HelpCommand.Default.TryRun(args, out exitCode)`. The `help` command is not an option, so `Context.Create`
would reject it; when the help command answers, `Execute` returns its exit code. Otherwise creates a `Context` using
`Context.Create(args)`, calls `run(context)`, and returns `context.ExitCode`. Catches any exception for which
`IsExpectedError` returns true — writes `"Error: {message}"` to stderr and returns 1. Catches any other `Exception` —
writes `"Unexpected error: {message}"` to stderr and re-throws so the runtime can record it.

**IsExpectedError**: Classifies an exception that reached `Execute`; private.

- *Parameters*: `Exception ex` — the exception; not null.
- *Returns*: `bool` — true for `ArgumentException`, `InvalidOperationException`, `IOException` (and its subclasses, such
  as `FileNotFoundException`), `UnauthorizedAccessException`, `NotSupportedException` (an unsupported path format),
  `FormatException`, and `InvalidDataException`; false otherwise.
- *Preconditions*: None.
- *Postconditions*: None; the method has no side effects.

The listed failures are caused by what the user supplied (arguments, files, or data), so they are reported as a plain
error rather than as a defect. The tool does not parse JSON, XML, or YAML itself and has no network code: the library
reads project and theme files and reports their problems as diagnostics, which `CompileCommand` writes through the
context, so no parser exception reaches `Execute`. A change that adds such code to the tool adds the exceptions it uses
to this single list.

**Run**: Dispatches execution based on parsed flags.

- *Parameters*: `Context context` — the parsed context.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: Exactly one handler has been called.

Inspects flags in priority order: (1) if `context.Version` is true, calls `context.WriteLine(Version)` and returns;
(2) calls `PrintBanner`; (3) if `context.Help` is true, calls `PrintHelp` and returns; (4) if `context.Validate` is
true, calls `Validation.Run(context)`; (5) otherwise calls `CompileCommand.Run(context)`, which compiles the project
file when the context has one (`--project` or a positional YAML file) and the Markdown files otherwise.

**PrintBanner**: Writes the tool name, version, and copyright line to `context`.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**PrintHelp**: Writes the usage synopsis (the compile usage for Markdown files, the compile usage for a project file,
and `printmark help [topic]`), the table of the compile options (the Markdown and project file arguments, `--project`,
`--output`, `--output-dir`, the document options `--title`, `--author`, `--subject`, `--keywords`, `--language`, and
`--meta`, `--strict`, `--severity`, `--theme`, `--page-size`, `--justify`, `--number-headings`, `--pdfa`,
`--attach-sources`, `--system-fonts`, `--creation-date`, `--modification-date`, and `--document-id`), and the table of
the general options (including the legacy `--result` alias and the `--depth` range 1 to 6) to `context`, with the two
file access lines taken word for word from `FileAccessCommandLine.HelpLines` of FileScope (one format for the whole
table, in a column as wide as the longest usage), and ends with `HelpCommand.Default.Footer`, the pointer to the help
command.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

### Error Handling

`Execute` handles errors at two levels. Expected errors (those for which `IsExpectedError` returns true: argument,
operation, file-system, path-format, and bad-data exceptions) are written to stderr as `"Error: {message}"` and cause
exit code 1 without a stack trace. Unexpected errors (`Exception`) are written to stderr as
`"Unexpected error: {message}"` and re-thrown so the runtime can record them in event logs; the process then ends with
the crash code of the runtime, the one case outside the 0/1 rule. `Run`, `PrintBanner`, and `PrintHelp` do not catch
exceptions; all errors propagate to `Execute`. Problems that `CompileCommand` finds in the command line or in the
compilation are reported through the context and do not reach `Execute`.

### Dependencies

- **HelpCommand** — `Program.Main` offers the arguments to `HelpCommand.Default.TryRun` before the options are parsed,
  and `PrintHelp` writes `HelpCommand.Default.Footer`.
- **Context** — `Program` reads parsed flags from `Context` and calls `Context.WriteLine` and `Context.WriteError` for
  all output.
- **Validation** — `Program.Run` calls `Validation.Run(context)` when the `--validate` flag is set.
- **CompileCommand** — `Program.Run` calls `CompileCommand.Run(context)` when no other action is requested, for Markdown
  files and for a project file alike.
- **FileScope** — `PrintHelp` prints `FileAccessCommandLine.HelpLines`, the help lines of `--file-access` and
  `--allow-root` (see *FileScope*, the Shared Package integration design).

### Callers

N/A - entry point, called by the host environment.
