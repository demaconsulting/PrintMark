## Cli Verification

This document describes the subsystem-level verification strategy for the Cli subsystem.

### Verification Approach

The `Cli` subsystem is verified by integration tests defined in `CliSubsystemTests.cs`. Each test exercises
`Context.Create`, `Program.Run`, and (for compilations) `CompileCommand.Run` together, treating them as the observable
subsystem interface. Tests pass controlled argument arrays and assert on captured console output, file-system
side-effects, and exit codes; the PDF files that the compilation scenarios write are read back with PdfKit (metadata,
page size, PDF/A identification, and embedded files). `Validation` (part of the `SelfTest` subsystem) and the PrintMark
library execute their
real logic in the scenarios that exercise the `--validate` and compilation paths; no mocking is applied at any level.

The help command is verified through `HelpCommand.Create`, which writes to in-memory writers.

### Test Environment

N/A - standard test environment. The compilation scenarios write Markdown and PDF files into a scratch folder of
FileScope (`ScratchDirectory`) in the temporary folder of the operating system and delete it afterwards. The link
fixtures use the link kinds that the machine can create; a kind that it cannot create skips the test with a reason, or
fails it when `FILESCOPE_REQUIRE_LINKS=1` (CI).

### Acceptance Criteria

- All integration tests pass with zero failures.
- All supported flags produce the correct observable behavior when passed through `Context.Create` and `Program.Run`.
- Invalid arguments produce exit code 1 and an error message.
- Log files and results files are created at the specified paths when the corresponding flags are used.
- The `help` command prints a requested topic from the built-in help cards.
- A compilation that is started from the command-line arguments writes the PDF file, with every document, page size, and
  layout option of the command line applied; warnings go to standard error without changing the exit code of 0, and
  errors (a missing input, a rejected option value, a bad `SOURCE_DATE_EPOCH`, a date or identifier option that is not
  in its form) go to standard error with exit code 1 and no PDF file.
- A project file given with `--project` or as a YAML argument is compiled, and the output, title, author, subject,
  keywords, language, and `--meta` values of the command line win over the project.
- A `--theme` file is applied, and a page size given with `--page-size` beats the theme only when it is given.
- `--strict` turns the warnings of a project into errors (exit code 1, no PDF file), and the same project without the
  flag succeeds with a warning.
- `--pdfa` makes the file identify itself with the level, and `--attach-sources` embeds the Markdown sources.
- `--pandoc-base defaults-file` resolves the bare input names of a Pandoc defaults file beside it, and `working` leaves
  them relative to the working folder.
- Failures of the `help` command are covered by the `HelpCommand` unit tests and by the system tests, which run the
  tool as a process.
- A log file or an output file that is a file that the run read (an input, a project file, an input that a project
  lists, a theme or a file that it extends, ...), and a log file that is the output file, are refused with an `Error:`
  line on standard error and exit code 1, and none of the files that the run read is modified; the log and the PDF
  file are written to a temporary file beside their path and reach it at the end of the run.
- The file access options reach the file scope of every file: with `--file-access block` the compile command refuses an
  input reached through a link, writes nothing, and exits with 1, while the default follows the link.

### Test Scenarios

**CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits**: Arguments `["--version"]` are passed through
`Context.Create` and `Program.Run`; standard output contains the version string and exit code is 0. This scenario is
tested by `CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits`.

**CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits_WithShortVFlag**: Arguments `["-v"]` are passed
through `Context.Create` and `Program.Run`; standard output contains the version string and exit code is 0. This
scenario is tested by `CliSubsystem_VersionFlow_ContextAndProgram_DisplaysVersionAndExits_WithShortVFlag`.

**CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits**: Arguments `["--help"]` are passed through
`Context.Create` and `Program.Run`; standard output contains help text and exit code is 0. This scenario is tested by
`CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits`.

**CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortQuestionFlag**: Arguments `["-?"]` are passed;
standard output contains help text and exit code is 0. This scenario is tested by
`CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortQuestionFlag`.

**CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortHFlag**: Arguments `["-h"]` are passed; standard
output contains help text and exit code is 0. This scenario is tested by
`CliSubsystem_HelpFlow_ContextAndProgram_DisplaysHelpAndExits_WithShortHFlag`.

**CliSubsystem_ValidateFlow_ContextAndProgram_RunsValidationAndExits**: Arguments `["--validate"]` are passed; standard
output contains `"Total Tests:"` and exit code is 0. This scenario is tested by
`CliSubsystem_ValidateFlow_ContextAndProgram_RunsValidationAndExits`.

**CliSubsystem_SilentFlow_ContextAndProgram_SuppressesOutput**: Arguments `["--version", "--silent"]` are passed;
standard output is empty and exit code is 0, confirming `--silent` suppresses all console output. This scenario is
tested by `CliSubsystem_SilentFlow_ContextAndProgram_SuppressesOutput`.

**CliSubsystem_ResultsFlow_ContextAndProgram_WritesResultsFile**: Arguments `["--validate", "--results", "<tmp>.trx"]`
are passed; a results file is created at the specified path and exit code is 0. This scenario is tested by
`CliSubsystem_ResultsFlow_ContextAndProgram_WritesResultsFile`.

**CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile**: Arguments `["--version", "--log", "<tmp>.log"]` are passed; a
log file is created at the specified path and holds the version output, and exit code is 0. This scenario is tested by
`CliSubsystem_LogFlow_ContextAndProgram_WritesLogFile`.

**CliSubsystem_InvalidArgs_ContextAndProgram_RejectsUnknownArgumentsAndExitsNonZero**: Arguments `["--unknown-flag"]`
are passed directly to `Program.Main`; exit code is 1 and standard error contains an error message including the unknown
flag. This scenario is tested by `CliSubsystem_InvalidArgs_ContextAndProgram_RejectsUnknownArgumentsAndExitsNonZero`.

**CliSubsystem_ErrorOutput_ContextAndProgram_WritesErrorToStderr**: A `Context` is created with no arguments and
`WriteError` is called with a known message; standard error receives the message and exit code is non-zero. This
scenario is tested by `CliSubsystem_ErrorOutput_ContextAndProgram_WritesErrorToStderr`.

**CliSubsystem_ResultAliasFlow_ContextAndProgram_WritesResultsFile**: Arguments
`["--validate", "--result", "<tmp>.trx"]` (legacy alias) are passed; a results file is created at the specified path
and exit code is 0. This scenario is tested by `CliSubsystem_ResultAliasFlow_ContextAndProgram_WritesResultsFile`.

**CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth**: The arguments `--validate`, `--silent`, `--depth 2`,
and `--log <tmp>.log` are passed; the heading depth is set to 2, the log holds a level-2 heading, and exit code is 0,
confirming the `--depth` flag is correctly parsed and propagated through `Context`. This scenario is tested by
`CliSubsystem_DepthFlow_ContextAndProgram_AdjustsHeadingDepth`.

**CliSubsystem_HelpCommand_TopicRequested_PrintsTopic**: Arguments `["help", "command-line"]` are offered to
`HelpCommand.TryRun`, which answers with the command-line topic and exit code 0. This scenario is tested by
`CliSubsystem_HelpCommand_TopicRequested_PrintsTopic`.

**CliSubsystem_CompileFlow_ContextAndCompileCommand_WritesPdf**: Arguments with one Markdown file and
`--output <file>.pdf` are passed through `Context.Create` and `Program.Run`; the PDF file is written, standard output
reports it, and exit code is 0, confirming that the input files and the output file parsed by `Context` reach
`CompileCommand`. This scenario is tested by `CliSubsystem_CompileFlow_ContextAndCompileCommand_WritesPdf`.

