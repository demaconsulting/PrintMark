### Validation

![SelfTest Structure](SelfTestView.svg)

#### Purpose

`Validation` orchestrates the self-validation test suite. Its single responsibility is to run a fixed set of internal
tests that exercise the tool's own functionality, print a summary to the provided `Context`, and optionally serialize
the results to a file. It does not define the tool's requirements; it verifies that the tool behaves correctly in the
deployment environment.

#### Data Model

`Validation` holds no instance state. The class is `internal static`; all state is local to `Run` and the private test
methods.

**MinimumNameWidth**: `int` constant (19) — the minimum width of the name column of the information table.

**MinimumValueWidth**: `int` constant (50) — the minimum width of the value column of the information table.

**SampleMarkdown**: `string` constant — the Markdown that the two compile tests turn into a PDF file. It has a
heading, a paragraph with bold, italic, code, and link text, a heading of the second level, a bulleted and a numbered
list, a quotation, a fenced code block, a thematic break, and a closing paragraph, so every kind of content that the
compiler renders is present and a broken stage of the pipeline shows up as a failure.

#### Key Methods

**Run**: Entry point for the self-validation suite.

- *Parameters*: `Context context` — the output channel and results configuration.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: A summary has been printed; if `context.ResultsFile` was set, a results file has been written or an
  error has been recorded for an unsupported extension.

Calls `PrintValidationHeader`, constructs a `TestResults` object named `"PrintMark Self-Validation"`, calls
`RunVersionTest`, `RunHelpTest`, `RunCompileSampleTest`, and `RunDeterministicOutputTest`, prints totals (using
`WriteError` if any tests failed), and calls `WriteResultsFile` if `context.ResultsFile` is set.

When a self-test fails, the failure is reported on the error channel as `✗ {name} - Failed: {reason}` (the reason is the
first condition that failed, or the message of an exception that the test raised, reported as
`✗ {name} - FAILED: {message}`), the test is recorded as `Failed` with that reason in the results, the summary line
`Failed: {n}` is an error, and the exit code is 1; the remaining tests still run, and the results file (when requested)
is still written, with the failed outcomes in it, so the failure is part of the qualification evidence and is never
lost.

The files of the run are the scratch folders and the two files that the user names. Every test that touches files
creates a scratch folder of its own (`ScratchPrefix`) with `ScratchDirectory.Create`; the folder is deleted when the
test ends, also when it fails, and nothing is written to the working directory. Only the log file and the results file
that the user named are written outside a scratch folder.

**PrintValidationHeader**: Writes the report heading and the information table.

- *Parameters*: `Context context` — the output channel and heading depth.
- *Returns*: `void`.

Writes a heading at `context.HeadingDepth`, then the lines that `FormatInformationTable` returns for the tool version,
machine name, OS version, .NET runtime, and UTC time stamp.

**FormatInformationTable**: Formats the information table as Markdown lines of one width.

- *Parameters*: `IReadOnlyList<(string Name, string Value)> rows` — the name and value of each row.
- *Returns*: `IReadOnlyList<string>` — the header line, the separator line, and one line per row.
- *Preconditions*: `rows` is not null (`ArgumentNullException` otherwise).

Computes the two column widths once: the name column is `MinimumNameWidth` (19) characters wide and the value column
`MinimumValueWidth` (50), or as wide as the longest entry of that column (including its header text, `Information` or
`Value`) when one is longer. The header, the separator, and every row are padded from these same widths, so every line
of the table has the same width. The method is `internal` so that the tests can format a table with long entries.

**RunVersionTest**: Verifies that `--version` produces a version string (test `PrintMark_VersionDisplay`).

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Creates a `ScratchDirectory` (FileScope), takes the log path from it with `PathOf`, invokes `Program.Run` with
`["--silent", "--log", logFile, "--version"]`, reads the log through the scope of the scratch folder, and asserts the
content matches a semver-like regex (`\b\d+\.\d+\.\d+`). Records pass or fail. Any exception is caught by a broad
`catch (Exception)` and recorded via `HandleTestException`.

**RunHelpTest**: Verifies that `--help` produces usage text (test `PrintMark_HelpDisplay`).

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Creates a `ScratchDirectory`, takes the log path from it with `PathOf`, invokes `Program.Run` with
`["--silent", "--log", logFile, "--help"]`, reads the log through the scope of the scratch folder, and asserts the
content contains both `"Usage:"` and the compile option `"--output"`. Records pass or fail. Any exception is caught by a
broad `catch (Exception)` and recorded via `HandleTestException`.

**RunCompileSampleTest**: Verifies that the tool compiles a Markdown sample (test `PrintMark_CompileSample`).

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Compiles the sample with `CompileSample` and passes only when all of these hold: the exit code is 0; the output file
exists and starts with the PDF signature `%PDF-`; the log has the line `Wrote ... (n pages)` with at least one page; and
the log has no `Warning:` line, so the accessibility check of the library found nothing. The first condition that fails
is the failure text.

