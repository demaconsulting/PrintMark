### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its single responsibility
is to parse the argument list, expose the parsed values as read-only properties, own the three output channels
(standard output, standard error, and the log file), and derive the exit code from whether any errors were reported.

#### Data Model

**_logWriter**: `StreamWriter?` — Log file writer; `null` when logging is not active.

**_hasErrors**: `bool` — Set to `true` on the first `WriteError` call; once set, cannot return to `false` within the
same invocation.

**Version**: `bool` — `true` when `-v` or `--version` was present in the argument list.

**Help**: `bool` — `true` when `-?`, `-h`, or `--help` was present in the argument list.

**Silent**: `bool` — `true` when `--silent` was present in the argument list.

**Validate**: `bool` — `true` when `--validate` was present in the argument list.

**ResultsFile**: `string?` — Path supplied after `--results` or `--result`, or `null` if neither flag was present.

**HeadingDepth**: `int` — Heading depth for markdown output; valid range 1–6, default 1; supplied via `--depth`.

**InputFiles**: `IReadOnlyList<string>` — the arguments that are not options, in the order given; empty by default.

**OutputFile**: `string?` — Path supplied after `-o` or `--output`, or `null` when none was given.

**Title**, **Author**, **Subject**: `string?` — the values of `--title`, `--author`, and `--subject`, or `null`. A null
title lets the compiler choose one.

**Keywords**: `IReadOnlyList<string>` — the entries of every `--keywords` option, split at commas, trimmed, with empty
entries dropped; empty by default.

**Language**: `string?` — the value of `--language`, or `null` for the default of the compiler.

**PageSize**: `PageSize` — the library's page size; `Letter` by default, `A4` after `--page-size a4`.

**Justify**, **NumberHeadings**: `bool` — `true` when `--justify` and `--number-headings` were present.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all properties set.
- *Preconditions*: `args` is not null (`ArgumentNullException` otherwise).
- *Postconditions*: All properties reflect the parsed argument state; the log file is open if `--log` was supplied, and
  no input file or output file was truncated by it.

Delegates to the private `ArgumentParser` helper to parse the arguments, then opens the log file by calling
`OpenLogFile` if `--log` was present. Opening a file for writing truncates it, so `OpenLogFile` first checks that the
log file is not an input file and not the output file, with `FileIdentity.IsSameFile` (links and letter case are
resolved the way `CompileCommand` resolves them), and throws before anything is opened or created when it is; the check
needs only the parsed arguments, so it is made at the open and the open is not deferred until the inputs and the output
have been validated by `CompileCommand`. `OpenLogFile` then calls `PathHelpers.CreateParentDirectory` so that a log file
in a folder that does not exist yet can be written. The parser reads the arguments left to right. An argument that names
an option sets the matching value, taking the next argument as its value when the option has one. An argument that
starts with a dash and is not a known option is an error; any other argument is an input file. Throws
`ArgumentException` for unknown or malformed arguments; throws `InvalidOperationException` if the log file is an input
file or the output file, if the folder cannot be created, or if the log file cannot be opened.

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

**Dispose**: Disposes the log file writer.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_logWriter` is disposed and set to null. Every log entry was flushed when it was written
  (`AutoFlush`), so closing the file loses nothing. May be called more than once.

#### Error Handling

`Context.Create` throws `ArgumentNullException` when `args` is null, `ArgumentException` for any unrecognized option
("Unsupported argument '{arg}'"), missing required value ("{option} requires {description}"), a `--depth` that is
not a whole number from 1 to 6 ("--depth requires an integer between 1 and 6 for ..."), or page size that is not
`letter` or `a4` ("--page-size requires 'letter' or 'a4', not '{value}'"; the comparison ignores case). A token that
is one of the tool's own option names (an exact match against the parser's list of known options) is treated as a
missing value, so `--log --silent` is an error rather than a log file named `--silent`; any other value, including one
that starts with `-`, is accepted. The exception is created without a parameter name, so its message is exactly the
text above with no `(Parameter 'args')` suffix. It throws `InvalidOperationException` ("Failed to open log file
'{path}': {detail}") when the `--log` file is also an input file (`{detail}` is "the file is also an input file") or the
output file ("the file is also the output file"), when the folder of the `--log` file cannot be created, or when the
file cannot be opened; an input file or an output file is never opened or changed by the log. These
exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not throw for the console channels. A failure to write the log file
(for example a full disk) is not hidden: it surfaces as an `IOException` from the method that wrote the entry, because
the log is audit evidence and losing it silently would be worse than failing; `WriteError` has set the error state
before it writes, so the exit code stays 1. `Program.Main` reports the exception as an expected failure.

`Dispose` never throws: a failure while closing the log file is ignored, since every entry was already flushed.

#### Dependencies

- **FileIdentity** — `IsSameFile` decides whether the log file is an input file or the output file.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the log file.
- **PrintMarkLibrary** — the `PageSize` enumeration is the type of the `PageSize` property.
- **.NET BCL** — `Console`, `StreamWriter`, and `Path`.

#### Callers

- **Program** — creates `Context` via `Context.Create` and calls `WriteLine` and `WriteError`.
- **CompileCommand** — reads the input files, the output file, and the options, and calls `WriteLine`,
  `WriteWarning`, and `WriteError`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine` and `WriteError`; it also creates a
  `Context` of its own for each self-validation test.
