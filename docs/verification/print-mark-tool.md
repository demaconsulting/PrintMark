# PrintMarkTool System Verification Design

This document describes the system-level verification strategy for PrintMarkTool, the command-line tool `printmark`
that compiles Markdown files into a PDF file with the PrintMark library.

## Verification Approach

System-level verification uses end-to-end integration tests that invoke the tool as a real process via the `Runner.Run`
helper in `IntegrationTests.cs` and `ProjectIntegrationTests.cs`, in the project `DemaConsulting.PrintMark.Tool.Tests`.
Each test exercises the full
stack (argument parsing, dispatch, compilation, and output) and validates both the exit code and the console output. The
tests treat the tool as a black box and assert only on observable results; no internal implementation details are
assumed. The tests of the subsystems and units sit beside them in the same project.

`Runner.Run` merges standard output and standard error into one combined output string, which suits most scenarios.
Where the stream matters, the scenarios use `Runner.RunSeparately`, which captures the two streams apart: the warning,
error, and diagnostic scenarios, the `help` failure scenario, and the diagnostic-location scenario assert that a
message appears on standard error and not on standard output. Per-stream assertions about `--silent` and the log file
are also made by the unit and subsystem tests.

The compile scenarios write Markdown files into a fresh scratch folder, run `printmark` on them, and verify the PDF file
by reading the written file back with PdfKit: the page count, the media box (paper size, including the US Letter
default), the title and the other metadata, the creation date, and the order of the text, which proves that several
input files are joined in command-line order. Determinism is verified by compiling the same inputs twice, with and
without `SOURCE_DATE_EPOCH`, in two processes of one runtime, and comparing the two files byte for byte; the scenarios
make no claim across runtimes, because another .NET runtime may compress the same content to other bytes. The scenarios
for a failed run set up an output file that already exists and assert that it is unchanged and that no temporary file
is left in the folder. A scenario that sets `SOURCE_DATE_EPOCH` sets it for the child process only, so the test process
and parallel tests are not affected.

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

All scenarios are expected to produce identical results on all supported runtime and platform combinations, except the
byte-for-byte comparisons, which are made within one runtime.

## Acceptance Criteria

- All integration tests pass with zero failures across all supported runtimes and platforms.
- Exit code 0 is returned for all valid invocations, including a compilation that reports only warnings.
- Exit code 1 is returned for all invalid invocations: no input file, a missing input file, a bad `SOURCE_DATE_EPOCH`,
  an unknown argument, a `--depth` outside 1 to 6, an unknown `help` topic, an output that is an input file, an output
  that cannot be replaced, a mistake in `--file-access` or `--allow-root`, an input that the link mode refuses, and an
  error that is found while `--silent` is given. There is no other failure code.
- Warnings are on standard error, errors are on standard error, and neither is on standard output.
- The PDF file written by a compilation has the page count, paper size (US Letter by default), metadata, and text order
  that the arguments call for; `--justify` and `--number-headings` each act on their own; and the file is written only
  when the compilation has no error.
- A failed run leaves an output file that already exists unchanged and leaves no temporary file; the output is never
  written over an input file (also through a hard link), and a `--log` file that is an input file or the output file is
  refused before it is opened, so neither is replaced; a `--results` file that is an input file is refused too.
- `--file-access` follows links by default and with `follow`, `within` follows a link only when its target is inside a
  root, and `block` follows none; an input or output that the scope refuses is an error with exit code 1 and nothing is
  written; a mistake in the options is reported before any input is read.
- Compiling the same inputs twice on one runtime gives identical files, with and without `SOURCE_DATE_EPOCH`, and
  `SOURCE_DATE_EPOCH` sets the creation date of the file.
- Results files are created at the specified paths when `--results` is used with `--validate`.
- Missing folders of the output, `--log`, and `--results` files are created.
- Silent mode (`--silent`) produces empty combined output.
- The `help` command lists the topics with exit code 0, `--search`, `--example`, and `--json` answer, and an unknown
  topic exits with code 1.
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

