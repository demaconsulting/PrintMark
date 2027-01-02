### CompileCommand Verification

This document describes the unit-level verification strategy for the `CompileCommand` unit.

#### Verification Approach

`CompileCommand` is verified with unit tests defined in `CompileCommandTests.cs` (Markdown files) and
`ProjectCommandTests.cs` (project files, theme files, strict mode, PDF/A, and attachments). Each test creates a real
`Context` from a controlled argument array and calls `CompileCommand.Run` in-process, with standard output and standard
error captured in memory. The PrintMark library (`PrintMarkCompiler`, `CompileOptions`, `MarkdownSource`) and the Shared
Package FileScope (through the file scope of the `Context`) are documented dependencies and are used for real; the one
exception is the pair of error-diagnostic scenarios, which replace the compile function of the unit through its
`CompileFunction` seam, because the library reports no error diagnostic for any Markdown today. Each test writes
Markdown input files into a scratch folder and checks the result in four ways: the exit code of the context, the
captured output of both streams, which files exist afterwards, and the written PDF file, which is read back with PdfKit
(page count, media box, metadata, creation date, the order of the text, the PDF/A identification, and the embedded
files). Determinism is verified by two runs on one runtime whose files are compared byte for byte; no claim is made
across runtimes. The tests that depend on `SOURCE_DATE_EPOCH` set the environment variable for the duration of the test
and restore its previous value afterwards.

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
- A missing or repeated input file, a missing output file, no input file, an output that is a file that the command line
  names, an option value that the library rejects, and a bad `SOURCE_DATE_EPOCH` are reported as `Error:` lines on the
  context, so the exit code is 1, and no PDF file is written; the error for a rejected option value has no
  parameter-name suffix.
- A project file (native or Pandoc defaults) is compiled in place of Markdown files and writes the output named on the
  command line (literally) or else by the project; the title, author, subject, keywords, language, `--meta` values, and
  theme files of the command line win over the project; two project files, Markdown files next to a project, a missing
  project, no output, an output that is a file that the run read (the project file, an input of the project, a theme, a
  metadata file, ...), and a project with an error diagnostic are errors with exit code 1 and no file. A log file that
  is a file that the run read is refused when the run ends and nothing of it is replaced; the log of a run with a
  project holds the entries from the start of the run.
- `--strict` turns the findings that strict mode covers (an unknown key of a project, a link without a target) into
  errors, for a project and for Markdown files without a project; without it the same input succeeds with warnings.
  `--meta` reaches the metadata of Markdown files without a project. Where the direct option and `--meta` name one key,
  the direct option wins, and the last of a repeated option or key wins.
- The page size, the PDF/A level, and the attach-sources choice reach the file only when the user gave them: a `--theme`
  page size applies without `--page-size`, a project PDF/A level applies without `--pdfa`, `--pdfa none` switches it
  off, and `--attach-sources` embeds the Markdown sources.
- Two names are the same file when their real paths are equal (every link, in the file name and in every folder of the
  path, is resolved by the scope through `Context.IsSameFile`), when both are hard links of one file, and when they
  differ only in letter case on a volume that ignores case; the output is never written over a file that the run read,
  whatever name it is given. On a case-sensitive volume a case-variant name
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

**CompileCommand_Run_AllowRootOnly_OutputOutsideRoot_IsAHostOutputAndIsWritten**: With `--allow-root` alone (which
implies `within`) and an output outside the root, the output is written (the `--output` file is a host output), and an
input outside the root is refused with the error about the allowed roots, exit code 1, and no output. This scenario is
tested by `CompileCommand_Run_AllowRootOnly_OutputOutsideRoot_IsAHostOutputAndIsWritten`.

The scenarios of the output folder (`--output-dir`) are in `CompileCommandOutputDirectoryTests.cs`. They use a small
synthetic documentation repository: one shared project that names the file from `docnumber`, `version`, `title`,
`subtitle`, and `docrev`, and a collection with a title page and a Pandoc defaults file that imports the shared project.

**CompileCommand_Run_OutputDirectory_OutsideTheAllowedRoots_WritesTheNamedFileAndCreatesTheFolder**: with `--meta
version=1.2.3 --file-access within --allow-root docs --strict` and a folder in another scratch folder that does not
exist, the run exits with 0, the file named `10020001-1.2.3 Acme Widget Library Overview Rev A.pdf` is in the new folder
(and the title of the document is in its information), and no PDF file is in the folder of the shared project. This
scenario is tested by `CompileCommand_Run_OutputDirectory_OutsideTheAllowedRoots_WritesTheNamedFileAndCreatesTheFolder`.

**CompileCommand_Run_OutputDirectory_InsideTheRepositoryWithLogInTheFolder_WritesBoth**: the folder is `generated`
beside the collection and `--log` names a file in it; the PDF file and the log are written, and the log names the file.
This scenario is tested by `CompileCommand_Run_OutputDirectory_InsideTheRepositoryWithLogInTheFolder_WritesBoth`.

**CompileCommand_Run_OutputDirectory_MissingField_ReportsAndWritesNothing**: no `version` is given; the run exits with
1, the error is a `PM0012` that names `{version}`, and the folder is not created. This scenario is tested by
`CompileCommand_Run_OutputDirectory_MissingField_ReportsAndWritesNothing`.

**CompileCommand_Run_OutputAndOutputDirectory_IsAUsageErrorAndWritesNothing**: `--output` and `--output-dir` together,
for a project and for Markdown files, exit with 1 with the message `--output and --output-dir cannot be used together`,
and neither the file nor the folder is created. This scenario is tested by
`CompileCommand_Run_OutputAndOutputDirectory_IsAUsageErrorAndWritesNothing`.

