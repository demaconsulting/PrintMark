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

The scenarios that need an environment variable use `Runner.RunWithEnvironment`, which sets the variables for the child
process only. The one scenario that must make the tool fail with an exception that its input did not cause (the
unexpected-error contract) does so without any hook in the tool: the child process gets the test assembly as a managed
startup hook (`DOTNET_STARTUP_HOOKS`, the type `StartupHook` in `StartupHook.cs`), which makes standard output fail with
an exception that the tool does not expect. The code of the tool is unchanged by this, and no production code path
exists for tests.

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
- Exit code 1 is returned for all expected failures: no input file, a missing input file, a bad `SOURCE_DATE_EPOCH`,
  an unknown argument, a `--depth` outside 1 to 6, an unknown `help` topic, an output that is an input file or the
  project file, an output that cannot be replaced, a results file that cannot be written, a mistake in `--file-access`
  or `--allow-root`, an input that the link mode refuses, a theme file that cannot be read, a PDF/A level with empty
  signature fields, a problem that `--strict` turns into an error, and an error that is found while `--silent` is given.
- The one exception is an unexpected defect, a failure that the input did not cause: it is reported as an
  `Unexpected error:` line on standard error and ends the process with the crash code of the runtime, which is neither 0
  nor 1.
- Warnings are on standard error, errors are on standard error, and neither is on standard output.
- The PDF file written by a compilation has the page count, paper size (US Letter by default), metadata, and text order
  that the arguments call for; `--justify` and `--number-headings` each act on their own; and the file is written only
  when the compilation has no error.
- A failed run leaves an output file that already exists unchanged and leaves no temporary file; the output is never
  written over an input file or the project file (also through a hard link); a `--log` file that is an input file, the
  project file, a file of the project, or the output file is refused before it is opened, so none of them is replaced; a
  `--results` file that is an input file, the output file, or the log file is refused too, also through a hard link.
- `--file-access` follows links by default and with `follow`, `within` follows a link only when its target is inside a
  root, and `block` follows none; this holds for every class of file: an input, a project or theme file, and the PDF,
  log, and results files. A file that the scope refuses, for a path outside the roots or through a link, is an error
  with exit code 1, nothing is written (the PDF file is not written when the log file is refused); a mistake in the
  options is reported before any input is read.
- `--strict` turns an unresolved link or anchor and the warnings of a loaded project or theme into errors, for plain
  Markdown files as well as for a project, and leaves a warning that is found while the pages are laid out a warning;
  without it, the same input exits with code 0 and writes the file.
- A theme file that cannot be read or is not valid is an error; an unknown key in a theme is a warning that names the
  file, and an error with `--strict`; repeated `--theme` options layer in the order given, key by key, and win over the
  themes of a project.
- Each `--pdfa` level (`a3a`, `a3b`, `a3u`, in any letter case) identifies the file with its conformance letter, and a
  level with empty signature fields is an error with no file.
- The names of the embedded files do not depend on the folder in which the tool is started, and the two builds give the
  same bytes.
- Compiling the same inputs twice on one runtime gives identical files, with and without `SOURCE_DATE_EPOCH`, and
  `SOURCE_DATE_EPOCH` sets the creation date of the file.
- Results files are created at the specified paths when `--results` is used with `--validate`; a results path that
  cannot be written (a folder in its place, or a folder that cannot be created) is an error and leaves no partial file.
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
written, and the input still holds its Markdown, confirming that the log file is refused when it is opened, before
anything is created. This scenario is tested by `PrintMarkTool_LogIsInput_Provided_ReportsErrorAndKeepsInput`.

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

**PrintMarkTool_Determinism_TwoProcessesWithFixedOptions_WriteIdenticalBytes**: The same Markdown file, in two folders
of different names, is compiled by two processes with `--creation-date`, `--modification-date` (with an offset), and
`--document-id` (in lower case); the first process runs with `TZ=UTC`, the second with `TZ=Asia/Tokyo` and a
`SOURCE_DATE_EPOCH` that the option overrides; both exit with code 0 and the two files are identical byte for byte. This
scenario is tested by `PrintMarkTool_Determinism_TwoProcessesWithFixedOptions_WriteIdenticalBytes`.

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

**PrintMarkTool_ResultsIsThemeFile_Provided_ReportsErrorAndKeepsTheme**: A theme file that has the name of a results
file is passed to `--validate` with `--theme` and also named with `--results`; the combined output contains
`the file is also an input file named on the command line`, the tool exits with code 1, and the theme file is unchanged.
This scenario is tested by `PrintMarkTool_ResultsIsThemeFile_Provided_ReportsErrorAndKeepsTheme`.

**PrintMarkTool_OutputIsThemeFile_Provided_ReportsErrorAndKeepsThemes**: A Markdown file is compiled with `--theme` that
names a theme which extends another theme, and the output is named as the first theme and then as the theme that it
extends; both runs exit with code 1 (`is also an input file named on the command line` for the first,
`was not written because it is a file that the run read` for the second), and both theme files keep their text.
This scenario is tested by `PrintMarkTool_OutputIsThemeFile_Provided_ReportsErrorAndKeepsThemes`.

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

**PrintMarkTool_FileAccessLegacyValueAndMissingRoot_ReportTheMessageOfFileScope**: The value `no-symlinks` of the
earlier tool, and a root `build/out` that does not exist, each end the run with exit code 1 and exactly the one line of
FileScope (the replacement to write, and `pass an existing regular file or folder as a root`), with no file written.
This scenario is tested by `PrintMarkTool_FileAccessLegacyValueAndMissingRoot_ReportTheMessageOfFileScope`.

**PrintMarkTool_AllowRootFile_OneIncludedFileOutsideTheContentFolder_IsAllowedWithoutOpeningItsFolder**: The layout of
issue 75 (a repository README included by a defaults file in `docs/overview`): with `--allow-root docs` the run fails
with `PM0012` for the README and writes nothing; with `--allow-root docs --allow-root README.md` it succeeds and the
PDF file has the README text; a second included file beside the README (`NOTES.md`) is still refused. This scenario is
tested by `PrintMarkTool_AllowRootFile_OneIncludedFileOutsideTheContentFolder_IsAllowedWithoutOpeningItsFolder`.

**PrintMarkTool_FileAccessWithin_ProjectOutsideTheWorkingFolder_FolderOfTheProjectIsADefaultRoot**: Run from a
folder beside the project folder, with `--file-access within` and no `--allow-root`, a project compiles with `--strict`
(its folder is a default root), and a project that also names a file in a third folder is refused with exit code 1
and no PDF file. This scenario is tested by
`PrintMarkTool_FileAccessWithin_ProjectOutsideTheWorkingFolder_FolderOfTheProjectIsADefaultRoot`.