**PrintMarkTool_PageSizeOption_Default_WritesLetterPages**: No page size is passed; the tool exits with code 0 and the
pages of the PDF file have the US Letter media box, 612 by 792 points. This scenario is tested by
`PrintMarkTool_PageSizeOption_Default_WritesLetterPages`.

**PrintMarkTool_MetadataOptions_Provided_WrittenToPdf**: The `--author`, `--subject`, `--keywords`, and `--language`
options are passed; the tool exits with code 0 and the PDF file carries the author, subject, keywords, and language.
This scenario is tested by `PrintMarkTool_MetadataOptions_Provided_WrittenToPdf`.

**PrintMarkTool_JustifyOption_Provided_ChangesLinesOnly**: The `--justify` option alone is passed for a document with a
long paragraph; the tool exits with code 0, the PDF file differs from the one compiled without it, and its headings are
still not numbered. This scenario is tested by `PrintMarkTool_JustifyOption_Provided_ChangesLinesOnly`.

**PrintMarkTool_NumberHeadingsOption_Provided_NumbersHeadings**: The `--number-headings` option alone is passed; the
tool exits with code 0 and the text of the PDF file has the numbered headings, which the file compiled without the
option does not. This scenario is tested by `PrintMarkTool_NumberHeadingsOption_Provided_NumbersHeadings`.

**PrintMarkTool_UnsupportedMarkdown_Warns_ExitsZeroAndWritesPdf**: A Markdown file with a construct that the library
cannot render is compiled with the two streams captured apart; standard error has a `Warning:` line with the file name,
the line, and the code of the diagnostic, standard output has none, the tool exits with code 0, and the PDF file is
written. This scenario is tested by `PrintMarkTool_UnsupportedMarkdown_Warns_ExitsZeroAndWritesPdf`.

**PrintMarkTool_Diagnostics_WithAndWithoutLocation_PrintsLocationWhenKnown**: A document with a table and an empty
Markdown file are compiled; the first gives `Warning: <file>:3: PM0001: <message>` and the second, whose diagnostic
belongs to the whole document, gives `Info: PM0009: <message>` with no file or line. This scenario is tested by
`PrintMarkTool_Diagnostics_WithAndWithoutLocation_PrintsLocationWhenKnown`.

**PrintMarkTool_MissingInputFile_Provided_ReportsErrorAndReturnsOne**: An input file that does not exist is passed with
the two streams captured apart; standard error has the line `Error: Input file '<name>' was not found`, standard output
has no `Error:` line, the tool exits with code 1, and no PDF file is written. This scenario is tested by
`PrintMarkTool_MissingInputFile_Provided_ReportsErrorAndReturnsOne`.

**PrintMarkTool_FailedCompile_ExistingOutput_LeavesOutputUntouched**: The output file already exists, and an option
value that the compiler rejects after the input was read (`--language "not a tag"`) is passed; the tool exits with code
1, the existing file holds exactly what it held before, and the folder holds only the input and the output file. This
scenario is tested by `PrintMarkTool_FailedCompile_ExistingOutput_LeavesOutputUntouched`.

**PrintMarkTool_OutputCannotBeReplaced_Failure_ReportsErrorAndLeavesNoTemporaryFile**: The output path is an existing
folder, which no file can replace, so the failure happens while the file is being written; the tool exits with code 1
with an `Error:` line and not a crash, the folder is untouched, and no temporary file is left. This scenario is tested
by `PrintMarkTool_OutputCannotBeReplaced_Failure_ReportsErrorAndLeavesNoTemporaryFile`.

**PrintMarkTool_OutputIsInput_Provided_ReportsErrorAndKeepsInput**: The output path is the input file; the tool exits
with code 1 with the error that the output file is also an input file, and the input still holds its Markdown. Names
that differ only in letter case, and symbolic links and junctions, are verified by the `Context` and `CompileCommand`
unit tests, because whether they are the same file depends on the volume and on the privilege to create the link. This
scenario is tested by `PrintMarkTool_OutputIsInput_Provided_ReportsErrorAndKeepsInput`.

