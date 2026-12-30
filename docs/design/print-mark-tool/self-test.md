## SelfTest

![SelfTest Structure](SelfTestView.svg)

### Overview

The `SelfTest` subsystem provides the self-validation framework for the PrintMark tool. It is invoked when the user
passes `--validate` on the command line. The subsystem runs a built-in suite of tests that exercise the tool's own
capabilities, including compiling a sample document, prints a pass/fail summary, and optionally writes the results to
a TRX or JUnit XML file for CI/CD integration. The `SelfTest` subsystem contains one unit: `Validation`.

### Interfaces

**Validation.Run**: Runs all self-validation tests, prints a summary, and optionally writes a results file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts a `Context` argument. Prints a Markdown-formatted heading (depth controlled by
  `context.HeadingDepth`) and a table of environment metadata, executes each test runner (`RunVersionTest`,
  `RunHelpTest`, `RunCompileSampleTest`, `RunDeterministicOutputTest`), prints aggregate totals (`Total Tests:`,
  `Passed:`, `Failed:`), and writes a results file if `context.ResultsFile` is set. Calls `context.WriteError` for each
  failed test and for unsupported results file extensions or a results file that cannot be written, causing
  `context.ExitCode` to return 1.
- *Constraints*: Throws `ArgumentNullException` if `context` is null. Each test runner wraps its execution in a broad
  `catch (Exception)` handler so that one test failure does not prevent remaining tests from running.

### Design

The `SelfTest` subsystem contains only the `Validation` unit. When `Program.Run` detects the `--validate` flag, it
calls `Validation.Run(context)`. The flow within `Validation.Run` is:

1. `PrintValidationHeader` writes a Markdown heading and a table containing tool version, machine name, OS
   description, .NET runtime description, and timestamp.
2. A `DemaConsulting.TestResults.TestResults` object is constructed to accumulate results.
3. Each test runner creates a `ScratchDirectory` (FileScope), runs the tool through a `Context` of its own with
   controlled arguments (capturing the output of the run to a log file with `--log` and `--silent`), checks the log, or
   the files that the run wrote, for the expected result, and records pass or fail. The version and help tests call
   `Program.Run`; the two compile tests call `CompileCommand.Run` on a built-in Markdown sample. Any exception is caught
   and recorded via `HandleTestException` so execution continues with the next test.
4. Totals are printed; `WriteError` is used for the failed count if any tests failed.
5. If `context.ResultsFile` is set, `WriteResultsFile` serializes the results. An unsupported file extension causes
   `WriteError` to be called and no file is written. A results file that is an input file, the output file, or the log
   file of the run is refused (the preflight of `Context.FindPreflightConflict`), and so is a failure to create the
   folder of the results file or
   to write the file (for example, a file stands where the folder must be): both are caught and reported through
   `WriteError` as `Error: Failed to write results file: {reason}`, so `context.ExitCode` becomes 1 and the exception
   does not escape. The file is written through the host scope of the context (staged in a temporary file beside the
   path and replaced in one step), and a path that is a file that the run read is refused when it is written.

The determinism test (`RunDeterministicOutputTest`) compiles the sample twice in the same process, so both runs use the
same runtime, with identical inputs and options, and passes only when the two PDF files are identical byte for byte.
The tool promises byte-identical output only for identical inputs and options on the same runtime (no wall-clock time
or random identifiers, and `SOURCE_DATE_EPOCH` honored); output produced by different runtimes is equivalent but its
compressed bytes may differ, so the test never compares files across runtimes.

The scratch folders come from FileScope (`ScratchDirectory`): each is unique, private to the user on Linux and
macOS, and deleted with everything in it, without following links, when it is disposed; disposal never throws, so a
cleanup problem cannot hide the result of a test. Setting `DEMA_KEEP_TEMP=1` keeps a folder for inspection. Only the
files that the user named (`--log` and `--results`) are written outside the scratch folders.