**CompileCommand_Run_OutputDirectory_WhiteSpace_IsAUsageError**: `--output-dir " "` exits with 1 and says that the
option requires a folder. This scenario is tested by `CompileCommand_Run_OutputDirectory_WhiteSpace_IsAUsageError`.

**CompileCommand_Run_OutputDirectory_MarkdownFiles_IsAUsageErrorAndWritesNothing**: a Markdown file whose first heading
is `User Guide` is given with `--output-dir`, and again with `--strict`, with `--meta`, and with `--theme`; each run
exits with 1 with the message `--output-dir holds the file that the 'output' of a project names` and `use --output
<file.pdf>`, and the folder is not created (no file is named after the title). This scenario is tested by
`CompileCommand_Run_OutputDirectory_MarkdownFiles_IsAUsageErrorAndWritesNothing`.

**CompileCommand_Run_OutputDirectory_ProjectWithoutOutput_ReportsAndWritesNothing**: a Pandoc defaults file with a
`title` and no `output` and `--output-dir` exits with 1 with a `PM0012` error that says that the project has no
`output` and to set `output` in the project; the folder is not created and no PDF file is written. This scenario is
tested by `CompileCommand_Run_OutputDirectory_ProjectWithoutOutput_ReportsAndWritesNothing`.

**CompileCommand_Run_OutputDirectory_LogIsTheOutputFile_IsRefused**: `--log` names the file that the folder and the
`output` of the project give; the PDF file is written at that path first, the log is refused (the run exits with 1 and
reports that the log file was not written), and the PDF file keeps the path. This
scenario is tested by `CompileCommand_Run_OutputDirectory_LogIsTheOutputFile_IsRefused`.

**CompileCommand_Run_OutputDirectory_OutputIsAnInputFile_IsRefused**: the template names the input file and the folder
is the folder of the input; the run exits with 1 with `also an input file` and the input keeps its content. This
scenario is tested by `CompileCommand_Run_OutputDirectory_OutputIsAnInputFile_IsRefused`.

**CompileCommand_Run_OutputDirectory_TemplateWithParentFolder_IsRefused**: a template `../escape.pdf` is an error
(`must be a relative path without '..'`), exit code 1, and nothing is written next to the folder or in it. This scenario
is tested by `CompileCommand_Run_OutputDirectory_TemplateWithParentFolder_IsRefused`.

**CompileCommand_Run_ProjectFileOutsideAllowedRoots_IsAHostInput**: A project outside the only allowed root names a
Markdown file inside it; the project is read through the host scope, the exit code is 0, and the output outside the root
is written. This scenario is tested by `CompileCommand_Run_ProjectFileOutsideAllowedRoots_IsAHostInput`.

**CompileCommand_Run_ProjectFileOutsideAllowedRoots_NamedInputAndOutputStayContent**: A project outside the root names
an input outside the root: the run exits with 1, names the input, and writes nothing. Another project names its own
output outside the root: the content scope refuses it with an access error and nothing is written. This scenario is
tested by `CompileCommand_Run_ProjectFileOutsideAllowedRoots_NamedInputAndOutputStayContent`.

**CompileCommand_Run_ProjectOutputIsHardLinkedFile_WithinIsRefusedAndFollowReplacesTheName**: The `output` that a
project names is a second name of another file. With `--file-access within` the run is refused with `HardLinkRefused`
and neither name changes; with no option the name is replaced by the PDF file and the other name keeps its content. This
scenario is tested by `CompileCommand_Run_ProjectOutputIsHardLinkedFile_WithinIsRefusedAndFollowReplacesTheName`.

**CompileCommand_Run_ProjectOutputIsSymbolicLink_BlockIsRefusedWithLinkRefused**: The project's `output` is a symbolic
link to another file in the root; `--file-access block` refuses it with `LinkRefused` and the file keeps its content.
This scenario (skipped where symbolic links cannot be created) is tested by
`CompileCommand_Run_ProjectOutputIsSymbolicLink_BlockIsRefusedWithLinkRefused`.

**CompileCommand_Run_ProjectOutputIsSymbolicLinkInsideTheRoots_WithinWritesThroughAndKeepsTheLink**: The same link with
`--file-access within`: the file that the link names holds the PDF file and the name is still a link. This scenario is
tested by `CompileCommand_Run_ProjectOutputIsSymbolicLinkInsideTheRoots_WithinWritesThroughAndKeepsTheLink`.

**CompileCommand_Run_ProjectOutputIsSymbolicLinkOutsideTheRoots_WithinIsRefused**: The link names a file outside every
root; `within` refuses it with an access error and the file keeps its content. This scenario is tested by
`CompileCommand_Run_ProjectOutputIsSymbolicLinkOutsideTheRoots_WithinIsRefused`.

**CompileCommand_Run_ProjectOutputIsSymbolicLinkToAnInput_WithinIsRefusedAndTheInputKeepsItsContent**: The link names
the Markdown input of the project; although `within` would write through it, the file is known by its identity as a file
that the run read (the project loader reports `The output file '...' is also an input file`, and the read set would
refuse the commit), so the run ends with exit code 1 and the input is unchanged. This scenario is tested by
`CompileCommand_Run_ProjectOutputIsSymbolicLinkToAnInput_WithinIsRefusedAndTheInputKeepsItsContent`.

**CompileCommand_Run_ProjectOutputNamesTheFileOfAFileRoot_IsDeniedAndNothingIsChanged**: The project's `output` names a
file that is also a file root of `--allow-root`; the write is refused with `Denied` and the file keeps its content. This
scenario is tested by `CompileCommand_Run_ProjectOutputNamesTheFileOfAFileRoot_IsDeniedAndNothingIsChanged`.

