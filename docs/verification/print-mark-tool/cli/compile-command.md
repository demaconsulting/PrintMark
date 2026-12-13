### CompileCommand Verification

This document describes the unit-level verification strategy for the `CompileCommand` unit.

#### Verification Approach

`CompileCommand` is verified with unit tests defined in `CompileCommandTests.cs`. Each test creates a real `Context`
from a controlled argument array and calls `CompileCommand.Run` in-process, with standard output and standard error
captured in memory. The PrintMark library (`PrintMarkCompiler`, `CompileOptions`, `MarkdownSource`) and the Shared
Package FileScope (through the file scope of the `Context`) are documented dependencies and are used for real; the one
exception is the pair of error-diagnostic scenarios, which replace the compile function of the unit through its
`CompileFunction` seam, because the library reports no error diagnostic for any Markdown today. Each test writes
Markdown input files into a scratch folder and checks the result in four ways: the exit code of the context, the
captured output of both streams, which files exist afterwards, and the written PDF file, which is read back with PdfKit
(page count, media box, metadata, creation date, and the order of the text). Determinism is verified by two runs on one
runtime whose files are compared byte for byte; no claim is made across runtimes. The tests that depend on
`SOURCE_DATE_EPOCH` set the environment variable for the duration of the test and restore its previous value afterwards.

#### Test Environment

N/A - standard test environment. The tests use a scratch folder of FileScope (`ScratchDirectory`, a unique folder in
the temporary folder of the operating system that is deleted afterwards without following links) and its link
fixtures through `LinkGate`; a link kind that the machine cannot create skips the test with the reason, and fails it in
CI, where `FILESCOPE_REQUIRE_LINKS=1`; they need no network and no installed fonts.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `CompileCommand.Run` throws `ArgumentNullException` for a null context.
- A valid compilation writes the PDF file, creating its folder, and reports the file and its page count; the files are
  joined in command-line order and the options of the context reach the file (metadata, paper size, justification, and
  heading numbers).
- A missing, repeated, or output-equal input file, a missing output file, no input file, an option value that the
  library rejects, and a bad `SOURCE_DATE_EPOCH` are reported as `Error:` lines on the context, so the exit code is 1,
  and no PDF file is written; the error for a rejected option value has no parameter-name suffix.
- Two names are the same file when their real paths are equal (every link, in the file name and in every folder of the
  path, is resolved by the scope through `Context.IsSameFile`), when both are hard links of one file, and when they
  differ only in letter case on a volume that ignores case; the output is never written over an input, whatever name it
  is given. On a case-sensitive volume a case-variant name
  is another file and is accepted.
- The output file is replaced only after the whole PDF file was written: a failure of the compilation (an option the
  library rejects, an error diagnostic) or of the write (an output path that is an existing folder) leaves an
  existing output file untouched and no temporary file behind; an output that is a hard link to another file is
  replaced as a name and the other file keeps its content.
- The link mode and the roots of the context govern the files: the default follows a link to a folder; `block` refuses
  an input reached through a link (an error, exit code 1, nothing written) and compiles plain files below the root;
  `within` follows a link whose target is inside the root and refuses one that leads out; an output outside every root
  is refused before any file or folder is created.
- Every diagnostic is written with its severity, its file and line when it has them, its code, and its message:
  warnings to standard error unless the context is silent, always to the log, leaving the exit code at 0 and the PDF
  file written; an error diagnostic to standard error with exit code 1, no PDF file, and the output file untouched; a
  note to standard output.
- `SOURCE_DATE_EPOCH` sets the creation date of the file for a whole number of seconds from 0 to 253402300799
  (surrounding white space ignored); an unset, empty, or blank variable gives no date; any other value is an error.
  Two runs on the same inputs, options, and variable on the same runtime give identical bytes.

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

**CompileCommand_Run_PageSizeA4_UsesA4Pages**: The page size is A4 and, in a second run, absent; the pages of the PDF
file have the A4 media box, and the default pages have the US Letter media box. This scenario is tested by
`CompileCommand_Run_PageSizeA4_UsesA4Pages`.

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

**CompileCommand_Run_OutputDiffersInCaseFromInput_RefusedOnlyOnCaseInsensitiveVolume**: The output path is the name of
the input file in capital letters. The test asks the volume whether that name reaches the input file (it exists). If it
does (Windows and default macOS volumes), the run is refused with the error that the output file is also an input
file, and the input still holds its Markdown; if it does not (Linux), the name is another file, the run succeeds, the
input is intact, and the PDF file is written under the other name. This scenario is tested by
`CompileCommand_Run_OutputDiffersInCaseFromInput_RefusedOnlyOnCaseInsensitiveVolume`.

**CompileCommand_Run_OutputIsLinkToInput_ReportsError**: The output path is a symbolic link to the input file; the run
is refused with the error that the output file is also an input file and the input is unchanged. The scenario is
skipped, with the reason of FileScope, when the machine cannot create a symbolic link (and failed in CI, which requires
it); it is supplementary evidence and is not linked to a unit requirement. This scenario is tested by
`CompileCommand_Run_OutputIsLinkToInput_ReportsError`.

