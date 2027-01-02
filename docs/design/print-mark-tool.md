# PrintMarkTool System Design

This document provides the system-level design for PrintMarkTool, the `DemaConsulting.PrintMark.Tool` package that
installs the `printmark` command, which compiles Markdown files into one print-ready, tagged PDF file.

![PrintMarkTool Structure](PrintMarkToolView.svg)

## Architecture

PrintMarkTool is a command-line application built on .NET. It is one system with one top-level unit (`Program`), two
subsystems (`Cli` and `SelfTest`), and three dependencies that the SysML2 model lists as parts of the system:

| Item | Kind | Responsibility |
| --- | --- | --- |
| `Program` | unit | Entry point: answers the `help` command, creates the `Context`, dispatches, returns the exit code |
| `Cli` | subsystem | The command-line interface: `Context`, `HelpCommand`, and `CompileCommand` |
| `Context` | unit of `Cli` | Parses the arguments, owns the file scope, the output channels, and the exit code |
| `HelpCommand` | unit of `Cli` | Answers `printmark help` from the help cards of the library and of the tool |
| `CompileCommand` | unit of `Cli` | Compiles the inputs or the project with the library and writes the PDF file |
| `SelfTest` | subsystem | The self-validation that `--validate` runs: `Validation` |
| `FileScope` | Shared Package | The scope of every file access: link policy, roots, atomic writes, identity |
| `HelpCards` | OTS item | Loads and serves the help cards of the library and of the tool for the `help` command |
| `TestResults` | OTS item | Collects the self-validation results and writes TRX or JUnit XML |

`Program` is the entry point. It first offers the arguments to `HelpCommand`, which answers the `help` command from the
built-in help cards (`HelpCards`). Otherwise it creates a `Context` from the `Cli` subsystem, dispatches to one action
(version, help, self-validation, or compilation), and returns the exit code from `Context`. The compilation is the main
action: `CompileCommand` reads the input files, calls the public API of PrintMarkLibrary, reports the diagnostics
through the `Context`, and writes the PDF file. `Validation` calls `Program.Run` and `CompileCommand.Run` to exercise
the tool during self-testing and records the outcomes with `TestResults`.

Every file access of the tool goes through one of two FileScope scopes, which the `Context` creates (see *FileScope*,
the Shared Package integration design). The **content scope** (`Context.Files`) is built from the command line
(`--file-access` and `--allow-root`) and reads everything that a document names: `CompileCommand` reads the Markdown
inputs with it, and the library reads the files of a project, the attachments, the pictures, and the files that pictures
name through it. The **host scope** (`Context.Host`) is a trusted scope with the same base folder that the options do
not confine, and it reads and writes what the person who runs the tool chose: `CompileCommand` reads the `--theme` files
(with the fonts and images next to them) and the root project file and writes the `--output` file and the file in the
`--output-dir` folder with it, `Context`
opens the log file with it, `Validation` writes the results file with it, and `Context` decides with it whether two file
names reach one file, so that no output, log, or results file replaces an input. This split is the one deliberate
relaxation of confinement: the invoker, not the content of a document, chooses these files, so a document cannot reach
them, a theme can read only the folder of its own file (a path that leaves it is refused), and the content scope is not
changed. `Validation` also creates its scratch folders with its `ScratchDirectory`. The tool has no file access of its
own: the banned-API list of FileScope makes the build fail when a unit uses a `System.IO` file API that bypasses the
scope, and the library, which receives the content scope as the content resolver of the compile
(`CompileOptions.Resources`), has none either: a diagram is drawn to vector graphics in memory, under every scope that
the tool made (`--file-access follow`, `within`, `block`, or `--allow-root`), and the files that a picture names are
read through that scope and judged by its roots and links (see *PrintMarkLibrary System Design*, *Dependencies*, and the
*Compiler* unit design).

The tool contains no PDF, Markdown, project, or layout code of its own. Everything that the document looks like and
everything that a project says is decided by PrintMarkLibrary; the tool only turns command-line arguments into library
options and project overrides and library diagnostics into messages.

## External Interfaces

**Command-Line Interface**: The primary input interface for tool invocation.

