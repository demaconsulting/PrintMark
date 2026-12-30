### Validation Verification

This document describes the unit-level verification strategy for the `Validation` unit.

#### Verification Approach

`Validation` is verified with unit tests defined in `ValidationTests.cs`. Tests supply a real `Context` object (not
mocked) with controlled arguments and assert on exit codes, output content, and result files. `Program`,
`CompileCommand`, the PrintMark library, and the Shared Package FileScope also execute their real implementations,
because the self-tests of the suite run the tool itself; no test doubles are introduced. Scratch folders of FileScope
(`ScratchDirectory`) are used for result file paths to keep tests isolated; the self-tests of the suite use scratch
folders of their own, which the passing compile tests show can be created, used, and read back.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `Validation.Run` throws `ArgumentNullException` for a null context argument.
- The validation summary output contains "Total Tests:", "Passed:", and "Failed:".
- The suite has four tests, `PrintMark_VersionDisplay`, `PrintMark_HelpDisplay`, `PrintMark_CompileSample`, and
  `PrintMark_DeterministicOutput`, and each one that passes is reported as passed.
- Every line of the validation information table (header, separator, and rows) has the same width, including when a name
  or value is longer than its column minimum.
- `context.ExitCode` is 0 when all sub-tests pass.
- TRX and JUnit XML result files are created, and their parsed XML root elements are `TestRun` and `testsuites`.
- An unsupported result file extension produces no file and an error message on the context.
- A results file whose folder cannot be created produces an error with exit code 1.
- A results file that is an input file, the output file, or the log file of the run produces an error with exit code 1,
  and the file is unchanged.
- A self-test that fails is reported by name with its reason, counted in the summary, recorded as failed in the results
  file, and gives exit code 1 while the other self-tests still run.
- The scratch folders of the self-tests are removed, and nothing is written to the working directory.
- The determinism test compares two compilations made in one process on one runtime.

#### Test Scenarios

**Validation_Run_NullContext_ThrowsArgumentNullException**: `Validation.Run` is called with a null context argument; an
`ArgumentNullException` is thrown, confirming the null guard at the unit boundary. This scenario is tested by
`Validation_Run_NullContext_ThrowsArgumentNullException`.

**Validation_Run_WithSilentContext_PrintsSummary**: `Validation.Run` is called with a silent context (output captured
separately); the summary contains "Total Tests:", "Passed:", and "Failed:", confirming the summary is always produced.
This scenario is tested by `Validation_Run_WithSilentContext_PrintsSummary`.

**Validation_Run_InformationTable_AllRowsHaveSameWidth**: `Validation.Run` is called with a silent context and a log
file; the information table in the log has seven rows (header, separator, and five values, including the time stamp),
and every row has the same width. This scenario is tested by `Validation_Run_InformationTable_AllRowsHaveSameWidth`.

**Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth**: `Validation.FormatInformationTable` is called
with a name longer than the 19-character name minimum and an 80-character value, longer than the 50-character value
minimum; the header, separator, and both rows have the same width and contain the long entries in full, confirming that
the header and separator widen with the rows. This scenario is tested by
`Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth`.

**Validation_Run_WithSilentContext_ExitCodeIsZero**: `Validation.Run` is called with a silent context;
`context.ExitCode` is 0 after the run, confirming all sub-tests pass in the standard environment. This scenario is
tested by `Validation_Run_WithSilentContext_ExitCodeIsZero`.

**Validation_Run_CompileSampleTest_PassesAndIsReported**: `Validation.Run` is called with a silent context and a log
file; the log contains `PrintMark_CompileSample - Passed`, confirming the sample compilation of the suite runs the
tool on a sample document and finds a PDF file with pages and no warning. This scenario is tested by
`Validation_Run_CompileSampleTest_PassesAndIsReported`.

**Validation_Run_DeterministicOutputTest_PassesAndIsReported**: `Validation.Run` is called with a silent context and a
log file; the log contains `PrintMark_DeterministicOutput - Passed`, confirming the suite compiles the sample twice on
the same runtime, with identical inputs and options, and finds the two files identical byte for byte. This scenario is
tested by `Validation_Run_DeterministicOutputTest_PassesAndIsReported`.

**Validation_Run_WithTrxResultsFile_WritesTrxFile**: `Validation.Run` is called with a context whose `ResultsFile`
points to a temporary `.trx` path; a file is created at the specified path and its parsed XML root element is
`TestRun`. This scenario is tested by `Validation_Run_WithTrxResultsFile_WritesTrxFile`.

