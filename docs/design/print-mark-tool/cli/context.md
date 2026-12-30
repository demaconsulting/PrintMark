### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its single responsibility is
to parse the argument list, expose the parsed values as read-only properties (an option that the user did not give is
unset, never a default, so that a project or a theme can decide), own the two file scopes of the run (the content scope
with the link mode and roots that the user chose, and the trusted host scope for the files that the user chose for the
run), own the three output channels (standard output, standard error, and the log file), decide whether two paths name
one file, and derive the exit code from whether any errors were reported.

#### Data Model

**_logWriter**: `StreamWriter?` — Log file writer; `null` when logging is not active.

**_logFile**: `string?` — the path of the log file as given, and **_logRealPath**: `string?` — the real path of the log
file: the real path of its folder and its own name, found after the log was opened (opening replaces a link at the path
by a new regular file, so the real path of the link before the open, which is its target, is not the path of the log;
and on Windows an open log cannot be queried through its own path); both `null` when logging is not active.

**_pendingLogFile**: `string?` and **_pendingLogEntries**: `List<string>` — for a run with a project file or a theme
file, the log path whose opening is deferred until the files of the project and the files that the themes extend are
known, and the entries written meanwhile (see *Create*); `null` and empty otherwise.

**Files**: `Scope` — the content scope: the FileScope scope through which every file that a document names (and the
Markdown files of the command line) is read: a trusted scope (links followed, no roots, base folder the working
directory taken once when the scope is created) by default, or a contained scope for `--file-access within` and
`block`. The context owns it and disposes it.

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

**ThemeFiles**: `IReadOnlyList<string>` — the values of the `--theme` options in the order given; empty by default. They
apply after the theme files of a project and below its overrides.

**OutputFile**: `string?` — Path supplied after `-o` or `--output`, or `null` when none was given.

**OutputDirectory**: `string?` — Folder supplied after `--output-dir`, or `null` when none was given. It is the folder
of the file that the project names (its `output` template, expanded), not a file, and it is kept apart
from `OutputFile`; the context only holds it (an empty value, and the combination with `--output`, are refused by
`CompileCommand`, so that `--help` and the other commands are not affected). A value that is missing, or that is another
option of the tool, is an `ArgumentException` like any option with a value. The log file is deferred, as it is with any
project file, because the file that the folder and the template name is known only after the load. A project that has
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

**FileAccess**, **AllowRoots** (private to the parser): the link mode of the last `--file-access` (`follow`, `within`,
or `block`, in any letter case; none when absent) and the folders of every `--allow-root`.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all properties set.
- *Preconditions*: `args` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: All properties reflect the parsed argument state; both file scopes exist; the log file is open if
  `--log` was supplied and no project file and no theme file is named (with either its opening is pending, see below),
  and no input file, project file, theme file, or output file was replaced by it.