**PrintMarkTool_OutputIsHardLinkToInput_Provided_ReportsErrorAndKeepsInput**: A hard link to the input file is named as
the output; the tool exits with code 1 with the error that the output file is also an input file, and the input still
holds its Markdown. A hard link needs no privilege, so this protection is verified on every machine, where the symbolic
link and junction variants are verified by the unit tests only on machines that can create them. This scenario is tested
by `PrintMarkTool_OutputIsHardLinkToInput_Provided_ReportsErrorAndKeepsInput`.

**PrintMarkTool_LogIsInput_Provided_ReportsErrorAndKeepsInput**: The `--log` path is the input file; the tool exits
with code 1 with an `Error: Failed to open log file` line that says the file is also an input file, no PDF file is
written, and the input still holds its Markdown, confirming that the log file is refused before it is opened (opening
truncates it). This scenario is tested by `PrintMarkTool_LogIsInput_Provided_ReportsErrorAndKeepsInput`.

**PrintMarkTool_LogIsOutput_Provided_ReportsErrorAndKeepsOutput**: The `--log` path is the output file, which already
exists; the tool exits with code 1 with the error that the log file is also the output file, and the output file still
holds its content. This scenario is tested by `PrintMarkTool_LogIsOutput_Provided_ReportsErrorAndKeepsOutput`.

**PrintMarkTool_ErrorDiagnostics_Silent_StillReturnsOne**: A missing input file is passed together with `--silent`; the
combined output is empty, yet the tool exits with code 1, confirming that `--silent` hides the console output but not
the exit code. This scenario is tested by `PrintMarkTool_ErrorDiagnostics_Silent_StillReturnsOne`.

**PrintMarkTool_SourceDateEpoch_Set_WritesCreationDate**: `SOURCE_DATE_EPOCH` is set for the tool process to a whole
number of seconds; the tool exits with code 0 and the PDF file carries the creation date that the number stands for;
without the variable the file has no creation date. This scenario is tested by
`PrintMarkTool_SourceDateEpoch_Set_WritesCreationDate`.

**PrintMarkTool_SourceDateEpoch_Invalid_ReportsErrorAndReturnsOne**: `SOURCE_DATE_EPOCH` is set to a value that is not a
whole number of seconds from 0 to 253402300799; the combined output names the variable in an `Error:` line that gives
the range, the tool exits with code 1, and no PDF file is written. The grammar and the boundaries are verified by the
`CompileCommand` unit tests. This scenario is tested by
`PrintMarkTool_SourceDateEpoch_Invalid_ReportsErrorAndReturnsOne`.

**PrintMarkTool_CompileTwice_SameInputs_ProducesIdenticalFiles**: The same inputs and options are compiled twice, with
`SOURCE_DATE_EPOCH` removed, to two output files in two processes of one runtime; both runs exit with code 0 and the
two files are identical byte for byte. This scenario is tested by
`PrintMarkTool_CompileTwice_SameInputs_ProducesIdenticalFiles`.

**PrintMarkTool_CompileTwice_SourceDateEpochSet_ProducesIdenticalFiles**: The same inputs and options are compiled twice
with the same `SOURCE_DATE_EPOCH`, in two processes of one runtime; both files are identical byte for byte and carry the
creation date. This scenario is tested by `PrintMarkTool_CompileTwice_SourceDateEpochSet_ProducesIdenticalFiles`.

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
exits with code 1 and the combined output contains an error message identifying the unknown argument. This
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

**PrintMarkTool_ResultsIsInput_Provided_ReportsErrorAndKeepsInput**: An input file that has the name of a results
file is passed to `--validate` and also named with `--results`; the self-tests run, the combined output contains
`Error: Failed to write results file: the file is also an input file`, the tool exits with code 1, and the file is
unchanged. This scenario is tested by `PrintMarkTool_ResultsIsInput_Provided_ReportsErrorAndKeepsInput`.