**PrintMarkTool_FileAccessDefault_OutputLogResultsThroughLinkedFolder_WritesFiles**: The PDF file and the log file are
written through a link to a folder with the default mode, and the results file with `--file-access follow`; all runs
exit with code 0 and the three files are in the real folder. This scenario is tested by
`PrintMarkTool_FileAccessDefault_OutputLogResultsThroughLinkedFolder_WritesFiles`.

**PrintMarkTool_FileAccessBlock_OutputLogResultsThroughLinkedFolder_AreHostOutputsAndAreWritten**: The same three paths
through the link are given with `--file-access block --allow-root <folder>`; each run exits with code 0 (the PDF file,
the log file, and the results file are host outputs, which the link policy of the content does not apply to) and the
three files are in the real folder, while a Markdown input reached through the link is refused with one `Error:` line
and exit code 1 and its PDF file is not written. This scenario is tested by
`PrintMarkTool_FileAccessBlock_OutputLogResultsThroughLinkedFolder_AreHostOutputsAndAreWritten`.

**PrintMarkTool_FileAccessWithin_OutputLogResultsOutsideRoot_AreHostOutputsAndAreWritten**: With `--file-access within`
and a root that holds the input, a PDF file, a log file, and a results file that lie outside the root are each written
(exit code 0, no `Error:`), while a Markdown input outside the root is refused (exit code 1, an error that names the
allowed roots) and its PDF file is not written. No link is needed, so this scenario runs on every machine. This scenario
is tested by `PrintMarkTool_FileAccessWithin_OutputLogResultsOutsideRoot_AreHostOutputsAndAreWritten`.

**PrintMarkTool_MermaidFence_VectorUnderEveryFileAccessMode**: A document with a Mermaid fence and a Mermaid file is
compiled with `--strict` and no file access option, with `--file-access within`, with `--allow-root .`, and with
`--file-access block` (four cases of one parameterized scenario). Every run exits with code 0 with no `PM0038`, and its
PDF file has no image object and holds the labels of both diagrams as text. This scenario is tested by
`PrintMarkTool_MermaidFence_VectorUnderEveryFileAccessMode`.

**PrintMarkTool_ChartDataFile_LoadedInsideTheRootsRefusedOutsideAndStrictFails**: A document with a Vega-Lite chart file
and its CSV beside it is compiled with `--strict` with no file access option and with `--allow-root docs`: both exit
with code 0 and the PDF file holds the labels of the CSV as text. A second chart names `../other/data.csv`: by default
(and with `--strict`) it is drawn from the file; under `--allow-root docs` it exits with code 0 with a `Warning:` line
with `PM0026` that names the confinement and not a missing base directory, and with `--strict` the same line is an
`Error:`, the exit code is 1, and no PDF file is written. This scenario is tested by
`PrintMarkTool_ChartDataFile_LoadedInsideTheRootsRefusedOutsideAndStrictFails`.

**PrintMarkTool_VegaLiteInline_VectorWhenConfined_AndPatternPixelsFailStrict**: A document with a Vega-Lite fence and a
`.vl.json` file, both with inline data, is compiled with `--strict` under `--file-access within`, `--allow-root .`, and
`--file-access block`: each run exits with code 0 with no `PM0038`, and the PDF file has no image object and holds the
title of the chart as text. A document with an SVG that has a pattern (a vector drawing that is lost to pixels) builds
with a `Warning:` line with `PM0038` that names the pattern and exit code 0, and with `--strict` the same line is an
`Error:`, the exit code is 1, and no PDF file is written. This scenario is tested by
`PrintMarkTool_VegaLiteInline_VectorWhenConfined_AndPatternPixelsFailStrict`.

**PrintMarkTool_UnexpectedError_Raised_ReportsUnexpectedErrorAndCrashesWithRuntimeCode**: The tool runs with the test
assembly as a managed startup hook, which makes the standard output fail with an exception that is not an expected
failure of the tool; standard error has the line `Unexpected error: Injected fault of the system test.` and no `Error:`
line, standard output is empty, and the exit code is neither 0 nor 1 (the crash code of the runtime, which differs
between operating systems). This scenario is the system evidence for the one exception to the exit-code rule (the unit
and subsystem tests raise each kind of failure through the `Program.Execute` seam). This scenario is tested by
`PrintMarkTool_UnexpectedError_Raised_ReportsUnexpectedErrorAndCrashesWithRuntimeCode`.

**PrintMarkTool_ResultsIsOutput_Provided_ReportsErrorAndKeepsOutput**: `--validate` is combined with an output file that
is also the results file; the self-tests run, the combined output contains
`Error: Failed to write results file: the file is also the output file`, the tool exits with code 1, and the file is
unchanged. This scenario is tested by `PrintMarkTool_ResultsIsOutput_Provided_ReportsErrorAndKeepsOutput`.

**PrintMarkTool_ResultsIsLog_Provided_ReportsErrorAndKeepsLog**: `--validate` is combined with one `.xml` path that is
both the log file and the results file; the tool exits with code 1 with
`Failed to write results file: the file is also the log file`, and the file still holds the log (the banner and the
summary) and no `<testsuites` element. This scenario is tested by
`PrintMarkTool_ResultsIsLog_Provided_ReportsErrorAndKeepsLog`.

**PrintMarkTool_ResultsIsHardLinkToOutput_Provided_ReportsErrorAndKeepsOutput**: The results file is a hard link to the
output file, which needs no privilege; the tool exits with code 1 with the error that the file is also the output file,
and the output file is unchanged, so the identity check and not only the text of the paths protects the file. This
scenario is tested by `PrintMarkTool_ResultsIsHardLinkToOutput_Provided_ReportsErrorAndKeepsOutput`.

**PrintMarkTool_ResultsFlag_TargetIsFolder_ReportsErrorAndWritesNothing**: The `--results` path is an existing folder,
so the file cannot be written however the folder is reached; the self-tests run, one
`Error: Failed to write results file:` line follows with no `Unexpected error`, the tool exits with code 1, and the
folder is still a folder, still empty, with nothing else created. This is the deterministic unwritable-target case (a
path whose folder cannot be created is the scenario above). This scenario is tested by
`PrintMarkTool_ResultsFlag_TargetIsFolder_ReportsErrorAndWritesNothing`.

**PrintMarkTool_MetaOption_PlainFiles_ReachesPdfAndBeatsFrontMatter**: Plain Markdown files whose front matter names an
author are compiled with `--meta author=...` and with `--meta subject=...`; the tool exits with code 0, the first file
carries the author of the command line, and the second carries the subject and keeps the author of the front matter.
This scenario is tested by `PrintMarkTool_MetaOption_PlainFiles_ReachesPdfAndBeatsFrontMatter`.