Delegates to the private `ArgumentParser` helper to parse the arguments, then creates the content scope with
`CreateScope` and, from its base folder, the trusted host scope (`Scope.Trusted(BaseDirectory)`, so a relative path
names one file for both; if that fails the content scope is disposed), and opens the log file by calling `OpenLogFile`
if `--log` was present. `CreateScope` follows the command-line contract of FileScope: without `--file-access` and
`--allow-root` the scope is trusted (`Scope.Trusted()`, which reads the working directory once); `--allow-root` alone
implies `within`; `--allow-root` with an explicit `--file-access follow` is an error; for `within` and `block` the scope
is created with `Scope.Create` from the base folder of the trusted scope, the link mode, and the roots (a relative root
is resolved against the working directory, and without a root the only root is the working directory), and FileScope
refuses a root that does not exist. All of this happens before any input is read. Opening the log replaces the file at
its path, so `OpenLogFile` first checks with `FindCollision` that the log file is not an input file, a project file, a
theme file, or the output file of the command line, and throws before anything is opened or created when it is. For
Markdown files the check needs only the parsed arguments, so the log is opened at once. A project file names its inputs
itself, and a theme file names the files it extends, and they are known only after `PrintMarkProject.Load` (or
`LoadFiles`), so for a run with a project file or a theme file `DeferLogFile` makes the same check against the
arguments, records the path, and opens nothing: the entries written before the project is loaded (the banner, for
instance) are kept in `_pendingLogEntries`, and `OpenPendingLog` (called by `CompileCommand` once the project is loaded)
compares the log path with the project file, every input the project lists, the output file, the files that configure
the document (the theme files, the files they extend, and the project files), and the theme files of the command line
before opening it, writes the kept entries first, and then continues as an open log. If the comparison finds a
collision, no log is created, the entries are dropped, and the reason is returned; `CompileCommand` reports it as an
error and compiles nothing, so no file of the project is replaced. A run that ends before the project is loaded (a
usage error, a missing project file, a project that cannot be loaded) opens no log at all: `Dispose` drops a pending
log, because until the files of the project are known the log could be one of them (a project that a Pandoc defaults
file imports), and its entries stay on the console. `OpenLogFile` opens the log through the host scope with
`Scope.CreateOrReplace`, which creates the folders that do not exist yet, keeps the previous log when the open fails,
and replaces a link or hard link at the path as a name instead of writing through it, and wraps the stream in a
`StreamWriter` with `AutoFlush`; after the open it records the real path of the new log (`LogRealPath`: the real path of
the folder and the name as written), so that a path to the former target of a replaced link is not taken for the log. If
the open fails, a `finally` block disposes the half-built context so that its scopes are not leaked. The parser reads
the arguments left to right. An argument that names an option sets the matching value, taking the next argument as its
value when the option has one (`--project`, `--theme`, `--meta`, `--pdfa`, and `--pandoc-base` among them, with their
value checks described under *Error Handling*; `--strict`, `--justify`, `--number-headings`, `--attach-sources`, and
`--system-fonts` take none). An argument that starts with a dash and is not a known option is an error; any other
argument is a project file when it ends with `.yaml` or `.yml` and an input file otherwise. Throws `ArgumentException`
for unknown or malformed arguments; throws `InvalidOperationException` if the log file is an input file, a project file,
a theme file, or the output file, if the host scope refuses the path (a malformed path, which FileScope reports as a
`PathException`), if the folder cannot be created, or if the log file cannot be opened. That is the one contract for a
log file that cannot be opened: every failure to open it reaches the caller as an `InvalidOperationException` with the
text "Failed to open log file '{path}': {detail}", and the original exception (`PathException`, `IOException`, or
`UnauthorizedAccessException`) is its inner exception.

**IsSameFile**: Decides whether two paths name the same file.

- *Parameters*: `string first`, `string second` — paths as the user wrote them.
- *Returns*: `bool`.
- *Preconditions*: Neither path is malformed (`ArgumentException`, a `PathException`, otherwise).
- *Postconditions*: The question is put to the host scope, so it is answered for a file outside the roots of the content
  scope too. True when the real paths are equal under `PathIdentity.Comparer` (`Scope.TryGetRealPath`, which
  resolves links, junctions, dot segments, and the on-disk spelling, also for a file that does not exist yet; the
  lexically resolved path when the scope cannot report one), or when both exist and `Scope.TryIsSameFile` finds the same
  file identity (two hard links of one file). A path that the scope refuses is the same as nothing; the operation that
  uses the path reports the refusal.

**FindCollision**: Finds out why a report file must not replace the file at a path.

- *Parameters*: `string path` — the path of the log file or the results file.
- *Returns*: `string?` — "the file is also an input file", "the file is also a project file", "the file is also a theme
  file", "the file is also the output file", "the file is also the log file", or `null`.
- *Preconditions*: The path is not malformed.
- *Postconditions*: Nothing was created or changed. The path of the open log is compared by its lexical resolution and
  by the real path found before it was opened, because on Windows the handle of the open log allows no other open that
  does not share deletion.

**OpenPendingLog**: Opens the log file whose opening `Create` deferred, after comparing it with the files of the
project.

- *Parameters*: `IEnumerable<string?> protectedFiles` — the project file, every input that the project lists, and the
  output file; null and empty entries are ignored.
- *Returns*: `string?` — `null` when the log was opened (or no opening was pending); otherwise "the file is also a file
  of the project", in which case no log was created and the entries written so far are not logged.