**CliSubsystem_CompileFlow_AllOptions_ReachPdf**: A Markdown file is compiled plainly and with every compile option of
the command line (`--title`, `--author`, `--subject`, `--keywords`, `--language`, `--page-size a4`, `--justify`, and
`--number-headings`) through `Context.Create` and `CompileCommand.Run`; both runs succeed, and the second file carries
the title, author, subject, keywords, and language, has A4 pages, has numbered headings, and differs from the plain
file, confirming that every option parsed by `Context` reaches the compilation. This scenario is tested by
`CliSubsystem_CompileFlow_AllOptions_ReachPdf`.

**CliSubsystem_CompileErrors_Main_ReportOnStderrExitOneAndWriteNoPdf**: `Program.Main` is run for a missing input
file, for a language tag that the library rejects, and for a bad `SOURCE_DATE_EPOCH`; each writes an `Error:` line on
standard error, the exit code is 1 each time, and no PDF file exists, confirming the error path across `Context`,
`CompileCommand`, and `Program`. This scenario is tested by
`CliSubsystem_CompileErrors_Main_ReportOnStderrExitOneAndWriteNoPdf`.

**CliSubsystem_FileProtection_Main_OutputOrLogIsInput_ReportsErrorAndKeepsFiles**: `Program.Main` is run with the
output file named as the input file, with the `--log` file named as the input file, and with the `--log` file named as
an existing output file; each writes an `Error:` line on standard error that says the file is also an input file or
the output file, the exit code is 1 each time, and the input and the output file still hold their content, confirming
the protection across `Context`, `CompileCommand`, and `Program`. This scenario is tested by
`CliSubsystem_FileProtection_Main_OutputOrLogIsInput_ReportsErrorAndKeepsFiles`.

**CliSubsystem_FileAccess_ContextAndCompileCommand_BlockRefusesLinkedInput**: An input is named through a link to its
folder and compiled with the default and then with `--file-access block --allow-root <folder>` through `Context.Create`
and `CompileCommand.Run`; the default writes the PDF file, and the blocked run has the `Block` link mode in its scope,
reports an error (exit code 1), and writes nothing, confirming that the options parsed by `Context` govern the files
that the compile command reads. This scenario is tested by
`CliSubsystem_FileAccess_ContextAndCompileCommand_BlockRefusesLinkedInput`.

**CliSubsystem_CompileDiagnostics_WarningsAndErrors_UseStderrAndExitCodes**: A Markdown file with a construct that the
library cannot render (a block of raw HTML, which gives the warning `PM0003`) is compiled, and then a missing input file
is named; the warning is written to standard error with exit code 0 and the PDF file is written, while the missing file
is written to standard error as an error with exit code 1, confirming the split between warnings and errors across
`Context` and `CompileCommand`. This scenario is tested by
`CliSubsystem_CompileDiagnostics_WarningsAndErrors_UseStderrAndExitCodes`.

**CliSubsystem_ProjectFlow_ContextAndCompileCommand_CompilesProjectWithOverrides**: A project file in a subfolder, which
lists one Markdown file, names its own output with a field, and sets a title, an author, and a version, is compiled
through `Context.Create` and `CompileCommand.Run` as given, and then with `--project`, `-o`, `--title`, `--author`,
`--subject`, `--keywords`, `--language`, and `--meta version=2`; the first run writes the file that the project names
and carries the author of the project, and the second writes the file named on the command line, which carries the
title, author, subject, keywords, and language of the command line and the text of the Markdown file, confirming that
the project options parsed by `Context` reach the compilation and win over the project. This scenario is tested by
`CliSubsystem_ProjectFlow_ContextAndCompileCommand_CompilesProjectWithOverrides`.

**CliSubsystem_ThemeFlow_ContextAndCompileCommand_AppliesThemeUnlessPageSizeGiven**: A Markdown file is compiled with a
`--theme` file that sets A5 pages, and again with `--page-size letter`; the first file has A5 pages (419.53 points
wide) and the second has US Letter pages (612 points wide), confirming that the theme file reaches the compilation and
that a page size that was given beats it. This scenario is tested by
`CliSubsystem_ThemeFlow_ContextAndCompileCommand_AppliesThemeUnlessPageSizeGiven`.

