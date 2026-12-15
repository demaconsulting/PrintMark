### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its single responsibility
is to parse the argument list, expose the parsed values as read-only properties (an option that the user did not give is
unset, never a default, so that a project or a theme can decide), own the file scope of the run (the
link mode and roots that the user chose), own the three output channels (standard output, standard error, and the log
file), decide whether two paths name one file, and derive the exit code from whether any errors were reported.

#### Data Model

**_logWriter**: `StreamWriter?` — Log file writer; `null` when logging is not active.

**_logFile**: `string?` — the path of the log file as given, and **_logRealPath**: `string?` — its real path, found
before the log was opened (on Windows an open log cannot be queried through its path); both `null` when logging is not
active.

**Files**: `Scope` — the FileScope scope through which every file of the run is read and written: a trusted scope
(links followed, no roots, base folder the working directory taken once when the scope is created) by default, or a
contained scope for `--file-access within` and `block`. The context owns it and disposes it.

**_hasErrors**: `bool` — Set to `true` on the first `WriteError` call; once set, cannot return to `false` within the
same invocation.

**Version**: `bool` — `true` when `-v` or `--version` was present in the argument list.

**Help**: `bool` — `true` when `-?`, `-h`, or `--help` was present in the argument list.

**Silent**: `bool` — `true` when `--silent` was present in the argument list.

**Validate**: `bool` — `true` when `--validate` was present in the argument list.

**ResultsFile**: `string?` — Path supplied after `--results` or `--result`, or `null` if neither flag was present.

**HeadingDepth**: `int` — Heading depth for markdown output; valid range 1–6, default 1; supplied via `--depth`.

**InputFiles**: `IReadOnlyList<string>` — the arguments that are not options and are not YAML files, in the order given;
empty by default.

**ProjectFiles**: `IReadOnlyList<string>` — the values of `--project` and every argument that is not an option and ends
with `.yaml` or `.yml` (in any letter case), in the order given; empty by default. A native `printmark.yaml` and a
Pandoc defaults file are told apart when the library loads the file, not here.

**Meta**: `IReadOnlyList<KeyValuePair<string, string>>` — the `--meta` options as key and value in the order given. The
value is split at the first equals sign, the key is trimmed, and the value is kept as written; the key is a dotted path
into the metadata, such as `author.0.name`.

**Strict**: `bool` — `true` when `--strict` was present (warnings are errors); `false` by default.

**ThemeFiles**: `IReadOnlyList<string>` — the values of the `--theme` options in the order given; empty by default. They
apply after the theme files of a project and below its overrides.

**OutputFile**: `string?` — Path supplied after `-o` or `--output`, or `null` when none was given.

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

**FileAccess**, **AllowRoots** (private to the parser): the link mode of the last `--file-access` (`follow`, `within`,
or `block`, in any letter case; none when absent) and the folders of every `--allow-root`.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all properties set.
- *Preconditions*: `args` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: All properties reflect the parsed argument state; the file scope exists; the log file is open if
  `--log` was supplied, and no input file or output file was replaced by it.

Delegates to the private `ArgumentParser` helper to parse the arguments, then creates the file scope with `CreateScope`
and opens the log file by calling `OpenLogFile` if `--log` was present. `CreateScope` follows the command-line contract
of FileScope: without `--file-access` and `--allow-root` the scope is trusted (`Scope.Trusted()`, which reads the
working directory once); `--allow-root` alone implies `within`; `--allow-root` with an explicit `--file-access follow`
is an error; for `within` and `block` the scope is created with `Scope.Create` from the base folder of the trusted
scope, the link mode, and the roots (a relative root is resolved against the working directory, and without a root the
only root is the working directory), and FileScope refuses a root that does not exist. All of this happens before any
input is read. Opening the log replaces the file at its path, so `OpenLogFile` first checks with `FindCollision` that
the log file is not an input file and not the output file, and throws before anything is opened or created when it is;
the check needs only the parsed arguments, so it is made at the open and the open is not deferred until the inputs and
the output have been validated by `CompileCommand`. `OpenLogFile` then opens the log with `Scope.CreateOrReplace`, which
creates the folders that do not exist yet, keeps the previous log when the open fails, and replaces a link or hard link
at the path as a name instead of writing through it, and wraps the stream in a `StreamWriter` with `AutoFlush`; if the
open fails, a `finally` block disposes the half-built context so that its scope is not leaked (no exception is caught).
The parser reads the arguments left to right. An argument that names an option sets the matching value, taking the next
argument as its value when the option has one (`--project`, `--theme`, `--meta`, and `--pdfa` among them, with their
value checks described under *Error Handling*; `--strict`, `--justify`, `--number-headings`, and `--attach-sources` take
none). An argument that starts with a dash and is not a known option is an error; any other argument is a project file
when it ends with `.yaml` or `.yml` and an input file otherwise. Throws `ArgumentException` for unknown or malformed
arguments; throws `InvalidOperationException` if the log file is an input file or the output file, if the scope refuses
the path, if the folder cannot be created, or if the log file cannot be opened.

