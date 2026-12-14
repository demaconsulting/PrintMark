### CompileCommand

![Cli Structure](CliView.svg)

#### Purpose

`CompileCommand` compiles the Markdown files named on the command line into one PDF file with the PrintMark library. It
is the unit between the command line and the library: it checks the inputs, builds the compile options from the
`Context` and the `SOURCE_DATE_EPOCH` environment variable, runs the compilation, reports every diagnostic, and writes
the PDF file only when there is no error. It decides nothing about the appearance of the document; that is the
library's work, and nothing about which files it may touch; that is the file scope of the `Context`, which holds the
link mode and the roots that the user chose.

#### Data Model

`CompileCommand` holds no state. The class is `internal static`.

**SourceDateEpochVariable**: `string` constant — `SOURCE_DATE_EPOCH`, the name of the environment variable that fixes
the creation date of the PDF file, as defined by the Reproducible Builds project.

**CompileFunction**: `delegate byte[] (IReadOnlyList<MarkdownSource>, CompileOptions, out CompileResult)` — the seam
through which `Run(Context, CompileFunction)` compiles; tests replace the library with it to verify the handling of an
error diagnostic, which the library reports for no Markdown today.

The unit reads these values of the `Context`: `InputFiles`, `OutputFile`, `Title`, `Author`, `Subject`, `Keywords`,
`Language`, `PageSize`, `Justify`, and `NumberHeadings`, and its `Files` scope and `IsSameFile` decision. It writes only
through `WriteLine`, `WriteWarning`, and `WriteError`.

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
2. Read every input file, in command-line order, with `MarkdownSource.FromFile(context.Files, path)` (UTF-8, through
   the scope). The name of a source is the path as typed, so diagnostics name the file the way the user wrote it.
3. Create a `PrintMarkCompiler` with the options from `CreateOptions` and compile the sources. The compile call goes
   through the `CompileFunction` seam: `Run(Context)` passes the library, and tests pass a function that reports
   diagnostics the library never reports today (an error diagnostic). An `ArgumentException` of the library (for
   example an invalid language tag) is reported as an error, with the `(Parameter '...')` suffix removed from its
   message, and the run ends.
4. Report every diagnostic with `ReportDiagnostics`. When the result is not a success (it has an error diagnostic),
   report that the output file was not written and end the run.
5. Write the bytes with `context.Files.Write` (see *Output writing* below) and report `Wrote {file} ({n} page|pages)`.

**CheckArguments**: Checks the input files and the output file of the context.

- *Parameters*: `Context context` — the context to check.
- *Returns*: `bool` — `true` when the compilation can start; otherwise at least one error was reported.

Reports an error when there are no input files (the message names the usage `printmark <input.md>... --output
<file.pdf>`) or no output file. Then asks the scope with `TryFileExists` about every input file and reports one error
for every input that does not exist, and one error with the reason of the scope for every input that the scope refuses
(a link that the mode does not allow, a path outside the roots), so that one run shows all of them. For the files that
exist, it asks whether two names are the same file with `Context.IsSameFile`: a file listed a second time is an error
(it would repeat its content), and an input that is the same file as the output is an error (the output would replace
the source). The comparison uses the real paths and file identities that the scope reports, so it follows every link on
the path of both names and recognizes hard links, and it is the one that `Context` uses for the log file.

**TryGetCreationDate**: Reads the creation date from `SOURCE_DATE_EPOCH`.

- *Parameters*: `Context context` — for error output; `out DateTimeOffset? creationDate`.
- *Returns*: `bool` — `false` when the variable is set to something that is not a date; an error was reported.

An unset, empty, or white-space variable asks for nothing: the result is `true` and the date is `null`, so the file
carries no date. Otherwise the trimmed value must be decimal digits only (`NumberStyles.None`: no sign, fraction,
exponent, or inner space; leading zeros are fine) and not greater than 253402300799, the Unix time of
9999-12-31T23:59:59Z, which is the last second that `DateTimeOffset` can represent; the date is that Unix time in UTC.
Any other value reports `SOURCE_DATE_EPOCH must be a whole number of seconds since 1970-01-01, from 0 to 253402300799,
not '{value}'`.

**Output writing**: Writes the PDF file without ever exposing a partial file.

- *Postconditions*: Either the output file holds exactly the bytes of the PDF file or, when an exception propagated, the
  output file is as it was before and no temporary file remains.

The unit calls `context.Files.Write(outputFile, stream => stream.Write(pdf))`. FileScope creates the missing folders of
the output file, streams the bytes into a temporary file in the same folder, and replaces the output file in one step
when the callback returns; it replaces a symbolic link or hard link at the output path as a name instead of writing
through it, and in the `within` and `block` modes it refuses a path outside the roots before it creates anything. If
the write fails (a full disk, no permission, an output path that is an existing folder), the temporary file is removed
and the exception propagates. The output file is reached only by the final replacement, so a failed compilation or a
failed write never touches an existing file. The unit has no writer of its own.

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
exceptions while reading an input file, creating the folder, or writing or replacing the output (`IOException`,
`UnauthorizedAccessException` for a path that the scope refuses, or `ArgumentException` for a malformed path) propagate
to `Program.Main`, which reports them as one `Error:` line with exit code 1; the scope has removed its temporary file
and left an existing output file untouched by then. An unexpected exception of the library is not caught.

**Determinism**: the unit adds no clock, machine, or random value (the temporary file name is random but never part of
the output), so the same inputs, options, and `SOURCE_DATE_EPOCH` give byte-identical files on the same .NET runtime;
the compressed streams of another runtime may differ while the decoded content is the same.

#### Dependencies

- **PrintMarkLibrary** — `PrintMarkCompiler`, `CompileOptions`, `CompileResult`, `MarkdownSource`, `Diagnostic`, and
  `DiagnosticSeverity`; the only code that turns Markdown into a PDF file.
- **Context** — the input values, the output channels, the file scope (`Files`), and `IsSameFile`, which decides whether
  two input names, or an input name and the output name, reach one file.
- **FileScope** (Shared Package) — `Scope.TryFileExists`, `Scope.Write`, and (through the library)
  `Scope.ReadAllText`.
- **HelpCommand** — `ToolName` for the usage message.
- **.NET BCL** — `Environment` and `DateTimeOffset`.

#### Callers

- **Program** — `Program.Run` calls `CompileCommand.Run` when no version, help, or validation action is requested.
- **Validation** — the two compile self-tests call `CompileCommand.Run` with a context of their own.
