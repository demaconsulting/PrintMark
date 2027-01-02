### CompileCommand

![Cli Structure](CliView.svg)

#### Purpose

`CompileCommand` compiles the Markdown files, or the project file, named on the command line into one PDF file with the
PrintMark library. It is the unit between the command line and the library: it checks the inputs, builds the compile
options and the project overrides from the `Context` and the `--creation-date` option or the `SOURCE_DATE_EPOCH`
environment variable, runs the compilation, reports every diagnostic, and writes the PDF file only when there is no
error. It decides nothing about the appearance of the document; that is the library's work, and nothing about which
files it may touch; that is the two file scopes of the `Context`: the content scope, which holds the link mode and the
roots that the user chose, and the trusted host scope for the files that the user chose for the run (the theme, the root
project file, the output, the output folder, the log file, and the results file), which those options do not confine
(the one deliberate relaxation of confinement; a document cannot name a host input). It also decides nothing about the
content of a project, its parts, or its theme layers: the library loads and layers them, and this unit only names the
files and passes the command-line values as the highest level.

#### Data Model

`CompileCommand` holds no state. The class is `internal static`.

**SourceDateEpochVariable**: `string` constant — `SOURCE_DATE_EPOCH`, the name of the environment variable that fixes
the creation date of the PDF file, as defined by the Reproducible Builds project.

**CompileFunction**: `delegate byte[] (IReadOnlyList<MarkdownSource>, CompileOptions, out CompileResult)` — the seam
through which `Run(Context, CompileFunction)` compiles; tests replace the library with it to verify the handling of an
error diagnostic, which the library reports for no Markdown today.

The unit reads these values of the `Context`: `InputFiles`, `ProjectFiles`, `OutputFile`, `OutputDirectory`, `Title`,
`Author`, `Subject`, `Keywords`, `Language`, `PageSize`, `Justify`, `NumberHeadings`, `PdfA`, `AttachSources`,
`SystemFonts`, `Meta`, `Strict`, and `ThemeFiles`, and its `Files` (content) and `Host` scopes and `IsSameFile`
decision. It writes only through `WriteLine`, `WriteWarning`, and `WriteError`.

#### Key Methods

**Run**: Compiles the input files or the project file of the context into the output file.

- *Parameters*: `Context context` — the command-line values and the output channels; not null.
- *Returns*: `void`.
- *Preconditions*: `context` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: Either the output file is written and its name and number of pages are reported, or at least one
  error was reported through the context and no output file was written.

Steps:

1. Check the two options that choose the output with `CheckOutputOptions`: `--output` together with `--output-dir`, and
   an `--output-dir` that is white space, are errors (`--output and --output-dir cannot be used together ...`,
   `--output-dir requires a folder`) that end the run with nothing read or written (the log is checked against the read
   set when the run ends, and a project run that ends before the load is over keeps an existing file at the log path).
   An `--output-dir` that the file system says is an existing file is an error too
   (`--output-dir '...' must be a folder, but it is a file`, asked of the host scope with `TryFileExists`, never from
   the text of the path). The check needs only the arguments, so it precedes everything else. The hint `PM0054` is
   reported next, with `ReportLiteralOutputHint`: when `--output` matches the field syntax (`{name}` or `{name|filter}`,
   a `[GeneratedRegex]`), a `Diagnostic` of `DiagnosticCodes.OutputLooksLikeTemplate` is made with the severity of the
   command-line override for that code (Warning by default, and never escalated by `--strict`) and written through
   `ReportDiagnostics`; only an Error ends the run (nothing is written). The text of the path makes no decision about
   any file: the path is used as written either way.
2. When the context has a project file (`--project` or a positional YAML file), call `RunProject` (below) and end the
   run; a project takes the whole job and names its own inputs. Otherwise continue with the steps for Markdown files.
3. Check the command line and the environment with `CheckArguments` and `TryGetCreationDate`, before any file is read;
   stop after the first of the two that reports an error (the error is on the console, and in the log, which is written
   when the run ends). `CheckArguments` also asks the context's read set (`Context.FindPreflightConflict`, by file
   identity) whether the output file is a file that the command line names as an input:
   `Error: The output file '{output}' is also an input file named on the command line`. `CheckArguments` refuses
   Markdown files together with `--output-dir`
   (`--output-dir holds the file that the 'output' of a project names, and Markdown files on the command line have no project; use --output <file.pdf> to name the file, or give a project file`):
   Markdown files have no `output` template, and no file name is made from the title.
