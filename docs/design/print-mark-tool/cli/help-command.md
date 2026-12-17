### HelpCommand

![Cli Structure](CliView.svg)

#### Purpose

`HelpCommand` answers the `printmark help` command from the help cards of the PrintMark library (`PrintMarkHelp`) and
the help cards that are embedded in the tool assembly. It is the only unit of the tool that references the HelpCards
library. The library cards explain the files that a user writes, without any command-line text; the tool adds the
command line.

#### Data Model

**ToolName**: `string` constant — `printmark`, the name of the tool as the user types it. The usage lines, the index
preamble, and the `{{tool}}` token of the cards are derived from it; `CompileCommand` and `Program` use it in their
usage messages.

**RootCardIds**: `string[]` — the ids of the root cards, which are the topics that `printmark help` lists: the roots of
the library (`PrintMarkHelp.RootIds`: `project`, `metadata`, `markdown`, `navigation`, `theme`, `signatures`,
`revisions`, `attachments`, `pdfa`, `errors`, `limits`, and `files`) followed by `getting-started`, `command-line`, and
`self-validation`. It is the one list of topics; a missing or extra root card fails the catalog. The library roots come
first because HelpCards orders the roots of each source separately, in the order in which the sources were added.

**Tags**: the closed tag vocabulary is the one of the library (`HelpTags`, applied with `PrintMarkHelp.Configure`):
every card needs a scope tag, and the three topics of the tool carry `hosting` (`command-line` also `file-access`).

**Cards**: `HelpSource` (private, static) — the cards embedded in the tool assembly, which import the source of the
library (`HelpSource.Imports`) so that an overlay can extend a library card and a link can name a library card by its
local id. Creating the source reads nothing. The source is named `printmark-tool`; the source of the library is named
`printmark-library`.

**Default**: `HelpCommand` (static) — the instance used by the tool; it writes to the console.

**_cli**: `HelpCli` — the command-line helper of HelpCards, created from `CreateOptions`. It is immutable and keeps no
state between calls.

**Help cards**: the Markdown files under `src/DemaConsulting.PrintMark.Tool/Help/`, embedded by the HelpCards build
targets: `_source.md`, the topics `getting-started.md`, `command-line.md`, and `self-validation.md`, and the overlay
cards that extend a library card (`extends: <card id>`): `project.md`, `metadata.md`, `theme.md`, `pdfa.md`,
`attachments.md`, `errors.md`, and `files.md`. An overlay adds only `command` examples (each states its `exit` and
`expect`, and runs in a scratch folder that holds the `source` examples of the card it extends) and a `## Command line`
section: the options that control what the card describes (`--project`, `--output`, `--title`, `--author`, `--meta`,
`--theme`, `--pdfa`, `--attach-sources`, `--strict`, `--file-access`, and `--allow-root`). The rules for writing cards
are in the *Help Cards* section of `CONTRIBUTING.md`. The `command-line` card is the reference for the options of the
tool: the Markdown and project file arguments, `--project`, `--output`, the document options (`--title`, `--author`,
`--subject`, `--keywords`, `--language`, `--meta`), `--strict`, `--theme`, `--page-size`, `--justify`,
`--number-headings`, `--pdfa`, `--attach-sources`, the general options (`--version`, `--help`, `--silent`, `--log`, and
`--validate` with `--results`, its legacy alias `--result`, and `--depth`), and the file access options (`--file-access`
and `--allow-root`), so it must change whenever an option of `Context` is added or changed; the short usage text of
`Program.PrintHelp` lists the same options. The cards state the determinism contract with its qualifications (the same
input files, options, and .NET runtime, with the same `SOURCE_DATE_EPOCH` or none, give an identical file), say exactly
what `--strict` makes an error and what stays a warning (see *CompileCommand*), name the legacy `--result` alias, and
show a restored local tool as `dotnet tool run printmark` and a global tool as `printmark`; `dotnet printmark` is not a
valid way to run a local tool and must not appear in a card (the tests check for it).

#### Key Methods

**TryRun**: Runs the help command when the arguments start with the `help` verb.

- *Parameters*: `string[] args` — the command-line arguments of the tool; `out int exitCode` — receives the exit code
  when the command was answered.
- *Returns*: `bool` — `true` when the command was answered; `false` when the tool should continue with its own option
  parser.
- *Preconditions*: None.
- *Postconditions*: When `false` is returned, nothing was written.

Delegates to `HelpCli.TryRun`, which builds the catalog only after the verb was recognized.

**Footer**: Gets the one-line pointer to the help command that ends the usage text, without building the catalog.

**CreateOptions**: Creates the options of the command-line helper.

- *Parameters*: optional `TextWriter` output and error writers (`null` for the console) and an optional version.
- *Returns*: `HelpCliOptions` — the tool name, the version (`Program.Version` unless given), the catalog configuration
  (`PrintMarkHelp.Configure`, the embedded cards of the tool, and `RootCardIds`), the usage lines, the index preamble,
  the exit codes (0 and 1), and the writers.
- *Preconditions*: None.
- *Postconditions*: `GetCatalogConfiguration` of the options gives the tests the composition that the tool ships.

**Create**: Creates a help command that writes to the given writers, with an optional version to show instead of
`Program.Version`; used by tests, which fix the version so that the measured width of a card does not depend on how the
build stamps the tool.

#### Error Handling

`TryRun` does not throw for user input; the library writes errors to the error writer and returns the exit code. The
exit codes follow the one rule of the tool (see *Help Command* in the system design): `CreateOptions` sets
`HelpCliOptions.ExitCodes` to 0 for success and 1 for both a usage error (a wrong argument, an unknown option, an
option without its value, an unknown or ambiguous topic) and an internal error (a defective catalog), instead of the
defaults 0, 2, and 70 of HelpCards. Answers go to the output writer and errors to the error writer. The validation test
reports every card defect at build time, so a defective catalog is not shipped.

The command is answered before the options are parsed, so no `Context` exists and the output and error providers of
HelpCards are not used: routing the answers through a `Context` would mean parsing the options a second time just for
help.

#### Dependencies

- **HelpCards** (OTS) — `HelpCli`, `HelpCliOptions`, `HelpSource`, and `HelpCatalogBuilder`; see *HelpCards*, the OTS
  integration design.
- **PrintMarkHelp** (library) — `PrintMarkHelp.Source` (imported by the cards of the tool), `PrintMarkHelp.RootIds`, and
  `PrintMarkHelp.Configure` (the closed vocabulary of tags); see *PrintMarkHelp Design*.
- **Program** — `Program.Version` supplies the version shown in the index and the `{{version}}` token.

#### Callers

- **Program** — `Program.Main` calls `HelpCommand.Default.TryRun` before `Context.Create`, and `Program.PrintHelp` ends
  the usage text with `HelpCommand.Default.Footer`.
- **CompileCommand** — reads `HelpCommand.ToolName` for its usage message.
