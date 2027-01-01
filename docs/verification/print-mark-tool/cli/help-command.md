### HelpCommand Verification

This document describes the unit-level verification strategy for the `HelpCommand` unit.

#### Verification Approach

`HelpCommand` is verified with unit tests defined in `HelpCommandTests.cs`. Each test creates a help command with
`HelpCommand.Create`, which writes to in-memory writers instead of the console. No mocking is applied: the tests use the
real help cards of the library and of the tool and the real HelpCards library, documented dependencies of the unit.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The help verb prints the topic index, and an argument list that does not start with it is not answered and writes
  nothing.
- The options `--search`, `--example`, and `--json` answer with exit code 0.
- An unknown topic, an unknown option, and an option without its value are written to the error writer, nothing goes
  to the output writer, and the exit code is 1 (the mapping of HelpCards' codes 2 and 70 to 1 is part of the shipped
  options).
- The shipped catalog passes validation with warnings treated as errors, has exactly the roots of the library and the
  three root topics of the tool, and tags every card with a scope tag of the closed vocabulary.
- The topics of the library cards that the tool extends print the library text with the command line of the tool.
- The topic `command-line` lists every option that the tool accepts and states what `--strict` makes an error; no card
  gives an unqualified promise of identical output.
- The command examples of the cards give the stated exit codes and output against the built tool; that is verified at
  the system level (see *PrintMark Tool Verification*,
  `PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`), not by the unit tests.
- Every card prints in lines of at most 120 characters, through `HelpCommand.TryRun`.

#### Test Scenarios

**HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero**: `TryRun` is called with `["help"]`; it answers with exit
code 0 and the output has the `Help topics (printmark help <topic>):` header followed by an `id  description` row for
every root topic. This scenario is tested by `HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero`.

**HelpCommand_TryRun_NotHelpVerb_ReturnsFalseAndWritesNothing**: `TryRun` is called with a normal command line and with
`["--silent", "help"]` (the verb in the wrong place); it returns `false` for both and neither writer received any text.
This scenario is tested by `HelpCommand_TryRun_NotHelpVerb_ReturnsFalseAndWritesNothing`.

**HelpCommand_TryRun_SearchExampleAndJsonOptions_AnswerWithExitCodeZero**: `TryRun` is called with
`help --search silent`, `help command-line --example compile`, and `help --json`; each answers with exit code 0, the
search lists the `command-line` topic, the example prints the command `printmark guide.md --output guide.pdf`, the JSON
answer starts a JSON document, and the error writer stays empty. This scenario is tested by
`HelpCommand_TryRun_SearchExampleAndJsonOptions_AnswerWithExitCodeZero`.

**HelpCommand_TryRun_UnknownTopic_ReturnsOneAndWritesError**: `TryRun` is called with `help no-such-topic`; it answers
with exit code 1, the output writer is empty, and the error writer names the topic and lists the known topics. This
scenario is tested by `HelpCommand_TryRun_UnknownTopic_ReturnsOneAndWritesError`; it gives the evidence for the errors
and for the exit code.

**HelpCommand_TryRun_UnknownOption_ReturnsOneAndWritesError**: `TryRun` is called with an option that does not exist and
with `--example` that lacks its value; both answer with exit code 1, the output writer is empty, and the error writer
names the option. This scenario is tested by `HelpCommand_TryRun_UnknownOption_ReturnsOneAndWritesError`.

**HelpCommand_CreateOptions_ExitCodes_UseZeroForSuccessAndOneForEveryFailure**: The shipped options are created; the
exit code of success is 0 and the exit codes of a usage error and of an internal error (a defective catalog) are both

1. A defective catalog cannot be provoked from the shipped cards, so its code is verified through this mapping. This
scenario is tested by `HelpCommand_CreateOptions_ExitCodes_UseZeroForSuccessAndOneForEveryFailure`.

**HelpCommand_CreateOptions_ShippedCatalog_PassesValidation**: The catalog configuration from `CreateOptions` is
validated with warnings treated as errors; no defect is reported, which proves that the root cards are exactly
`RootCardIds`, that every card carries a scope tag, that the cards of the library and of the tool are within the limits
for cards and root index pages, and that every command example parses as a command line of the
tool. This scenario is tested by `HelpCommand_CreateOptions_ShippedCatalog_PassesValidation`.

**HelpCommand_TryRun_GettingStartedTopic_UsesDotnetToolRunForLocalTools**: `TryRun` is called with
`help getting-started`; the answer contains `dotnet tool run printmark` and does not contain `dotnet printmark`, which
is not a valid way to run a local tool. This scenario is tested by
`HelpCommand_TryRun_GettingStartedTopic_UsesDotnetToolRunForLocalTools`.

