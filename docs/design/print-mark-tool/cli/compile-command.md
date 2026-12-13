### CompileCommand

![Cli Structure](CliView.svg)

#### Purpose

`CompileCommand` compiles the Markdown files named on the command line into one PDF file with the PrintMark library. It
is the unit between the command line and the library: it checks the inputs, builds the compile options from the
`Context` and the `SOURCE_DATE_EPOCH` environment variable, runs the compilation, reports every diagnostic, and writes
the PDF file only when there is no error. It decides nothing about the appearance of the document; that is the
library's work.

#### Data Model

`CompileCommand` holds no state. The class is `internal static`.

**SourceDateEpochVariable**: `string` constant — `SOURCE_DATE_EPOCH`, the name of the environment variable that fixes
the creation date of the PDF file, as defined by the Reproducible Builds project.

The unit reads these values of the `Context`: `InputFiles`, `OutputFile`, `Title`, `Author`, `Subject`, `Keywords`,
`Language`, `PageSize`, `Justify`, and `NumberHeadings`. It writes only through `WriteLine`, `WriteWarning`, and
`WriteError`.

#### Key Methods

**Run**: Compiles the input files of the context into the output file of the context.

- *Parameters*: `Context context` — the command-line values and the output channels; not null.
- *Returns*: `void`.
- *Preconditions*: `context` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: Either the output file is written and its name and number of pages are reported, or at least one
  error was reported through the context and no output file was written.

Steps:

1. Check the command line and the environment with `CheckArguments` and `TryGetCreationDate`, before any file is read;
   stop after the first of the two that reports an error.
2. Read every input file, in command-line order, with `MarkdownSource.FromFile` (UTF-8). The name of a source is the
   path as typed, so diagnostics name the file the way the user wrote it.
3. Create a `PrintMarkCompiler` with the options from `CreateOptions` and compile the sources. An
   `ArgumentException` of the library (for example an invalid language tag) is reported as an error, with the
   `(Parameter '...')` suffix removed from its message, and the run ends.
4. Report every diagnostic with `ReportDiagnostics`. When the result is not a success (it has an error diagnostic),
   report that the output file was not written and end the run.
5. Create the folder of the output file with `PathHelpers.CreateParentDirectory`, write the bytes with
   `File.WriteAllBytes`, and report `Wrote {file} ({n} page|pages)`.

**CheckArguments**: Checks the input files and the output file of the context.

- *Parameters*: `Context context` — the context to check.
- *Returns*: `bool` — `true` when the compilation can start; otherwise at least one error was reported.

Reports an error when there are no input files (the message names the usage `printmark <input.md>... --output
<file.pdf>`) or no output file. Then reports one error for every input file that does not exist, so that one run shows
all of them. For the files that exist, it compares full paths: a file listed a second time is an error (it would
repeat its content), and an input that is the same file as the output is an error (the output would replace the
source). The comparison is ordinal on the full path, which is the same on every platform; a path that differs from
the output path only in letter case on a case-insensitive volume is not recognized.

**TryGetCreationDate**: Reads the creation date from `SOURCE_DATE_EPOCH`.

- *Parameters*: `Context context` — for error output; `out DateTimeOffset? creationDate`.
- *Returns*: `bool` — `false` when the variable is set to something that is not a date; an error was reported.

An unset, empty, or white-space variable asks for nothing: the result is `true` and the date is `null`, so the file
carries no date. Otherwise the trimmed value must be digits only (no sign), a whole number of seconds that
`DateTimeOffset` can represent; the date is that Unix time in UTC. Any other value reports `SOURCE_DATE_EPOCH must be
a whole number of seconds since 1970-01-01, not '{value}'`.

**CreateOptions**: Builds the `CompileOptions` from the context.

- *Parameters*: `Context context`, `DateTimeOffset? creationDate`.
- *Returns*: `CompileOptions` — the title, author, subject, keywords, language, page size, justification, heading
  numbering, and creation date. A language that the user did not give keeps the default of `CompileOptions`; the
  tool has no default of its own.

**ReportDiagnostics**: Writes each diagnostic to the context.

- *Parameters*: `Context context`, `IReadOnlyList<Diagnostic> diagnostics`.
- *Returns*: `void`.

Each diagnostic becomes the line `{Severity}: {location}{Code}: {Message}`, where the location is `file:line: `,
`file: `, or nothing, in that order of availability, so that editors and build logs can link to it. A diagnostic of
severity error goes to `Context.WriteError`, a warning to `Context.WriteWarning`, and a note (info) to
`Context.WriteLine`.

**RemoveParameterName**: Removes the ` (Parameter '...')` suffix that the runtime adds to the message of an
argument exception, because the message is for a user of the command line.

#### Error Handling

Everything that a user can correct is reported through the context with `Context.WriteError` and ends the run without
writing the output file: a missing input or output, a missing, repeated, or overwritten input file, a bad
`SOURCE_DATE_EPOCH`, an option value that the library rejects, and a compilation with an error diagnostic. The exit
code of the program is then 1, whether or not `--silent` hides the message, and the message is in the log file when
`--log` is given. Warnings are written with `Context.WriteWarning` and do not change the exit code. File-system
exceptions while reading an input file, creating the folder, or writing the output (`IOException`,
`UnauthorizedAccessException`, `NotSupportedException`, or `ArgumentException` for a malformed path) propagate to
`Program.Main`, which reports them as one `Error:` line with exit code 1. An unexpected exception of the library is not
caught.

#### Dependencies

- **PrintMarkLibrary** — `PrintMarkCompiler`, `CompileOptions`, `CompileResult`, `MarkdownSource`, `Diagnostic`, and
  `DiagnosticSeverity`; the only code that turns Markdown into a PDF file.
- **Context** — the input values, and the output channels.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the output file.
- **HelpCommand** — `ToolName` for the usage message.
- **.NET BCL** — `File`, `Path`, `Environment`, and `DateTimeOffset`.

#### Callers

- **Program** — `Program.Run` calls `CompileCommand.Run` when no version, help, or validation action is requested.
- **Validation** — the two compile self-tests call `CompileCommand.Run` with a context of their own.