**IsSameFile**: Decides whether two paths name the same file.

- *Parameters*: `string first`, `string second` — paths as the user wrote them.
- *Returns*: `bool`.
- *Preconditions*: Neither path is malformed (`ArgumentException`, a `PathException`, otherwise).
- *Postconditions*: True when the real paths are equal under `PathIdentity.Comparer` (`Scope.TryGetRealPath`, which
  resolves links, junctions, dot segments, and the on-disk spelling, also for a file that does not exist yet; the
  lexically resolved path when the scope cannot report one), or when both exist and `Scope.TryIsSameFile` finds the same
  file identity (two hard links of one file). A path that the scope refuses is the same as nothing; the operation that
  uses the path reports the refusal.

**FindCollision**: Finds out why a report file must not replace the file at a path.

- *Parameters*: `string path` — the path of the log file or the results file.
- *Returns*: `string?` — "the file is also an input file", "the file is also the output file", "the file is also the log
  file", or `null`.
- *Preconditions*: The path is not malformed.
- *Postconditions*: Nothing was created or changed. The path of the open log is compared by its lexical resolution and
  by the real path found before it was opened, because on Windows the handle of the open log allows no other open that
  does not share deletion.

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

**Dispose**: Disposes the log file writer and the file scope.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_logWriter` is disposed and set to null, and the scope is released. Every log entry was flushed
  when it was written (`AutoFlush`), so closing the file loses nothing. May be called more than once.

#### Error Handling

`Context.Create` throws `ArgumentNullException` when `args` is null, `ArgumentException` for any unrecognized option
("Unsupported argument '{arg}'"), missing required value ("{option} requires {description}"), a `--depth` that is not a
whole number from 1 to 6 ("--depth requires an integer between 1 and 6 for ..."), or page size that is not `letter` or
`a4` ("--page-size requires 'letter' or 'a4', not '{value}'"; the comparison ignores case), a `--pdfa` level that is not
`none`, `a3a`, `a3b`, or `a3u` ("--pdfa requires 'none', 'a3a', 'a3b', or 'a3u', not '{value}'"; the comparison ignores
case), a `--meta` value without an equals sign or with an empty key ("--meta requires key=value, not '{value}'"), a
missing `--project`, `--theme`, `--meta`, or `--pdfa` value ("{option} requires a project file argument", "a theme file
argument", "a key=value argument", or "a level argument"), a `--file-access` value that
is not `follow`, `within`, or `block` ("Option value '{value}' is not valid; --file-access takes follow, within, or
block."), or `--allow-root` combined with `--file-access follow` ("Option value '--allow-root' is not valid; it cannot
be used with --file-access follow."); it throws `PathException` (an `ArgumentException`) for a root that does not exist,
with the message of FileScope. A token that is one of the tool's own option names (an exact match against the parser's
list of known options) is treated as a missing value, so `--log --silent` is an error rather than a log file named
`--silent`; any other value, including one that starts with `-`, is accepted. The exception is created without a
parameter name, so its message is exactly the text above with no `(Parameter 'args')` suffix. It throws
`InvalidOperationException` ("Failed to open log file '{path}': {detail}") when the `--log` file is also an input file
(`{detail}` is "the file is also an input file") or the output file ("the file is also the output file"), when the scope
refuses the log path (a path outside the roots, or a link that the mode refuses), when the folder of the `--log` file
cannot be created, or when the file cannot be opened; an input file or an output file is never opened or changed by the
log. These exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not throw for the console channels. A failure to write the log file
(for example a full disk) is not hidden: it surfaces as an `IOException` from the method that wrote the entry, because
the log is audit evidence and losing it silently would be worse than failing; `WriteError` has set the error state
before it writes, so the exit code stays 1. `Program.Main` reports the exception as an expected failure.

`Dispose` never throws: a failure while closing the log file is ignored, since every entry was already flushed.

#### Dependencies

- **FileScope** (Shared Package) — `Scope.Trusted`, `Scope.Create`, `Scope.CreateOrReplace`, `Scope.TryGetRealPath`,
  `Scope.TryIsSameFile`, `Scope.Resolve`, `LinkMode`, `ScopeOptions`, and `PathIdentity`.
- **PrintMarkLibrary** — the `PageSize` and `PdfALevel` enumerations are the types of the `PageSize` and `PdfA`
  properties.
- **.NET BCL** — `Console` and `StreamWriter`.

#### Callers

- **Program** — creates `Context` via `Context.Create` and calls `WriteLine` and `WriteError`.
- **CompileCommand** — reads the input files, the project files, the output file, the options (including `Meta`,
  `Strict`, `ThemeFiles`, `PdfA`, and `AttachSources`), and the file scope, and calls `IsSameFile`, `WriteLine`,
  `WriteWarning`, and `WriteError`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine`, `WriteError`, `FindCollision`, and `Files`;
  it also creates a `Context` of its own for each self-validation test.
