### Context Verification

This document describes the unit-level verification strategy for the `Context` unit.

#### Verification Approach

`Context` is verified with unit tests defined in `ContextTests.cs`. `Context` depends on .NET BCL types (`Console`,
`StreamWriter`), on `FileIdentity` for deciding whether the log file is an input or the output, and on `PathHelpers`
for creating the log folder; these are used as they are, so no mocking or test
doubles are required. Tests call `Context.Create` with controlled argument arrays, inspect the resulting properties and
exit codes, and verify output written to captured streams.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- All flag properties are correctly set for each recognized argument.
- Arguments that do not start with a dash are collected as input files, in command-line order.
- The compile options set the output file, the document metadata, the paper size, and the layout switches, and the
  keywords are split at commas, trimmed, and collected over repeated options.
- `ArgumentException` is thrown for all unknown or malformed arguments, including an option of the tool given in place
  of a required value, a `--depth` outside 1 to 6 (both ends of the range are accepted), and an unknown page size, and
  its message has no parameter-name suffix; `ArgumentNullException` is thrown for a null argument array.
- `ExitCode` is 1 after `WriteError` is called and 0 otherwise; `WriteWarning` never changes it.
- Silent mode suppresses console output but does not affect the log file.
- A log file that is the same file as an input file or as the output file is refused with an `InvalidOperationException`
  before it is opened, so the file keeps its content; any other log file is opened as before.
- `Dispose` never throws and may be repeated.

#### Test Scenarios

**Context_Create_NoArguments_ReturnsDefaultContext**: `Context.Create` is called with an empty argument array; all
boolean flags are false, `ResultsFile` is null, `HeadingDepth` is 1, there are no input files and no keywords, the
output file, title, author, subject, and language are null, the page size is Letter, and exit code is 0. This scenario
is tested by `Context_Create_NoArguments_ReturnsDefaultContext`.

**Context_Create_VersionFlag_SetsVersionTrue**: `Context.Create` is called with `["--version"]`; the `Version` property
is true. This scenario is tested by `Context_Create_VersionFlag_SetsVersionTrue`.

**Context_Create_ShortVersionFlag_SetsVersionTrue**: `Context.Create` is called with `["-v"]`; the `Version` property is
true. This scenario is tested by `Context_Create_ShortVersionFlag_SetsVersionTrue`.

**Context_Create_HelpFlag_SetsHelpTrue**: `Context.Create` is called with `["--help"]`; the `Help` property is
true. This scenario is tested by `Context_Create_HelpFlag_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_H_SetsHelpTrue**: `Context.Create` is called with `["-h"]`; the `Help` property is true.
This scenario is tested by `Context_Create_ShortHelpFlag_H_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_Question_SetsHelpTrue**: `Context.Create` is called with `["-?"]`; the `Help` property is
true. This scenario is tested by `Context_Create_ShortHelpFlag_Question_SetsHelpTrue`.

**Context_Create_SilentFlag_SetsSilentTrue**: `Context.Create` is called with `["--silent"]`; the `Silent` property is
true. This scenario is tested by `Context_Create_SilentFlag_SetsSilentTrue`.

**Context_Create_ValidateFlag_SetsValidateTrue**: `Context.Create` is called with `["--validate"]`; the `Validate`
property is true. This scenario is tested by `Context_Create_ValidateFlag_SetsValidateTrue`.

**Context_Create_ResultsFlag_SetsResultsFile**: `Context.Create` is called with `["--results", "output.trx"]`;
`ResultsFile` equals `"output.trx"`. This scenario is tested by `Context_Create_ResultsFlag_SetsResultsFile`.

**Context_Create_LogFlag_OpensLogFile**: `Context.Create` is called with `["--log", "<tmp>.log"]` and then `WriteLine`
is called with a test message; the log file is created and contains the test message. This scenario is tested by
`Context_Create_LogFlag_OpensLogFile`.

**Context_Create_UnknownArgument_ThrowsArgumentException**: `Context.Create` is called with `["--unknown"]`; an
`ArgumentException` containing "Unsupported argument" is thrown. This scenario is tested by
`Context_Create_UnknownArgument_ThrowsArgumentException`.

**Context_Create_UnknownArgument_MessageHasNoParameterName**: `Context.Create` is called with `["--unknown"]`; the
`ArgumentException` message is exactly `Unsupported argument '--unknown'`, with no `(Parameter 'args')` suffix. This
scenario is tested by `Context_Create_UnknownArgument_MessageHasNoParameterName`.

**Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException**: `Context.Create` is called with
`["--log", "--silent"]`; the option `--silent` is not taken as the file name, and an
`ArgumentException` with the message `--log requires a filename argument` is thrown. This scenario is tested by
`Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException`.

**Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException**: `Context.Create` is called with
`["--results", "--validate"]`; an `ArgumentException` with the message `--results requires a results filename argument`
is thrown. This scenario is tested by `Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException`.

**Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile**: `Context.Create` is called with
`["--results", "-results.trx"]`; a value that starts with `-` but is not an option of the tool is accepted, and
`ResultsFile` equals `"-results.trx"`. This scenario is tested by
`Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile`.

