## Program Verification

This document describes the unit-level verification strategy for the `Program` unit.

### Verification Approach

`Program` is verified with unit tests defined in `ProgramTests.cs`. Because `Program` directly instantiates `Context`
from real arguments and calls `Validation.Run` and `CompileCommand.Run` when needed, no mocking is required. Tests pass
controlled argument arrays and assert on captured console output and exit codes. The compilation itself is verified
with the `CompileCommand` unit; here only the dispatch to it is observed, through the missing-input error that an empty
argument array provokes and through a small project in a scratch folder (`--project`) whose PDF file is read back.

### Test Environment

N/A - standard test environment. The project dispatch scenario writes a Markdown file, a project file, and the PDF file
into a scratch folder of FileScope (`ScratchDirectory`) in the temporary folder of the operating system and deletes it
afterwards.

### Acceptance Criteria

- All unit tests pass with zero failures.
- Exit code 0 is returned for all valid flag combinations.
- Exit code 1 is returned when invalid arguments are supplied to `Program.Main`, when no input file is given, and for a
  `help` command that fails (an unknown topic): the tool has one code for an expected failure.
- Exit code 1 and one `Error:` line on stderr are returned for an invalid argument, for a log file that cannot be
  opened, and for every kind of expected failure (argument, operation, file-system, path-format, and bad-data
  exceptions) that is raised through the action seam of `Program.Execute`.
- Any other exception is written as one `Unexpected error:` line and re-thrown, so the runtime ends the process with its
  crash code. The unit evidence is the action seam of `Program.Execute`; the system-level evidence of this contract is
  `PrintMarkTool_UnexpectedError_Raised_ReportsUnexpectedErrorAndCrashesWithRuntimeCode` (in `print-mark-tool.md`),
  which runs the tool process with a test-only startup hook that raises an unexpected exception.
- `Program.Version` returns a non-empty, non-null string.
- `Program.Main` answers the `help` command before the options are parsed, and the usage information lists every option
  of the tool (including the project, theme, PDF/A, attachment, strict, and file access options), the legacy `--result`
  alias and the `--depth` range, and ends with the pointer to the help command.
- A command line that names a project file is handed to the compile command after the banner, and the project is
  compiled to the output file that the command line names.

### Test Scenarios

**Program_Run_WithVersionFlag_DisplaysVersionOnly**: `Program.Run` is called with a context created from
`["--version"]`; the output contains the version string, "Copyright" does not appear, the banner prefix does not
appear, and exit code is 0, confirming version-only output with no banner. This scenario is tested by
`Program_Run_WithVersionFlag_DisplaysVersionOnly`.

**Program_Run_WithHelpFlag_DisplaysUsageInformation**: `Program.Run` is called with a context from `["--help"]`; the
output contains "Usage:", "Compile options:", "General options:", "--version", "--help", and the `help [topic]` usage
line, ends with the pointer to the help command, and exit code is 0. This scenario is tested by
`Program_Run_WithHelpFlag_DisplaysUsageInformation`.

**Program_Run_WithValidateFlag_RunsValidation**: `Program.Run` is called with a context from `["--validate"]`; the
output contains "Total Tests:" and exit code is 0, confirming the self-validation suite is invoked and completes
successfully. This scenario is tested by `Program_Run_WithValidateFlag_RunsValidation`.

**Program_Run_NoArguments_ReportsMissingInput**: `Program.Run` is called with a context from an empty argument
array; the output contains the tool name and copyright notice (the banner, which the version action does not print),
standard error is exactly the line
`Error: No input files. Usage: printmark <input.md>... --output <file.pdf>`, and exit code is 1, confirming that the
compilation is the default action and that it needs input files. This scenario is tested by
`Program_Run_NoArguments_ReportsMissingInput`.

**Program_Version_ReturnsNonEmptyString**: The `Program.Version` static property is read; the returned string is
non-empty and non-null, confirming the version is resolvable from the assembly attributes. This scenario is tested by
`Program_Version_ReturnsNonEmptyString`.