**CliSubsystem_StrictFlow_ContextAndCompileCommand_WarningBecomesError**: `Program.Main` is run for a project with an
unknown key (a warning), without and with `--strict`; the first run writes a `Warning:` on standard error, exits with 0,
and writes the PDF file, and the second writes an `Error:`, exits with 1, and writes no file, confirming strict mode
across `Context`, `CompileCommand`, and `Program`. This scenario is tested by
`CliSubsystem_StrictFlow_ContextAndCompileCommand_WarningBecomesError`.

**CliSubsystem_PdfAFlow_ContextAndCompileCommand_IdentifiesFileAndEmbedsSources**: A Markdown file is compiled plainly
and with `--pdfa a3u --attach-sources`; the plain file has no PDF/A identification and no embedded file, and the second
file identifies itself as PDF/A-3 with conformance `U` and embeds the Markdown source, confirming that both options
reach the compilation. This scenario is tested by
`CliSubsystem_PdfAFlow_ContextAndCompileCommand_IdentifiesFileAndEmbedsSources`.

**CliSubsystem_SystemFontsFlow_ContextAndCompileCommand_ReachesTheCompiler**: A Markdown file and a project with a CJK
character are compiled without and with `--system-fonts` through `Context` and `CompileCommand`; without the option the
output suggests the option, with it it never does, and the two ways of compiling agree about whether a font was used,
confirming that the option reaches the compiler for files and projects. This scenario is tested by
`CliSubsystem_SystemFontsFlow_ContextAndCompileCommand_ReachesTheCompiler`.

**CliSubsystem_PandocBaseFlow_ContextAndCompileCommand_ResolvesAgainstTheChosenFolder**: A Pandoc defaults file with a
bare input name is compiled with `--pandoc-base defaults-file`, which writes the PDF file, and with `--pandoc-base
working`, which reports the missing file, exits with 1, and writes nothing, confirming that the option reaches the
loader across `Context` and `CompileCommand`. This scenario is tested by
`CliSubsystem_PandocBaseFlow_ContextAndCompileCommand_ResolvesAgainstTheChosenFolder`.

**CliSubsystem_OutputDirectoryFlow_ContextAndCompileCommand_NamesTheFileFromTheProjectInANewFolder**: a Pandoc defaults
file that imports a shared project from another folder is compiled with
`--file-access within --allow-root docs --strict --output-dir` and a folder in another scratch folder that does not
exist; the exit code is 0 and the only file in the new folder is the one that the template of the shared project names
from the front matter of the collection. This scenario is tested by
`CliSubsystem_OutputDirectoryFlow_ContextAndCompileCommand_NamesTheFileFromTheProjectInANewFolder`.

**CliSubsystem_OutputDirectoryFlow_WithOutput_IsAUsageErrorAndWritesNothing**: `Program.Main` is run with `--output` and
`--output-dir`; the exit code is 1, the error stream names both options, and neither the file nor the folder exists.
This scenario is tested by `CliSubsystem_OutputDirectoryFlow_WithOutput_IsAUsageErrorAndWritesNothing`.

**CliSubsystem_OutputDirectoryFlow_ProjectWithoutOutput_IsAnErrorAndWritesNothing**: `Program.Main` is run with a native
project that has no `output` and `--output-dir`; the exit code is 1, the error stream says that the project has no
`output`, and the folder does not exist (no file is named after the title). This scenario is tested by
`CliSubsystem_OutputDirectoryFlow_ProjectWithoutOutput_IsAnErrorAndWritesNothing`.

**CliSubsystem_OutputDirectoryFlow_MarkdownFiles_IsAUsageErrorAndWritesNothing**: `Program.Main` is run with a Markdown
file and `--output-dir`; the exit code is 1, the error stream says that `--output-dir` holds the file that the `output`
of a project names, and the folder does not exist. This scenario is tested by
`CliSubsystem_OutputDirectoryFlow_MarkdownFiles_IsAUsageErrorAndWritesNothing`.