**PrintMarkTool_FileAccessDefault_InputThroughLinkedFolder_WritesPdf**: A Markdown file is named through a link to its
folder, with no file access option and with `--file-access follow`; both runs exit with code 0 and write the PDF file,
because the default follows links as the tool always did. This scenario is tested by
`PrintMarkTool_FileAccessDefault_InputThroughLinkedFolder_WritesPdf`.

**PrintMarkTool_FileAccessBlock_InputThroughLinkedFolder_ReportsErrorAndWritesNothing**: The same input is compiled with
`--file-access block --allow-root <folder>`; the tool exits with code 1 with one `Error:` line from the scope (no
`Unexpected error`), and no PDF file is written. This scenario is tested by
`PrintMarkTool_FileAccessBlock_InputThroughLinkedFolder_ReportsErrorAndWritesNothing`.

**PrintMarkTool_FileAccessWithin_LinkInsideAndOutsideRoot_FollowsOnlyInside**: With `--file-access within` and one
allowed root, an input reached through a link to a folder inside the root is compiled (exit code 0), and an input
reached through a link to a folder outside every root is refused (exit code 1, an `Error:` line, no file written). This
scenario is tested by `PrintMarkTool_FileAccessWithin_LinkInsideAndOutsideRoot_FollowsOnlyInside`.

**PrintMarkTool_FileAccessOptions_Mistakes_ReportErrorBeforeReadingInputs**: A missing input is passed with an unknown
mode, with `--allow-root` and `--file-access follow`, and with a root that does not exist; each run exits with code 1
with one `Error:` line about the option (the two messages of the shared contract are asserted exactly), none mentions
the missing input, which shows that the options are checked before any input is read, and no file is written. This
scenario is tested by `PrintMarkTool_FileAccessOptions_Mistakes_ReportErrorBeforeReadingInputs`.

**PrintMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel**: The `--validate` flag is combined with
`--depth 3`; the combined output contains `###` (heading at depth 3) and the tool exits with code 0. This scenario is
tested by `PrintMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel`.

**PrintMarkTool_DepthOption_OutOfRange_ReportsErrorAndReturnsOne**: `--validate` is combined with `--depth 7` and with
`--depth 0`; each exits with code 1 and an `Error: --depth requires an integer between 1 and 6` line, and no
self-test runs. This scenario is tested by `PrintMarkTool_DepthOption_OutOfRange_ReportsErrorAndReturnsOne`.

**PrintMarkTool_ResultAlias_LegacyFlag_WritesResultsFile**: The `--validate` flag is combined with `--result <path>.trx`
(the legacy alias); a TRX file is created at the specified path and the tool exits with code 0. This scenario is tested
by `PrintMarkTool_ResultAlias_LegacyFlag_WritesResultsFile`.

**PrintMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero**: The `--validate` flag is combined with
`--results <path>.bad` (unsupported extension); the tool exits with code 1 and no file is created at the
specified path. This scenario is tested by `PrintMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero`.

**PrintMarkTool_HelpTopics_HelpVerb_ListsTopics**: The `help` command is passed as the sole argument; the combined
output has the `Help topics (printmark help <topic>):` header and an `id  description` row for every root topic,
contains no banner, and the tool exits with code 0. This scenario is tested by
`PrintMarkTool_HelpTopics_HelpVerb_ListsTopics`.

**PrintMarkTool_HelpTopics_UnknownTopic_ReturnsOne**: The arguments `help no-such-topic` name a topic that does not
exist, with the two streams captured apart; the tool exits with code 1, the failure code of the whole tool (not the 2
that HelpCards would use), and standard error, not standard output, names the topic. This scenario is tested by
`PrintMarkTool_HelpTopics_UnknownTopic_ReturnsOne`.