**CompileCommand_Run_OutputIsHardLinkToInput_ReportsError**: The output path is a hard link to the input file; the run
is refused with the error that the output file is also an input file and the input is unchanged. A hard link needs no
privilege, so this runs everywhere. This scenario is tested by
`CompileCommand_Run_OutputIsHardLinkToInput_ReportsError`.

**CompileCommand_Run_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile**: The output path is a hard link to a
file that is not an input; the run succeeds, the output is a PDF file, and the other file keeps its content, because the
scope replaces the link as a name and never writes through it. This scenario is tested by
`CompileCommand_Run_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`.

**CompileCommand_Run_FileAccessDefault_FollowsLinkedFolder**: An input is named through a link to its folder, with no
option and with `--file-access follow`; both runs write the PDF file. This scenario is tested by
`CompileCommand_Run_FileAccessDefault_FollowsLinkedFolder`.

**CompileCommand_Run_FileAccessBlock_InputThroughLinkedFolder_IsRefused**: With `--file-access block` and the scratch
folder as the root, the same input is refused with an `Error:` line, the exit code is 1, and no PDF file is written.
This scenario is tested by `CompileCommand_Run_FileAccessBlock_InputThroughLinkedFolder_IsRefused`.

**CompileCommand_Run_FileAccessBlock_PlainFilesBelowRoot_Compile**: With `--file-access block`, a plain input below the
root is compiled and the output below a missing folder is written. This scenario is tested by
`CompileCommand_Run_FileAccessBlock_PlainFilesBelowRoot_Compile`.

**CompileCommand_Run_FileAccessWithin_LinkInsideRoot_IsFollowed**: With `--file-access within`, an input reached through
a link to a folder inside the root is compiled. This scenario is tested by
`CompileCommand_Run_FileAccessWithin_LinkInsideRoot_IsFollowed`.

**CompileCommand_Run_FileAccessWithin_LinkLeadsOutsideRoot_IsRefused**: With `--file-access within` and only an inner
folder as the root, an input reached through a link to a folder outside the root is refused, the exit code is 1, and
nothing is written. This scenario is tested by `CompileCommand_Run_FileAccessWithin_LinkLeadsOutsideRoot_IsRefused`.

**CompileCommand_Run_AllowRootOnly_OutputOutsideRoot_IsRefused**: With `--allow-root` alone (which implies `within`) and
an output outside the root, the scope refuses the output with an access error before any file or folder is created. This
scenario is tested by `CompileCommand_Run_AllowRootOnly_OutputOutsideRoot_IsRefused`.

**CompileCommand_Run_OutputInLinkedFolderOfInput_ReportsError**: The input file lies in a real folder, and the output
path names the same file through a symbolic link to that folder; the run is refused with the error that the output file
is also an input file and the input is unchanged, confirming that a link on a folder of the path is resolved. The link
is a junction on Windows and a symbolic link elsewhere. This scenario is tested by
`CompileCommand_Run_OutputInLinkedFolderOfInput_ReportsError`.

**CompileCommand_Run_InputIsLinkToOutput_ReportsError**: An input is a symbolic link to the file that is named as the
output; the run is refused with the error that the output file is also an input file and the file is unchanged. Skipped,
with a stated reason, where symbolic links are not allowed; supplementary evidence, not linked to a requirement. This
scenario is tested by `CompileCommand_Run_InputIsLinkToOutput_ReportsError`.

**CompileCommand_Run_InputsThroughLinkedFolder_ReportsError**: An input file is named once directly and once through a
symbolic link to its folder; the error that the file is listed more than once is reported, the exit code is 1, and no
PDF file is written. Skipped, with a stated reason, where symbolic links are not allowed; supplementary evidence, not
linked to a requirement. This scenario is tested by `CompileCommand_Run_InputsThroughLinkedFolder_ReportsError`.

**CompileCommand_Run_InputListedTwice_ReportsError**: The same input file is given twice; the error that the file is
listed more than once is reported, the exit code is 1, and no PDF file is written. This scenario is tested by
`CompileCommand_Run_InputListedTwice_ReportsError`.

**CompileCommand_Run_InputsDifferInCase_RepeatedOnlyOnCaseInsensitiveVolume**: An input file is named twice, the second
time in capital letters. If the volume ignores case, the two names are one file and the run is refused with the error
that the file is listed more than once; otherwise a second file with that name is created for the test and both files
are compiled. This scenario is tested by `CompileCommand_Run_InputsDifferInCase_RepeatedOnlyOnCaseInsensitiveVolume`.

**CompileCommand_Run_Warnings_WrittenToStderrAndExitCodeIsZero**: A Markdown file with a construct that the library
cannot render is compiled; standard error has a `Warning:` line with the file name, the line number, and the code of
the diagnostic, standard output has no such line, the exit code is 0, and the PDF file is written. This scenario is
tested by `CompileCommand_Run_Warnings_WrittenToStderrAndExitCodeIsZero`.