**HelpCommand_TryRun_CommandLineTopic_ListsEveryOption**: `TryRun` is called with `help command-line`; the answer names
every option that the tool accepts (the document options, `--strict`, `--theme`, the general options with `--log`, the
file access options, and `--validate` with `--results`, the legacy alias `--result`, and `--depth`), and the checks are
aggregated so that one run reports every option that is missing. This scenario is tested by
`HelpCommand_TryRun_CommandLineTopic_ListsEveryOption`.

**HelpCommand_TryRun_CommandLineTopic_StatesStrictScope**: `TryRun` is called with `help command-line`; the answer
states that a link or anchor without a target, an image that is not drawn, missing, or unreadable (in a figure or a
page layer), the warnings found while the project, its metadata, and its themes are loaded, a field without a value in
the `output` file name, and a PDF/A finding are errors that exit 1 and write no PDF file, that other warnings and raw
HTML stay warnings, and not the earlier statement that a character the fonts lack stays a warning. This scenario is
tested by `HelpCommand_TryRun_CommandLineTopic_StatesStrictScope`.

**HelpCommand_TryRun_CommandLineTopic_NamesEveryCodeThatStrictModeMakesAnError**: `TryRun` is called with
`help command-line`; the section "What becomes an error" of the strict card of the library is read (the library tests
prove that card against the compiler), and the answer names every code in it (including `PM0035`, `PM0038`, `PM0044`,
and `PM0045`) except the warnings of loading a project, which it states as a group, and says that information stays
information (`PM0046`). This scenario is tested by
`HelpCommand_TryRun_CommandLineTopic_NamesEveryCodeThatStrictModeMakesAnError`.

**HelpCommand_TryRun_SelfValidationTopic_NamesTheResultAlias**: `TryRun` is called with `help self-validation`; the
answer names `--results <file>` and its alias `--result`. This scenario is tested by
`HelpCommand_TryRun_SelfValidationTopic_NamesTheResultAlias`.

**HelpCommand_TryRun_Topics_StateQualifiedDeterminism**: `TryRun` prints the topic `command-line` and every card of the
shipped catalog; the topic names `SOURCE_DATE_EPOCH` and the same input, options, and .NET runtime, and no card says
"identical for identical input". This scenario is tested by `HelpCommand_TryRun_Topics_StateQualifiedDeterminism`.

**HelpCommand_CreateOptions_ShippedCatalog_HasLibraryAndToolRoots**: The shipped catalog is built; its root topics are
exactly the roots of the library followed by `getting-started`, `command-line`, and `self-validation`. This scenario is
tested by `HelpCommand_CreateOptions_ShippedCatalog_HasLibraryAndToolRoots`.

**HelpCommand_CreateOptions_ShippedCatalog_EveryCardHasAScopeTag**: Every card of the shipped catalog has a scope tag of
the closed vocabulary of the library and no tag outside it, and every card of the tool carries the tag `hosting`. This
scenario is tested by `HelpCommand_CreateOptions_ShippedCatalog_EveryCardHasAScopeTag`.

**HelpCommand_CreateOptions_ShippedCatalog_MergesLibraryCardsAndOverlays**: For each of the overlays of the tool, the
merged card comes from the source of the library, has the title and the body of the library card followed by a
`## Command line` section, keeps the examples of the library card first, and adds only command examples that state
their expected output; a library card without an overlay is unchanged. This scenario is tested by
`HelpCommand_CreateOptions_ShippedCatalog_MergesLibraryCardsAndOverlays`.

**HelpCommand_TryRun_LibraryTopic_PrintsTheCardWithToolOverlay**: `TryRun` is called with `help project`; the answer
has the library text (the version line of a project) and the command line that the overlay adds, and the error writer is
empty. This scenario is tested by `HelpCommand_TryRun_LibraryTopic_PrintsTheCardWithToolOverlay`.

**HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth**: Every card of the shipped catalog is printed through
`HelpCommand.TryRun`, created with a fixed, long prerelease version in place of the build's version, with its links and
tokens expanded; each exits with code 0 and has no line longer than 120 characters. This scenario is tested by
`HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth`.

**HelpCommand_TryRun_ProjectTopic_NamesAllowRootForASharedProject**: The topic `project` is printed; it names a shared
project, the fix `--allow-root docs`, and running from the repository root. This scenario is tested by
`HelpCommand_TryRun_ProjectTopic_NamesAllowRootForASharedProject`.
