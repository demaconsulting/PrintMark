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
- *Preconditions*: `args` is not null.
- *Postconditions*: All properties reflect the parsed argument state; the log file is open if `--log` was supplied.

Delegates to the private `ArgumentParser` helper to parse the arguments, then opens the log file by calling
`OpenLogFile` if `--log` was present. `OpenLogFile` first calls `PathHelpers.CreateParentDirectory` so that a log file
in a folder that does not exist yet can be written. The parser reads the arguments left to right. An argument that
names an option sets the matching value, taking the next argument as its value when the option has one. An argument
that starts with a dash and is not a known option is an error; any other argument is an input file. Throws
`ArgumentException` for unknown or malformed arguments; throws `InvalidOperationException` if the folder cannot be
created or the log file cannot be opened.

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
- *Postconditions*: `_logWriter` is disposed and set to null; any buffered log content is flushed.

#### Error Handling

`Create` throws `ArgumentException` for any unrecognized option ("Unsupported argument '{arg}'"), missing required
value ("{option} requires {description}"), or page size that is not `letter` or `a4` ("--page-size requires 'letter'
or 'a4', not '{value}'"; the comparison ignores case). A token that is one of the tool's own option names (an exact
match against the parser's list of known options) is treated as a missing value, so `--log --silent` is an error
rather than a log file named `--silent`; any other value, including one that starts with `-`, is accepted. The
exception is created without a parameter name, so its message is exactly the text above with no `(Parameter 'args')`
suffix. It throws `InvalidOperationException` ("Failed to open log file '{path}': {detail}") when the folder of the
`--log` file cannot be created or the file cannot be opened. Both exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not throw; they write to whichever output channels are available.

`Dispose` does not throw; any disposal errors are silently ignored.

#### Dependencies

- **PathHelpers** — `CreateParentDirectory` creates the folder of the log file.
- **PrintMarkLibrary** — the `PageSize` enumeration is the type of the `PageSize` property.
- **.NET BCL** — `Console`, `StreamWriter`, and `Path`.

#### Callers

- **Program** — creates `Context` via `Context.Create` and calls `WriteLine` and `WriteError`.
- **CompileCommand** — reads the input files, the output file, and the options, and calls `WriteLine`,
  `WriteWarning`, and `WriteError`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine` and `WriteError`; it also creates a
  `Context` of its own for each self-validation test.
