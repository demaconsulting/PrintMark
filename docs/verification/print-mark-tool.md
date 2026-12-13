# PrintMarkTool System Verification Design

This document describes the system-level verification strategy for PrintMarkTool, the command-line tool `printmark`
that compiles Markdown files into a PDF file with the PrintMark library.

## Verification Approach

System-level verification uses end-to-end integration tests that invoke the tool as a real process via the `Runner.Run`
helper in `IntegrationTests.cs`, in the project `DemaConsulting.PrintMark.Tool.Tests`. Each test exercises the full
stack (argument parsing, dispatch, compilation, and output) and validates both the exit code and the console output. The
tests treat the tool as a black box and assert only on observable results; no internal implementation details are
assumed. The tests of the subsystems and units sit beside them in the same project.

`Runner.Run` merges standard output and standard error into one combined output string. Per-stream assertions (for
example "standard error is empty") are therefore not possible at this level; they are made by the unit and subsystem
tests, and all assertions here are made against the combined output.

The compile scenarios write Markdown files into a fresh scratch folder, run `printmark` on them, and verify the PDF file
by reading the written file back with PdfKit: the page count, the media box (paper size), the title and the other
metadata, the creation date, and the order of the text, which proves that several input files are joined in
command-line order. Determinism is verified by compiling the same inputs twice and comparing the two files byte for
byte. A scenario that sets `SOURCE_DATE_EPOCH` sets it for the child process only, so the test process and parallel
tests are not affected.

The help examples are verified with the example runner of HelpCards. It saves the source examples of each help card to a
fresh scratch folder and calls a delegate for each command example; the delegate runs the built tool in that folder with
`Runner.RunInDirectory`, and the runner compares the exit code and the output with the `exit` and `expect` values of the
example.

## Test Environment

- **Framework**: xUnit v3 running under the .NET SDK on the Microsoft Testing Platform
- **Execution**: `dotnet test` invoked by `build.ps1` and the CI pipeline, for `net10.0` and `net11.0`, on Windows,
  Linux, and macOS
- **Dependencies**: the built tool; no external services, databases, or network access
- **Files**: each test creates its own scratch folder with a unique name in the temporary folder of the operating system
  and deletes it afterwards
- **Isolation**: each test method creates its own data; there is no shared state between tests

All scenarios are expected to produce identical results on all supported runtime and platform combinations.

## Acceptance Criteria

- All integration tests pass with zero failures across all supported runtimes and platforms.
- Exit code 0 is returned for all valid invocations, including a compilation that reports only warnings.
- Exit code 1 is returned for all invalid invocations: no input file, a missing input file, a bad `SOURCE_DATE_EPOCH`,
  an unknown argument, and an error that is found while `--silent` is given.
- The PDF file written by a compilation has the page count, paper size, metadata, and text order that the arguments
  call for, and it is written only when the compilation has no error.
- Compiling the same inputs twice gives identical files, and `SOURCE_DATE_EPOCH` sets the creation date of the file.
- Results files are created at the specified paths when `--results` is used with `--validate`.
- Missing folders of the output, `--log`, and `--results` files are created.
- Silent mode (`--silent`) produces empty combined output.
- The `help` command lists the topics with exit code 0, and exits with code 2 for an unknown topic.
- Every command example in the help cards gives the exit code and output that its card states.
- The platform requirements are proven by the same scenarios passing on Windows, Linux, and macOS and on each target
  framework (source-filtered links in the requirements).

## Test Scenarios

**PrintMarkTool_CompileFile_Provided_WritesPdf**: One Markdown file and `--output <file>.pdf` are passed; the tool exits
with code 0, the combined output reports the file written with its page count, and the file is a PDF file with at least
one page. This scenario is tested by `PrintMarkTool_CompileFile_Provided_WritesPdf`.

**PrintMarkTool_CompileSeveralFiles_Provided_JoinsInOrder**: Several Markdown files are passed in an order that differs
from their alphabetical order; the tool exits with code 0 and the text of the PDF file reads in command-line order. This
scenario is tested by `PrintMarkTool_CompileSeveralFiles_Provided_JoinsInOrder`.

**PrintMarkTool_TitleOption_Provided_SetsPdfTitle**: The `--title` option is passed; the tool exits with code 0 and the
PDF file carries the given title. This scenario is tested by `PrintMarkTool_TitleOption_Provided_SetsPdfTitle`.

