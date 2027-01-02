### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its single responsibility is
to parse the argument list, expose the parsed values as read-only properties (an option that the user did not give is
unset, never a default, so that a project or a theme can decide), own the two file scopes of the run (the content scope
with the link mode and roots that the user chose, and the trusted host scope for the files that the user chose for the
run), own the three output channels (standard output, standard error, and the log file), keep the set of files that the
run reads (the read set) and write every output so that it never replaces one of them (see *Read Set and Staged
Outputs* below), decide whether two paths name one file, and derive the exit code from whether any errors were reported.

#### Data Model

**_log**: `StagedOutput?` — the staged log: a new temporary file beside the log path that becomes the log when the run
ends; `null` when logging is not active or after the log was committed, refused, or discarded. **_logWriter**:
`StreamWriter?` — the writer over its stream (`AutoFlush`, so every entry is in the temporary file when it is written);
`null` when logging is not active or after `Finish`.

**_logFile**: `string?` — the path of the log file as given on the command line; `null` when logging is not active.

**_readsComplete**: `bool` — `false` for a run with a project file or a theme file until `MarkReadsComplete` says that
the load is over (a project lists files and a theme names the files it extends, and none of them is in the read set
before the load reads it); `true` otherwise. It is the one case where the read set does not know the files that the run
would have read (see *Finish*). **_finished**: `bool` — `Finish` has run.

**Reads**: `FileReadLog` — the read set: the identity (volume and file index, never the text of a path) of every file
that the run read. `Create` registers the files that the command line names (the Markdown files, the project files, and
the theme files) through the host scope; the library adds every other file that it reads while it loads and compiles
(the context passes the set as `ProjectOverrides.ReadLog` and `CompileOptions.ReadLog`); an output that was written
joins it.

**Files**: `Scope` — the content scope: the FileScope scope through which every file that a document names (and the
Markdown files of the command line) is read: a trusted scope (links followed, no roots, base folder the working
directory taken once when the scope is created) by default, or a contained scope for `--file-access within` and
`block` or `--allow-root`, over the roots that were given (folders or single files) or, by default, the working
directory and the folder of each project file and Markdown input. The project that a run names puts its `output` through
this scope too (`CompileCommand`), so the write rules of a contained scope apply to it: `block` refuses a link at the
name, `within` writes through a symbolic link to a file under a folder root, a hard-linked name and the file of a file
root are refused, and a name that is too long or not valid is refused (`TooLong`, `InvalidName`). The context owns it
and disposes it.

**Host**: `Scope` — the host scope: a trusted scope (links followed, no roots) with the base folder of `Files`,
through which the tool reads what the person who runs it chose (the `--theme` files with their assets and the root
project file) and writes the `--output` file, the `--output-dir` folder, and the `--log` and `--results` files.
`--file-access` and `--allow-root` do not
confine it: those files are chosen by the invoker and cannot be named by a document, which is the one deliberate
relaxation of confinement (the content scope is not touched, and a document cannot reach a host input through it).
The context owns it and disposes it.

**_hasErrors**: `bool` — Set to `true` on the first `WriteError` call; once set, cannot return to `false` within the
same invocation.

**Version**: `bool` — `true` when `-v` or `--version` was present in the argument list.

**Help**: `bool` — `true` when `-?`, `-h`, or `--help` was present in the argument list.

**Silent**: `bool` — `true` when `--silent` was present in the argument list.

**Validate**: `bool` — `true` when `--validate` was present in the argument list.

**ResultsFile**: `string?` — Path supplied after `--results` or `--result`, or `null` if neither flag was present.

**HeadingDepth**: `int` — Heading depth for markdown output; valid range 1–6, default 1; supplied via `--depth`.

**InputFiles**: `IReadOnlyList<string>` — every positional argument that is not a project file (a `.yaml` or `.yml`
argument is a project file instead), in the order given; empty by default. The two groups are mutually exclusive: a
command line with both is refused by `CompileCommand`.