**CompileCommand_Run_ProjectOutputNameOver255Characters_ReportsTooLongAndWritesNothing**: A project whose title makes
a 304-character file name, run with the links followed and with `within`, is refused with `TooLong` and leaves no PDF
file or temporary file. This scenario is tested by
`CompileCommand_Run_ProjectOutputNameOver255Characters_ReportsTooLongAndWritesNothing`.

**CompileCommand_Run_ThemeOptionsOutsideAllowedRoots_EachThemeReadsItsOwnFolder**: Two `--theme` files in two folders
outside the root each name a font beside them; plain Markdown inside the root compile with both fonts embedded and no
`PM0018`. This scenario is tested by `CompileCommand_Run_ThemeOptionsOutsideAllowedRoots_EachThemeReadsItsOwnFolder`.

**CompileCommand_Run_AttachProjectFiles_HostProjectAndThemeOutsideRoots_AreEmbedded**: A project that attaches its
project files, with the project file and the `--theme` file outside the root, embeds both files. This scenario is tested
by `CompileCommand_Run_AttachProjectFiles_HostProjectAndThemeOutsideRoots_AreEmbedded`.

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
cannot render (a block of raw HTML, which gives the warning `PM0003`) is compiled; standard error has a `Warning:` line
with the file name, the line number, and the code of the diagnostic, standard output has no such line, the exit code is
0, and the PDF file is written. This scenario is tested by
`CompileCommand_Run_Warnings_WrittenToStderrAndExitCodeIsZero`.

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

**CompileCommand_Run_PlainFilesInvalidLanguage_ReportsErrorWithoutSource**: A language that is not a language tag is
given for Markdown files with no project file, together with `--strict` and, in a second run, `--meta`, so that the
files are loaded as a project; an `Error:` line with code `PM0012` and no file name names the language, the line has no
`(Parameter '...')` suffix and is not the report of an exception, the exit code is 1, and no PDF file is written. This
scenario is tested by `CompileCommand_Run_PlainFilesInvalidLanguage_ReportsErrorWithoutSource`.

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

**CompileCommand_Run_DeterminismOptions_AreWrittenToTheFile**: The command is run on one Markdown file with
`--creation-date 2026-03-01T12:00:00+01:00`, `--modification-date 2026-03-02T08:30:00Z`, and `--document-id` with 32
hexadecimal digits; the PDF file has the creation date with its offset, the modification date, and the identifier as the
first part of the `/ID` of the trailer. This scenario is tested by
`CompileCommand_Run_DeterminismOptions_AreWrittenToTheFile`.

**CompileCommand_Run_DeterminismOptionsWithProjectAndStrict_AreWrittenToTheFile**: A native project, and the Markdown
file of it with `--strict` (which goes through the project machinery), are compiled with `--creation-date 2026-03-01`
and `--document-id`; both files have midnight UTC as the creation date and as the modification date (which was not
given), and the identifier. This scenario is tested by
`CompileCommand_Run_DeterminismOptionsWithProjectAndStrict_AreWrittenToTheFile`.

**CompileCommand_Run_ModificationDateAlone_IsTheOnlyDate**: With `--modification-date` only, the file has no creation
date and the modification date. This scenario is tested by `CompileCommand_Run_ModificationDateAlone_IsTheOnlyDate`.

**CompileCommand_Run_CreationDateOption_WinsOverSourceDateEpochButAnInvalidVariableStillFails**: With
`SOURCE_DATE_EPOCH=1700000000` and `--creation-date 2026-03-01T00:00:00Z` the file has the date of the option; with the
variable alone it has the date of the variable; with `SOURCE_DATE_EPOCH=soon` and the option the run exits with code 1
with the error of the variable and writes no file. This scenario is tested by
`CompileCommand_Run_CreationDateOption_WinsOverSourceDateEpochButAnInvalidVariableStillFails`.

**CompileCommand_Run_DeterminismOptions_GiveIdenticalBytesOnRepeat**: The same input with the three options compiled
twice, with compressed streams, gives two files that are identical byte for byte. This scenario is tested by
`CompileCommand_Run_DeterminismOptions_GiveIdenticalBytesOnRepeat`.

**CompileCommand_Run_PageSizeOption_BeatsTheThemeOnlyWhenGiven**: Plain Markdown files are compiled with a `--theme`
file that sets A5 pages, with and without `--page-size letter`; with the option the pages are US Letter and without it
they are A5, confirming that the page size counts only when it was given. This scenario is tested by
`CompileCommand_Run_PageSizeOption_BeatsTheThemeOnlyWhenGiven`.

**CompileCommand_Run_NativeProject_WritesPdfAtProjectOutputWithMetadata**: A native project in a subfolder lists one
Markdown file, an output name that uses the title field, and a title and an author, and is the only argument; the file
that the project names is written next to the project, the output line names it with one page, and the file carries the
title and author of the project. This scenario is tested by
`CompileCommand_Run_NativeProject_WritesPdfAtProjectOutputWithMetadata`.

**CompileCommand_Run_PandocDefaultsAsPositional_CompilesAndReportsIgnoredKeys**: A Pandoc defaults file with a title
file and a Markdown file, given as the only positional argument, is imported; the compilation succeeds, the keys that
PrintMark cannot use are reported as `PM0014`, and the file carries the title and author of the title file. This
scenario is tested by `CompileCommand_Run_PandocDefaultsAsPositional_CompilesAndReportsIgnoredKeys`.

**CompileCommand_Run_TwoProjectFiles_ReportsErrorAndWritesNothing**: Two project files are given; the run reports
`Only one project file can be given`, exits with 1, and writes no file. This scenario is tested by
`CompileCommand_Run_TwoProjectFiles_ReportsErrorAndWritesNothing`.