**PrintMarkTool_MetaOption_PlainFiles_IndexPath_WarnsPM0037**: The tool is run as a process on a Markdown file whose
front matter holds one keyword, with `--meta` values that append a keyword and name an index past the end; it exits
with code 0, standard error holds `Warning: PM0037:` with the path and the reason and no `Unexpected error`, and the
file carries both keywords; with `--strict` it writes `Error: PM0037:`, exits with code 1, and writes no file. This
scenario is tested by `PrintMarkTool_MetaOption_PlainFiles_IndexPath_WarnsPM0037`.

**PrintMarkTool_MetaOption_Project_IndexPath_AppendsAndWarns**: The tool is run as a process on a project with one
revision and a revisions part, with `--project` and with the project as the argument, and with `--meta` values that
append a second revision and name an index past the end; both runs exit with code 0, write one warning with the project
file as the source and code `PM0037` for the index past the end only, and write a file that shows the appended revision
and keeps the first; with `--strict` the tool writes an `Error:` with code `PM0037`, exits with code 1, and writes no
file. This scenario is tested by `PrintMarkTool_MetaOption_Project_IndexPath_AppendsAndWarns`.

**PrintMarkTool_MetaOption_Project_IndexPath_SetsAnItemOfAnExistingList**: The tool is run as a process on a project
with two revisions and a revisions part, with a `--meta` value for the description of the first revision (an index
within the existing list); it exits with code 0, standard error holds no warning and no `PM0037`, and the file shows the
new description of the first revision, no longer shows the old one, and still shows the description of the second
revision as written. This scenario is tested by `PrintMarkTool_MetaOption_Project_IndexPath_SetsAnItemOfAnExistingList`.

**PrintMarkTool_PlainFiles_FrontMatter_IsReadWithAndWithoutProjectOptions**: A Markdown file whose front matter names a
title, an author, and a subject (and whose first heading is another text) is compiled with no option, with `--strict`,
and with `--meta version=1`; each run exits with code 0 and each file carries the title, the author, and the subject of
the front matter, and the file of the run without an option is byte-identical to the file of the `--strict` run. This
scenario is tested by `PrintMarkTool_PlainFiles_FrontMatter_IsReadWithAndWithoutProjectOptions`.

**PrintMarkTool_PdfALevel_Provided_IdentifiesTheLevel**: `--pdfa` is passed with `a3a`, `a3b`, `a3u`, `A3B`, and `none`;
each run exits with code 0 without an error, and the file carries part 3 with the conformance letter A, B, U, B, and no
identification for `none`. This scenario is tested by `PrintMarkTool_PdfALevel_Provided_IdentifiesTheLevel`.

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

**PrintMarkTool_HelpTopic_LibraryCard_PrintsTheCard**: The arguments `help project/schema` and `help files` are passed;
the tool exits with code 0 for both, the first answer has the title and the version line of a project from the library
card and no banner, and the second has the text of the library card and the file access option that the overlay of the
tool adds. This scenario is tested by `PrintMarkTool_HelpTopic_LibraryCard_PrintsTheCard`.

**PrintMarkTool_HelpSearch_LibraryWords_FindsTheCards**: The arguments `help --search "pandoc defaults"` are passed; the
tool exits with code 0, the output lists the card `project/pandoc` of the library, and there is no banner. This scenario
is tested by `PrintMarkTool_HelpSearch_LibraryWords_FindsTheCards`.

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

**PrintMarkTool_PandocDefaults_WorkingFolderPathsAndStrict_NotesBuildAndUnknownKeyFails**: A Pandoc defaults file whose
paths are relative to the working folder, with a `template`, a `toc-depth`, and `filters` (the definition of the issue),
is compiled; the tool exits with code 0, names the ignored keys (`template` and `filters`) as `Info:` notes and no
warning, and writes a PDF file with the title and numbered sections. With `--strict` the same input also exits with code
0 and writes the file. A defaults file with the same template and a key that no Pandoc schema has exits with code 1 with
`--strict`, names the project in the error, and writes no file. This scenario is tested by
`PrintMarkTool_PandocDefaults_WorkingFolderPathsAndStrict_NotesBuildAndUnknownKeyFails`.

**PrintMarkTool_Strict_PandocDefaultsAmbiguousAnchor_NamesTheWinnerAndAnchorsFirstBuilds**: A Pandoc defaults file lists
three files, and the first links to a heading anchor that the other two have. With `--strict` the tool exits with code
1, reports `PM0043` with the message that names the second file (the first with the anchor in document order, the one
Pandoc would pick), and writes no file. With `x-printmark: {anchors: first}` the tool exits with code 0 and reports
neither `PM0043` nor `PM0028`, and two runs give the same file byte for byte; with `anchors: all` it exits with code 1
and names the key and the values. This scenario is tested by
`PrintMarkTool_Strict_PandocDefaultsAmbiguousAnchor_NamesTheWinnerAndAnchorsFirstBuilds`.

**PrintMarkTool_Strict_PlainFilesUnresolvedLinkAndAnchor_WarnsOrFails**: Two plain Markdown files, with no project and
no theme, hold a link to a heading that does not exist, a link to a missing heading of the other file, and a link to a
file outside the document; without `--strict` standard error has a `Warning:` line with `PM0028` for each anchor and
`PM0006` for the file link, the tool exits with code 0, and the PDF file is written; with `--strict` the same three
lines are `Error:` lines, the tool exits with code 1, and no PDF file is written. This scenario is tested by
`PrintMarkTool_Strict_PlainFilesUnresolvedLinkAndAnchor_WarnsOrFails`.

**PrintMarkTool_NativeProject_StrictWithSeverity_OverrideBeatsStrictForTheNamedCode**: The tool runs as a process on a
strict native project whose only problem is one character that no bundled font has (`PM0035`). Without `--severity` it
exits with code 1, standard error has an `Error:` line with `PM0035`, and no PDF file is written. With
`--severity PM0035=warning` it exits with code 0, standard error has the `Warning:` line with the file and line, and the
PDF file is written and holds the question mark in place of the character. With `--severity PM9999=warning` it exits
with code 1 with `Error: Unknown diagnostic code 'PM9999'; see help errors/codes`, and writes no file. This scenario is
tested by `PrintMarkTool_NativeProject_StrictWithSeverity_OverrideBeatsStrictForTheNamedCode`.