4. When the context has theme files, is strict (`--strict`), or has `--meta` pairs, call `RunThemedFiles` (below) and
   end the run: the theme layering, the strict mode, and the metadata tree exist only
   in a project, so the files must be loaded as one for those options to take effect (without this step `--strict` and
   `--meta` were silently ignored for
   Markdown files). Plain files without any of the three take the direct path below, where the library reads the front
   matter of the files as the metadata of the document (the same lowest level of metadata as in a project), so that the
   options only add what the files cannot say.
5. Read every input file, in command-line order, with `MarkdownSource.FromFile(context.Files, path)` (UTF-8, through
   the scope, decoded by the library's `TextDecoder`, which reports a file that is not clean text as `PM0055` and a
   converted UTF-16 file as `PM0056`; both are printed with the other diagnostics and `--strict` takes the other path
   of step 4, where the loader reads the files and strict mode makes `PM0055` an error).
   The name of a source is the path as typed, so diagnostics name the file the way the user wrote it.
6. Create a `PrintMarkCompiler` with the options from `CreateOptions` and compile the sources. The compile call goes
   through the `CompileFunction` seam: `Run(Context)` passes the library, and tests pass a function that reports
   diagnostics the library never reports today (an error diagnostic). An `ArgumentException` of the library (for
   example an invalid language tag) is reported as an error, with the `(Parameter '...')` suffix removed from its
   message, and the run ends.
7. Report every diagnostic with `ReportDiagnostics`. When the result is not a success (it has an error diagnostic),
   report that the output file was not written and end the run.
8. Write the bytes with `context.WriteOutputFile(context.Host, ...)` (the output file is a host output; the PDF file is
   staged in a temporary file beside the target and replaces it only when the target is not a file that the run read;
   see *Output writing* below) and report `Wrote {file} ({n} page|pages)`.

**RunProject**: Compiles the project that the context names, a native `printmark.yaml` or a Pandoc defaults file.

- *Parameters*: `Context context`.
- *Returns*: `void`.

Calls `CheckProjectArguments` and `TryGetCreationDate`, stopping after the first that reports an error (the error is on
the console; the files that the project and its themes import are not known, so the log of such a run does not replace
an existing file). Then loads the project with
`PrintMarkProject.Load(context.Host, context.Files, projectFile, overrides)` (the root project file is a host input,
read through the host scope; everything it names is content), where the overrides come from `CreateProjectOverrides`,
calls `Context.MarkReadsComplete` (the load has read every file that a project names), and hands the loaded project to
`CompileLoaded`. The library decides whether the file is native or Pandoc defaults and resolves the paths in it; every
file it names is read through the content scope of the context, so `--file-access` governs it.

**RunThemedFiles**: Compiles Markdown files that need the project machinery: `--theme` files, `--strict`, or `--meta`.

- *Parameters*: `Context context`, `DateTimeOffset? creationDate`.
- *Returns*: `void`.

Loads the input files as a project of one content part with
`PrintMarkProject.LoadFiles(context.Files, inputFiles, overrides)` (the `--theme` files are given to the overrides as
`ThemeSource.FromHostFile(context.Host, path)`, so each is read through the host scope with its assets from its own
folder; a theme that cannot be read is a PM0012 error of the load), so that the theme layering, the strict mode, and the
`--meta` values of the library apply, calls `Context.MarkReadsComplete`, and compiles it with `CompileLoaded`. The
checks of the input files have already been made by `CheckArguments`. There is no project file.

**CompileLoaded**: Compiles a loaded project and writes the PDF file.

- *Parameters*: `Context context`, `PrintMarkProject project`, `string projectName` — names the project in messages,
  `DateTimeOffset? creationDate`.
- *Returns*: `void`.

First takes the output file from the context (taken literally), else from the resolved output path of the project (the
`output` template of the project, expanded and joined to the `--output-dir` folder when one was given, or the project
folder otherwise; with a folder and no `output` the load has a `PM0012` error and no path, which is reported below as a
project with errors). When the project has an error diagnostic (a missing input file, an unusable theme, or, under
strict mode, a finding that strict mode makes an error), reports the diagnostics and
`Error: The project '{name}' has errors and was not compiled`, and ends the run. Otherwise reports an error when no
output file is named. Then compiles the project with a `PrintMarkCompiler` built from `CreateProjectOptions` (the
options carry the read set of the context, so the compilation records the includes, pictures, diagram data, and fonts
that it reads), reports the diagnostics, and, only when the compilation has no error, writes the file with
`Context.WriteOutputFile` as described under *Output writing*. The output is never compared with a list of the files of
the project: the read set, which the load and the compilation filled, is asked at the moment the output replaces its
target, so an output that is the project file, an input, a theme or a file that a theme extends, a metadata file, an
attachment, an include, a picture, diagram data, or a font is refused
(`Error: '{output}' was not written because it is a file that the run read`) and left as it was. An `ArgumentException`
of the library is reported as in `Run`.