**CompileCommand_Run_MarkdownFilesNextToProject_ReportsErrorAndWritesNothing**: A project file and a Markdown file are
given; the run reports `cannot be listed next to a project file`, exits with 1, and writes no file. This scenario is
tested by `CompileCommand_Run_MarkdownFilesNextToProject_ReportsErrorAndWritesNothing`.

**CompileCommand_Run_MissingProjectFile_ReportsErrorAndWritesNothing**: A project file that does not exist is given; the
run reports `was not found`, exits with 1, and writes no file. This scenario is tested by
`CompileCommand_Run_MissingProjectFile_ReportsErrorAndWritesNothing`.

**CompileCommand_Run_ProjectWithoutOutput_ReportsErrorAndWritesNothing**: A project that names no output is given
without `--output`; the run reports `No output file`, exits with 1, and writes no PDF file. This scenario is tested by
`CompileCommand_Run_ProjectWithoutOutput_ReportsErrorAndWritesNothing`.

**CompileCommand_Run_ProjectOutputIsInputOfProject_ReportsErrorAndKeepsInput**: The output option names an input file of
the project (not named on the command line); the run compiles, reports `was not written because it is a file that the
run read`, exits with 1, and the input keeps its content. This scenario is
tested by `CompileCommand_Run_ProjectOutputIsInputOfProject_ReportsErrorAndKeepsInput`.

**CompileCommand_Run_OutputIsProjectFile_IsRefusedAndKeepsProject**: The output option names the project file; the run
reports `is also an input file named on the command line`, exits with 1, and the project file keeps its content. This
scenario is tested by `CompileCommand_Run_OutputIsProjectFile_IsRefusedAndKeepsProject`.

**CompileCommand_Run_LogIsProjectFile_IsRefusedAndKeepsProject**: The `--log` option names the project file; creating
the context is refused with an `InvalidOperationException` that says the file is an input file named on the command
line, and the project file keeps its content. This scenario is tested by
`CompileCommand_Run_LogIsProjectFile_IsRefusedAndKeepsProject`.

**CompileCommand_Run_OutputIsThemeFile_IsRefusedAndKeepsTheme** and
**CompileCommand_Run_ProjectWithThemeOption_OutputIsThemeFile_IsRefusedAndKeepsTheme**: The output option names the
theme file of `--theme`, for Markdown files and for a project; each run reports `is also an input file named on the
command line`, exits with 1, writes no PDF file, and the theme keeps its text. These scenarios are tested by
`CompileCommand_Run_OutputIsThemeFile_IsRefusedAndKeepsTheme` and
`CompileCommand_Run_ProjectWithThemeOption_OutputIsThemeFile_IsRefusedAndKeepsTheme`.

**CompileCommand_Run_OutputIsThemeInTheExtendsChain_IsRefusedAndKeepsTheThemes**: A theme extends a theme that extends a
third; the output names the file at the bottom of the chain and then the one in the middle (files that the command line
does not name, so the read set learns them when the themes are loaded); both runs report `was not written because it is
a file that the run read`, exit with 1, and all three files keep their text. This scenario is tested by
`CompileCommand_Run_OutputIsThemeInTheExtendsChain_IsRefusedAndKeepsTheThemes`.

**CompileCommand_Run_OutputIsThemeFileByAnotherSpelling_IsRefusedAndKeepsTheme**,
**CompileCommand_Run_OutputIsHardLinkToThemeFile_IsRefusedAndKeepsTheme**, and
**CompileCommand_Run_OutputIsThemeFileThroughALinkedFolder_IsRefusedAndKeepsTheme**: The output reaches the theme file
through a path that goes down a folder and up again, through a hard link, and through a link to its folder; each is
refused as above (`is also an input file named on the command line`) and the theme keeps its text. The linked folder
case is skipped where links cannot be created, and failed in CI, which requires them; it is supplementary evidence and
no requirement links it. These scenarios are tested by the three tests named.

**CompileCommand_Run_OutputIsThemeFileOfTheProject_IsRefusedAndKeepsTheme** and
**CompileCommand_Run_ProjectWithThemeOption_OutputIsProjectFile_IsRefusedAndKeepsProject**: The output names a theme
file that the project lists in its `theme` key (refused at the write: `was not written because it is a file that the run
read`), and the project file when a theme is given too (refused up front: `is also an input file named on the command
line`); each file keeps its text. These scenarios are tested by the two tests named.

**CompileCommand_Run_ThemeChain_OtherOutput_IsWritten**: With a theme that extends another, an output that is none of
the files is written and the run exits with 0. This scenario is tested by
`CompileCommand_Run_ThemeChain_OtherOutput_IsWritten`.

**CompileCommand_Run_LogIsThemeFile_IsRefusedAndKeepsTheme** and
**CompileCommand_Run_LogIsThemeInTheExtendsChain_IsRefusedAndKeepsTheme**: The `--log` option names the theme file of
`--theme`, and a file that the theme extends; the first is refused when the context is created, with an
`InvalidOperationException` that says the file is an input file named on the command line, the second when the run ends
(the themes have read the file), with the error that the log file was not written because it is a file that the run read
and exit code 1; the theme files keep their text and no temporary file is left. These scenarios are tested by the two
tests named.

**CompileCommand_Run_LogIsInputOfProject_IsRefusedAndKeepsInput**: The `--log` option names an input file that the
project lists; when the run ends the log is refused with the error that the log file was not written because it is a
file that the run read, the run exits with 1, and the input keeps its content; no temporary file is left. This scenario
is tested by `CompileCommand_Run_LogIsInputOfProject_IsRefusedAndKeepsInput`.