**ProjectFiles**: `IReadOnlyList<string>` — the values of `--project` and every argument that is not an option and ends
with `.yaml` or `.yml` (in any letter case), in the order given; empty by default. A native `printmark.yaml` and a
Pandoc defaults file are told apart when the library loads the file, not here.

**Meta**: `IReadOnlyList<KeyValuePair<string, string>>` — the `--meta` options as key and value in the order given. The
value is split at the first equals sign, the key is trimmed (before it is checked, so a key of only white space is as
empty as no key), and the value is kept as written; the key is a dotted path
into the metadata, such as `author.0.name`.

**Strict**: `bool` — `true` when `--strict` was present (the findings that `--strict` makes errors, see
*CompileCommand*, are errors); `false` by default.

**SeverityOverrides**: `IReadOnlyDictionary<string, DiagnosticSeverity>` — the `--severity CODE=level` options, by code
in upper case; empty by default. The parser splits the value at the first equals sign and trims both halves: the code
(any letter case, written in upper case here) must be defined in `DiagnosticCatalog`, else the message is
`Unknown diagnostic code 'X'; see help errors/codes`, and the level (`info`, `warning`, or `error`, any letter case) is
converted by a switch on the lower-cased text, else the message is
`--severity level must be info, warning, or error, not 'x'`; a value with no code or no equals sign is
`--severity requires CODE=level, not 'x'`, and a missing value, or another option of the tool in its place, is
`--severity requires a CODE=level argument`. A later option for the same code replaces the earlier one. Every failure is
an `ArgumentException` that `Program` reports as one `Error:` line before any file is read. The property is a copy of
the parser's map.

**CreationDate**, **ModificationDate**: `DateTimeOffset?` — the `--creation-date` and `--modification-date` options;
`null` by default. The parser accepts exactly `yyyy-MM-ddTHH:mm:ssZ`, `yyyy-MM-ddTHH:mm:ss±hh:mm` (the offset is
kept), and `yyyy-MM-dd` (midnight UTC), after trimming, with the invariant culture and no local time zone, so that no
value depends on the machine; any other value (including a time without an offset and a fraction of a second) is
`--creation-date requires a date such as 2026-03-01T12:00:00Z, 2026-03-01T12:00:00+01:00, or 2026-03-01, not 'x'`. A
later option replaces the earlier one. `CompileCommand` takes the creation date from the context before
`SOURCE_DATE_EPOCH`.

**DocumentId**: `string?` — the `--document-id` option, exactly 32 hexadecimal digits of either case (trimmed, kept as
written); `null` by default; any other value is `--document-id requires exactly 32 hexadecimal digits, not 'x'`. A
missing value is `--{name} requires a date argument` (or `a 32-digit hexadecimal argument`). Every failure is an
`ArgumentException` that `Program` reports as one `Error:` line before any file is read.

**ThemeFiles**: `IReadOnlyList<string>` — the values of the `--theme` options in the order given; empty by default. They
apply after the theme files of a project and below its overrides.

**OutputFile**: `string?` — Path supplied after `-o` or `--output`, or `null` when none was given.

**OutputDirectory**: `string?` — Folder supplied after `--output-dir`, or `null` when none was given. It is the folder
of the file that the project names (its `output` template, expanded), not a file, and it is kept apart
from `OutputFile`; the context only holds it (an empty value, and the combination with `--output`, are refused by
`CompileCommand`, so that `--help` and the other commands are not affected). A value that is missing, or that is another
option of the tool, is an `ArgumentException` like any option with a value. The log file is checked like any other file
of the run, when the run ends. A project that has
no `output` gives the folder no file name, and Markdown files on the command line have no project at all, so both are
errors of `CompileCommand` and no name is invented.

**Title**, **Author**, **Subject**: `string?` — the values of `--title`, `--author`, and `--subject`, or `null`. A null
title lets the compiler choose one.

