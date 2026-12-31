## SelfTest Verification

This document describes the subsystem-level verification strategy for the SelfTest subsystem.

### Verification Approach

The `SelfTest` subsystem is verified by integration tests defined in `SelfTestSubsystemTests.cs`. Each test exercises
`Validation.Run` with a real `Context` to confirm that the subsystem produces correct output and result files across the
supported result-format options, and that the compilation tests of the suite are run and reported. No mocking is
applied; `Context`, `Program`, `CompileCommand`, the PrintMark library, and the Shared Package FileScope all execute
their real implementations. Scratch folders of FileScope (`ScratchDirectory`) are used for result file output to keep
tests isolated and leave no permanent file-system side-effects.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All integration tests pass with zero failures.
- `Validation.Run` completes successfully with exit code 0 when no result file is requested, and the output shows that
  the suite executed: four tests reported as passed, with totals `Total Tests: 4`, `Passed: 4`, and `Failed: 0`.
- TRX and JUnit XML result files are generated with the correct XML root elements when valid file paths are supplied.
- The result files report the compilation tests of the suite, `PrintMark_CompileSample` and
  `PrintMark_DeterministicOutput`, together with the other tests of the suite; each is verified by a scenario of its
  own.
- The determinism test compares two compilations made on the same runtime; no comparison across runtimes is made.
- An unsupported result file extension produces exit code 1 and no file is created.
- A results file whose folder cannot be created produces an error, exit code 1, and no file.
- A results file that is an input file of the run is refused with an error and exit code 1, and the file is unchanged.

### Test Scenarios

**SelfTestSubsystem_ValidationWorkflow_NoResultFiles_CompletesSuccessfully**: `Validation.Run` is called with a context
that does not specify any results file and writes its output to a log file; validation completes without error, exit
code is 0, and the log contains the pass line of each of the four tests and the totals `Total Tests: 4`, `Passed: 4`,
and `Failed: 0`, which shows that the suite was executed. This scenario is tested by
`SelfTestSubsystem_ValidationWorkflow_NoResultFiles_CompletesSuccessfully`.

**SelfTestSubsystem_ValidationWorkflow_WithTrxFile_GeneratesResults**: `Validation.Run` is called with a context whose
`ResultsFile` points to a temporary `.trx` path; a TRX file containing the `<TestRun` XML element is created and exit
code is 0. This scenario is tested by `SelfTestSubsystem_ValidationWorkflow_WithTrxFile_GeneratesResults`.

**SelfTestSubsystem_ValidationWorkflow_WithJUnitFile_GeneratesResults**: `Validation.Run` is called with a context whose
`ResultsFile` points to a temporary `.xml` path; a JUnit XML file containing the `<testsuites` XML element is created
and exit code is 0. This scenario is tested by `SelfTestSubsystem_ValidationWorkflow_WithJUnitFile_GeneratesResults`.

**SelfTestSubsystem_ValidationWorkflow_WithBothResultFiles_GeneratesBothResults**: Two separate `Validation.Run` calls
are made, one targeting a `.trx` path and one targeting a `.xml` path; both files are created with the correct root XML
elements and exit code is 0 for each run. This scenario is tested by
`SelfTestSubsystem_ValidationWorkflow_WithBothResultFiles_GeneratesBothResults`.

**SelfTestSubsystem_ValidationWorkflow_WithUnsupportedExtension_EmitsErrorAndNoFile**: `Validation.Run` is called with a
context whose `ResultsFile` has a `.bad` extension; no file is created at the specified path, `context.ExitCode` is 1,
and an error message identifying the unsupported format is written via `context.WriteError`. This scenario is tested by
`SelfTestSubsystem_ValidationWorkflow_WithUnsupportedExtension_EmitsErrorAndNoFile`.

**SelfTestSubsystem_ValidationWorkflow_CompileSampleTest_ReportedInResults**: `Validation.Run` is called with a context
whose `ResultsFile` points to a temporary `.trx` path; the results file names the `PrintMark_CompileSample` test, no
test is reported as failed, and exit code is 0, confirming that the sample compilation runs as part of the suite and is
reported. This scenario is tested by `SelfTestSubsystem_ValidationWorkflow_CompileSampleTest_ReportedInResults`.

**SelfTestSubsystem_ValidationWorkflow_DeterministicOutputTest_ReportedInResults**: `Validation.Run` is called with a
context whose `ResultsFile` points to a temporary `.trx` path; the results file names the
`PrintMark_DeterministicOutput` test, no test is reported as failed, and exit code is 0, confirming that the comparison
of two compilations on the same runtime runs as part of the suite and is reported. This scenario is tested by
`SelfTestSubsystem_ValidationWorkflow_DeterministicOutputTest_ReportedInResults`.

**SelfTestSubsystem_ValidationWorkflow_ResultsFolderBlockedByFile_EmitsErrorAndNoFile**: `Validation.Run` is called with
a context whose `ResultsFile` is a `.trx` path below an existing file, and a log file; `context.ExitCode` is 1, the log
contains `Error: Failed to write results file:`, no results file exists, and the blocking file is unchanged. This
scenario is tested by `SelfTestSubsystem_ValidationWorkflow_ResultsFolderBlockedByFile_EmitsErrorAndNoFile`.

**SelfTestSubsystem_ValidationWorkflow_ResultsIsInputFile_EmitsErrorAndKeepsInput**: `Validation.Run` is called with an
input file that has the name of a results file, the same path as `--results`, and a log file; `context.ExitCode` is 1,
the log says that the file is also an input file named on the command line, and the file keeps its content. This
scenario is tested by `SelfTestSubsystem_ValidationWorkflow_ResultsIsInputFile_EmitsErrorAndKeepsInput`.

**SelfTestSubsystem_ValidationWorkflow_ResultsIsThemeFile_EmitsErrorAndKeepsTheme**: `Validation.Run` is called with a
theme file that has the name of a results file, the same path as `--results`, and a log file; `context.ExitCode` is 1,
the log says that the file is also an input file named on the command line, and the file keeps its content. This
scenario is tested by `SelfTestSubsystem_ValidationWorkflow_ResultsIsThemeFile_EmitsErrorAndKeepsTheme`.