**CompileCommand_Run_LogIsOutputOfProject_IsRefusedAndKeepsOutput**: The `--log` option names the output file that the
project names, which already exists; the PDF file is written first and keeps the path, the log is refused (it would
replace a file that the run wrote), and the run exits with 1. This scenario is tested by
`CompileCommand_Run_LogIsOutputOfProject_IsRefusedAndKeepsOutput`.

**CompileCommand_Run_ProjectWithLog_LogHoldsEntriesFromTheStart**: A project is compiled through `Program.Execute` with
a log file; the log holds the banner, which was written before the project was loaded, and then the `Wrote` line, in
that order. This scenario is tested by `CompileCommand_Run_ProjectWithLog_LogHoldsEntriesFromTheStart`.

**CompileCommand_Run_ProjectWithLog_MissingProjectFile_ErrorIsOnConsoleAndInTheNewLog**: A project file that does not
exist is given with a log file that does not exist; the run exits with 1, the error `was not found` is on the console,
and it is in the log, which is written when the run ends because no file at its path could be one that the project
imports. This scenario is tested by
`CompileCommand_Run_ProjectWithLog_MissingProjectFile_ErrorIsOnConsoleAndInTheNewLog`.

**CompileCommand_Run_UsageErrorBeforeLoad_LogIsAnImportedProject_ImportedProjectIsNotTruncated**: A Pandoc defaults
file imports `shared.yaml`, and the run names that file as the log with `--output` and `--output-dir` together (a usage
error found before the load); the run exits with 1, and the imported project keeps its content, because a run that ended
before the load does not replace an existing file with its log. This scenario is tested by
`CompileCommand_Run_UsageErrorBeforeLoad_LogIsAnImportedProject_ImportedProjectIsNotTruncated`.

**CompileCommand_Run_OutputDirectory_LogIsAMetadataFileOfTheProject_IsRefusedAndKeepsTheFile**: The `--log` option
names a metadata file that the project reads; when the run ends the log is refused as a file that the run read and the
metadata file keeps its content. This scenario is tested by
`CompileCommand_Run_OutputDirectory_LogIsAMetadataFileOfTheProject_IsRefusedAndKeepsTheFile`.

**CompileCommand_Run_PlainFilesWithStrict_BrokenLinkIsErrorAndNothingWritten**: A plain Markdown file (no project, no
theme) with a link to an anchor that does not exist is compiled without and with `--strict`; the first run writes a
`Warning:` with code `PM0028` and the file, the second reports an `Error:` with that code, exits with 1, and writes no
file. This scenario is tested by `CompileCommand_Run_PlainFilesWithStrict_BrokenLinkIsErrorAndNothingWritten`.

**CompileCommand_Run_SeverityError_PlainFiles_ExitsOneAndWritesNothing**: A plain Markdown file with raw HTML (`PM0003`,
a warning) is compiled with `--severity PM0003=error`; standard error has an `Error:` line with the file, the line, and
the code and no `Warning:` line, the command says that the file was not written because the compilation failed, the exit
code is 1, and no file exists. `CompileCommand_Run_SeverityInfo_PlainFiles_PrintsInformationAndWritesTheFile` lowers the
same finding with `pm0003=INFO`: an `Info:` line on standard output, nothing on standard error, exit code 0, and the
file is written; `CompileCommand_Run_SeverityForAnotherCode_ChangesNothing` names `PM0035` for the same document and the
warning is unchanged. These scenarios are tested by
`CompileCommand_Run_SeverityError_PlainFiles_ExitsOneAndWritesNothing`,
`CompileCommand_Run_SeverityInfo_PlainFiles_PrintsInformationAndWritesTheFile`, and
`CompileCommand_Run_SeverityForAnotherCode_ChangesNothing`.

**CompileCommand_Run_StrictWithSeverityWarning_LowersTheNamedCodeOnly**: A plain Markdown file with a link to a file
outside the document (`PM0006`) is compiled with `--strict` (an `Error:` line, exit code 1, no file) and with
`--strict --severity PM0006=warning` (a `Warning:` line, exit code 0, the file is written).
`CompileCommand_Run_StrictWithSeverityError_RaisesWhatStrictLeavesAWarning` compiles raw HTML with `--strict` (a
warning, exit code 0) and with `--strict --severity PM0003=error` (an `Error:` line, exit code 1, no file), and
`CompileCommand_Run_SeverityRepeated_LastEntryForTheCodeWins` gives `PM0003=error` and then `PM0003=info` (information,
exit code 0). These scenarios are tested by `CompileCommand_Run_StrictWithSeverityWarning_LowersTheNamedCodeOnly`,
`CompileCommand_Run_StrictWithSeverityError_RaisesWhatStrictLeavesAWarning`, and
`CompileCommand_Run_SeverityRepeated_LastEntryForTheCodeWins`.

**CompileCommand_Run_Project_SeverityOptionWinsOverTheProjectFileKey**: A strict project whose `severity` key raises
`PM0003` to an error and lowers `PM0006` to a warning is compiled alone (an `Error:` for `PM0003`, a `Warning:` for
`PM0006`, exit code 1, no file) and with `--severity PM0003=warning --severity PM0006=error` (the two levels are
reversed and the exit code is 1, no file). `CompileCommand_Run_Project_StrictWithSeverityWarning_BuildsAndWritesTheFile`
compiles a strict project with a link that strict mode makes an error and `--severity PM0006=warning`: a warning,
exit code 0, and the file is written. These scenarios are tested by
`CompileCommand_Run_Project_SeverityOptionWinsOverTheProjectFileKey` and
`CompileCommand_Run_Project_StrictWithSeverityWarning_BuildsAndWritesTheFile`.