**Validation_Run_WithResultsFileInMissingFolder_WritesFile**: `Validation.Run` is called with a context whose
`ResultsFile` is a `.trx` path below a folder that does not exist; the folder is created, the parsed XML root element
of the file is `TestRun`, and `context.ExitCode` is 0. This scenario is tested by
`Validation_Run_WithResultsFileInMissingFolder_WritesFile`.

**Validation_Run_WithResultsFolderBlockedByFile_ReportsError**: `Validation.Run` is called with a silent context, a log
file, and a `.trx` results path whose folder name is taken by an existing file; `context.ExitCode` is 1 and the log
contains `Error: Failed to write results file:`. This scenario is tested by
`Validation_Run_WithResultsFolderBlockedByFile_ReportsError`.

**Validation_Run_WithXmlResultsFile_WritesXmlFile**: `Validation.Run` is called with a context whose `ResultsFile`
points to a temporary `.xml` path; a file is created at the specified path and its parsed XML root element is
`testsuites`.
This scenario is tested by `Validation_Run_WithXmlResultsFile_WritesXmlFile`.

**Validation_Run_ResultsFileIsInputFile_ReportsErrorAndKeepsInput**: `Validation.Run` is called with a silent context, a
log file, an input file that has the name of a results file, and that same path as `--results`; `context.ExitCode` is 1,
the log contains `Error: Failed to write results file: the file is also an input file named on the command line`, and
the file keeps its content. This scenario is tested by
`Validation_Run_ResultsFileIsInputFile_ReportsErrorAndKeepsInput`.

**Validation_Run_ResultsFileIsThemeFile_ReportsErrorAndKeepsTheme**: `Validation.Run` is called with a silent context, a
log file, a theme file that has the name of a results file (given with `--theme`), and that same path as `--results`;
`context.ExitCode` is 1, the log contains `Error: Failed to write results file: the file is also an input file named on
the command line`, and the
file keeps its content. This scenario is tested by `Validation_Run_ResultsFileIsThemeFile_ReportsErrorAndKeepsTheme`.

**Validation_Run_ResultsFileIsOutputFile_ReportsErrorAndKeepsOutput**: `Validation.Run` is called with a silent context,
a log file, an existing file that is named both as the output file and as `--results`; `context.ExitCode` is 1, the log
contains `Error: Failed to write results file: the file is also the output file`, and the file keeps its content. This
scenario is tested by `Validation_Run_ResultsFileIsOutputFile_ReportsErrorAndKeepsOutput`.

**Validation_Run_ResultsFileIsLogFile_ReportsErrorAndKeepsLog**: `Validation.Run` is called with one path as both the
`--log` file and the `--results` file (with an `.xml` extension); `context.ExitCode` is 1, the log contains the
refusal `the file is also the log file` and the report of the run, and it does not contain a results document. This
scenario is tested by `Validation_Run_ResultsFileIsLogFile_ReportsErrorAndKeepsLog`.

**Validation_Run_SelfTestFails_ReportsFailureRecordsItAndExitsOne**: `SOURCE_DATE_EPOCH` is set to an invalid value, so
that every compilation of the sample fails, and `Validation.Run` is called with a silent context, a log file, and a TRX
results file; `context.ExitCode` is 1, the log names `✗ PrintMark_CompileSample - Failed: Exit code 1` and
`✗ PrintMark_DeterministicOutput - Failed:`, the summary reads `Passed: 2` and `Failed: 2` (the version and help tests
still ran), and the results file holds both the `Passed` and the `Failed` outcomes. The variable is restored afterwards.
This scenario is tested by `Validation_Run_SelfTestFails_ReportsFailureRecordsItAndExitsOne`.

**Validation_Run_ScratchFolders_AreRemovedAndWorkingDirectoryIsUntouched**: The entries of the working directory and the
scratch folders (`printmark_validation_*`) of the temporary folder are listed, `Validation.Run` is called with a log
file and a TRX results file, and the lists are taken again; the run succeeds, the working directory has no new entry, no
scratch folder remains, and the two named files exist. This scenario is tested by
`Validation_Run_ScratchFolders_AreRemovedAndWorkingDirectoryIsUntouched`.

**Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile**: `Validation.Run` is called with a context whose
`ResultsFile` has a `.json` extension (unsupported); no file is created, no exception is thrown, and an error message
indicating the unsupported format is written to the context. This scenario is tested by
`Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile`.