**Keywords**: `IReadOnlyList<string>` — the entries of every `--keywords` option, split at commas, trimmed, with empty
entries dropped; empty by default.

**Language**: `string?` — the value of `--language`, or `null` for the default of the compiler.

**PageSize**: `PageSize?` — the library's page size: `Letter` after `--page-size letter`, `A4` after `--page-size a4`,
in any letter case; `null` when the option was not given, so that the theme decides.

**Justify**, **NumberHeadings**: `bool?` — `true` when `--justify` and `--number-headings` were present; `null` when
absent, so that the project and the theme decide. The flags never give `false`.

**PdfA**: `PdfALevel?` — the level of `--pdfa` (`none`, `a3a`, `a3b`, or `a3u`, in any letter case); `null` when the
option was not given, so that the project decides. `none` is a choice that switches a project level off.

**AttachSources**: `bool?` — `true` when `--attach-sources` was present; `null` otherwise, so that the project decides.

**SystemFonts**: `bool` — `true` when `--system-fonts` was present, `false` otherwise (a switch of the invoker, not a
choice that a project can make: the machine that builds the document is the business of whoever runs the build, so there
is no project key and no `null` for the project to fill).

**PandocBaseDefaultsFile**: `bool?` — the base of the paths of a Pandoc defaults file from `--pandoc-base`
(`defaults-file` is `true`, `working` is `false`, in any letter case); `null` when the option was not given, so that the
`x-printmark.base` key of the file decides (and the working folder without it). The last of repeated options wins.

**Access**: `FileAccessCommandLine` (public in the private parser): FileScope's parser and validator of `--file-access`
and `--allow-root`. The parser passes both options to `Access.Consume`; the values, the messages, the help lines, and
the creation of the content scope are FileScope's, and `Context` adds nothing to them but the list of source files.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all properties set.
- *Preconditions*: `args` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: All properties reflect the parsed argument state; both file scopes exist; the files that the command
  line names as inputs are in the read set; the staged log is open (a new temporary file beside the log path, with
  nothing replaced or truncated) if `--log` was supplied, and the log path is not a file that the command line names as
  an input or the output file.

Delegates to the private `ArgumentParser` helper to parse the arguments, then creates the trusted host scope
(`Scope.Trusted()`, the one place that reads the working directory) and from it the content scope with
`FileAccessCommandLine.CreateContentScope(host.BaseDirectory, sourceFiles)` (if that fails the host scope is disposed),
registers the named inputs, and opens the log file by calling `OpenLogFile` if `--log` was present. The content scope
follows the command-line contract of FileScope: without `--file-access` and `--allow-root` (or with `follow`) it is
trusted (`Scope.Trusted(baseDirectory)`); `--allow-root` alone implies `within`; `--allow-root` with an explicit
`--file-access follow` is an error; for `within` and `block` the roots are exactly the `--allow-root` values as written
(folders or single files, a relative root resolved against the working directory) or, without a root, the working
directory and the folder of each source file, which are the project or Pandoc defaults files (given with `--project` or
as an argument) and the Markdown inputs, in that order, with an empty argument left out (it keeps its own diagnostic
when it is read); the theme files, the outputs, the log, and the results file are not source files. `Scope.Create`
places nested roots by file identity, so the context compares no path text to decide a root or to remove a duplicate; a
default root that the nesting rules refuse is left out (it only narrows), an input in a folder that does not exist is
refused with the message that names the input, and FileScope refuses a root that does not exist, a network share, and an
explicit nested root that is reached through a link. The tool sets neither `AcceptReducedGuarantees` nor
`AllowHardLinks`. All of this happens before any input is read.
`RegisterNamedInputs` puts every Markdown file, project file, and theme file of the command line into the read set (by
file identity, looked up through the host scope, which reaches every path of the command line): a run that compiles
reads them all, so they are known at once. That is the preflight: `OpenLogFile` asks `FindPreflightConflict` whether the
log path is a file in the read set (by identity, so a link, a hard link, and a letter-case variant count) or is the
output file, and throws before anything is opened or created when it is, so a usage error found later never harms a file
that the command line named. The log is then opened as a `StagedOutput` through the host scope: `Scope.OpenWriteAtomic`
creates a new temporary file beside the log path (and the folders that do not exist yet) and refuses a folder at the
path, so opening the log never replaces or truncates anything, whatever the path is; the stream is wrapped in a
`StreamWriter` with `AutoFlush`. The log reaches its path only when the run ends (see *Finish*). If the open fails, a
`finally` block disposes the half-built context so that its scopes are not leaked and no temporary file is left. The
parser reads the arguments left to right. An argument that names an option sets the matching value, taking the next
argument as its value when the option has one (`--project`, `--theme`, `--meta`, `--pdfa`, and `--pandoc-base` among
them, with their value checks described under *Error Handling*; `--strict`, `--justify`, `--number-headings`,
`--attach-sources`, and `--system-fonts` take none). An argument that starts with a dash and is not a known option is an
error; any other argument is a project file when it ends with `.yaml` or `.yml` and an input file otherwise. Throws
`ArgumentException` for unknown or malformed arguments; throws `InvalidOperationException` if the log file is a file
that the command line names as an input or the output file, if the host scope refuses the path (a malformed path, which
FileScope reports as a `PathException`), if the folder cannot be created, or if the log file cannot be opened. That is
the one contract for a log file that cannot be opened: every failure to open it reaches the caller as an
`InvalidOperationException` with the text "Failed to open log file '{path}': {detail}", and the original exception
(`PathException`, `IOException`, or `UnauthorizedAccessException`) is its inner exception.