**CompileCommand_Run_Project_SeverityErrorOnALoadWarning_ProjectIsNotCompiled**: A project with an unknown key
(`PM0013`, a warning of the load) builds with exit code 0, and with `--severity PM0013=error` standard error has the
`Error:` line with `PM0013` and the message that the project has errors and was not compiled, the exit code is 1, and no
file exists. `CompileCommand_Run_Project_ErrorOfLoading_IsNeverLowered` gives a project with a missing input file and
`--severity PM0012=info`: the `Error:` line with `PM0012` is still there, the exit code is 1, and no file exists. These
scenarios are tested by `CompileCommand_Run_Project_SeverityErrorOnALoadWarning_ProjectIsNotCompiled` and
`CompileCommand_Run_Project_ErrorOfLoading_IsNeverLowered`.

**CompileCommand_Run_Project_StrictFlag_ProjectFileLoweringTheLinkCode_StillFailsAndWritesNoPdf**: A project whose
`severity` key lowers `PM0006` to information, over a document with a link to a file outside it, is compiled with
`--strict`: standard error has the `Error:` line with `PM0006`, standard output has the `Info:` note `PM0057` that says
`The project file sets PM0006 to info, but it stays error`, the exit code is 1, and no file exists: the file cannot
lower a code, with or without `--strict`.
`CompileCommand_Run_Project_ProjectFileLowering_IsRefusedWithoutStrictAndHostSeverityWorks` compiles the same project
without `--strict` (a `Warning:` line with `PM0006`, the note `PM0057` that says
`The project file sets PM0006 to info, but it stays warning`, exit code 0, the file is written), a project that is
strict by its own `strict: true` (`Error:`, the note, exit code 1, no file), and the project with
`--strict --severity PM0006=info` and with `--severity PM0006=info` alone (the host's own choice: information, exit code
0, the file is written, no `PM0057`). These scenarios are tested by the two tests named.

**CompileCommand_Run_PlainFilesWithMeta_ValueIsInPdfAndBeatsFrontMatter**: A plain Markdown file whose front matter sets
a subject is compiled with `--meta subject=...`; the subject of the option is in the information dictionary of the file.
This scenario is tested by `CompileCommand_Run_PlainFilesWithMeta_ValueIsInPdfAndBeatsFrontMatter`.

**CompileCommand_Run_ProjectWithMetaIndexOverrides_AppendsAndWarnsForTheRest**: A project with two keywords and no
author is compiled twice, with the project as the argument and with `--project`, and with four `--meta` values: an index
equal to the length of the keywords, an index past the end of the keywords, index 0 of the absent author, and an index
into the title text. Each run exits with code 0 and writes two `Warning:` lines with code `PM0037` that name the index
past the end and the index into the text, and the file carries the three keywords, the created author, and the title as
written. This scenario is tested by `CompileCommand_Run_ProjectWithMetaIndexOverrides_AppendsAndWarnsForTheRest`.

**CompileCommand_Run_PlainFilesWithMetaIndexOverride_WarnsAndWritesFile**: A plain Markdown file whose front matter
holds one keyword is compiled with `--meta` values that replace item 0, append item 1, and name an index past the end;
the run exits with code 0, writes one `Warning: PM0037:` line (with no file name, and no crash) that names the path and
the reason, and the file carries the two keywords. This scenario is tested by
`CompileCommand_Run_PlainFilesWithMetaIndexOverride_WarnsAndWritesFile`.

**CompileCommand_Run_MetaIndexOverrideStrict_IsErrorAndWritesNothing**: A project and a plain Markdown file are each
compiled with `--strict` and an index past the end of a list; each run writes an `Error:` with code `PM0037`, exits with
1, and writes no file. This scenario is tested by `CompileCommand_Run_MetaIndexOverrideStrict_IsErrorAndWritesNothing`.

**CompileCommand_Run_MetaIndexOverrides_AreAppliedInCommandLineOrder**: A project with two keywords is compiled with two
`--meta` values for the next two indexes, in order and in the other order; in order, both keywords are appended and no
`PM0037` is written; in the other order, one `PM0037` warning names the index that came first and only the other keyword
is appended. This scenario is tested by `CompileCommand_Run_MetaIndexOverrides_AreAppliedInCommandLineOrder`.

**CompileCommand_Run_PlainFilesWithFrontMatter_MetadataIsInPdf**: A plain Markdown file whose front matter sets a title,
an author, and a subject is compiled with no option; the title, the author, and the subject of the front matter are in
the information dictionary of the file. This scenario is tested by
`CompileCommand_Run_PlainFilesWithFrontMatter_MetadataIsInPdf`.

**CompileCommand_Run_MetaCollidingWithDirectOptions_OptionsWinAndLastRepeatWins**: A project is compiled with `--meta`
values for the subject, keywords, language, title, and author, and with the direct options for the same keys, some of
them repeated; the file carries the value of the direct option for every key, the last of the repeated `--subject`, and
the joined entries of the repeated `--keywords`. This scenario is tested by
`CompileCommand_Run_MetaCollidingWithDirectOptions_OptionsWinAndLastRepeatWins`.

**CompileCommand_Run_MetaWithoutDirectOption_BeatsProject**: A project is compiled with `--meta` values for the subject
(repeated) and the language and no direct option; the last repeated `--meta` value and the language win over the
project. This scenario is tested by `CompileCommand_Run_MetaWithoutDirectOption_BeatsProject`.
**CompileCommand_Run_ProjectWithMissingInput_ReportsDiagnosticAndExitsOne**: A project names a Markdown file that does
not exist; the diagnostic `PM0012` with the file name is reported, the exit code is 1, and no PDF file is written. This
scenario is tested by `CompileCommand_Run_ProjectWithMissingInput_ReportsDiagnosticAndExitsOne`.