**PrintMarkTool_PageSizeOption_A4_WritesA4Pages**: The `--page-size a4` option is passed; the tool exits with code 0 and
the pages of the PDF file have the A4 media box. This scenario is tested by
`PrintMarkTool_PageSizeOption_A4_WritesA4Pages`.

**PrintMarkTool_MetadataOptions_Provided_WrittenToPdf**: The `--author`, `--subject`, `--keywords`, and `--language`
options are passed; the tool exits with code 0 and the PDF file carries the author, subject, keywords, and language.
This scenario is tested by `PrintMarkTool_MetadataOptions_Provided_WrittenToPdf`.

**PrintMarkTool_LayoutOptions_Provided_AppliedToPdf**: The `--justify` and `--number-headings` options are passed; the
tool exits with code 0 and the PDF file differs from the one compiled without them, with the numbered headings in its
text. This scenario is tested by `PrintMarkTool_LayoutOptions_Provided_AppliedToPdf`.

**PrintMarkTool_UnsupportedMarkdown_Warns_ExitsZeroAndWritesPdf**: A Markdown file with a construct that the library
cannot render yet is compiled; the combined output has a `Warning:` line with the file name, the line, and the code of
the diagnostic, the tool exits with code 0, and the PDF file is written. This scenario is tested by
`PrintMarkTool_UnsupportedMarkdown_Warns_ExitsZeroAndWritesPdf`.

**PrintMarkTool_MissingInputFile_Provided_ReportsErrorAndReturnsOne**: An input file that does not exist is passed; the
combined output has the line `Error: Input file '<name>' was not found`, the tool exits with code 1, and no PDF file is
written. This scenario is tested by `PrintMarkTool_MissingInputFile_Provided_ReportsErrorAndReturnsOne`.

**PrintMarkTool_ErrorDiagnostics_Silent_StillReturnsOne**: A missing input file is passed together with `--silent`; the
combined output is empty, yet the tool exits with code 1, confirming that `--silent` hides the console output but not
the exit code. This scenario is tested by `PrintMarkTool_ErrorDiagnostics_Silent_StillReturnsOne`.

**PrintMarkTool_SourceDateEpoch_Set_WritesCreationDate**: `SOURCE_DATE_EPOCH` is set for the tool process to a whole
number of seconds; the tool exits with code 0 and the PDF file carries the creation date that the number stands for.
This scenario is tested by `PrintMarkTool_SourceDateEpoch_Set_WritesCreationDate`.

**PrintMarkTool_SourceDateEpoch_Invalid_ReportsErrorAndReturnsOne**: `SOURCE_DATE_EPOCH` is set to a value that is not a
whole number; the combined output names the variable in an `Error:` line, the tool exits with code 1, and no PDF file is
written. This scenario is tested by `PrintMarkTool_SourceDateEpoch_Invalid_ReportsErrorAndReturnsOne`.

**PrintMarkTool_CompileTwice_SameInputs_ProducesIdenticalFiles**: The same inputs and options are compiled twice to two
output files; both runs exit with code 0 and the two files are identical byte for byte. This scenario is tested by
`PrintMarkTool_CompileTwice_SameInputs_ProducesIdenticalFiles`.

**PrintMarkTool_OutputFolder_Missing_CreatesFolder**: The `--output` path lies below a folder that does not exist; the
tool exits with code 0, the folder is created, and the PDF file is written into it. This scenario is tested by
`PrintMarkTool_OutputFolder_Missing_CreatesFolder`.

**PrintMarkTool_VersionFlag_Provided_OutputsVersion**: The `--version` flag is passed as the sole argument; the tool
outputs the version string and exits with code 0. This scenario is tested by
`PrintMarkTool_VersionFlag_Provided_OutputsVersion`.

**PrintMarkTool_HelpFlag_Provided_OutputsUsageInformation**: The `--help` flag is passed as the sole argument; the
combined output contains the usage line, "Compile options:", "General options:", and the main options, and the tool
exits with code 0. This scenario is tested by `PrintMarkTool_HelpFlag_Provided_OutputsUsageInformation`.

**PrintMarkTool_NoArguments_Invoked_ReportsMissingInputAndReturnsOne**: The tool is invoked with no arguments; the
combined output has the banner and an `Error:` line that says there are no input files and shows the usage, and the exit
code is 1. This scenario is tested by `PrintMarkTool_NoArguments_Invoked_ReportsMissingInputAndReturnsOne`.

**PrintMarkTool_ValidateFlag_Provided_RunsValidation**: The `--validate` flag is passed as the sole argument; the
combined output contains "Total Tests:" and the tool exits with code 0, confirming the self-validation suite runs and
completes successfully. This scenario is tested by `PrintMarkTool_ValidateFlag_Provided_RunsValidation`.

**PrintMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile**: The `--validate` flag is combined with
`--results <path>.trx`; a TRX file containing a `<TestRun` XML element is created at the specified path and the tool
exits with code 0. This scenario is tested by `PrintMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**PrintMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile**: The `--validate` flag is combined with
`--results <path>.xml`; a JUnit XML file containing a `<testsuites` XML element is created at the specified path and the
tool exits with code 0. This scenario is tested by
`PrintMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.

**PrintMarkTool_SilentFlag_Provided_SuppressesOutput**: The `--version` and `--silent` flags are passed together; the
combined output is empty or whitespace-only while the tool exits with code 0, confirming silent mode suppresses all
console output. This scenario is tested by `PrintMarkTool_SilentFlag_Provided_SuppressesOutput`.

**PrintMarkTool_LogFlag_Provided_WritesOutputToFile**: The `--log <path>` flag is passed pointing to a temporary file;
the tool exits with code 0 and the log file is created containing output that also appears in the combined console
output. This scenario is tested by `PrintMarkTool_LogFlag_Provided_WritesOutputToFile`.

**PrintMarkTool_UnknownArgument_Provided_ReturnsError**: An unrecognized argument (`--unknown`) is passed; the tool
exits with a non-zero code and the combined output contains an error message identifying the unknown argument. This
scenario is tested by `PrintMarkTool_UnknownArgument_Provided_ReturnsError`.

**PrintMarkTool_OutputFiles_MissingFolder_CreatesFolders**: The `--validate` flag is combined with `--log` and
`--results` paths below folders that do not exist; the tool exits with code 0, and the log file and the TRX file are
written into the newly created folders. This scenario is tested by
`PrintMarkTool_OutputFiles_MissingFolder_CreatesFolders`.

**PrintMarkTool_LogFlag_FolderCannotBeCreated_ReportsError**: The `--log` path names a folder that is an existing file;
the tool exits with code 1 and the combined output is a single `Error: Failed to open log file ...` line with no
`Unexpected error`. This scenario is tested by `PrintMarkTool_LogFlag_FolderCannotBeCreated_ReportsError`.

**PrintMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError**: The `--validate` flag is combined with a `--results`
path whose folder is an existing file; the self-tests run, the combined output contains
`Error: Failed to write results file:` and no `Unexpected error`, and the tool exits with code 1.
This scenario is tested by `PrintMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError`.

**PrintMarkTool_LogFlag_FollowedByOption_ReportsMissingValue**: The arguments `--log --silent` are passed in an empty
working folder; the tool exits with code 1, the combined output is exactly `Error: --log requires a filename argument`
(no parameter-name suffix), and no file is created. This scenario is tested by
`PrintMarkTool_LogFlag_FollowedByOption_ReportsMissingValue`.

**PrintMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel**: The `--validate` flag is combined with
`--depth 3`; the combined output contains `###` (heading at depth 3) and the tool exits with code 0. This scenario is
tested by `PrintMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel`.

**PrintMarkTool_ResultAlias_LegacyFlag_WritesResultsFile**: The `--validate` flag is combined with `--result <path>.trx`
(the legacy alias); a TRX file is created at the specified path and the tool exits with code 0. This scenario is tested
by `PrintMarkTool_ResultAlias_LegacyFlag_WritesResultsFile`.

**PrintMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero**: The `--validate` flag is combined with
`--results <path>.bad` (unsupported extension); the tool exits with a non-zero code and no file is created at the
specified path. This scenario is tested by `PrintMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero`.

**PrintMarkTool_HelpTopics_HelpVerb_ListsTopics**: The `help` command is passed as the sole argument; the combined
output has the `Help topics (printmark help <topic>):` header and an `id  description` row for every root topic,
contains no banner, and the tool exits with code 0. This scenario is tested by
`PrintMarkTool_HelpTopics_HelpVerb_ListsTopics`.

**PrintMarkTool_HelpTopics_UnknownTopic_ReturnsUsageError**: The arguments `help no-such-topic` name a topic that does
not exist; the tool exits with code 2 and the combined output names the topic. This scenario is tested by
`PrintMarkTool_HelpTopics_UnknownTopic_ReturnsUsageError`.

**PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults**: The catalog that the tool ships is built, and every
command example of every card is run against the built tool in a scratch folder; each run gives the exit code and output
fragment that its card states, and at least one command example exists. This scenario is tested by
`PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`.