**Context_Create_LogFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with `["--log"]` (value
missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_LogFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with `["--results"]`
(value missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultAliasFlag_SetsResultsFile**: `Context.Create` is called with `["--result", "output.trx"]` (legacy
alias); `ResultsFile` equals `"output.trx"`, identical to the `--results` flag behavior. This scenario is tested by
`Context_Create_ResultAliasFlag_SetsResultsFile`.

**Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with `["--result"]`
(value missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_SetsHeadingDepth**: `Context.Create` is called with `["--depth", "3"]`; `HeadingDepth`
equals 3. This scenario is tested by `Context_Create_DepthFlag_SetsHeadingDepth`.

**Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth**: `Context.Create` is called with an empty argument array;
`HeadingDepth` equals 1 (the default; valid range is 1–6). This scenario is tested by
`Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth`.

**Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with `["--depth"]` (value
missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException**: `Context.Create` is called with
`["--depth", "abc"]`; an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException**: `Context.Create` is called with `["--depth", "0"]`
(below the minimum of 1); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException**: `Context.Create` is called with
`["--depth", "7"]` (above the maximum of 6); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_RangeBoundaries_AreAccepted**: `Context.Create` is called with `["--depth", "1"]` and with
`["--depth", "6"]`; `HeadingDepth` equals 1 and 6, the two ends of the range. This scenario is tested by
`Context_Create_DepthFlag_RangeBoundaries_AreAccepted`.

**Context_Create_NullArguments_ThrowsArgumentNullException**: `Context.Create` is called with a null array; an
`ArgumentNullException` is thrown, confirming the null guard at the unit boundary. This scenario is tested by
`Context_Create_NullArguments_ThrowsArgumentNullException`.

**Context_Dispose_CalledTwice_DoesNotThrow**: A context without a log file and a context with one (after a `WriteLine`)
are each disposed twice; nothing is thrown and the entry is in the log file. This scenario is tested by
`Context_Dispose_CalledTwice_DoesNotThrow`.

**Context_WriteLine_AfterDispose_DoesNotThrowAndKeepsNoLateEntry**: A silent context with a log file is disposed and
then `WriteLine` is called; nothing is thrown and the closed log file holds no late entry. A failure to write a log
entry or to close the file cannot be provoked portably, so those two behaviors of the design (`IOException` from the
writing method; failures of the close ignored) are verified by inspection of the design and the code only. This
scenario is tested by `Context_WriteLine_AfterDispose_DoesNotThrowAndKeepsNoLateEntry`.

**Context_Create_PositionalArguments_AreInputFilesInOrder**: `Context.Create` is called with several arguments that do
not start with a dash, mixed with options; `InputFiles` holds exactly those arguments in command-line order. This
scenario is tested by `Context_Create_PositionalArguments_AreInputFilesInOrder`.

**Context_Create_OutputFlag_SetsOutputFile**: `Context.Create` is called with `["--output", "guide.pdf"]`; `OutputFile`
equals `"guide.pdf"`. This scenario is tested by `Context_Create_OutputFlag_SetsOutputFile`.

**Context_Create_ShortOutputFlag_SetsOutputFile**: `Context.Create` is called with `["-o", "guide.pdf"]`; `OutputFile`
equals `"guide.pdf"`, identical to the `--output` behavior. This scenario is tested by
`Context_Create_ShortOutputFlag_SetsOutputFile`.

**Context_Create_OutputFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with `["--output"]`
(value missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_OutputFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_TitleAuthorSubjectLanguageFlags_SetValues**: `Context.Create` is called with the `--title`, `--author`,
`--subject`, and `--language` options and a value for each; each property equals its value. This scenario is tested by
`Context_Create_TitleAuthorSubjectLanguageFlags_SetValues`.

**Context_Create_KeywordsFlag_SplitsAndTrimsEntries**: `Context.Create` is called with `--keywords` and a
comma-separated list that has blanks around the entries; `Keywords` holds the entries, trimmed, in order. This scenario
is tested by `Context_Create_KeywordsFlag_SplitsAndTrimsEntries`.

**Context_Create_KeywordsFlag_Repeated_AddsEntries**: `Context.Create` is called with `--keywords` twice; `Keywords`
holds the entries of both options, in order. This scenario is tested by
`Context_Create_KeywordsFlag_Repeated_AddsEntries`.

**Context_Create_PageSizeFlag_Letter_SetsLetter**: `Context.Create` is called with `["--page-size", "letter"]`;
`PageSize` is Letter. This scenario is tested by `Context_Create_PageSizeFlag_Letter_SetsLetter`.

**Context_Create_PageSizeFlag_A4_SetsA4**: `Context.Create` is called with `["--page-size", "a4"]`; `PageSize` is A4.
This scenario is tested by `Context_Create_PageSizeFlag_A4_SetsA4`.

**Context_Create_PageSizeFlag_UnknownValue_ThrowsArgumentException**: `Context.Create` is called with a page size that
the tool does not know; an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_PageSizeFlag_UnknownValue_ThrowsArgumentException`.

**Context_Create_JustifyAndNumberHeadingsFlags_SetTrue**: `Context.Create` is called with `--justify` and
`--number-headings`; `Justify` and `NumberHeadings` are true. This scenario is tested by
`Context_Create_JustifyAndNumberHeadingsFlags_SetTrue`.

**Context_WriteLine_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteLine` with a test message; the
message appears on standard output. This scenario is tested by `Context_WriteLine_NotSilent_WritesToConsole`.

**Context_WriteLine_Silent_DoesNotWriteToConsole**: A silent `Context` (created with `["--silent"]`) calls `WriteLine`;
standard output receives nothing, confirming `--silent` suppresses normal output. This scenario is tested by
`Context_WriteLine_Silent_DoesNotWriteToConsole`.

**Context_WriteError_Silent_DoesNotWriteToConsole**: A silent `Context` calls `WriteError`; standard error receives
nothing, confirming `--silent` also suppresses error output. This scenario is tested by
`Context_WriteError_Silent_DoesNotWriteToConsole`.

**Context_WriteError_SetsErrorExitCode**: A `Context` calls `WriteError`; `ExitCode` is 1 after the call. This scenario
is tested by `Context_WriteError_SetsErrorExitCode`.

**Context_WriteError_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteError` with a test message; the
message appears on standard error. This scenario is tested by `Context_WriteError_NotSilent_WritesToConsole`.

**Context_WriteError_WritesToLogFile**: A `Context` created with `["--silent", "--log", "<tmp>.log"]` calls `WriteError`
with a test message; the message appears in the log file, confirming errors are always written to the log regardless of
`--silent`. This scenario is tested by `Context_WriteError_WritesToLogFile`.

**Context_WriteWarning_NotSilent_WritesToStandardError**: A non-silent `Context` calls `WriteWarning` with a test
message; the message appears on standard error. This scenario is tested by
`Context_WriteWarning_NotSilent_WritesToStandardError`.

**Context_WriteWarning_Silent_DoesNotWriteToConsole**: A silent `Context` calls `WriteWarning`; neither standard output
nor standard error receives anything. This scenario is tested by `Context_WriteWarning_Silent_DoesNotWriteToConsole`.

**Context_WriteWarning_DoesNotSetErrorExitCode**: A `Context` calls `WriteWarning`; `ExitCode` is still 0, confirming a
warning does not fail the run. This scenario is tested by `Context_WriteWarning_DoesNotSetErrorExitCode`.

**Context_WriteWarning_WritesToLogFile**: A `Context` created with `["--silent", "--log", "<tmp>.log"]` calls
`WriteWarning` with a test message; the message appears in the log file, confirming warnings are logged regardless of
`--silent`. This scenario is tested by `Context_WriteWarning_WritesToLogFile`.

**Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException**: `Context.Create` is called with
`["--log", "/invalid/\x00path.log"]`; an `InvalidOperationException` is thrown because the log file cannot be opened.
This scenario is tested by `Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException`.

**Context_Create_LogFlag_MissingFolder_CreatesLogFile**: `Context.Create` is called with a `--log` path below a folder
that does not exist, and `WriteLine` is called; the folder is created and the log file contains the message. This
scenario is tested by `Context_Create_LogFlag_MissingFolder_CreatesLogFile`.

**Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException**: `Context.Create` is called with a
`--log` path whose folder name is taken by an existing file; an `InvalidOperationException` whose message starts with
`Failed to open log file` is thrown. This scenario is tested by
`Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException`.

**Context_Create_LogFlag_IsInputFile_ThrowsAndKeepsInput**: `Context.Create` is called with a Markdown file as the input
and the same path as the `--log` file; an `InvalidOperationException` whose message starts with
`Failed to open log file` and contains `is also an input file` is thrown, and the input file still holds its content,
confirming that the log file is refused before it is opened (an open for writing truncates the file). This scenario is
tested by `Context_Create_LogFlag_IsInputFile_ThrowsAndKeepsInput`.

**Context_Create_LogFlag_IsOutputFile_ThrowsAndKeepsOutput**: `Context.Create` is called with an input file, an existing
output file, and the output file as the `--log` file; an `InvalidOperationException` whose message contains
`is also the output file` is thrown, and the output file still holds its content. This scenario is tested by
`Context_Create_LogFlag_IsOutputFile_ThrowsAndKeepsOutput`.

**Context_Create_LogFlag_IsInputFileThroughLinkedFolder_ThrowsAndKeepsInput**: The `--log` path names an input file
through a symbolic link to its folder; an `InvalidOperationException` is thrown and the input is unchanged. Skipped,
with a stated reason, where symbolic links are not allowed; supplementary evidence, not linked to a requirement. This
scenario is tested by `Context_Create_LogFlag_IsInputFileThroughLinkedFolder_ThrowsAndKeepsInput`.

**Context_Create_LogFlag_OtherFileThanInputAndOutput_OpensLogFile**: `Context.Create` is called with an input file, an
output name, and a different `--log` file; the log file is opened, `WriteLine` reaches it, and the input file is
unchanged, confirming that the check refuses only the files it names. This scenario is tested by
`Context_Create_LogFlag_OtherFileThanInputAndOutput_OpensLogFile`.