**CompileCommand_Run_ProjectWithOverrides_CommandLineWins**: A project with its own title, author, and version is
compiled with `-o` for a name that holds a field in braces, and with `--meta title=Meta`, `--title`, `--meta version=2`,
and `--author`; the file has exactly the literal output name, the title of `--title` (which beats `--meta title`), and
the author of `--author`. This scenario is tested by `CompileCommand_Run_ProjectWithOverrides_CommandLineWins`.

**CompileCommand_Run_ProjectWithPdfTitle_ExpandsTemplateAndTitleOptionWins**: A project with a `pdf-title` template
gives the expanded text as the title of the file; `--title` beats the template; and `--meta pdf-title=...` replaces the
template. This scenario is tested by `CompileCommand_Run_ProjectWithPdfTitle_ExpandsTemplateAndTitleOptionWins`.

**CompileCommand_Run_ProjectWithPdfAuthor_MetaSetsItAndAuthorOptionStaysASigner**: `--meta pdf-author=Example Co` sets
the Author of the file without a signer of that name; `--author` alone sets the Author and a signer; and with a
`pdf-author` in the project the Author is the template and the person of `--author` still signs. This scenario is tested
by `CompileCommand_Run_ProjectWithPdfAuthor_MetaSetsItAndAuthorOptionStaysASigner`.

**CompileCommand_Run_ProjectWithDocumentOptions_AppliedToPdf**: A project with a subject and a language is compiled with
`--subject`, `--keywords`, and `--language`; the file keeps the title of the project and carries the subject, the
keywords, and the language of the command line. This scenario is tested by
`CompileCommand_Run_ProjectWithDocumentOptions_AppliedToPdf`.

**CompileCommand_Run_ProjectWithMetaOption_OverridesMetadataAndOutputName**: A project whose output name uses the
version field is compiled with `--meta version=2` and `--meta subject=...`; the file with version 2 in its name is
written, the one with the version of the project is not, and the file carries the subject of the option. This scenario
is tested by `CompileCommand_Run_ProjectWithMetaOption_OverridesMetadataAndOutputName`.

**CompileCommand_Run_StrictProjectWithWarning_ExitsOneAndWritesNothing**: A project with an unknown key is compiled
without and with `--strict`; the first run writes a `Warning:` with code `PM0013` and exit code 0, and the second
reports an `Error:` with the same code, exits with 1, and writes no file. This scenario is tested by
`CompileCommand_Run_StrictProjectWithWarning_ExitsOneAndWritesNothing`.

**CompileCommand_Run_OutputFieldWithoutValue_ExitsOneWritesNothingAndKeepsTheExistingFile**: A project whose output is
`{rev}.pdf`, where `rev` has no value, is compiled in a folder that already holds a file named `.pdf`, without and with
`--strict`; each run prints an `Error:` that says that the output file name needs the field `{rev}`, which has no value
(and no `PM0015`), exits with 1, and writes no file, the folder holds the same files as before, and the existing file
keeps its text. A second project with `{rev|draft}.pdf` writes `draft.pdf` and exits with 0, also with `--strict`, and
still leaves the existing file as it was. This scenario is tested by
`CompileCommand_Run_OutputFieldWithoutValue_ExitsOneWritesNothingAndKeepsTheExistingFile`.

**CompileCommand_Run_StrictProjectWithBrokenLink_ExitsOneAndWritesNothing**: A project whose Markdown links to an anchor
that does not exist is compiled without and with `--strict`; the first run writes a `Warning:` with code `PM0028`, exits
with 0, and writes the file, and the second reports an `Error:` with that code, exits with 1, and writes no file. This
scenario is tested by `CompileCommand_Run_StrictProjectWithBrokenLink_ExitsOneAndWritesNothing`.

**CompileCommand_Run_ThemeOption_AppliesTheTheme**: A project is compiled with a `--theme` file that sets A4 pages; the
exit code is 0, no warning says that themes are not applied, and the pages have the A4 media box. This scenario is
tested by `CompileCommand_Run_ThemeOption_AppliesTheTheme`.

**CompileCommand_Run_ThemeOption_MissingFile_IsAnError**: A project is compiled with a `--theme` file that does not
exist; the exit code is not 0 and the diagnostic `PM0012` is reported. This scenario is tested by
`CompileCommand_Run_ThemeOption_MissingFile_IsAnError`.

**CompileCommand_Run_PdfAOption_SetsLevelAndOverridesProject**: A project that asks for PDF/A-3b is compiled without the
option, with `--pdfa none`, and as plain Markdown with `--pdfa a3u`; the first file identifies itself as PDF/A-3 `B`,
the second has no PDF/A identification, and the third identifies itself as PDF/A-3 `U`. This scenario is tested by
`CompileCommand_Run_PdfAOption_SetsLevelAndOverridesProject`.

**CompileCommand_Run_AttachSourcesOption_EmbedsMarkdownSources**: A project and a plain Markdown file are compiled with
`--pdfa a3u --attach-sources`, and the project also without them; the files from the options embed the Markdown source
and the file without the option embeds nothing. This scenario is tested by
`CompileCommand_Run_AttachSourcesOption_EmbedsMarkdownSources`.

**CompileCommand_Run_SystemFontsOption_SetsUseSystemFontsOfTheCompileOptions**: A compile function that records the
options is run without and with `--system-fonts`; `UseSystemFonts` is false and then true. This scenario is tested by
`CompileCommand_Run_SystemFontsOption_SetsUseSystemFontsOfTheCompileOptions`.