**PrintMarkTool_OutputDirIsAFile_SaysItMustBeAFolderAndWritesNothing** and
**PrintMarkTool_LateLogRefusal_SaysThePdfSucceededAndKeepsNoTemporaryLog** (`PrintMark-Cli-MigrationHints`): the
subsystem is verified through the tool as a process: an `--output-dir` that is a file is an error that says it must be a
folder, and a `--log` that names a file that the document read is refused at the end with the message that the PDF file
was written and only the log was refused. The literal `--output` with field syntax (`PM0054`) is verified by the
scenarios of the CompileCommand unit. These scenarios are tested by the tests of those names.

**CliSubsystem_OutputDirectoryFlow_EmptyFolder_IsAUsageErrorAndWritesNothing**: `Program.Main` is run with a Markdown
file and `--output-dir " "`; the exit code is 1, the error stream says that `--output-dir` requires a folder, and no PDF
file is written. This scenario is tested by
`CliSubsystem_OutputDirectoryFlow_EmptyFolder_IsAUsageErrorAndWritesNothing`.

**CliSubsystem_CompileFlow_TwoFilesAndNewOutputFolder_JoinsInOrderCreatesFolderAndReplacesOutput**: `Program.Main` is
run with two Markdown files named in the reverse of their alphabetical order and an output below folders that do not
exist; the folders are created and the file is written, then a stale file is put at the output path and the run is
repeated; the stale file is replaced by a PDF file, and the text of the first named file comes before the text of the
second. This scenario is tested by
`CliSubsystem_CompileFlow_TwoFilesAndNewOutputFolder_JoinsInOrderCreatesFolderAndReplacesOutput`.

**CliSubsystem_MetaFlow_PlainFiles_ReachesPdfMetadataOnly**: A plain Markdown file (no project, no theme) is compiled
without and with `--meta subject=...`; the subject is in the information dictionary of the second file only, and the
title of both files is the same. This scenario is tested by `CliSubsystem_MetaFlow_PlainFiles_ReachesPdfMetadataOnly`.

**CliSubsystem_FrontMatterFlow_PlainFiles_ReachesPdfMetadataWithAndWithoutOptions**: A plain Markdown file whose front
matter names a title and an author is compiled with no option, with `--strict`, and with `--meta`; every file carries
the title and the author of the front matter. This scenario is tested by
`CliSubsystem_FrontMatterFlow_PlainFiles_ReachesPdfMetadataWithAndWithoutOptions`.

**CliSubsystem_MetaFlow_Project_OverriddenValueIsInPdf**: A project with a subject is compiled without and with
`--meta subject=...`; the first file has the subject of the project and the second the subject of the option. This
scenario is tested by `CliSubsystem_MetaFlow_Project_OverriddenValueIsInPdf`.

**CliSubsystem_MetaFlow_Project_IndexOverrides_AppendAndRefuse**: `Program.Main` is run for a project with two keywords
and no author, with `--project` and with the project as the argument, and with `--meta` values that append a third
keyword, create the author, and name an index past the end; both runs exit with 0, write one `Warning:` with code
`PM0037` to the error stream, and write a file that carries the three keywords and the author. This scenario is tested
by `CliSubsystem_MetaFlow_Project_IndexOverrides_AppendAndRefuse`.

**CliSubsystem_MetaFlow_PlainFiles_IndexOverride_WarnsAndStrictFails**: `Program.Main` is run for a plain Markdown file
with a keyword in its front matter and `--meta` values that append a keyword and name an index past the end; the run
exits with 0, writes a `Warning: PM0037:` line, and the file carries both keywords; with `--strict` the run writes an
`Error: PM0037:` line, exits with 1, and writes no file. This scenario is tested by
`CliSubsystem_MetaFlow_PlainFiles_IndexOverride_WarnsAndStrictFails`.