- *Type*: CLI.
- *Role*: Consumer (the host environment invokes the system with command-line arguments).
- *Contract*: Accepts the `help` command as the first argument (see Help Command below), or any number of Markdown input
  files, or one project (a native `printmark.yaml` or a Pandoc defaults file, given with `--project <file>` or as an
  argument that ends with `.yaml` or `.yml`), followed or preceded by `-o`/`--output <file>` or `--output-dir <folder>`
  (the folder of the file that the project names, so it needs a project that sets `output`; not both) and the options
  `--title <text>`, `--author <text>`,
  `--subject <text>`, `--keywords <list>`, `--language <tag>`, `--meta <key=value>` (repeatable), `--theme <file>`
  (repeatable), `--page-size letter|a4`, `--justify`, `--number-headings`, `--pdfa none|a3a|a3b|a3u`,
  `--attach-sources`, `--system-fonts`, `--strict`, and `--pandoc-base working|defaults-file` (the folder that the
  relative paths of a Pandoc defaults file are relative to; the default is the file's `x-printmark: {base: ...}`, else
  the working folder); and the general options `-v`/`--version`, `-?`/`-h`/`--help`, `--silent`, `--validate`,
  `--results <file>`, `--result <file>` (legacy alias for `--results`), `--depth <n>`, and `--log <file>`; and the file
  access options `--file-access follow|within|block` (default `follow`) and `--allow-root <folder or file>` (repeatable;
  implies `within`), which are the shared command-line contract of FileScope, parsed and worded by its
  `FileAccessCommandLine`. An argument that does not start with a dash and
  does not end with `.yaml` or `.yml` is an input file. *Exit codes*: 0 for success and 1 for every expected failure (an
  argument error, a failed compilation, a failed self-validation, a file that cannot be written, and a `help` command
  that fails); this is the one statement of the rule, which every other document refers to. The one exception is an
  unexpected defect, a failure that the input did not cause, which is re-thrown and ends the process with the crash code
  of the runtime, so that it stays visible as a defect. *Custom properties* (issue #125): the tool has no option of its
  own for them in this release; `--meta custom-properties.values.NAME=text` (and `.namespace`, `.prefix`, and `.info`)
  sets them through the layered metadata, above the front matter (a value that the command line sets is a host-level
  value), and a name that contains a dot can only be written in YAML or through the library. A fact that is not valid
  is a `PM0059` error at its file and line, and `--severity PM0059=warning` lowers it like any other code.
- *Constraints*: Unknown arguments cause exit code 1 and an error message on stderr. A run without input files or a
  project is an error, and so is a run that mixes Markdown files and a project; a run without an output file is an error
  unless the project names one; a `--log` file that is an input file or the output file is an error too (it is checked
  when the log file is opened, so nothing is replaced; with a project the log file is opened after the project is loaded
  and is also compared with the project file and every file that the project names). `--strict` (or `strict: true` in a
  project) makes an unresolved link or anchor of the Markdown files, a picture or page-layer image that is missing or
  cannot be read, and the warnings found while a project or theme is loaded errors, for plain Markdown files as well as
  for a project; any other warning found while the pages are laid out stays a warning. A theme file that cannot be read
  or is not valid is an error, and an unknown key in a theme is a warning (an error with `--strict`). A mistake in
  `--file-access` or `--allow-root` (an unknown mode, a value of the earlier tool, `--allow-root` with `follow`, or a
  root that is not an existing regular file or folder, each with the message of FileScope) is an argument error, found
  before any input is read. *Error reporting and `--silent`/`--log`*: argument errors, and a log file that cannot be
  opened, are found while the `Context` is being created, before `--silent` and `--log` take effect, so they are always
  printed to stderr and never logged. Every error found after that is reported through `Context.WriteError`: `--silent`
  hides it from the console, `--log` records it, and the exit code is 1 either way. An exception that escapes to
  `Program.Main` is printed to stderr like an argument error.

**Markdown Files and Project Files** (inbound): the input files named on the command line.

- *Type*: Files.
- *Role*: Consumer.
- *Contract*: UTF-8 Markdown text, joined in the order of the command line into one document, or a project file that
  lists the files (see the user guide). With a project, the options of the command line win over the project.
- *Constraints*: Every file must exist; a file listed twice, or equal to the output file or to the project file, is an
  error. Two names are the same file when their real paths are equal (FileScope resolves every link on the path, in the
  file name and in every folder, and the spelling that the file system stores, so names that differ only in letter case
  on a file system that ignores case are equal too), or when both exist and have the same file identity (two hard links
  of one file). The log file and the results file must not be an input file, the project file, or a theme file either
  (opening or writing them would replace it), and the results file must not be the output file or the log file. The link
  mode of the run decides which paths may be read or written: `follow` (the default) uses any link, `within` only links
  whose target is inside an allowed root, and `block` no link; a path of the content that the scope refuses (an input,
  or a file that a project names) is reported as an error and nothing is written. The theme files, the project file, the
  PDF file, the log file, and the results file are host inputs and outputs that the link mode and the roots do not apply
  to. Markdown has no syntax errors, so a file is never rejected for its content: constructs that cannot be rendered are
  replaced by readable text and reported as warnings.

**PDF File** (outbound): the output file named with `--output`, or the file that the project names inside the folder of
`--output-dir`.

- *Type*: File.
- *Role*: Provider.
- *Contract*: A tagged PDF file written by PrintMarkLibrary. The folder of the file is created when it does not
  exist. The file is written only when the compilation has no error, so a failed run leaves no new file and never
  replaces an input file. The file scope writes the bytes to a temporary file in the folder of the output file, and
  that file replaces the output file only after the last byte was written; when the compilation or the write fails, an
  output file that existed before is left untouched and the temporary file is removed. A link or hard link at the output
  path that the user chose is replaced as a name and never written through, so the file it points to keeps its content.
  (The `output` that a project names is content and is written through the content scope, which decides a link by its
  mode: see *Context*.) A reader of the folder
  therefore never sees a half-written file.
- *Constraints*: The path must be writable (it is a host output, so `--file-access` and `--allow-root` do not apply to
  it); a folder that cannot be created, a file that cannot be written or replaced (for example a path that is an
  existing folder), or a path that the scope refuses, is reported as an `Error:` with exit code 1.

**SOURCE_DATE_EPOCH** (inbound): the environment variable of the Reproducible Builds project.

- *Type*: Environment variable.
- *Role*: Consumer.
- *Contract*: A whole number of seconds since 1970-01-01T00:00:00Z, written as decimal digits only (no sign,
  fraction, exponent, or separator; leading zeros and surrounding white space are accepted), from 0 to
  253402300799 (9999-12-31T23:59:59Z, the last second that `DateTimeOffset` can represent). When it is set, the
  creation date of the PDF file is that instant, unless `--creation-date` is given, which wins. When it is not set,
  empty, or only white space, the file carries no creation date (unless `--creation-date` gives one). The tool
  adds no clock, machine, or random value of its own, so compiling the same files with the
  same options and the same variable twice on the same .NET runtime gives byte-identical files. Another runtime may
  compress the same content to other bytes, so across runtimes the files hold the same decoded content but are not
  necessarily byte-identical (they are with the library option `CompressStreams` `false`, which the tool does not
  expose).
- *Constraints*: Any other value is an error (exit code 1) that names the variable, the range, and the value, and
  nothing is written; this holds even when `--creation-date` is given, so a bad environment is never hidden.

**Determinism options** (`--creation-date`, `--modification-date`, `--document-id`): the command-line values that fix
the dates and the first part of the file identifier.

- *Type*: CLI.
- *Role*: Provider.
- *Contract*: A date is `yyyy-MM-ddTHH:mm:ssZ`, `yyyy-MM-ddTHH:mm:ss±hh:mm` (the offset is kept), or `yyyy-MM-dd`
  (midnight UTC), to the whole second; the identifier is exactly 32 hexadecimal digits in either case. A repeated option
  keeps the last value. The values reach the library as `CompileOptions.CreationDate`, `ModificationDate`, and
  `DocumentId`, for Markdown files and for a project alike; the creation date is `--creation-date`, else
  `SOURCE_DATE_EPOCH`, else none. A project file has no key for them: they belong to one build.
- *Constraints*: A value that is not one of those forms (a time without an offset, a fraction of a second, a date that
  does not exist, a missing value) is an `Error:` with exit code 1 before any file is read, and nothing is written.

**Help Command**: Built-in help, answered from the help cards of the library and the help cards embedded in the tool
assembly.

- *Type*: CLI.
- *Role*: Provider.
- *Contract*: `printmark help` prints the topic index (the topics of the library about the files that a user writes,
  then the topics of the tool) and `printmark help <topic>` prints a topic card with its examples; a library topic that
  the tool controls is printed with the command line of the tool added; HelpCards adds `--search <words>`,
  `--example <name>`, and `--json`. Follows the exit code rule above: 0 for success and 1 for a wrong help argument, an
  unknown topic, or a defective card catalog (the tool maps the defaults of HelpCards, 2 and 70, to 1 with
  `HelpCliOptions.ExitCodes`).
- *Constraints*: `help` must be the first argument. It is answered before the options are parsed, so `--silent` and
  `--log` do not apply and no banner is printed. Errors of the help command are written to standard error.

**Standard Output**: Normal program output written to `Console.Out`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes the version, the banner, the help text, the validation summary, notes of the compilation, and
  the line that reports the file written and its number of pages. Suppressed when `--silent` is active; the log file
  still receives all output.
- *Constraints*: Human-readable text; no machine-parseable format contract.

**Standard Error**: Warning and error output written to `Console.Error`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes warnings of the compilation in yellow, and error messages in red when a failure occurs. A
  diagnostic is written as `Warning: guide.md:12: PM0002: message` (severity, file, line, stable code, message; an
  error has the same form with `Error:`), with the file and line left out when the diagnostic has none. A warning
  never changes the exit code. Output sent through the context is suppressed when `--silent` is active, but the exit
  code is still set to 1 for an error; argument errors are always written (see *Error reporting* under Command-Line
  Interface).
- *Constraints*: Color output requires a terminal that supports `ConsoleColor`.

**Log File**: Optional persistent output file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--log <file>` is supplied, all `Context.WriteLine`, `Context.WriteWarning`, and
  `Context.WriteError` output is written to the file regardless of `--silent`. The file scope replaces the file at the
  path when the log is opened (a link or hard link at the path is replaced as a name, never written through), and the
  folder is created when it does not exist.
- *Constraints*: The path must be writable; failure to create the folder or open the file raises an
  `InvalidOperationException` and causes exit code 1. A failure to write an entry later (for example a full disk)
  surfaces as an `IOException` from the `Context` method that wrote it, which `Program.Main` reports as an `Error:`
  line with exit code 1: the log is audit evidence, so a lost entry is never ignored silently. Every entry is flushed
  when it is written, so closing the file at the end loses nothing, and a failure while closing is ignored.

**Results File**: Optional self-validation results file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--results <file>` is supplied alongside `--validate`, self-validation results are serialized to
  the file. Extension `.trx` selects MSTest TRX format; `.xml` selects JUnit XML format. The folder of the file is
  created when it does not exist, and the file is written atomically by the file scope.
- *Constraints*: Any other extension causes an error message and exit code 1; no file is written. A folder that
  cannot be created, a file that cannot be written, or a results file that is an input file, the output file, or the
  log file, is reported through `Context.WriteError` as `Failed to write results file: ...` after the self-tests ran,
  and causes exit code 1.

## Dependencies

- **PrintMarkLibrary** (the library system of this repository): compiles the Markdown into the PDF file. The tool uses
  only its public API (`PrintMarkCompiler`, `CompileOptions`, `CompileResult`, `MarkdownSource`, `PrintMarkProject`,
  `ProjectOverrides`, `Diagnostic`, `DiagnosticSeverity`, `PageSize`, and `PdfALevel`); see *System Design* of
  PrintMarkLibrary. The package of the tool carries the library with everything that the library ships with: Markdig,
  SharpYaml, PdfKit, the Fonts packages, and CanvasNet. The tool does not reference them directly, so their design
  and verification are recorded once, for the library.
- **DemaConsulting.FileScope** (Shared Package): gives every file the tool reads or writes the base folder, link mode,
  and roots that the user chose, and provides the atomic output writes, the crash-safe log stream, the real-path and
  file-identity decisions, and the scratch folders (see *FileScope*, the Shared Package integration design).
- **DemaConsulting.TestResults**: provides `TestResults`, `TestResult`, and `TestOutcome` for accumulating
  self-validation results, and `TrxSerializer` and `JUnitSerializer` (`DemaConsulting.TestResults.IO`) for writing
  results files (see *TestResults*, the OTS integration design).
- **DemaConsulting.HelpCards**: loads, validates, and serves the help cards of the library and of the tool for the
  `help` command (see *HelpCards*, the OTS integration design).

The OTS tools that build, test, and document the tool never ship; they are described in *OTS Integration Design*.

## Risk Control Measures

N/A - PrintMarkTool is a document-publishing tool with no safety-critical functionality that requires risk control
measures (IEC 62304 §5.3.3). Its quality measures are that it never replaces a file that the run read, writes no output
after an error, and produces the same bytes for the same inputs on the same runtime.

## Data Flow

1. The host environment starts the tool process and passes command-line arguments to `Program.Main`.
2. `Program.Main` offers the arguments to `HelpCommand.TryRun`. When the first argument is `help`, the help command
   builds the card catalog, writes its answer to the console, and `Program.Main` returns its exit code. Any other
   first argument returns at once without building the catalog.
3. `Program.Main` calls `Context.Create(args)`, which parses the arguments (input files, project files, output file,
   document options, metadata values, theme files, page size, layout flags, PDF/A level, and the general options),
   creates the trusted host scope and the content scope from `--file-access` and `--allow-root` (through
   `FileAccessCommandLine`, with the project files and Markdown inputs as the source files of the default roots), and
   opens the log file
   if `--log` was specified. An `ArgumentException` or `InvalidOperationException` at this point is caught, written to
   stderr, and causes exit code 1.
4. `Program.Run(context)` inspects the parsed flags and dispatches to one handler:
   - `--version` flag → `context.WriteLine(Version)`, then return.
   - Otherwise, `PrintBanner` is called first; then:
     - `--help` flag → `PrintHelp(context)`, which ends with the pointer to the help command, then return.
     - `--validate` flag → `Validation.Run(context)`.
     - No such flag → `CompileCommand.Run(context)`.
5. `CompileCommand.Run` checks the input and output files (or the project and its output), reads `--creation-date` or
   `SOURCE_DATE_EPOCH`,
   loads a project through the library with the overrides of the command line, or reads every input file as UTF-8 text
   through the content scope, compiles with the library (the theme files and the project file through the host scope),
   reports each diagnostic through the context, and, when there is no error, has the host scope write the PDF file (the
   scope creates the missing folders and replaces the output file in one step).
6. `Program.Main` returns `context.ExitCode` (0 if no errors were reported, 1 otherwise). An expected failure that
   escapes to `Program.Main` (an argument, operation, file-system, or bad-data exception) is written to stderr as
   `Error: {message}` and causes exit code 1; any other exception is written as `Unexpected error: {message}` and
   re-thrown.

## Design Constraints

- Platform: multi-targets net10.0 and net11.0 framework compatibility specifications on Windows, Linux, and macOS.
- Threading: single-threaded console application; no shared mutable state between invocations.
- Determinism: the output file depends on the input files and the options only. The tool adds no clock, machine, or
  user information; the only dates are those of `--creation-date`, `--modification-date`, and `SOURCE_DATE_EPOCH`. The
  guarantee of identical bytes is for one .NET runtime; see *SOURCE_DATE_EPOCH* above for the meaning across runtimes.
- Immutability: `Context` properties are set once at construction via `init` accessors and are read-only thereafter;
  the lists of input files and keywords are copies of the parsed lists, exposed as read-only lists.
- Resource lifecycle: `Context` implements `IDisposable`; callers must dispose it to close any open log file handle and
  to release the file scopes, the content scope of which holds the handles of its roots in the `within` and `block`
  modes.
- Path safety: every path goes through one of the two file scopes of the `Context`, which resolve a relative path
  against the working directory that it took once, when it was created, never against hidden process state. The tool
  never replaces or truncates a file that the run read: the context keeps the read set (the identity of every file that
  the run read, by file identity: the files that the command line names from the start, and every file that the library
  reads while it loads and compiles), and the PDF file, the log file, and the results file are each written to a
  temporary file beside the target and replace it only at the end of the run, when the target is not in the read set
  (see *Markdown Files and Project Files* above, and the design of `Context`). The comparison is a lookup of the file
  identity in the set, and `Context.IsSameFile` (shared by `CompileCommand` and `Validation`) compares the outputs with
  each other; both use nothing but the real-path and file-identity decisions of FileScope. Documented limits: the fonts
  installed on the machine, the files that a library caller's own resolver reads without reporting a real path, a
  replacement by another process between the check and the rename, and file systems that report no file identity.
- File access policy: the user chooses with `--file-access` how links are treated and with `--allow-root` which folders
  files may be in (folders or single files; the roots default to the working folder and the folder of the project file
  and of each Markdown input); the tool offers the choice and the content scope enforces it for every read of the
  content of a document, so no unit of the tool decides about a link. The files that the user chose for the run (the
  theme, the project file, and the output, log, and results files) are read and written through the trusted host scope,
  which the choice does not apply to. The default (`follow`) is how the tool always behaved. The tool never sets
  `AcceptReducedGuarantees` or `AllowHardLinks`, so a contained run refuses a network share and a hard-linked file.
- Output folders and commit: the scope (the host scope for the `--output` file and for the file in the `--output-dir`
  folder) creates the missing folder of every
  output (the PDF file, the log file, the results file) and every output is staged in a temporary file beside its target
  (beside the file that a `within` write goes through to, for the project's `output` at a symbolic link)
  and replaces it in one step (the log when the run ends, the PDF file and the results file when they are written), so a
  failure never leaves a partial file and never destroys an earlier good file; a run that is killed leaves the previous
  files untouched and a temporary file beside the log. Each caller reports the failures of the
  write (`IOException`, `UnauthorizedAccessException` for a path that the scope refuses, and `ArgumentException` for a
  malformed path, such as one with a NUL character) as an expected `Error:` with exit code 1.
- Packaging: the tool is a .NET tool package whose command is `printmark`; it needs the .NET runtime of one of the
  supported target frameworks and no other program.