**CheckProjectArguments**: Checks the project arguments of the context.

- *Parameters*: `Context context`; `out string projectFile` — the first project file.
- *Returns*: `bool` — `true` when the project can be loaded; otherwise at least one error was reported.

Reports an error when more than one project file is given ("Only one project file can be given"), when Markdown files
are given next to it ("Markdown files cannot be listed next to a project file; list them in the project"), when the host
scope refuses the path, and when the project file does not exist (both questions are put to `context.Host`) ("Project
file '{file}' was not found"); every problem is reported, so one run shows all of them.

**CreateProjectOverrides**: Builds the `ProjectOverrides` of the library from the context.

- *Parameters*: `Context context`.
- *Returns*: `ProjectOverrides` — the highest level of the metadata and of the settings of a project.

Builds the metadata map from the `--meta` pairs in order (the last of a repeated key wins), then sets `subject`,
`language`, and (joined with `, `) `keywords` from their options, so that the specific options beat `--meta` for the
same key; passes `Title` and `Author` (which the library lets beat the metadata map), the output file (used literally,
with no fields expanded) or the output folder (`OutputDirectory`, which the library joins to the expanded name; the
context never holds both, because `Run` refuses that), the theme files (each as a `ThemeSource.FromHostFile` source of
`Themes`), the base of Pandoc paths (`DefaultsFileBase`, as the context holds it, so an option that was not given leaves
the choice to the defaults file), `Strict` only when the flag was given (`null` leaves the decision to the project), and
`SeverityOverrides` (the map of the `--severity` options, which the library layers above the `severity` key of the
project file; they are the host's choice, so they may lower a code, also one that `--strict` raised, while the key of
the file can only raise a code, see *ProjectLoader Design*).

`CreateOptions`, the compile options of Markdown files that need no project, also sets `SeverityOverrides`, so the
override reaches plain files without forcing them through a project. `CreateProjectOptions` does not: the overrides of a
project are remembered by the loaded project, which applies them to its compilation. Either way the diagnostics the
command reports, the exit code, and whether the file is written follow the final severities: an override that raises a
finding to an error gives the `was not written because the compilation failed` (or `has errors and was not compiled`)
message and exit code 1; one that lowers a finding that `--strict` made an error lets the run succeed and write the
file.

The precedence of a metadata value, highest first: for `title` and `author`, the option (`--title`, `--author`), then
`--meta`, then the project and its metadata files, then the front matter of the Markdown files; for `subject`,
`language`, and `keywords`, the option (`--subject`, `--language`, `--keywords`, the entries of repeated `--keywords`
options being joined), then `--meta`, then the same lower levels; for every other key, `--meta`, with the last of a
repeated key winning, then the lower levels. A repeated `--title`, `--author`, `--subject`, or `--language` is decided
by the parser of the context (the last one wins).

A key with a list index (`revisions.1.version`, `approver.0.name`) is passed on in the same way, in command-line order:
the tool does not decide what an index means. The library sets an item, appends an item (the index equals the length
of the list), creates a list (index 0 where the key has none), sets a numeric key that a map already has as that key, or
ignores the value and reports the warning PM0037,
which `ReportDiagnostics` writes like any other diagnostic (to the error channel, with no file name for Markdown
files, which have no project file) and which strict mode makes an error.

**CheckOutputOptions**: Checks the two options that choose the output.

- *Parameters*: `Context context`.
- *Returns*: `bool` — `true` when the options can be used; otherwise one error was reported.

`--output` is the exact file (no field is expanded) and `--output-dir` the folder of the file that the project names, so
a command line that gives both is an error, and so is a folder that is empty or white space. The check reads no file and
runs first in `Run`, so nothing is created or written after it fails.

**CheckArguments**: Checks the input files and the output file of the context.

- *Parameters*: `Context context` — the context to check.
- *Returns*: `bool` — `true` when the compilation can start; otherwise at least one error was reported.

Reports an error when there are no input files (the message names the usage
`printmark <input.md>... --output <file.pdf>`), when an output folder is given (Markdown files have no project, so no
`output` template to name a file in the folder; the message points to `--output` and to a project file), or when no
output file is given. Then asks the scope with `TryFileExists` about every input file and reports one error for every
input that does not exist, and one error with the reason of the scope for every input that the scope refuses (a link
that the mode does not allow, a path outside the roots), so that one run shows all of them. For the files that exist, it
asks whether two names are the same file with `Context.IsSameFile`: a file listed a second time is an error (it would
repeat its content). Then asks the context's read set, with `Context.FindPreflightConflict`, whether the output file is
a file that the command line names as an input: that is an error (the output would replace the source) before anything
is read. The comparison is by the file identity that the scope reports, so it follows every link on the path of both
names and recognizes hard links, and it is the one that `Context` uses for the log file. For a project with an output
folder there is no output file yet at this point; the file that the name resolves to is compared with the read set when
it is written, once the project has worked out the name.

**TryGetCreationDate**: Reads the creation date: `--creation-date` of the context, else `SOURCE_DATE_EPOCH`.

- *Parameters*: `Context context` — for the date option and for error output; `out DateTimeOffset? creationDate`.
- *Returns*: `bool` — `false` when the variable is set to something that is not a date; an error was reported.

An unset, empty, or white-space variable asks for nothing: the result is `true` and the date is the `--creation-date` of
the context, or `null` when there is none, so the file carries no date. Otherwise the trimmed value must be decimal
digits only (`NumberStyles.None`: no sign, fraction, exponent, or inner space; leading zeros are fine) and not greater
than 253402300799, the Unix time of 9999-12-31T23:59:59Z, which is the last second that `DateTimeOffset` can represent;
the date is `--creation-date` when given, else that Unix time in UTC. The variable is checked even when the option wins,
so a bad environment is never hidden. Any other value reports `SOURCE_DATE_EPOCH must be a whole number of seconds since
1970-01-01, from 0 to 253402300799, not '{value}'`. The modification date and the document identifier need no
reading: `CreateOptions` and `CreateProjectOptions` copy `ModificationDate` and `DocumentId` from the context, which
checked them when the command line was parsed.

**Output writing**: Writes the PDF file without ever exposing a partial file and without replacing a file that the run
read.

- *Postconditions*: Either the output file holds exactly the bytes of the PDF file or, when it was refused or an
  exception propagated, the output file is as it was before and no temporary file remains.

The unit calls `context.WriteOutputFile(context.Host, outputFile, pdf)` for the `--output` file and for the file that
the project resolved inside the `--output-dir` folder (the folder is chosen by the invoker, like the output file, so the
roots of the content do not apply, and a path that leaves it is not possible: the project refuses a name with `..`), and
`context.WriteOutputFile(context.Files, ...)` for the output that a project names without a folder (content). The
context stages the bytes in a temporary file beside the target (FileScope creates the missing folders, names the
temporary file by a stable pattern, and, for the content scope in the `within` and `block` modes, refuses a path outside
the roots before it creates anything; the host scope has no roots), compares the target with the files that the run read
(by file identity), and replaces the target in one step only when it is not one of them. Through the host scope it
replaces a symbolic link or hard link at the output path as a name instead of writing through it; through the content
scope the mode decides: `follow` replaces the name, `block` refuses a link (`LinkRefused`), `within` writes through a
symbolic link to a file under a folder root (the link stays, and the temporary file is made beside that file; a link to
a file outside the roots is refused), both contained modes refuse a hard-linked name (`HardLinkRefused`) and the file of
a file root (`Denied`), and a file name that is too long or not valid is refused (`TooLong`, `InvalidName`) in every
mode; the read-set comparison follows links by file identity, so a link to a file that the run read is refused before
anything is written. The refusals of FileScope are exceptions that propagate as expected errors. If the target is a file
that the run read, the temporary file is removed, the target is untouched, and the unit reports
`Error: '{output}' was not written because it is a file that the run read` (exit code 1, no "Wrote" line). If the write
fails (a full disk, no permission, an output path that is an existing folder), the temporary file is removed and the
exception propagates. The output file is reached only by the final replacement, so a failed compilation, a refused
output, or a failed write never touches an existing file. The unit has no writer of its own.

**CreateOptions**: Builds the `CompileOptions` from the context.

- *Parameters*: `Context context`, `DateTimeOffset? creationDate`.
- *Returns*: `CompileOptions` — the title, author, subject, keywords, language, page size, justification, heading
  numbering, PDF/A level, attach-sources choice, creation date, modification date, document identifier, and the content
  resolver (`Resources`, the file scope of
  the context, through which pictures, the files that they name, and theme fonts and images are read). Each of the page
  size, justification, heading numbering, PDF/A level, and attach-sources choice is passed as the context holds it: an
  option that the user did not give stays `null`, so the project and the theme decide, and one that was given beats
  both. A language that the user did not give keeps the default of `CompileOptions`; the tool has no default of its own.
  `UseSystemFonts` is the system-fonts switch of the context (off unless `--system-fonts` was given). The options of a
  loaded project (`CreateProjectOptions`, also used for Markdown files that go through a project because of `--strict`,
  `--theme`, or `--meta`) carry the same switch, so the option reaches the compiler in every way a document is compiled;
  it is an option of the compiler and not of `ProjectOverrides`, because it needs no help at load time.: Writes each
  diagnostic to the context.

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
writing the output file: a missing input or output, a missing or repeated input file, an ambiguous or incomplete project
command line (two project files, Markdown files next to a project, a project that does not exist, no output, an output
that is a file that the command line names), an `--output-dir` that is an existing file, a project with an error
diagnostic (including every warning under `--strict`), a missing theme file, a bad `SOURCE_DATE_EPOCH`, an option value
that the library rejects, and a compilation with an error diagnostic. The exit code of the program is then 1, whether or
not `--silent` hides the message, and the message is in the log file when `--log` is given. Warnings are written with
`Context.WriteWarning` and do not change the exit code, unless `--strict` makes the library report them as errors.
Strict mode (owner decision D4) makes errors of the findings of the load of the project and of the references of the
Markdown files: a link or anchor that has no target, the warnings about the project, metadata, and theme files, and a
PDF/A finding (a missing field, `PM0015`, is a warning in strict mode and never an error; the one exception is a field
of the output file name template that has no value, which the library refuses with an error in every mode, so that
nothing is written or replaced); it also makes errors of the pictures that cannot be used (`PM0019`, `PM0024`, and
`PM0025`: a figure or a page-layer image such as a cover logo that is missing, unreadable, or damaged), which the
library reports while the pages are laid out; the other warnings that arise while the pages are laid out stay warnings.
It is applied when a project is loaded, and Markdown files with `--strict` are loaded as a project of one part for that
reason (step 3 of *Run*), so the flag has the same effect with and without a project file. `--severity` sets the level
of single codes and beats `--strict` for the code it names, in both directions; it does not force plain files through a
project (its compile options carry it, see `CreateOptions`). The `severity` key of a project file is content and can
only raise a code: it cannot lower one below the level that the code has, with or without `--strict` (the library keeps
the note `PM0057` for the refused entry), which only `--severity` can do. File-system exceptions while reading an input
file, creating the folder, or writing or replacing the output (`IOException`, `UnauthorizedAccessException` for a path
that the scope refuses, or `ArgumentException` for a malformed path) propagate to `Program.Main`, which reports them as
one `Error:` line with exit code 1; the scope has removed its temporary file and left an existing output file untouched
by then. An unexpected exception of the library is not caught.

**Determinism**: the unit adds no clock, machine, or random value (the temporary file name is random but never part of
the output), so the same inputs and options (`--creation-date`, `--modification-date`, `--document-id`, and
`SOURCE_DATE_EPOCH`) give byte-identical files on the same .NET runtime; the compressed streams of another runtime may
differ while the decoded content is the same (the tool does not turn the compression off).

#### Dependencies

- **PrintMarkLibrary** — `PrintMarkCompiler`, `PrintMarkProject` (`Load` and `LoadFiles`), `ThemeSource.FromHostFile`,
  `ProjectOverrides` and `CompileOptions` (with their `ReadLog`), `CompileResult`, `MarkdownSource`, `Diagnostic`, and
  `DiagnosticSeverity`; the only code that turns Markdown or a project into a PDF file.
- **Context** — the input values, the output channels, the file scopes (`Files` and `Host`), the read set (`Reads`),
  `IsSameFile`, `FindPreflightConflict`, `MarkReadsComplete`, and `WriteOutputFile`, which stages and commits the PDF
  file.
- **FileScope** (Shared Package) — `Scope.TryFileExists`, and (through the library) `Scope.ReadAllText`;
  the project file is read through the host scope of the context and everything it names through the content scope.
- **HelpCommand** — `ToolName` for the usage message.
- **.NET BCL** — `Environment` and `DateTimeOffset`.

#### Callers

- **Program** — `Program.Run` calls `CompileCommand.Run` when no version, help, or validation action is requested, for
  Markdown files and for a project file.
- **Validation** — the two compile self-tests call `CompileCommand.Run` with a context of their own.
