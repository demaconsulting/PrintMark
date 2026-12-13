### CompileCommand Verification

This document describes the unit-level verification strategy for the `CompileCommand` unit.

#### Verification Approach

`CompileCommand` is verified with unit tests defined in `CompileCommandTests.cs`. Each test creates a real `Context`
from a controlled argument array and calls `CompileCommand.Run` in-process, with standard output and standard error
captured in memory. The PrintMark library (`PrintMarkCompiler`, `CompileOptions`, `MarkdownSource`) and `PathHelpers`
are documented dependencies and are used for real; nothing is mocked. Each test writes Markdown input files into a
scratch
folder and checks the result in four ways: the exit code of the context, the captured output of both streams, which
files exist afterwards, and the written PDF file, which is read back with PdfKit (page count, media box, metadata,
creation date, and the order of the text). Determinism is verified by two runs whose files are compared byte for byte.
The tests that depend on `SOURCE_DATE_EPOCH` set the environment variable for the duration of the test and restore its
previous value afterwards.

#### Test Environment

N/A - standard test environment. The tests use a scratch folder with a unique name in the temporary folder of the
operating system and delete it afterwards; they need no network and no installed fonts.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `CompileCommand.Run` throws `ArgumentNullException` for a null context.
- A valid compilation writes the PDF file, creating its folder, and reports the file and its page count; the files are
  joined in command-line order and the options of the context reach the file (metadata, paper size, justification, and
  heading numbers).
- A missing, repeated, or output-equal input file, a missing output file, no input file, an option value that the
  library rejects, and a bad `SOURCE_DATE_EPOCH` are reported as `Error:` lines on the context, so the exit code is 1,
  and no
  PDF file is written; the error for a rejected option value has no parameter-name suffix, and an input file is never
  replaced.
- Warnings of the compilation are written as `Warning:` lines with the file name, line, and code, to standard error
  unless the context is silent, are always written to the log, and leave the exit code at 0 and the PDF file written.
- `SOURCE_DATE_EPOCH` sets the creation date of the file; without it the file has no date, and two runs on the same
  inputs give identical bytes.

#### Test Scenarios

**CompileCommand_Run_NullContext_ThrowsArgumentNullException**: `CompileCommand.Run` is called with a null context; an
`ArgumentNullException` is thrown, confirming the null guard at the unit boundary. This scenario is tested by
`CompileCommand_Run_NullContext_ThrowsArgumentNullException`.

**CompileCommand_Run_OneFile_WritesPdfAndReportsPageCount**: One Markdown file and an output path are given; a PDF file
is written at the output path, the output has a `Wrote <file> (<n> page(s))` line whose page count equals the page count
of the file, and the exit code is 0. This scenario is tested by
`CompileCommand_Run_OneFile_WritesPdfAndReportsPageCount`.

**CompileCommand_Run_SeveralFiles_JoinsInCommandLineOrder**: Several Markdown files are given in an order that differs
from their alphabetical order; the text of the PDF file reads in command-line order. This scenario is tested by
`CompileCommand_Run_SeveralFiles_JoinsInCommandLineOrder`.

**CompileCommand_Run_DocumentOptions_AppliedToPdf**: The title, author, subject, keywords, and language are given; the
PDF file carries each of them. This scenario is tested by `CompileCommand_Run_DocumentOptions_AppliedToPdf`.

**CompileCommand_Run_PageSizeA4_UsesA4Pages**: The page size is A4; the pages of the PDF file have the A4 media box.
This scenario is tested by `CompileCommand_Run_PageSizeA4_UsesA4Pages`.

**CompileCommand_Run_JustifyAndNumberHeadings_AppliedToPdf**: Justification and heading numbers are switched on; the PDF
file differs from the one compiled without them and its text has the heading numbers. This scenario is tested by
`CompileCommand_Run_JustifyAndNumberHeadings_AppliedToPdf`.

**CompileCommand_Run_MissingInputFile_ReportsErrorAndWritesNothing**: An input file that does not exist is given; the
error `Error: Input file '<name>' was not found` is reported, the exit code is 1, and no PDF file is written. This
scenario is tested by `CompileCommand_Run_MissingInputFile_ReportsErrorAndWritesNothing`.

**CompileCommand_Run_NoInputFiles_ReportsError**: No input file is given; the error `Error: No input files` with the
usage is reported, the exit code is 1, and no PDF file is written. This scenario is tested by
`CompileCommand_Run_NoInputFiles_ReportsError`.

**CompileCommand_Run_NoOutputFile_ReportsError**: Input files are given but no output file; the error
`Error: No output file` that points to `--output` is reported and the exit code is 1. This scenario is tested by
`CompileCommand_Run_NoOutputFile_ReportsError`.

**CompileCommand_Run_OutputIsAlsoInput_ReportsError**: The output path names one of the input files; an error is
reported, the exit code is 1, and the input file is left unchanged, confirming that the output never overwrites an
input. This scenario is tested by `CompileCommand_Run_OutputIsAlsoInput_ReportsError`.

**CompileCommand_Run_InputListedTwice_ReportsError**: The same input file is given twice; the error that the file is
listed more than once is reported, the exit code is 1, and no PDF file is written. This scenario is tested by
`CompileCommand_Run_InputListedTwice_ReportsError`.

**CompileCommand_Run_Warnings_WrittenToStderrAndExitCodeIsZero**: A Markdown file with a construct that the library
cannot render yet is compiled; standard error has a `Warning:` line with the file name, the line number, and the code of
the diagnostic, standard output has no such line, the exit code is 0, and the PDF file is written. This scenario is
tested by `CompileCommand_Run_Warnings_WrittenToStderrAndExitCodeIsZero`.

**CompileCommand_Run_WarningsWhenSilent_NotPrintedButLogged**: The same compilation is run with `--silent` and a log
file; nothing is printed, the log file holds the `Warning:` line, and the exit code is 0. This scenario is tested by
`CompileCommand_Run_WarningsWhenSilent_NotPrintedButLogged`.

**CompileCommand_Run_OutputFolderMissing_CreatesFolder**: The output path lies below a folder that does not exist; the
folder is created, the PDF file is written into it, and the exit code is 0. This scenario is tested by
`CompileCommand_Run_OutputFolderMissing_CreatesFolder`.

**CompileCommand_Run_InvalidLanguage_ReportsErrorWithoutParameterName**: A language tag that the library rejects is
given; an `Error:` line that names the problem is reported without a `(Parameter '...')` suffix, the exit code is 1, and
no PDF file is written. This scenario is tested by
`CompileCommand_Run_InvalidLanguage_ReportsErrorWithoutParameterName`.

**CompileCommand_Run_SourceDateEpoch_SetsCreationDate**: `SOURCE_DATE_EPOCH` is set to a whole number of seconds; the
creation date of the PDF file is the date that the number stands for. This scenario is tested by
`CompileCommand_Run_SourceDateEpoch_SetsCreationDate`.

**CompileCommand_Run_InvalidSourceDateEpoch_ReportsError**: `SOURCE_DATE_EPOCH` is set to a value that is not a whole
number of seconds; an error that names the variable is reported, the exit code is 1, and no PDF file is written. This
scenario is tested by `CompileCommand_Run_InvalidSourceDateEpoch_ReportsError`.

**CompileCommand_Run_RepeatedRuns_ProduceIdenticalBytes**: The same inputs and options are compiled twice into two
output files; the two files are identical byte for byte. This scenario is tested by
`CompileCommand_Run_RepeatedRuns_ProduceIdenticalBytes`.