- *Preconditions*: `protectedFiles` is not null; each path is not malformed.
- *Postconditions*: A pending log is no longer pending: it is open, or refused. Nothing that is named in
  `protectedFiles` was replaced. Throws `InvalidOperationException` ("Failed to open log file ...") when the log cannot
  be opened, as `Create` does.

**WriteLine**: Writes a message to standard output and to the log file.

- *Parameters*: `string message` — the message to write.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stdout (unless `Silent`) and in the log file (if open).

**WriteWarning**: Writes a warning to standard error and to the log file.

- *Parameters*: `string message` — the warning.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stderr in yellow (unless `Silent`) and in the log file (if open); `_hasErrors` and
  therefore `ExitCode` are unchanged.

**WriteError**: Writes an error message, sets the error state, and records to the log file.

- *Parameters*: `string message` — the error message.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` is true; message is on stderr in red (unless `Silent`) and in the log file (if
  open).

**Dispose**: Disposes the log file writer and both file scopes.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: A log whose opening was still pending is dropped, never opened (its path was not compared with
  every file of the project, and the log replaces whatever is at its path), `_logWriter` is disposed and set to null,
  and the scope is released even when closing the log
  failed (and the host scope is released even when releasing the content scope failed). Every log entry was flushed when
  it was written (`AutoFlush`), so closing the file loses nothing. May be called more than once.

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
level argument", or "a base argument"), a `--file-access` value that is not `follow`, `within`, or `block` ("Option
value '{value}' is not valid; --file-access takes follow, within, or block."), or `--allow-root` combined with
`--file-access follow` ("Option value '--allow-root' is not valid; it cannot be used with --file-access follow."); it
throws `PathException` (an `ArgumentException`) for a root that does not exist, with the message of FileScope. A token
that is one of the tool's own option names (an exact match against the parser's list of known options) is treated as a
missing value, so `--log --silent` is an error rather than a log file named `--silent`; any other value, including one
that starts with `-`, is accepted. The exception is created without a parameter name, so its message is exactly the text
above with no `(Parameter 'args')` suffix. It throws `InvalidOperationException` ("Failed to open log file '{path}':
{detail}") when the `--log` file is also an input file (`{detail}` is "the file is also an input file"), a project file,
a theme file, or the output file ("the file is also the output file"), when the host scope refuses the log path (a
malformed path; the roots and the link mode of the content do not apply to a log), when the folder of the `--log` file
cannot be created, or when the file cannot be opened; an input file, a project file, a theme file, or an output file is
never opened or changed by the log. The exception that FileScope or the file system raised is kept as the inner
exception. These exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not throw for the console channels. A failure to write the log file
(for example a full disk) is not hidden: it surfaces as an `IOException` from the method that wrote the entry, because
the log is audit evidence and losing it silently would be worse than failing; `WriteError` has set the error state
before it writes, so the exit code stays 1. `Program.Main` reports the exception as an expected failure.

`Dispose` never throws: a failure while closing the log file, or while releasing a scope
(an `IOException` or `UnauthorizedAccessException`) is ignored, since every entry was already flushed and a scope holds
nothing that is still pending; the scopes are released in nested `finally` blocks, so a failure to close the log or the
first scope never keeps another open.

#### Dependencies

- **FileScope** (Shared Package) — `Scope.Trusted`, `Scope.Create`, `Scope.CreateOrReplace` (through the host
  scope), `Scope.TryGetRealPath`,
  `Scope.TryIsSameFile`, `Scope.Resolve`, `LinkMode`, `ScopeOptions`, and `PathIdentity`.
- **PrintMarkLibrary** — the `PageSize` and `PdfALevel` enumerations are the types of the `PageSize` and `PdfA`
  properties.
- **.NET BCL** — `Console` and `StreamWriter`.

#### Callers

- **Program** — creates `Context` via `Context.Create` and calls `WriteLine` and `WriteError`.
- **CompileCommand** — reads the input files, the project files, the output file, the options (including `Meta`,
  `Strict`, `ThemeFiles`, `PdfA`, `AttachSources`, and `SystemFonts`), and both file scopes (`Files` and `Host`), and
  calls `IsSameFile`, `WriteLine`, `WriteWarning`, and `WriteError`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine`, `WriteError`, `FindCollision`, and `Host`
  (the results file); it also creates a `Context` of its own for each self-validation test.