**CompileCommand_Run_WarningsWhenSilent_NotPrintedButLogged**: The same compilation is run with `--silent` and a log
file; nothing is printed, the log file holds the `Warning:` line, and the exit code is 0. This scenario is tested by
`CompileCommand_Run_WarningsWhenSilent_NotPrintedButLogged`.

**CompileCommand_Run_ErrorDiagnostic_ReportsOnStderrExitsOneAndWritesNothing**: The compile function is replaced by one
that reports an error with a file and a line, a warning with neither, and a note with a file but no line (the library
reports no error diagnostic for any Markdown today); standard error has `Error: <file>:3: PM9999: ...`,
`Warning: PM9998: ...`, and the message that the output file was not written, standard output has the
`Info: <file>: PM9997: ...` line and no `Wrote` line, the exit code is 1, and no PDF file exists. This scenario is
tested by `CompileCommand_Run_ErrorDiagnostic_ReportsOnStderrExitsOneAndWritesNothing`.

**CompileCommand_Run_ErrorDiagnostic_ExistingOutputUntouched**: The same replaced compile function is run with an
output file that already exists; the exit code is 1, the file holds exactly what it held before, and the folder holds
no temporary file. This scenario is tested by `CompileCommand_Run_ErrorDiagnostic_ExistingOutputUntouched`.

**CompileCommand_Run_OutputFolderMissing_CreatesFolder**: The output path lies below a folder that does not exist; the
folder is created, the PDF file is written into it, and the exit code is 0. This scenario is tested by
`CompileCommand_Run_OutputFolderMissing_CreatesFolder`.

**CompileCommand_Run_ExistingOutput_ReplacedOnSuccess**: The output file already exists with other content; after a
successful compilation it is a PDF file and the folder holds only the input and the output, so the temporary file was
moved. This scenario is tested by `CompileCommand_Run_ExistingOutput_ReplacedOnSuccess`.

**CompileCommand_Run_CompileFails_ExistingOutputUntouched**: The output file already exists and a language tag that
the library rejects is given; the exit code is 1, the file holds exactly what it held before, and no temporary file
remains. This scenario is tested by `CompileCommand_Run_CompileFails_ExistingOutputUntouched`.

**CompileCommand_Run_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile**: The output path is an existing folder, which no
file can replace; the move fails, a file-system exception (`IOException` or `UnauthorizedAccessException`) reaches the
caller, the temporary file written next to it is removed, and the folder is untouched. This scenario is tested by
`CompileCommand_Run_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile`.

**CompileCommand_Run_InvalidLanguage_ReportsErrorWithoutParameterName**: A language tag that the library rejects is
given; an `Error:` line that names the problem is reported without a `(Parameter '...')` suffix, the exit code is 1, and
no PDF file is written. This scenario is tested by
`CompileCommand_Run_InvalidLanguage_ReportsErrorWithoutParameterName`.

**CompileCommand_Run_SourceDateEpoch_SetsCreationDate**: `SOURCE_DATE_EPOCH` is set to a whole number of seconds; the
creation date of the PDF file is the date that the number stands for, and without the variable the file has no date.
This scenario is tested by `CompileCommand_Run_SourceDateEpoch_SetsCreationDate`.

**CompileCommand_Run_SourceDateEpochBoundaries_AreAccepted**: `SOURCE_DATE_EPOCH` is set to `0`, to `253402300799`, to a
value with surrounding blanks, and to a value with leading zeros; each is accepted and the creation date is that
instant. This scenario is tested by `CompileCommand_Run_SourceDateEpochBoundaries_AreAccepted`.

**CompileCommand_Run_EmptySourceDateEpoch_WritesNoCreationDate**: `SOURCE_DATE_EPOCH` is empty, and then blank; the run
succeeds and the file has no creation date. This scenario is tested by
`CompileCommand_Run_EmptySourceDateEpoch_WritesNoCreationDate`.

**CompileCommand_Run_InvalidSourceDateEpoch_ReportsError**: `SOURCE_DATE_EPOCH` is set to text, a negative number, a
number with a plus sign, a fraction, an exponent, a hexadecimal number, a number too large for a 64-bit integer, and the
two numbers just above the range; each is reported with an error that names the variable, the range, and the value,
the exit code is 1, and no PDF file is written. This scenario is tested by
`CompileCommand_Run_InvalidSourceDateEpoch_ReportsError`.

**CompileCommand_Run_RepeatedRuns_ProduceIdenticalBytes**: The same inputs, options, and `SOURCE_DATE_EPOCH` are
compiled twice in one process, on one runtime, into two output files; the two files are identical byte for byte. The
test makes no claim across runtimes. This scenario is tested by `CompileCommand_Run_RepeatedRuns_ProduceIdenticalBytes`.