**CompileCommand_Run_SystemFontsOption_ReachesTheCompilerForFilesAndProjects**: A Markdown file with a CJK character is
compiled as plain files, as a project, and as files that go through a project (`--meta`), without and with
`--system-fonts`, with the real library and the fonts of the machine, whatever they are; without the option the warning
`PM0035` suggests the option; with it the output never suggests the option and has either the note `PM0046` (a font was
found) or the warning without the suggestion; text that the bundled fonts cover gives the same file with and without the
option and no note. This scenario is tested by
`CompileCommand_Run_SystemFontsOption_ReachesTheCompilerForFilesAndProjects`.

**CompileCommand_Run_PandocBaseOption_ResolvesInputsAgainstTheDefaultsFile**: A Pandoc defaults file that names its
input by a bare name is compiled without the option, which reports the file as missing with exit code 1, and with
`--pandoc-base defaults-file`, which writes the PDF file. This scenario is tested by
`CompileCommand_Run_PandocBaseOption_ResolvesInputsAgainstTheDefaultsFile`.

**CompileCommand_Run_ProjectFileAccessWithin_InputOutsideRoot_IsRefused**: A project inside the root names an input file
outside the root, and the run has `--allow-root` for the folder of the project; the input is reported, the exit code is
1, and no PDF file is written. This scenario is tested by
`CompileCommand_Run_ProjectFileAccessWithin_InputOutsideRoot_IsRefused`.

**CompileCommand_Run_OutputDirectory_IsAFile_SaysItMustBeAFolderAndWritesNothing**: `--output-dir` names an existing
file; the run reports `--output-dir '...' must be a folder, but it is a file`, exits with code 1, writes no PDF file,
and leaves the file as it was. This scenario is tested by
`CompileCommand_Run_OutputDirectory_IsAFile_SaysItMustBeAFolderAndWritesNothing`.

**CompileCommand_Run_OutputDirectory_ExistingAndMissingFolder_AreNotFiles**: An existing folder and a folder that does
not exist yet are used as before and the PDF file is written in each. This scenario is tested by
`CompileCommand_Run_OutputDirectory_ExistingAndMissingFolder_AreNotFiles`.

**CompileCommand_Run_LiteralOutputWithFieldSyntax_WarnsAndWritesTheLiteralName**: `--output` with `{docnumber}` in its
name is used with Markdown files and with a project; each run reports the warning `PM0054` that suggests the `output`
of the project and `--output-dir`, exits with code 0, and writes the file with the braces in its name. This scenario is
tested by `CompileCommand_Run_LiteralOutputWithFieldSyntax_WarnsAndWritesTheLiteralName`.

**CompileCommand_Run_LiteralOutputWithoutFieldSyntax_GivesNoHint**: A plain name, a lone brace, empty braces, and braces
that hold a space give no `PM0054`. This scenario is tested by
`CompileCommand_Run_LiteralOutputWithoutFieldSyntax_GivesNoHint`.

**CompileCommand_Run_LiteralOutputHint_StrictKeepsItAWarningAndSeverityChangesIt**: With `--strict` the hint is still a
warning and the run exits with code 0; `--severity PM0054=error` makes it an error, exits with code 1, and writes no
file; `--severity PM0054=info` prints it as a note. This scenario is tested by
`CompileCommand_Run_LiteralOutputHint_StrictKeepsItAWarningAndSeverityChangesIt`.

**CompileCommand_Run_MarkdownThatMixesUtf8AndUtf16_WarnsAndStillWritesThePdf** (`PrintMark-CompileCommand-TextInputs`):
The Markdown file of the issue (UTF-8 with a byte order mark, then UTF-16LE) is read by the library, and the run prints
a warning `report.md:2: PM0055` with the byte offset and the UTF-16LE hint on the error channel, exits with code 0, and
writes the PDF file. This scenario is tested by
`CompileCommand_Run_MarkdownThatMixesUtf8AndUtf16_WarnsAndStillWritesThePdf`.

**CompileCommand_Run_StrictMakesTheEncodingWarningAnErrorAndSeverityOverridesIt**: With `--strict` the warning is an
error, the run exits with code 1 and writes no file (for Markdown files and for a project); `--severity PM0055=info`
beats `--strict` and prints a note with exit code 0; `--severity PM0055=error` fails a run that is not strict. This
scenario is tested by `CompileCommand_Run_StrictMakesTheEncodingWarningAnErrorAndSeverityOverridesIt`.

**CompileCommand_Run_NulOrInvalidByte_IsReportedAtItsLineInStrictMode**: A NUL byte and a lone invalid byte on line 3
are reported as `a.md:3: PM0055` with the byte offset, and fail a strict run. This scenario is tested by
`CompileCommand_Run_NulOrInvalidByte_IsReportedAtItsLineInStrictMode`.

**CompileCommand_Run_Utf16WithAByteOrderMark_IsConvertedWithANote**: UTF-16LE and UTF-16BE files with a byte order mark
are converted: the run prints the note `PM0056` on the output channel, exits with code 0 also with `--strict`, and
writes the PDF file. This scenario is tested by `CompileCommand_Run_Utf16WithAByteOrderMark_IsConvertedWithANote`.

**CompileCommand_Run_IncludedFileThatIsNotUtf8_IsReportedAtTheFenceAndFailsAStrictRun**: A fence on line 3 that includes
the log of the issue is reported as `guide.md:3: PM0055: The included file 'build.log' ...` (a warning, exit code 0,
PDF file written) and fails a strict run with no PDF file. This scenario is tested by
`CompileCommand_Run_IncludedFileThatIsNotUtf8_IsReportedAtTheFenceAndFailsAStrictRun`.