**CliSubsystem_MetaFlow_Project_IndexOverride_SetsAnItemOfAnExistingList**: `Program.Main` is run for a project with two
keywords, with `--project` and with the project as the argument, and for a plain Markdown file with two keywords in its
front matter, each with a `--meta` value for index 0 of the keywords (an index within the existing list); every run
exits with 0 and writes nothing to the error stream, and the file carries the new first keyword and the second keyword
as written, and for the project the title as written. This scenario is tested by
`CliSubsystem_MetaFlow_Project_IndexOverride_SetsAnItemOfAnExistingList`.

**CliSubsystem_MetaFlow_Project_IndexOverrides_AreAppliedInCommandLineOrder**: `Program.Main` is run for a project with
two keywords and two `--meta` values for the next two indexes, in order and in the other order; the first run exits with
0, reports nothing, and writes four keywords; the second exits with 0, reports one `PM0037` warning for the index that
came first, and writes three keywords. This scenario is tested by
`CliSubsystem_MetaFlow_Project_IndexOverrides_AreAppliedInCommandLineOrder`.

**CliSubsystem_MetaFlow_Project_IndexOverrideStrict_FailsAndWritesNothing**: `Program.Main` is run for a project with
`--strict` and a `--meta` index past the end of the keywords; the run writes an `Error:` line with code `PM0037` that
names the path, exits with 1, and writes no file. This scenario is tested by
`CliSubsystem_MetaFlow_Project_IndexOverrideStrict_FailsAndWritesNothing`.

**CliSubsystem_JustifyFlow_OnlyLayoutChanges**: A long paragraph is compiled without and with `--justify`; the title and
author of the two files are the same and their bytes differ, so the option changes the layout and nothing else. This
scenario is tested by `CliSubsystem_JustifyFlow_OnlyLayoutChanges`.

**CliSubsystem_StrictFlow_PlainFiles_BrokenLinkBecomesError**: `Program.Main` is run for a plain Markdown file with a
link to a heading that does not exist, without and with `--strict`; the first run writes a `Warning:` and the file, the
second writes an `Error:` with code `PM0028`, exits with 1, and writes no file. This scenario is tested by
`CliSubsystem_StrictFlow_PlainFiles_BrokenLinkBecomesError`.

**CompileCommand_Run_SeverityError_PlainFiles_ExitsOneAndWritesNothing**,
**CompileCommand_Run_StrictWithSeverityWarning_LowersTheNamedCodeOnly**,
**CompileCommand_Run_Project_SeverityOptionWinsOverTheProjectFileKey**, and
**CompileCommand_Run_Project_StrictFlag_ProjectFileLoweringTheLinkCode_StillFailsAndWritesNoPdf**
(`PrintMark-Cli-Severity`): the `--severity` option of the command line reaches the compilation of plain Markdown files
and of a project through the context and the compile command, so that the report, the exit code, and whether the file is
written follow the final severity, and `--strict` is a floor that the `severity` key of a project file cannot lower; the
scenarios are described in *Context Verification* and *CompileCommand Verification*, and the test names are those of the
scenarios, so the subsystem requirement is traced to the tests that run the two units together on real files.

**CompileCommand_Run_DeterminismOptions_AreWrittenToTheFile**,
**CompileCommand_Run_CreationDateOption_WinsOverSourceDateEpochButAnInvalidVariableStillFails**, and
**Context_Create_BadDate_ThrowsArgumentExceptionNamingTheOptionAndValue** (`PrintMark-Cli-DeterminismOptions`): the
`--creation-date`, `--modification-date`, and `--document-id` options reach the file through the context and the compile
command, the creation date of the option beats `SOURCE_DATE_EPOCH` while an invalid variable is still an error, and a
value in another form is refused before any file is read; the scenarios are described in *Context Verification* and
*CompileCommand Verification*, and the test names are those of the scenarios.