**IsSameFile**: Decides whether two paths name the same file.

- *Parameters*: `string first`, `string second` — paths as the user wrote them.
- *Returns*: `bool`.
- *Preconditions*: Neither path is malformed (`ArgumentException`, a `PathException`, otherwise).
- *Postconditions*: The question is put to the host scope, so it is answered for a file outside the roots of the content
  scope too. True when the real paths are equal under `PathIdentity.Comparer` (`Scope.TryGetRealPath`, which
  resolves links, junctions, dot segments, and the on-disk spelling, also for a file that does not exist yet; an
  `IOException`, never a guess, when the scope cannot report one), or when both exist and `Scope.TryIsSameFile` finds
  the same
  file identity (two hard links of one file). A path that the scope refuses is the same as nothing; the operation that
  uses the path reports the refusal.

**FindPreflightConflict**: Finds out, before anything is read, why a path that the command line names as an output
cannot be used.

- *Parameters*: `string path` — the path of the output as the user wrote it; `OutputTarget target` — which output it is
  (`Log`, `Output`, or `Results`), so that an output is not compared with itself.
- *Returns*: `string?` — a phrase that follows a subject: "is also an input file named on the command line" (the path is
  a file in the read set: a Markdown file, project file, or theme file of the command line), "is also the log file", "is
  also the output file", or `null`.
- *Preconditions*: The path is not malformed (`ArgumentException`).
- *Postconditions*: Nothing was created or changed. The read set is asked by file identity (`FileReadLog.Contains`); the
  outputs are compared with each other by real path and identity (`IsSameFile`). The log is compared with the output;
  the results file with the log and the output; the output with the log. Throws `IOException` when a file exists at the
  path and no identity can be found (the answer fails closed).

**MarkReadsComplete**: Says that the load of the project is over, so that every file that the run reads is known (see
`_readsComplete` and *Finish*). `CompileCommand` calls it after `PrintMarkProject.Load` or `LoadFiles` returns.

**MarkPdfWritten**: Records the path of the PDF file that `CompileCommand` has written, so that `Finish` can say that
the PDF succeeded when only the log is refused. It changes no decision about a file.

**WriteOutputFile**: Writes the PDF file or the results file to a staged output and replaces the target only when it is
not a file that the run read.