**RunDeterministicOutputTest**: Verifies reproducible output (test `PrintMark_DeterministicOutput`).

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Compiles the sample twice, into two files of one scratch folder, and passes only when both exit codes are 0 and the
two files are identical byte for byte. The test does not set `SOURCE_DATE_EPOCH`; whatever the environment holds, the
two runs see the same value.

**CompileSample**: Compiles the built-in sample through the tool.

- *Parameters*: `ScratchDirectory scratch`, `string name` — the base name of the three files.
- *Returns*: the exit code, the path of the PDF file, and the text of the log of the run.

Writes the sample to `{name}.md` with `ScratchDirectory.WriteText`, creates a `Context` for
`["--silent", "--log", {name}.log, {name}.md, "--output", {name}.pdf]`, calls `CompileCommand.Run`, and reads the log.

**StartsWithPdfSignature**: Tests whether a file exists and starts with `%PDF-`, reading it through a scope.

**RecordOutcome**: Records the outcome of a test from its failure text: no text means pass (`✓ {name} - Passed`);
otherwise the test is failed with that text as its error message and `Context.WriteError` is called.

**WriteResultsFile**: Serializes `testResults` to `context.ResultsFile`.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Determines the format from the file extension: `.trx` uses `TrxSerializer.Serialize`; `.xml` uses
`JUnitSerializer.Serialize`. Any other extension calls `context.WriteError` with a descriptive message and returns
without writing. Then it asks `context.FindPreflightConflict` whether the results file is a file that the command line
names as an input, the output file, or the log file of the run, and reports
`Failed to write results file: the file {reason}` without writing when it is. Otherwise it writes the file with
`context.WriteOutputFile(context.Host, ...)`, which stages the bytes in a temporary file beside the path (creating the
folder of the results file when it does not exist), refuses a path that is a file that the run read, and replaces the
file in one step, replacing a link or hard link at the path instead of writing through it. Folder-creation and
file-write exceptions that the scope and the write document (`IOException`, `UnauthorizedAccessException`,
`NotSupportedException`, and `ArgumentException`) are caught by an exception filter and reported via
`context.WriteError`; any other exception is a defect of the tool and propagates to `Program.Main`.

**CreateTestResult**: Creates a `TestResult` pre-populated with class and code-base metadata.

- *Parameters*: `string testName`.
- *Returns*: `DemaConsulting.TestResults.TestResult` with `ClassName = "Validation"` and `CodeBase = "PrintMark"`.

**FinalizeTestResult**: Sets elapsed duration and appends the result to the collection.

- *Parameters*: `DemaConsulting.TestResults.TestResult test`, `DateTime startTime`,
  `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

**HandleTestException**: Records a test failure from a caught exception.

- *Parameters*: `DemaConsulting.TestResults.TestResult test`, `Context context`, `string testName`, `Exception ex`.
- *Returns*: `void`.

Sets `test.Outcome` to `Failed`, records `ex.Message` as `test.ErrorMessage`, and calls `context.WriteError` with a
failure message.

**ScratchPrefix**: `string` constant — the prefix of the names of the scratch folders (`printmark_validation_`).

#### Error Handling

`Run` throws `ArgumentNullException` if `context` is null. Each test runner wraps its body in a broad
`catch (Exception)` to ensure test-suite robustness: any unexpected exception is recorded as a test failure via
`HandleTestException` and execution continues with the next test. `WriteResultsFile` catches the file-system, path, and
path-format exceptions of the scope and the write (an exception filter, not a broad catch) and reports them via
`context.WriteError`; a failure to create a scratch folder is an exception of the test that needs it
and is recorded as that test's failure.

An unsupported `context.ResultsFile` extension is treated as a user error: `WriteError` is called with a descriptive
message (e.g., `"Error: Unsupported results file format '.json'. Use .trx or .xml extension."`) and the method returns
without writing a file, causing `context.ExitCode` to return 1.

#### Dependencies

- **Context** — output channel for header lines, test result lines, and summary totals; each test creates a `Context`
  of its own to run the tool.
- **Program** — `Program.Run` is called within the version and help tests to exercise the tool.
- **CompileCommand** — `CompileCommand.Run` is called within the two compile tests to exercise the tool.
- **FileScope** (Shared Package) — `ScratchDirectory` (`Create`, `PathOf`, `WriteText`, `Scope`) for the scratch folder
  of each self-test, which is deleted without following links when it is disposed; the scope of the context
  (`Context.Files`) for the results file.
- **TestResults** (OTS) — `TestResults`, `TestResult`, and `TestOutcome` types for accumulating and representing
  self-validation results, and `TrxSerializer` and `JUnitSerializer` (`DemaConsulting.TestResults.IO`) for serializing
  them to `.trx` and `.xml` files; see *TestResults*, the OTS integration design.

#### Callers

- **Program** — calls `Validation.Run(context)` when the `--validate` flag is set.