**PrintMarkTool_HelpSearch_Words_ListsMatchingTopics**: The arguments `help --search silent` are passed; the tool exits
with code 0, the output lists the `command-line` topic, and there is no banner. This scenario is tested by
`PrintMarkTool_HelpSearch_Words_ListsMatchingTopics`.

**PrintMarkTool_HelpExample_NamedExample_PrintsTheExample**: The arguments `help command-line --example compile` are
passed; the tool exits with code 0 and prints the command of that example. This scenario is tested by
`PrintMarkTool_HelpExample_NamedExample_PrintsTheExample`.

**PrintMarkTool_HelpJson_Index_PrintsJsonDocument**: The arguments `help --json` are passed; the tool exits with code 0
and the output is one JSON document that names the tool and lists exactly the root topics. This scenario is tested by
`PrintMarkTool_HelpJson_Index_PrintsJsonDocument`.

**PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults**: The catalog that the tool ships is built, and every
command example of every card is run against the built tool in a scratch folder; each run gives the exit code and output
fragment that its card states, and at least one command example exists. This scenario is tested by
`PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`.

### Project Mode And The Document Options

The scenarios of `ProjectIntegrationTests.cs` and the option scenario of `IntegrationTests.cs` verify `--project`,
`--meta`, `--theme`, `--pdfa`, `--attach-sources`, and `--strict`. Each runs the tool as a process in a scratch folder,
so the path rules that depend on the working folder are the real ones.

**PrintMarkTool_NativeProject_GlobAndMeta_CompilesInOrderReproducibly**: A native project in a subfolder lists a file
and a pattern, names its output from the metadata, and is compiled twice with `--meta version=1.2.3`; both runs exit
with code 0, the output is named from the metadata with the version of the command line, the chapters follow the file in
sorted order, and the two files are identical byte for byte. This scenario is tested by
`PrintMarkTool_NativeProject_GlobAndMeta_CompilesInOrderReproducibly`.

**PrintMarkTool_PandocDefaults_WorkingFolderPathsAndStrict_WarnsOrFails**: A Pandoc defaults file whose paths are
relative to the working folder is compiled; the tool exits with code 0, names the ignored keys as a warning and a note,
and writes a PDF file with the title and numbered sections. With `--strict` the same input exits with code 1, names the
project in the error, and writes no file. This scenario is tested by
`PrintMarkTool_PandocDefaults_WorkingFolderPathsAndStrict_WarnsOrFails`.

**PrintMarkTool_ThemeOption_Provided_StylesTheDocumentAndReportsBadThemes**: Plain Markdown is compiled with
`--number-headings`, once with a theme file that sets the heading number format and once without; only the first file
prints the numbers in the theme format. A theme with an unknown key is named in the report and the document is still
written, with exit code 0. This scenario is tested by
`PrintMarkTool_ThemeOption_Provided_StylesTheDocumentAndReportsBadThemes`.

**PrintMarkTool_PdfAAndAttachSourcesOptions_Provided_IdentifyFileAndEmbedSources**: `--pdfa a3u --attach-sources` is
passed; the file identifies itself as PDF/A-3u and embeds the Markdown source as an attachment, a run without the
options does neither, and a level that does not exist exits with code 1. This scenario is tested by
`PrintMarkTool_PdfAAndAttachSourcesOptions_Provided_IdentifyFileAndEmbedSources`.

**PrintMarkTool_FileAccessWithin_InputOutsideRoot_IsRefused**: A project in the working folder lists a file outside it
and `--file-access within` is passed; the tool exits with code 1, names the file, and writes no output. This scenario is
tested by `PrintMarkTool_FileAccessWithin_InputOutsideRoot_IsRefused`.

**PrintMarkTool_Help_ListsProjectOptions**: `--help` is passed; the usage text names `--project`, `--meta`, `--strict`,
`--theme`, and the project argument, with exit code 0. This scenario is tested by
`PrintMarkTool_Help_ListsProjectOptions`.
