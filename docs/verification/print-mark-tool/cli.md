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
- A compilation that is started from the command-line arguments writes the PDF file, with every document, page size,
  and layout option of the command line applied; warnings go to standard error without changing the exit code of 0,
  and errors (a missing input, a rejected option value, a bad `SOURCE_DATE_EPOCH`) go to standard error with exit code
  1 and no PDF file.
- A project file given with `--project` or as a YAML argument is compiled, and the output, title, author, subject,
  keywords, language, and `--meta` values of the command line win over the project.
- A `--theme` file is applied, and a page size given with `--page-size` beats the theme only when it is given.
- `--strict` turns the warnings of a project into errors (exit code 1, no PDF file), and the same project without the
  flag succeeds with a warning.
- `--pdfa` makes the file identify itself with the level, and `--attach-sources` embeds the Markdown sources.
- Failures of the `help` command are covered by the `HelpCommand` unit tests and by the system tests, which run the
  tool as a process.
- A log file that is an input file or the output file, and an output file that is an input file, are refused with an
  `Error:` line on standard error and exit code 1, and none of the files is modified.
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