**CliSubsystem_CompileErrors_DuplicateInputAndBadOptionValues_ExitOneAndKeepOutput**: `Program.Main` is run with a file
named twice and with an unknown page size, an unknown PDF/A level, a `--depth` of 9, a `--meta` without a value, an
unknown `--file-access` value, and a `--keywords` without a value; each writes an `Error:` line and exits with 1, the
duplicate is reported as `is listed more than once`, and the existing output file keeps its content. This scenario is
tested by `CliSubsystem_CompileErrors_DuplicateInputAndBadOptionValues_ExitOneAndKeepOutput`.

**CliSubsystem_ThemeFlow_RepeatedThemes_LastWinsAndBeatsProjectTheme**: A project with a theme of A5 pages is compiled
alone, with one extra A4 theme, and with an A4 theme and a Letter theme in both orders; the pages are A5, A4, Letter,
and A4, so the themes layer in the order given, the last wins, and they beat the theme of the project. This scenario is
tested by `CliSubsystem_ThemeFlow_RepeatedThemes_LastWinsAndBeatsProjectTheme`.

**CliSubsystem_FileAccess_AllowRoot_OutputAndLogAreHostOutputsOutsideTheRoot**: With `--allow-root` for the folder of
the input, an output inside the root and an output and a log file outside the root are all written (host outputs; exit
code 0), an input outside the root is refused (exit code 1), and `--file-access follow` together with `--allow-root` is
an error that names `--allow-root`. This scenario is tested by
`CliSubsystem_FileAccess_AllowRoot_OutputAndLogAreHostOutputsOutsideTheRoot`.

**CliSubsystem_HostInputs_ProjectThemeOutputAndLogOutsideRoots_ContentStaysConfined**: `Program.Main` is run with a
project, a theme, an output, and a log file outside the only allowed root, the project naming a Markdown file inside it:
the PDF file and the log file are written and the exit code is 0; the same run with a project that names a Markdown file
outside the root exits with 1 and writes nothing. This scenario is tested by
`CliSubsystem_HostInputs_ProjectThemeOutputAndLogOutsideRoots_ContentStaysConfined`.

**CliSubsystem_FileProtection_Main_LogIsProjectFileInputOrOutputOrOutputIsProjectFile_ReportsErrorAndKeepsFiles**:
`Program.Main` is run for a project with one input and an existing output, with the `--log` file named as the project
file, as the input that the project lists, and as the output that the project names, and with the output named as the
project file; each exits with 1 with an error that says input file named on the command line or log file, and the
project file and the input keep their content; the output that the project names is replaced by the PDF file of the run
and the log never replaces it (the log of a project run reaches its path when the run ends, after the comparison with
the files that the run read). This scenario is tested by
`CliSubsystem_FileProtection_Main_LogIsProjectFileInputOrOutputOrOutputIsProjectFile_ReportsErrorAndKeepsFiles`.

**CliSubsystem_FileProtection_Main_OutputIsThemeFileOrFileThatAThemeExtends_ReportsErrorAndKeepsFiles**:
`Program.Main` is run with a Markdown file and a `--theme` that extends another theme, with the output named as the
theme, as the theme that it extends, and with the `--log` file named as the theme that it extends; each exits with 1,
the error for the named theme says `is also an input file named on the command line`, the one for the extended theme
says `was not written because it is a file that the run read`, and the one for the log says log file; no PDF file is
written for the two output runs, and both theme files keep their text. This scenario is tested by
`CliSubsystem_FileProtection_Main_OutputIsThemeFileOrFileThatAThemeExtends_ReportsErrorAndKeepsFiles`.

The text inputs (`PM0055` and `PM0056`, `PrintMark-Cli-TextInputs`) are verified by the unit scenarios of the
CompileCommand class and by the system test `PrintMarkTool_TextInputs_MixedUtf8AndUtf16_WarnsAndStrictFailsTheRun`
(see *PrintMarkTool System Verification*): the subsystem only prints what the library reports and maps strict mode to
the exit code.