**PrintMarkTool_NativeProject_ProjectFileLowering_KeepsTheLevelUnlessTheHostChoosesIt**: The tool runs as a
process on a native project whose `severity` key lowers `PM0006` to information, over a document with a link to a file
outside it. Without `--strict` it exits with code 0, standard error has the `Warning:` line with `PM0006` at the file
and line, standard output has the `PM0057` note that says the code stays a warning, and the file is written. With
`--strict` it exits with code 1, standard error has the `Error:` line with `PM0006` at the file and line, standard
output has the `PM0057` note that says the code stays an error, and no file is written. With
`--strict --severity PM0006=info` (the host's choice) it exits with code 0, writes the file, and has no `PM0057`. This
scenario is tested by `PrintMarkTool_NativeProject_ProjectFileLowering_KeepsTheLevelUnlessTheHostChoosesIt`.

**PrintMarkTool_Strict_ProjectKey_UnresolvedAnchorFailsWithoutTheOption**: Two native projects over a file with an
unresolved anchor differ only in `strict: true`; the first exits with code 0 with a `PM0028` warning and writes the
file, the second exits with code 1 with the `PM0028` error, with no option on the command line, and writes no file. This
scenario is tested by `PrintMarkTool_Strict_ProjectKey_UnresolvedAnchorFailsWithoutTheOption`.

**PrintMarkTool_Strict_MissingImage_WarnsOrFails**: A file with a picture that does not exist is compiled as a plain
file without `--strict` (the `PM0024` finding is a `Warning:` line, the tool exits with code 0, and the PDF file is
written) and with `--strict`, both as a plain file and as a project (the finding is an `Error:` line, the tool exits
with code 1, and no PDF file is written). This scenario is tested by `PrintMarkTool_Strict_MissingImage_WarnsOrFails`.

**PrintMarkTool_Strict_OtherLayoutWarningAndRawHtml_StayWarnings**: A file with an unknown span class (`PM0036`) and an
unknown inline tag `<file>` (`PM0004`) is compiled with `--strict`; both findings are `Warning:` lines, the tool exits
with code 0, and the PDF file is written, because only the image problems of the layout stage and the findings of
loading are made errors. This scenario is tested by `PrintMarkTool_Strict_OtherLayoutWarningAndRawHtml_StayWarnings`.

**PrintMarkTool_Project_PatternMatchingNothing_IsReportedOnce**: A project lists a file and a pattern that matches
nothing; standard error has exactly one `PM0012` warning for the pattern, the tool exits with code 0 and writes the
file; with `--strict` there is exactly one `PM0012` error, exit code 1, and no file. This scenario is tested by
`PrintMarkTool_Project_PatternMatchingNothing_IsReportedOnce`.

**PrintMarkTool_RevisionsShowEmpty_False_OmitsTheEmptyPartUnderStrict**: With the exact command line of issue 58
(`docs/printmark.yaml --file-access within --allow-root docs --strict -o out.pdf`), a project of a revisions part and
a body with no `revisions` metadata gives a PDF file of two pages ("No revisions recorded." and the body) and no `PM`
finding without the key, and a PDF file of one page with the body text only (no "Revision History" and no empty text)
and no `PM` finding with `show-empty: false`, both with exit code 0; a project that puts `show-empty: false` on a
content part gives a `PM0012` error that names the key, exit code 1, and no file. This scenario is tested by
`PrintMarkTool_RevisionsShowEmpty_False_OmitsTheEmptyPartUnderStrict`.

**PrintMarkTool_NativeProject_TableWithShortIds_KeepsEveryIdWholeAndReproducibly**: With the exact command line of issue
59 (`docs/printmark.yaml --file-access within --allow-root docs --strict -o out.pdf`), a project of one body part whose
Markdown file has a pipe table with delimiter dashes 3, 3, and 66 and the rows `REQ-001` and `REQ-002` gives exit code 0
and no warning on standard error; the text extracted from the PDF file has `REQ-001 pump_driver` and
`REQ-002 pump_driver`, the letters of each ID are drawn on one baseline (a split ID has `REQ-` and its digits on two
baselines, which is what the tool did before the fix), and both rows are complete; a second build with the same input
writes the same bytes. This scenario is tested by
`PrintMarkTool_NativeProject_TableWithShortIds_KeepsEveryIdWholeAndReproducibly`.

**PrintMarkTool_NativeProject_BreakLadder_ReportsCharacterBreaksAndScaleAsWarningsAndReproducibly**: A project of three
parts (a table of six columns of the ID `SYS-REQ-0001234`, a table with `REQ-001` and a hash of 200 characters, and a
table of forty columns) built with `--strict` gives exit code 0; the standard error has `PM0027` exactly twice (the hash
and the forty columns, so the crowded IDs, which break at their hyphens, are not reported), with the words "between
characters" and "text is scaled"; a second build writes the same bytes; and the extracted text has the six IDs whole and
the row of the hash table. This scenario is tested by
`PrintMarkTool_NativeProject_BreakLadder_ReportsCharacterBreaksAndScaleAsWarningsAndReproducibly`.

**PrintMarkTool_BundledMontserrat_WithinAndStrict_CompilesCleanlyAndReproducibly**: A project of one part whose theme
names `Montserrat` for the body and the headings (no `fonts` entry and no font file) and sets `pdfa: a3u`, built with
`--file-access within --allow-root docs --strict`, gives exit code 0 and no warning or error on the standard error; a
second build writes the same bytes; and the file embeds the four faces `Montserrat-Regular`, `Montserrat-Bold`,
`Montserrat-Italic`, and `Montserrat-BoldItalic` as subsets. This scenario is tested by
`PrintMarkTool_BundledMontserrat_WithinAndStrict_CompilesCleanlyAndReproducibly`.

**PrintMarkTool_MontserratWeights_WithinAndStrict_CompileCleanlyAndReproducibly**: A project of a cover part and a
content part whose theme sets the body and the subtitle of the cover in `weight: light` and the title in
`weight: extra-bold` of Montserrat (no `fonts` entry and no font file) and sets `pdfa: a3u`, built with
`--file-access within --allow-root docs --strict`, gives exit code 0 and no warning or error on the standard error; a
second build writes the same bytes; and the file embeds `Montserrat-ExtraBold`, `Montserrat-Light`, and
`Montserrat-Bold` (the strong word) as subsets. This scenario is tested by
`PrintMarkTool_MontserratWeights_WithinAndStrict_CompileCleanlyAndReproducibly`.

**PrintMarkTool_FaceNotAvailable_IsOneWarningAndAnErrorInStrict**: A project whose theme sets the body in
`weight: light` (Liberation Sans has no Light face), with a heading and forty paragraphs that have strong words, gives
exit code 0, the PDF file, and exactly one line
`Warning: light.theme.yaml:2: PM0052: The font 'Liberation Sans' has no Light face; its Regular face is used instead (theme 'light.theme.yaml', style 'body', key 'weight').`
(followed by the advice) on the standard
error; the same project with `--strict` gives exactly one `Error: light.theme.yaml:2: PM0052` line, exit code 1, and no
PDF file. This
scenario is tested by `PrintMarkTool_FaceNotAvailable_IsOneWarningAndAnErrorInStrict`.

**PrintMarkTool_FaceNotAvailable_CustomFamilyWithoutBold_IsReportedUntilTheFaceIsDeclared**: A project whose theme
defines the family `Brand` from one font file (the CFF test font) and sets the body in it, with a strong word and Greek
letters, gives exit code 0 and
`Warning: brand.theme.yaml:4: PM0052: The font 'Brand' has no Bold face; its Regular face is used instead (theme 'brand.theme.yaml', style 'body', key 'font', for its strong or emphasized text).`;
the same project with the `bold` key naming the same file, built with `--strict`, gives exit code 0 with no `PM0052` and
no `PM0035` (the Greek letters are drawn by another family of the chain). This scenario is tested by
`PrintMarkTool_FaceNotAvailable_CustomFamilyWithoutBold_IsReportedUntilTheFaceIsDeclared`.

**PrintMarkTool_FaceNotAvailable_SvgSemiBoldText_IsSilentInStrictAndThemeRequestIsStillReported**: A picture whose text
is `font-weight="600"` in `sans-serif` and in `monospace` (Liberation has no Semi-Bold face), shown from a Markdown file
compiled with `--strict`, gives exit code 0, the PDF file, and no `PM0052` on the standard error; the same picture in a
project whose theme sets the body in `weight: light` gives exit code 0 and exactly one `PM0052` line, the one of the
theme (`theme 'light.theme.yaml', style 'body', key 'weight'`). This scenario is tested by
`PrintMarkTool_FaceNotAvailable_SvgSemiBoldText_IsSilentInStrictAndThemeRequestIsStillReported`.

**PrintMarkTool_NativeProject_WbrAndSoftHyphen_BreakWithoutReportAndExtractWhole**: A project with a paragraph with
`<wbr>` between the pieces of a long word, a table cell with `&shy;`, and inline code with a zero-width space, built
with `--strict`, gives exit code 0 and no `PM0004` or any other warning on the standard error; a second build writes the
same bytes; and the extracted text has each word whole, the text of a backtick code span `<wbr>` as typed, no hint
character, and no hyphen after a piece. This scenario is tested by
`PrintMarkTool_NativeProject_WbrAndSoftHyphen_BreakWithoutReportAndExtractWhole`.

**PrintMarkTool_ThemeOption_Provided_StylesTheDocumentAndReportsBadThemes**: Plain Markdown is compiled with
`--number-headings`, once with a theme file that sets the heading number format and once without; only the first file
prints the numbers in the theme format. A theme with an unknown key is named in the report as a warning and the document
is still written, with exit code 0. This scenario is tested by
`PrintMarkTool_ThemeOption_Provided_StylesTheDocumentAndReportsBadThemes`.

**PrintMarkTool_ThemeOption_BadFiles_ReportErrorsAndStrictFailsOnUnknownKeys**: A theme file that does not exist and a
theme file that is not valid YAML each give an `Error:` line with `PM0012` that names the file, exit code 1, and no PDF
file; a theme with an unknown key gives a `Warning:` with `PM0013`, the file name, and the line, exit code 0, and the
file, and with `--strict` the same line is an `Error:`, the exit code is 1, and no file is written. This scenario is
tested by `PrintMarkTool_ThemeOption_BadFiles_ReportErrorsAndStrictFailsOnUnknownKeys`.

**PrintMarkTool_ThemeOption_Repeated_UnknownKeyNamesTheFileThatHoldsIt**: Two theme files are given with `--theme`, an
unknown key only in the first (on line 3); the run exits with code 0 and writes exactly one `Warning:` with `PM0013`,
and it names the first file and line 3, not the second file. This scenario is tested by
`PrintMarkTool_ThemeOption_Repeated_UnknownKeyNamesTheFileThatHoldsIt`.

**PrintMarkTool_ThemeOption_Repeated_LayersInOrderAndLastWins**: Three themes set a heading number format and, in the
first, the A5 page size; the same document is compiled with the first and second theme in both orders, with a project
whose own theme has a third format, and without the option. The theme given last decides the number format, the A5 size
of the first theme stays when the second does not set a size (the layers merge key by key), a theme of the command line
wins over the theme of the project, and the project alone keeps its own format and the Letter size. None of the themes
writes `extends: default`, which would put the built-in theme above the themes before it. This scenario is tested by
`PrintMarkTool_ThemeOption_Repeated_LayersInOrderAndLastWins`.

**PrintMarkTool_PdfAAndAttachSourcesOptions_Provided_IdentifyFileAndEmbedSources**: `--pdfa a3u --attach-sources` is
passed; the file identifies itself as PDF/A-3u and embeds the Markdown source as an attachment, a run without the
options does neither, and a level that does not exist exits with code 1. This scenario is tested by
`PrintMarkTool_PdfAAndAttachSourcesOptions_Provided_IdentifyFileAndEmbedSources`.

**PrintMarkTool_PandocBase_DefaultsFileFolderAndFrame_BuildFromParentWorkingFolder**: A defaults file with bare input
names is run from the folder above it: without an option it exits with 1, names the file found beside the defaults file
and writes nothing; with `--pandoc-base defaults-file` it writes the PDF file; a second defaults file with the key
`x-printmark: {base: defaults-file}` and a frame (a cover, the body at the token, signatories from its metadata) writes
a file with the signer in it; `--pandoc-base working` beats the key and exits with 1; and a value that is not a base is
a usage error that names the choices. This scenario is tested by
`PrintMarkTool_PandocBase_DefaultsFileFolderAndFrame_BuildFromParentWorkingFolder`.

**PrintMarkTool_FileAccessWithin_PandocBareNamesBesideDefaults_GivesBaseHintAndBuildsWithBase**: The defaults file with
bare input names is run from the folder above it, with and without `--file-access within --allow-root docs`: both exit
with 1 and name the file found beside the defaults file with `--pandoc-base defaults-file`, and the confined run does
not say "outside the allowed roots" and writes nothing; adding `--pandoc-base defaults-file` under the same confinement
writes the PDF file; a second defaults file that names an input that exists only outside the root exits with 1 and says
"outside the allowed roots" with no hint. This scenario is tested by
`PrintMarkTool_FileAccessWithin_PandocBareNamesBesideDefaults_GivesBaseHintAndBuildsWithBase`.

**PrintMarkTool_SystemFontsOption_Provided_DrawsWithInstalledFontOrKeepsTheWarning**: The tool is run as a process on a
document with a CJK character, without the option (a `Warning:` with `PM0035` that suggests `--system-fonts`, exit code
0), with it, and with it and `--strict`. Which fonts the machine has is not assumed: with the option the output never
suggests the option and has the note `PM0046` on standard output (the character is drawn with an installed font;
`--strict` also exits with 0) or, on a machine without such a font, the warning on standard error (and `--strict` exits
with 1). A document that the bundled fonts cover is the same file with and without the option and has no note. This
scenario is tested by `PrintMarkTool_SystemFontsOption_Provided_DrawsWithInstalledFontOrKeepsTheWarning`.

**PrintMarkTool_PdfAWithSignatureFields_Provided_ReportsErrorAndWritesNothing**: A project with a signature part that
writes empty signature fields is compiled without a level, which writes the file, and with `--pdfa a3u`, which gives an
`Error:` line with `PM0032` that says PDF/A cannot be combined with empty signature fields, exit code 1, and no file.
This scenario is tested by `PrintMarkTool_PdfAWithSignatureFields_Provided_ReportsErrorAndWritesNothing`.

**PrintMarkTool_AttachSources_FromTwoWorkingFolders_NamesAreRelativeAndBytesIdentical**: A project in a subfolder that
embeds its sources and its own file, and the same Markdown files given with `--attach-sources`, are each compiled from
the scratch folder and from the subfolder; the embedded names are the paths relative to the project folder (`a.md`,
`printmark.yaml`, `sub/b.md`) or to the common folder of the files (`a.md`, `sub/b.md`), the same from both folders, and
the two files of each pair are identical byte for byte. This scenario is tested by
`PrintMarkTool_AttachSources_FromTwoWorkingFolders_NamesAreRelativeAndBytesIdentical`.

**PrintMarkTool_AttachFiles_ReachedThroughParentFolder_NamesAndBytesIdentical**: A project in a subfolder attaches a
file beside the subfolder (`../other/n.txt`) and a file that leaves the subfolder and comes back below it
(`../docs/sub/back.txt`); it is compiled from the scratch folder and from the subfolder, where the first path starts
with `..`. The embedded names are `n.txt` and `sub/back.txt` in both builds and the two files are identical byte for
byte. This scenario is tested by `PrintMarkTool_AttachFiles_ReachedThroughParentFolder_NamesAndBytesIdentical`.

**PrintMarkTool_ProjectFiles_LogOrOutputIsAFileOfTheProject_ReportsErrorAndKeepsFiles**: With a project, the `--log`
path is the project file, an input of the project, and the output of the project, and the `-o` path is the project file;
each run exits with code 1 with the error that names the collision (a file that the command line names is refused when
the log is opened, every other file when the run ends, against everything that the run read), and the project file and
the input keep their content; the output of the project is the PDF file that the run wrote, which the log never
replaces. This scenario is tested by
`PrintMarkTool_ProjectFiles_LogOrOutputIsAFileOfTheProject_ReportsErrorAndKeepsFiles`.

**PrintMarkTool_PdfTarget_IsAFileTheRunRead_IsRefusedAndKeepsTheFile** and
**PrintMarkTool_LogTarget_IsAFileTheRunRead_IsRefusedAndKeepsTheFile**: For each kind of file that a document reads (a
Markdown file, a project, the project that a Pandoc defaults file imports, a theme, a metadata file, an attachment, an
include, a picture, diagram data, and a font of a host theme and of a project theme), the tool is run with that file as
the `--output` and then as the `--log`; each run exits with code 1 with
`is also an input file named on the command line` for a file that the command line names (and `Failed to open log file`
for the log) and with `was not written because it is a file that the run read` (and
`The log file '...' was not written`) for every other, the file keeps its bytes, and no temporary file is left. These
scenarios are tested by the two theories of the same names.

**PrintMarkTool_PlainMarkdownRun_LogIsAnImage_IsRefusedAndKeepsTheImage** and
**PrintMarkTool_ProjectNamedOutput_IsAnImageTheDocumentUses_IsRefused**: A plain run whose log is a PNG picture of the
document, and a project whose `output` names the picture it shows; each exits with code 1, and the picture keeps its
bytes (the log used to replace it, and a picture was not one of the files that the output was compared with). These
scenarios are tested by the two tests of the same names.

**PrintMarkTool_OutputIsHardLinkToAnIncludedFile_IsRefusedAndKeepsBothNames** and
**PrintMarkTool_LogIsHardLinkToAnImage_IsRefusedAndKeepsBothNames**: The output is a hard link to an included file, and
the log is a hard link to a picture; each is refused, and both names keep their content. A hard link needs no privilege,
so this runs everywhere. These scenarios are tested by the two tests of the same names.

**PrintMarkTool_OutputDirIsALinkedFolder_TemplateNamesAnImageOfTheFolder_IsRefused**: The `--output-dir` folder is a
link to the folder of a project whose `output` template names the picture that the document shows; the run is refused by
file identity and the picture keeps its content. Skipped where links cannot be created (failed in CI, which requires
them); it is supplementary evidence. This scenario is tested by
`PrintMarkTool_OutputDirIsALinkedFolder_TemplateNamesAnImageOfTheFolder_IsRefused`.

**PrintMarkTool_FailureBeforeAnyRead_LogNamesANamedInput_KeepsTheInput** and
**PrintMarkTool_FailureBeforeTheLoad_LogNamesAFileTheProjectLists_KeepsTheFile**: A run with a usage error (no output
file) and the log named as the Markdown file keeps the file; a project run that fails before the load (`--output`
together with `--output-dir`) and a log named as a file that the project lists keeps that file, because such a run never
replaces an existing file with its log. These scenarios are tested by the two tests of the same names.

**PrintMarkTool_FailingRun_PreviousPdfIsUntouchedAndLogHoldsTheRun**: A run with a missing input, an existing PDF file,
and an existing log exits with code 1, leaves the PDF file untouched, replaces the log by the log of the run (the banner
and the error, not the previous content), and leaves no temporary file. This scenario is tested by
`PrintMarkTool_FailingRun_PreviousPdfIsUntouchedAndLogHoldsTheRun`.

**PrintMarkTool_LogIsWrittenAtTheEndOfTheRun_HoldsTheWholeRun**: A successful run with a PDF file and a log in a folder
that does not exist writes both, the log holds the banner and the result line, and no temporary file is left. This
scenario is tested by `PrintMarkTool_LogIsWrittenAtTheEndOfTheRun_HoldsTheWholeRun`.

**PrintMarkTool_ResultsFile_IsAFileTheRunRead_IsRefused**: `--validate` with an input and `--results` naming the same
file exits with code 1 with `Failed to write results file: the file is also an input file named on the command line`,
and the file keeps its content. This scenario is tested by `PrintMarkTool_ResultsFile_IsAFileTheRunRead_IsRefused`.

**PrintMarkTool_CrossVolume_DocumentOnAnotherDrive_RendersIncludeAndImage**,
**PrintMarkTool_CrossVolume_WithinAndAllowRootOnAnotherDrive_RendersIncludeAndImage**, and
**PrintMarkTool_CrossVolume_ProjectOnAnotherDrive_RendersIncludeAndImage**: On Windows, a Markdown file (an include and
a PNG picture next to it) or a project file is on a `subst` drive and the tool runs as a process whose working
directory is a folder on another drive, given the full path on the drive, `-o out.pdf`, and `--strict` (so any warning
that the include or the picture was refused is an error); the second test adds `--file-access within` and
`--allow-root` with the folder on the drive. The tool exits with code 0, the error output has no warning and no `PM0053`
or `PM0024`, and the PDF file in the working directory has the text of the include and `Figure 1: A red square`. The
tests skip, with the reason, where the machine is not Windows, has no `subst` command, or has no free drive letter. With
FileScope 0.4.0 the tool refuses every file of the document (`Path 'X:/docs/inc.txt' is not supported here`). These
scenarios are tested by the three tests of the same names.

**PrintMarkTool_FileAccessWithin_InputOutsideRoot_IsRefused**: A project in the working folder lists a file outside it
and `--file-access within` is passed; the tool exits with code 1, names the file, and writes no output. This scenario is
tested by `PrintMarkTool_FileAccessWithin_InputOutsideRoot_IsRefused`.

**PrintMarkTool_FileAccessWithin_ThemeOutsideRoot_IsAHostInputAndIsApplied**: A theme file outside the working folder
(it sets A4) is named with `--theme` and `--file-access within` is passed; the tool exits with code 0 without an error
and the PDF file has A4 pages: the theme is a host input, which the roots do not confine. This scenario is tested by
`PrintMarkTool_FileAccessWithin_ThemeOutsideRoot_IsAHostInputAndIsApplied`.

**PrintMarkTool_HostInputs_ThemeFontAndOutputOutsideTheRoots_ProjectCompilesWithTheFont**: The command of the issue is
run: a project `docs/p.yaml` with `--allow-root docs`, `--theme themes/t.yaml` (A4, a custom body font that lies beside
the theme), `-o out/x.pdf`, and `--log out/run.log`, with the theme, the output, and the log outside the root; the tool
exits with code 0 without an error, the file has A4 pages and embeds the font of the theme, and the log names the file.
This scenario is tested by `PrintMarkTool_HostInputs_ThemeFontAndOutputOutsideTheRoots_ProjectCompilesWithTheFont`.

**PrintMarkTool_HostInputs_ThemeAssetOutsideItsFolder_IsRefused**: Two themes name a font through `..` (one inside the
allowed root, one beside the project, both readable by the content scope); each run exits with code 1 with a `PM0018`
error that says the font lies outside the folder of the theme, and no file is written. This scenario is tested by
`PrintMarkTool_HostInputs_ThemeAssetOutsideItsFolder_IsRefused`.

**PrintMarkTool_HostInputs_ThemeExtendsChain_EachThemeReadsItsOwnFolder**: A child theme in one folder extends a base
theme in another, each naming a font beside it; the tool exits with code 0 and embeds both fonts. This scenario is
tested by `PrintMarkTool_HostInputs_ThemeExtendsChain_EachThemeReadsItsOwnFolder`.

**PrintMarkTool_HostInputs_ContentOutsideTheRootsOrInTheThemeFolder_IsStillRefused**: With a host theme that draws a
logo from its own folder, a document names a picture outside the roots and a picture in the folder of the theme: both
are refused with a `PM0024` warning each and the file has as many image objects as a document without pictures (the logo
of the theme only), and a project that names a Markdown file outside the roots exits with code 1 and writes no file.
This scenario is tested by `PrintMarkTool_HostInputs_ContentOutsideTheRootsOrInTheThemeFolder_IsStillRefused`.

**PrintMarkTool_FileAccessBlock_HostThemeAndOutputThroughLink_AreUsedWhileContentLinkIsBlocked**: With `--file-access
block --allow-root docs`, a theme and the output are reached through linked folders and compile (exit code 0, A4 pages),
while a Markdown file reached through a link inside the root is refused (exit code 1). This scenario is tested by
`PrintMarkTool_FileAccessBlock_HostThemeAndOutputThroughLink_AreUsedWhileContentLinkIsBlocked`.

**PrintMarkTool_Help_ListsProjectOptions**: `--help` is passed; the usage text names `--project`, `--meta`, `--strict`,
`--theme`, and the project argument, with exit code 0. This scenario is tested by
`PrintMarkTool_Help_ListsProjectOptions`.

### Typed Files

The scenarios are in `TypedFilesIntegrationTests.cs`; the tool runs as a process in a scratch folder.

**PrintMarkTool_TypedFiles_WithinAndStrict_ComposeAndRebuildIdentically** (`PrintMark-Tool-TypedFiles`): a project that
lists a Markdown file, a C file, a VHDL file, a log, and a diagram, and whose Markdown file includes a C++ header in a
fence, is built twice with `--file-access within --allow-root docs --strict`; both runs exit with code 0 and print no
warning or error, the two files are the same bytes, and the text has "Listing 1: Utility", "Listing 2: Hello in C",
"Listing 3: Blinker", "Figure 1: The flow", the reference "See Listing 2.", and the lines of every file. This scenario
is tested by `PrintMarkTool_TypedFiles_WithinAndStrict_ComposeAndRebuildIdentically`.

**PrintMarkTool_TypedFiles_MistakesInEntries_AreReportedAtTheLineOfTheEntry**: an unknown `as` is the error
`Error: printmark.yaml:5: PM0012` on the error stream with exit code 1 and no PDF file; a bad `lines` is a warning at
its line with exit code 0 and the file written, and with `--strict` it is an error with exit code 1 and no file. This
scenario is tested by `PrintMarkTool_TypedFiles_MistakesInEntries_AreReportedAtTheLineOfTheEntry`.

**PrintMarkTool_TypedFiles_OutsideTheAllowedRoots_AreRefusedForEntriesAndIncludes**: with
`--file-access within --allow-root docs`, a code file that an entry lists outside the root is an error at the entry
(exit code 1, no file), a file that a fence includes outside the root is a `PM0053` warning at the fence with exit code
0 and no text of the file in the PDF file, and with `--strict` it is an error with exit code 1 and no file. This
scenario is tested by `PrintMarkTool_TypedFiles_OutsideTheAllowedRoots_AreRefusedForEntriesAndIncludes`.

### Output Folder

The scenarios are in `OutputDirectoryIntegrationTests.cs`; the tool runs as a process in scratch folders. The content is
a synthetic documentation repository modeled on a real one: a shared project `docs/theme/shared.yaml` with the template
`{docnumber}-{version} {title} {subtitle} Rev {docrev}.pdf`, a cover, and a body, and two collections (`overview` and
`design`) that each have a `title.txt` with the front matter, a chapter, and a Pandoc defaults file with
`x-printmark: {project: ../theme/shared.yaml, base: defaults-file}`.

**PrintMarkTool_OutputDir_LocalBuild_EachCollectionWritesItsNamedFileBesideItself** (`PrintMark-Tool-OutputDirectory`):
both collections are built with `--meta version=1.2.3 --meta date=2026-12-29 --file-access within --allow-root docs
--allow-root . --strict --output-dir docs/{collection}/generated --log docs/{collection}/generated/printmark.log`; both
runs exit with 0 without a warning or an error, each folder holds the file with the exact name (`10020001-1.2.3 Acme
Widget Library Overview Rev A.pdf` and `10020002-1.2.3 Acme Widget Library Software Design Document Rev A.pdf`), no PDF
file is in the folder of the shared project, the log is beside the file, and the text of the file has the title and the
subtitle. This scenario is tested by
`PrintMarkTool_OutputDir_LocalBuild_EachCollectionWritesItsNamedFileBesideItself`.

**PrintMarkTool_OutputDir_CiBuild_WritesOutsideTheRepositoryAndTheRoots**: the same build with the folder in a staging
folder outside the repository and outside `--allow-root`, and the log in a third folder, exits with 0, writes the file
with the same name and the log where it was asked for, and the bytes of the file are those of the local build. This
scenario is tested by `PrintMarkTool_OutputDir_CiBuild_WritesOutsideTheRepositoryAndTheRoots`.

**PrintMarkTool_OutputDir_MissingFolderAndSubfolderTemplate_AreCreated**: a native project with the template
`{docnumber}/{title} {docrev|draft}.pdf` and a folder `build/pdf/new` that does not exist writes
`build/pdf/new/D-7/Widget Guide draft.pdf`: the folders are created, the subfolder of the template is below the folder,
and the default is used for the field that has no value. This scenario is tested by
`PrintMarkTool_OutputDir_MissingFolderAndSubfolderTemplate_AreCreated`.

**PrintMarkTool_OutputDir_MissingFieldAndUnsafeTemplate_FailWithNothingWritten**: a collection without a `version` fails
with exit code 1 and a `PM0012` error that names `{version}`; a project whose template is `../escape.pdf` fails with
`must be a relative path without '..'`; no folder and no file is created. This scenario is tested by
`PrintMarkTool_OutputDir_MissingFieldAndUnsafeTemplate_FailWithNothingWritten`.

**PrintMarkTool_OutputDir_ProjectWithoutOutput_FailsWithNothingWritten** (`PrintMark-Tool-OutputDirectoryNeedsOutput`):
a Pandoc defaults file with a `title` and no `output`, run with `--output-dir out`, exits with 1 with a `PM0012` error
that says that the project has no `output`, and with `has errors and was not compiled`; no file is written (no file
named after the title) and the folder is not created. This scenario is tested by
`PrintMarkTool_OutputDir_ProjectWithoutOutput_FailsWithNothingWritten`.

**PrintMarkTool_OutputDir_MarkdownFiles_IsAUsageErrorAndWritesNothing** (`PrintMark-Tool-OutputDirectoryMarkdownFiles`):
a Markdown file on the command line with `--output-dir out`, and again with `--strict --meta version=1`, exits with 1
with the message `--output-dir holds the file that the 'output' of a project names`, and the folder is not created. This
scenario is tested by `PrintMarkTool_OutputDir_MarkdownFiles_IsAUsageErrorAndWritesNothing`.

**PrintMarkTool_OutputDir_WithOutput_IsAUsageErrorAndWritesNothing** (`PrintMark-Tool-OutputDirectoryWithOutput`):
`--output` together with `--output-dir` exits with 1 with the message `--output and --output-dir cannot be used
together`, and neither the file nor the folder is created. This scenario is tested by
`PrintMarkTool_OutputDir_WithOutput_IsAUsageErrorAndWritesNothing`.

**PrintMarkTool_OutputDir_EmptyFolder_IsAUsageErrorAndWritesNothing** (`PrintMark-Tool-OutputDirectoryEmpty`): an empty
`--output-dir` exits with 1 with the message `--output-dir requires a folder`, and no file is written. This scenario is
tested by `PrintMarkTool_OutputDir_EmptyFolder_IsAUsageErrorAndWritesNothing`.

**PrintMarkTool_OutputDirIsAFile_SaysItMustBeAFolderAndWritesNothing** (`PrintMark-Tool-MigrationHints`): the tool is
run as a process on a project with `--output-dir` that names an existing file; it exits with 1 with the message
`--output-dir 'out' must be a folder, but it is a file`, and the file and the folder are as they were. This scenario is
tested by `PrintMarkTool_OutputDirIsAFile_SaysItMustBeAFolderAndWritesNothing`.

**PrintMarkTool_LateLogRefusal_SaysThePdfSucceededAndKeepsNoTemporaryLog** (`PrintMark-Tool-MigrationHints`): the tool
is run as a process on a document with a picture, with `--log` naming the picture; the PDF file is complete, the exit
code is 1, the message says that the PDF file was written and only the log was refused, the console has the result line,
the picture is unchanged, and no temporary file is left. This scenario is tested by
`PrintMarkTool_LateLogRefusal_SaysThePdfSucceededAndKeepsNoTemporaryLog`.

**PrintMarkTool_TextInputs_MixedUtf8AndUtf16_WarnsAndStrictFailsTheRun** (`PrintMark-Tool-TextInputs`): the tool is run
as a process on the Markdown file that Windows PowerShell 5.1 leaves when it appends to a UTF-8 file with a byte order
mark (UTF-8 text, then UTF-16LE): it prints the warning `report.md:2: PM0055` with the byte offset 14 and the UTF-16LE
hint, exits with 0, and writes the PDF file; with `--strict` (for the file and for a project that lists it) it prints
an error, exits with 1, and writes no file; a UTF-16LE file with a byte order mark is converted with the note `PM0056`,
exits with 0 also with `--strict`, and writes the PDF file. This scenario is tested by
`PrintMarkTool_TextInputs_MixedUtf8AndUtf16_WarnsAndStrictFailsTheRun`.

**PrintMarkTool_CustomProperties_FrontMatter_WritesTheFactsDeterministically**, **_MetaOption_SetsAndOverridesFacts**,
**_NamespaceOption_MovesTheFacts**, and **_BadName_IsAnErrorWithFileAndLineAndCanBeLowered**
(`PrintMark-Tool-CustomProperties`): the tool is run as a process on a Markdown file whose front matter has a
`custom-properties` block. The facts (one of them a template over `{docnumber}`) read back from the PDF file, and a
second run gives the same bytes. `--meta custom-properties.values.Digest=...` beats the fact of the front matter,
`--meta custom-properties.values.Build=...` adds one, and `--meta custom-properties.info=true` also writes the entries
to the information dictionary; `--meta custom-properties.namespace=...` and `.prefix=...` move the facts to another
namespace. A fact with a name that has a space prints `Error: a.md:5: PM0059`, exits with 1, and writes no file; with
`--severity PM0059=warning` it prints the warning, exits with 0, and writes the file without that fact. These scenarios
are tested by the four tests named.