**Program_Main_WithInvalidArgs_ReturnsOne**: `Program.Main` is invoked with `["--invalid-argument"]`; the
exit code is 1, confirming that invalid arguments are caught and handled without re-throwing. This scenario is tested by
`Program_Main_WithInvalidArgs_ReturnsOne`.

**Program_Main_WithUnknownHelpTopic_ReturnsOne**: `Program.Main` is invoked with `["help", "no-such-topic"]`; the exit
code is 1, the single failure code of the tool and not the usage-error code 2 that HelpCards uses by default, and
standard error names the topic. This scenario is tested by `Program_Main_WithUnknownHelpTopic_ReturnsOne`.

**Program_Execute_ExpectedFailure_ReportsErrorAndReturnsOne**: `Program.Execute` is run with an action that throws, in
turn, an `ArgumentException`, `InvalidOperationException`, `IOException`, `FileNotFoundException`,
`DirectoryNotFoundException`, `UnauthorizedAccessException`, `NotSupportedException`, `FormatException`, and
`InvalidDataException`; for each, standard error is exactly one `Error: message` line and the exit code is 1. The
action seam is the only way to raise the types that no real input of the tool provokes; the observable stderr format
and exit code are what is asserted, not the classification method. This scenario is tested by
`Program_Execute_ExpectedFailure_ReportsErrorAndReturnsOne`.

**Program_Execute_UnexpectedFailure_ReportsUnexpectedErrorAndRethrows**: `Program.Execute` is run with an action that
throws a `NullReferenceException`; the same exception is re-thrown to the caller after standard error received exactly
one `Unexpected error: defect` line, so the runtime can record it and the failure is not mistaken for a user error.
This scenario is tested by `Program_Execute_UnexpectedFailure_ReportsUnexpectedErrorAndRethrows`.

**Program_Run_WithHelpFlag_ListsResultAliasAndDepthRange**: `Program.Run` is called with a context from `["--help"]`;
the usage lists `--result <file>` as the legacy alias for `--results` and gives the range `1 to 6` of `--depth`. This
scenario is tested by `Program_Run_WithHelpFlag_ListsResultAliasAndDepthRange`.

**Program_Run_WithHelpFlag_ListsEveryCompileOption**: `Program.Run` is called with a context from `["--help"]`; the
usage contains the `<project.yaml>` argument form and every option of the compile command and the file access options
(`--project`, `--output`, `--title`, `--author`, `--subject`, `--keywords`, `--language`, `--meta`, `--strict`,
`--theme`, `--page-size`, `--justify`, `--number-headings`, `--pdfa`, `--attach-sources`, `--file-access`, and
`--allow-root`), confirming that the usage matches the options that `Context` accepts. This scenario is tested by
`Program_Run_WithHelpFlag_ListsEveryCompileOption`.

**Program_Run_WithHelpFlag_PrintsTheFileAccessHelpLinesVerbatim**: `Program.Run` is called with a context from
`["--help"]`; the usage contains each of the two lines of `FileAccessCommandLine.HelpLines` exactly as FileScope words
them, in the column of the option table, and no line of the usage is longer than 120 characters. This scenario is tested
by `Program_Run_WithHelpFlag_PrintsTheFileAccessHelpLinesVerbatim`.

**Program_Run_WithHelpFlag_DescribesStrictScopeAndResultAlias**: `Program.Run` is called with a context from
`["--help"]`; the `--strict` line of the usage names what the flag makes an error (links, project, metadata, and theme
warnings, and PDF/A findings), the vague wording "Treat warnings as errors" is gone, and `--result <file>` is listed as
the legacy alias. This scenario is tested by `Program_Run_WithHelpFlag_DescribesStrictScopeAndResultAlias`.

**Program_Run_ProjectFile_CompilesProject**: `Program.Run` is called with a context from `--project <project.yaml>` and
`-o <file>.pdf`, where the project lists one Markdown file and sets a title; the output has the banner and the
`Wrote <file> (1 page)` line, the exit code is 0, and the PDF file has the title of the project, confirming that a
project file is dispatched to the compile command as the default action. This scenario is tested by
`Program_Run_ProjectFile_CompilesProject`.

**Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne**: `Program.Main` is invoked with a `--log` path whose
folder name is taken by an existing file; standard error holds one line that starts with
`Error: Failed to open log file` and the exit code is 1, confirming a file failure goes through the expected-error catch
of `Main`. This scenario is tested by `Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne`.

**Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne**: `Program.Main` is invoked with a `--log` path that
contains a NUL character, which is not a valid path on any platform; standard error holds one line that starts with
`Error: Failed to open log file` and the exit code is 1, confirming that the `ArgumentException` of a malformed output
path is reported as an expected error and not as a crash. This scenario is tested by
`Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne`.

**Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne**: `Program.Main` is invoked with `--validate` and
a `--results` path that contains a NUL character; the self-validation summary is printed, standard error starts with
`Error: Failed to write results file:`, and the exit code is 1, confirming the results writer reports a malformed output
path as an expected error. This scenario is tested by
`Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne`.

**Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName**: `Program.Main` is invoked with
`["--invalid-argument"]`; the exit code is 1 and standard error is exactly
`Error: Unsupported argument '--invalid-argument'`, with no `(Parameter 'args')` suffix. This scenario is tested by
`Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName`.

**Program_Main_SeverityBadValue_ReportsTheErrorAndExitsOne**: `Program.Main` is invoked with `--severity` and
`PM9999=error`, `PM0003=fatal`, or `PM0003`, and a Markdown file and an output; the exit code is 1 and standard error is
exactly `Error: Unknown diagnostic code 'PM9999'; see help errors/codes`,
`Error: --severity level must be info, warning, or error, not 'fatal'`, or `Error: --severity requires CODE=level, not
'PM0003'`, before any file is read. `Program_Main_Help_ListsTheSeverityOption` proves that `--help` lists
`--severity <CODE=level>` with the sentence that it beats `--strict` for the code. These scenarios are tested by
`Program_Main_SeverityBadValue_ReportsTheErrorAndExitsOne` and `Program_Main_Help_ListsTheSeverityOption`.

**Program_Main_DeterminismBadValue_ReportsTheErrorAndExitsOne**: `Program.Main` is invoked with
`--creation-date tomorrow`, with `--modification-date 2026-03-01T12:00:00` (no offset), or with `--document-id 1234`,
and a Markdown file and an output; the exit code is 1 and standard error is exactly the `Error:` line that names the
option, the accepted form, and the value, with no parameter name, before any file is read.
`Program_Main_Help_ListsTheDeterminismOptions` proves that `--help` lists `--creation-date <date>` with the sentence
that it beats `SOURCE_DATE_EPOCH`, `--modification-date <date>`, and `--document-id <hex>`. These scenarios are tested
by `Program_Main_DeterminismBadValue_ReportsTheErrorAndExitsOne` and `Program_Main_Help_ListsTheDeterminismOptions`.

**Program_Run_WithShortVersionFlag_DisplaysVersion**: `Program.Run` is called with a context from `["-v"]`; the output
contains the version string and exit code is 0. This scenario is tested by
`Program_Run_WithShortVersionFlag_DisplaysVersion`.

**Program_Run_WithShortHelpFlag_DisplaysUsage**: `Program.Run` is called with a context from `["-h"]`; the output
contains "Usage:" and "Compile options:" and exit code is 0. This scenario is tested by
`Program_Run_WithShortHelpFlag_DisplaysUsage`.

**Program_Run_WithQuestionMarkFlag_DisplaysUsage**: `Program.Run` is called with a context from `["-?"]`; the output
contains "Usage:" and "Compile options:" and exit code is 0. This scenario is tested by
`Program_Run_WithQuestionMarkFlag_DisplaysUsage`.

**Program_Main_WithHelpVerb_PrintsHelpIndex**: `Program.Main` is invoked with `["help"]`, which is not an option; the
captured console output has the help topic index header and an `id  description` row for every root topic, no banner,
and the exit code is 0, confirming the help command is answered before the options are parsed. This scenario is tested
by `Program_Main_WithHelpVerb_PrintsHelpIndex`.