- *Parameters*: `Scope scope` — the scope that writes the file (the host scope for a path of the command line);
  `string path`; `ReadOnlySpan<byte> content`.
- *Returns*: `bool` — `true` when the file was written; `false` when the target is a file in the read set, in which case
  the temporary file was removed, the target is untouched, and the error "Error: '{path}' was not written because it is
  a file that the run read" was reported.
- *Postconditions*: The content went to a new temporary file beside the target (the missing folders are created) and the
  target was replaced in one step after the check against the read set; a file that was written is added to the read set
  so that a later output (the log) cannot replace it. Throws `PathException`, `UnauthorizedAccessException`, or
  `IOException` when the file cannot be written; the previous file is intact and the temporary file is removed.

**Finish**: Ends the outputs of the run: the log replaces its path.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None; calling it again does nothing.
- *Postconditions*: The writer is closed, so a later message reaches only the console. When the run has a project or a
  theme file and ended before `MarkReadsComplete` and a file exists at the log path, nothing is replaced (that file may
  be one that the project lists or a theme extends, and it is not in the read set yet), the temporary file is removed,
  and "Error: The log file '{path}' was not written: the run ended before every file of the project was known, and a
  file already exists there that the project might read" is reported. Otherwise the staged log is committed unless the
  log path is a file in the read set, in which case the temporary file is removed, the log path is untouched, and
  "Error: The log file '{path}' was not written because it is a file that the run read" is reported (on the console
  only: the log is closed), which sets the exit code to 1. When `MarkPdfWritten` recorded a PDF file (by its path, which
  is used only in the message) and the log path is not that file by identity (`IsPdfFile`; a path whose identity cannot
  be found counts as another file), the error is "Error: The PDF file '{pdf}' was written, but the log file '{path}' was
  not written because it is a file that the run read; the log entries are on the console, so choose another --log path":
  the PDF succeeded and only the log was refused. The refused log is not kept under a temporary name, because
  FileScope's staged stream removes its temporary file on disposal and does not expose its path (decision D2 of the plan
  of #115); the console already has every entry. A failure of the replacement itself (a locked destination, a full disk)
  propagates as `IOException` or `UnauthorizedAccessException` after FileScope has removed the temporary file and kept
  the destination. `Program.Execute` calls it before it reads `ExitCode`.

**WriteLine**: Writes a message to standard output and to the log file.

- *Parameters*: `string message` — the message to write.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stdout (unless `Silent`) and in the staged log (if open).

**WriteWarning**: Writes a warning to standard error and to the log file.

- *Parameters*: `string message` — the warning.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stderr in yellow (unless `Silent`) and in the staged log (if open); `_hasErrors` and
  therefore `ExitCode` are unchanged.

**WriteError**: Writes an error message, sets the error state, and records to the log file.

- *Parameters*: `string message` — the error message.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` is true; message is on stderr in red (unless `Silent`) and in the staged log (if
  open).

**Dispose**: Ends the log like `Finish` and disposes both file scopes.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `Finish` has run (a caller that only disposes still gets its log, or its refusal on the standard
  error stream), the temporary log file is gone, and both scopes are released even when ending the log failed (and the
  host scope is released even when releasing the content scope failed). Every log entry was flushed when it was written
  (`AutoFlush`), so ending the log loses nothing. May be called more than once.

#### Read Set and Staged Outputs

The guarantee is that a run never replaces or truncates a file that it read, with the PDF file, the log, or the
results file. It rests on three parts that the context ties together:

1. **The read set** (`Reads`, a `FileReadLog` of the library): the identity of every file that the run read, kept by
   file identity so that a link, a junction, a hard link, and a letter-case variant of a file are that file. The command
   line names some files (the Markdown files, the project files, the theme files); the library records the rest at the
   places where it reads (the project loader, the theme loader, the attachment reader, and the resolvers that read
   includes, pictures, diagram data, and fonts).
2. **Staged outputs** (`StagedOutput`): the PDF file, the log, and the results file are each written to a new temporary
   file beside the target (FileScope names it `.fs-` and twelve lowercase hexadecimal digits and `.tmp`) and replace the
   target by one rename when the output is committed, after the target was compared with the read set. A refused or
   failed output removes the temporary file and leaves the target as it was. The log is opened at the start (so every
   entry is flushed to the temporary file) and committed when the run ends; the PDF file and the results file are in
   memory and are staged and committed when they are written. `StagedOutput` (an internal helper of this unit, in
   `Cli/StagedOutput.cs`) is that staging: `Open(scope, path)` creates the temporary file with `Scope.OpenWriteAtomic`,
   `TryCommit(reads)` compares the target with the read set and commits it (`false` when refused), and `Dispose`
   discards what was not committed.
3. **The preflight** (`FindPreflightConflict`): the files that the command line names are in the set from the start, so
   a path of an output that is one of them is refused before anything is read.

Failure and crash behavior (the PDF file, then the log):

- **Usage error, missing input, failure before any read**: nothing is staged for the PDF file. The temporary log was
  created at `Create`; `Finish` checks the target against the read set and replaces it or refuses (and keeps an
  existing file when a project or theme run ended before the load was over).
- **The log or output path is a file that the command line names**: refused with the message and nothing created;
  `Create` throws before anything is created.
- **The compilation has an error diagnostic**: the PDF file is not staged and an existing file is untouched; the log is
  committed with the diagnostics.
- **The target is a file that the run read**: refused, temporary file removed, `Error:` and exit code 1; the log gets
  the same at `Finish` (console only).
- **Replacement fails (locked destination, full disk)**: FileScope keeps the destination; `Error:` and exit code 1. The
  log goes through `Finish` the same way, and `Dispose` swallows the failure to the standard error stream.
- **An expected exception ends the run**: no PDF file is written; `Execute` ends the log (`Dispose`), then reports the
  `Error:` line on the console.
- **An unexpected exception**: no PDF file is written; ended as above, then the exception is rethrown.
- **The process is killed**: no output at the target. A temporary file beside the log path holds every flushed entry,
  and the previous log is untouched.

Limits (also in the user guide): the fonts that `--system-fonts` takes from the machine are read outside any resolver
and are not in the read set; a library caller's own resolver is recorded only when it reports a real path in
`Resource.Identity`; a path replaced by another process between the check and the rename is not covered (the check and
the rename are not one atomic step); and on a file system that reports no file identity (some network and FAT volumes)
FileScope compares real paths, which does not recognize a hard link, so there the comparison is best effort. The tool
never accepts reduced guarantees in FileScope, so it behaves as the operating system's file index does; an existing file
whose identity cannot be found at all is refused (fail closed).

#### Error Handling

`Context.Create` throws `ArgumentNullException` when `args` is null, `ArgumentException` for any unrecognized option
("Unsupported argument '{arg}'"), missing required value ("{option} requires {description}"), a `--depth` that is not a
whole number from 1 to 6 ("--depth requires an integer between 1 and 6 for ..."), or page size that is not `letter` or
`a4` ("--page-size requires 'letter' or 'a4', not '{value}'"; the comparison ignores case), a `--pdfa` level that is not
`none`, `a3a`, `a3b`, or `a3u` ("--pdfa requires 'none', 'a3a', 'a3b', or 'a3u', not '{value}'"; the comparison ignores
case), a `--pandoc-base` value that is not `working` or `defaults-file` ("--pandoc-base requires 'working' or
'defaults-file', not '{value}'"; the comparison ignores case), a `--meta` value without an equals sign or with an empty
key ("--meta requires key=value, not '{value}'"), a missing `--project`, `--theme`, `--meta`, `--pdfa`, or
`--pandoc-base` value ("{option} requires a project file argument", "a theme file argument", "a key=value argument", "a
level argument", or "a base argument"), and the values of the two file access options: `--file-access` and
`--allow-root` are parsed by `FileAccessCommandLine` of FileScope, which takes the next argument as the value whatever
it looks like and throws `PathException` (an `ArgumentException`) with its messages for a value that is not `follow`,
`within`, or `block`, for a value of the earlier tool (`any`, `roots`, `no-symlinks`, `roots,no-symlinks`, and
`no-symlinks,roots`, each with the
value to write instead), for a missing value, for `--allow-root` combined with `--file-access follow` (in either order),
and for a root that is not an existing regular file or folder ("Path '{root}' does not exist; pass an existing regular
file or folder as a root."); a root on a network share or a nested root reached through a link is a
`PathAccessException` (an `UnauthorizedAccessException`); all of them reach `Program` as expected errors with no change
of wording. A token that is one of the tool's own option names (an exact match against the parser's list of known
options, which includes the two file access options) is treated as a missing value of the other options, so
`--log --silent` is an error rather than a log file named `--silent`, and `--log --file-access` is a missing `--log`
value; for the two file access options the next argument is their value, so `--file-access --silent` reports `--silent`
as an invalid mode; any other value, including one that starts with `-`, is accepted. The exception is created without a
parameter name, so its message is exactly the text above with no `(Parameter 'args')` suffix. It throws
`InvalidOperationException` ("Failed to open log file '{path}': {detail}") when the `--log` file is a file that the
command line names as an input (`{detail}` is "the file is also an input file named on the command line") or the output
file ("the file is also the output file"), when the host scope refuses the log path (a malformed path; the roots and the
link mode of the content do not apply to a log), when the folder of the `--log` file cannot be created, or when the file
cannot be opened; a file that the command line names is never opened or changed by the log. The exception that FileScope
or the file system raised is kept as the inner exception. These exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not throw for the console channels. A failure to write the log file
(for example a full disk) is not hidden: it surfaces as an `IOException` from the method that wrote the entry, because
the log is audit evidence and losing it silently would be worse than failing; `WriteError` has set the error state
before it writes, so the exit code stays 1. `Program.Main` reports the exception as an expected failure.

`Dispose` never throws: a failure while ending the log (an `IOException`, `UnauthorizedAccessException`, or the like) is
written to the standard error stream and the previous log is kept, and a failure while releasing a scope (an
`IOException` or `UnauthorizedAccessException`) is ignored, since a scope holds nothing that is still pending; the
scopes are released in nested `finally` blocks, so a failure to end the log or to release the first scope never keeps
another open.

#### Dependencies

- **FileScope** (Shared Package) — `Scope.Trusted`, `Scope.Create`, `Scope.OpenWriteAtomic` (through the host scope and
  the scope of an output), `Scope.TryGetRealPath`, `Scope.TryIsSameFile`, `Scope.TryGetInfo`, `Scope.Resolve`,
  `Scope.IsTemporaryName` (tests), `LinkMode`, `ScopeOptions`, and `PathIdentity`.
- **PrintMarkLibrary** — the `PageSize` and `PdfALevel` enumerations are the types of the `PageSize` and `PdfA`
  properties, and `FileReadLog` is the type of the read set.
- **.NET BCL** — `Console` and `StreamWriter`.

#### Callers

- **Program** — creates `Context` via `Context.Create`, calls `WriteLine` and `WriteError`, and calls `Finish` after the
  run and before it reads the exit code.
- **CompileCommand** — reads the input files, the project files, the output file, the options (including `Meta`,
  `Strict`, `ThemeFiles`, `PdfA`, `AttachSources`, and `SystemFonts`), both file scopes (`Files` and `Host`), and
  `Reads` (it passes it to the library), and calls `FindPreflightConflict`, `IsSameFile`, `MarkReadsComplete`,
  `WriteOutputFile`, `WriteLine`, `WriteWarning`, and `WriteError`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine`, `WriteError`, `FindPreflightConflict`,
  `WriteOutputFile`, and `Host` (the results file); it also creates a `Context` of its own for each self-validation test
  and calls `Finish` on it.
