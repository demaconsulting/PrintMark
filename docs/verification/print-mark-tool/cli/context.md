### Context Verification

This document describes the unit-level verification strategy for the `Context` unit.

#### Verification Approach

`Context` is verified with unit tests defined in `ContextTests.cs`. `Context` depends on .NET BCL types (`Console`,
`StreamWriter`) and on the Shared Package FileScope for the file scope of the run, the log stream, and the real-path and
file-identity decisions; these are used as they are, so no mocking or test doubles are required. Tests call
`Context.Create` with controlled argument arrays, inspect the resulting properties and exit codes, and verify output
written to captured streams. The scratch folders, files, and links of the tests come from FileScope
(`ScratchDirectory`); the link kinds that need no privilege on the machine (a hard link everywhere, a junction on
Windows, a symbolic link to a folder elsewhere) run everywhere, and a kind that the machine cannot create skips the test
with the reason, or fails it when `FILESCOPE_REQUIRE_LINKS=1` (CI).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- All flag properties are correctly set for each recognized argument.
- Arguments that do not start with a dash and are not YAML files are collected as input files, in command-line order.
- The compile options set the output file, the document metadata, the paper size, the layout switches, the project
  files, the `--meta` pairs, the strict flag, the theme files, the PDF/A level, and the attach-sources choice; the
  keywords are split at commas, trimmed, and collected over repeated options; an option that the user did not give is
  unset (null), never a default; a YAML argument is a project file in any letter case and a `--theme` value never is;
  a `--meta` value is split at the first equals sign.
- `ArgumentException` is thrown for all unknown or malformed arguments, including an option of the tool given in place
  of a required value, a `--depth` outside 1 to 6 (both ends of the range are accepted), an unknown page size or PDF/A
  level, and a `--meta` value without `key=value`, and
  its message has no parameter-name suffix; `ArgumentNullException` is thrown for a null argument array.
- `ExitCode` is 1 after `WriteError` is called and 0 otherwise; `WriteWarning` never changes it.
- Silent mode suppresses console output but does not affect the log file.
- A log file that is a file that the command line names as an input (a Markdown file, a project file, or a theme file,
  also through a link, a hard link, or when neither exists yet) or the output file is refused with an
  `InvalidOperationException` before anything is created, so the file keeps its content. The log is written to a new
  temporary file beside its path (nothing is replaced or truncated while the run goes on, and a killed run leaves the
  previous log and a temporary file), and replaces its path in one step when the run ends (`Finish`, or the disposal),
  unless the path is a file that the run read: then nothing is replaced, no temporary file is left, an error is
  reported, and the exit code is 1; a project or theme run that ends before the load is over keeps an existing file at
  the log path. Any other log file is written as before, a hard link at the log path is replaced as a name (the file it
  shared content with keeps its content), and the PDF file and the results file are written through the same staged
  output.
- Without file access options the scope is trusted (follow, no roots, the working directory as base); `--file-access`
  selects the link mode in any letter case and the last value wins; `within` and `block` have the working directory as
  their one root unless `--allow-root` names others, and `--allow-root` alone implies `within`; an unknown value, a
  missing value, `--allow-root` with `follow`, and a root that does not exist are errors.
- `IsSameFile` is true for a file named with dot segments, through a hard link, and through a link to its folder, and
  false for two files with the same content and for a file that does not exist; `FindPreflightConflict` names the role
  of the file that an output would destroy.
- `Dispose` never throws, releases the file scope, and may be repeated.
- A log file that cannot be opened (a folder, a folder that cannot be created, a malformed path) is reported as an
  `InvalidOperationException` that keeps the cause as its inner exception.

#### Test Scenarios

**Context_Create_NoArguments_ReturnsDefaultContext**: `Context.Create` is called with an empty argument array; all
boolean flags are false, `ResultsFile` is null, `HeadingDepth` is 1, there are no input files and no keywords, the
output file, title, author, subject, and language are null, the page size, justification, and heading numbering are
null (unset, so that a project or a theme decides), and exit code is 0. This scenario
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

**Context_Create_HostScope_IsTrustedOverTheBaseFolderOfTheContentScope**: A context without options and one with
`--file-access block --allow-root <folder>` each have a host scope that is not the content scope, follows links, has no
root, and has the base folder of the content scope; the second keeps a blocking content scope with one root. This
scenario is tested by `Context_Create_HostScope_IsTrustedOverTheBaseFolderOfTheContentScope`.

**Context_Dispose_ReleasesTheContentScopeAndTheHostScope**: A context is disposed twice; both scopes then refuse every
operation, and the second disposal does not throw. This scenario is tested by
`Context_Dispose_ReleasesTheContentScopeAndTheHostScope`.

**Context_Create_LogFlag_OutsideAllowedRoots_IsOpenedThroughTheHostScope**: `--log` names a file outside the only
allowed root; the log is opened and holds the entry that was written. This scenario is tested by
`Context_Create_LogFlag_OutsideAllowedRoots_IsOpenedThroughTheHostScope`.

**Context_IsSameFile_OutsideAllowedRoots_IsAnsweredByTheHostScope**: Two spellings of a file outside the only allowed
root are the same file, and two different files are not, which the content scope could not answer. This scenario is
tested by `Context_IsSameFile_OutsideAllowedRoots_IsAnsweredByTheHostScope`.

**Context_Dispose_ReleasesFileScope**: A context without options is disposed; the file scope then refuses every
operation with an `ObjectDisposedException`, so the scope was released. This scenario is tested by
`Context_Dispose_ReleasesFileScope`.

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

**Context_Create_OutputDirFlag_SetsOutputDirectory**: `Context.Create` is called with `["in.md", "--output-dir",
"build/out"]`; `OutputDirectory` equals `"build/out"`, `OutputFile` is `null`, and without the option `OutputDirectory`
is `null`. This scenario is tested by `Context_Create_OutputDirFlag_SetsOutputDirectory`.

**Context_Create_OutputDirFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with
`["in.md", "--output-dir"]` (value missing) and with `["in.md", "--output-dir", "--silent"]` (another option in place
of the value); an `ArgumentException` that says `--output-dir requires a folder argument` is thrown for both. This
scenario is tested by `Context_Create_OutputDirFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_OutputAndOutputDirFlags_DoNotSwallowEachOther**: `--output --output-dir out` and `--output-dir
--output out.pdf` are each an `ArgumentException`, because an option does not take the other as its value. This
scenario is tested by `Context_Create_OutputAndOutputDirFlags_DoNotSwallowEachOther`.

**Context_Create_TitleAuthorSubjectLanguageFlags_SetValues**: `Context.Create` is called with the `--title`, `--author`,
`--subject`, and `--language` options and a value for each; each property equals its value. This scenario is tested by
`Context_Create_TitleAuthorSubjectLanguageFlags_SetValues`.

**Context_Create_KeywordsFlag_SplitsAndTrimsEntries**: `Context.Create` is called with `--keywords` and a
comma-separated list that has blanks around the entries; `Keywords` holds the entries, trimmed, in order. This scenario
is tested by `Context_Create_KeywordsFlag_SplitsAndTrimsEntries`.

**Context_Create_KeywordsFlag_Repeated_AddsEntries**: `Context.Create` is called with `--keywords` twice; `Keywords`
holds the entries of both options, in order. This scenario is tested by
`Context_Create_KeywordsFlag_Repeated_AddsEntries`.

**Context_Create_PageSizeFlag_Letter_SetsLetter**: `Context.Create` is called with `["--page-size", "LETTER"]`;
`PageSize` is Letter, in any letter case. This scenario is tested by `Context_Create_PageSizeFlag_Letter_SetsLetter`.

**Context_Create_PageSizeFlag_A4_SetsA4**: `Context.Create` is called with `["--page-size", "a4"]` and with `A4`;
`PageSize` is A4 for both. This scenario is tested by `Context_Create_PageSizeFlag_A4_SetsA4`.

**Context_Create_PageSizeFlag_UnknownValue_ThrowsArgumentException**: `Context.Create` is called with a page size that
the tool does not know, and with the option at the end; an `ArgumentException` is thrown with the message that names the
choices, and a missing value is reported as a missing page size argument. This scenario is tested by
`Context_Create_PageSizeFlag_UnknownValue_ThrowsArgumentException`.

**Context_Create_JustifyAndNumberHeadingsFlags_SetTrue**: `Context.Create` is called with `--justify` and
`--number-headings`; `Justify` and `NumberHeadings` are true. This scenario is tested by
`Context_Create_JustifyAndNumberHeadingsFlags_SetTrue`.

**Context_Create_SystemFontsFlag_SetsTrue**: `Context.Create` is called with `--system-fonts` and with no arguments;
`SystemFonts` is true for the first and false for the second (a plain switch, never `null`: the project has no say). The
listing of the option in the usage text is tested by `Program_Run_WithHelpFlag_ListsEveryCompileOption`. This scenario
is tested by `Context_Create_SystemFontsFlag_SetsTrue`.

**Context_Create_NoArguments_ProjectOptionsAreUnset**: `Context.Create` is called with an empty argument array; there
are no project files, no `--meta` pairs, and no theme files, the strict flag and the system-fonts flag are false, and
the PDF/A level and the attach-sources choice are null. This scenario is tested by
`Context_Create_NoArguments_ProjectOptionsAreUnset`.

**Context_Create_ProjectFlagAndYamlArguments_AreProjectFilesInOrder**: `Context.Create` is called with `--project
a.yaml`, then `b.YML`, `c.md`, and `d.yml`; the project files are `a.yaml`, `b.YML`, and `d.yml` in that order (the
extension counts in any letter case), and `c.md` is the one input file. This scenario is tested by
`Context_Create_ProjectFlagAndYamlArguments_AreProjectFilesInOrder`.

**Context_Create_ProjectOrThemeFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called with `--project`
and with `--theme` at the end of the arguments, and followed by an option of the tool; an `ArgumentException` is thrown
whose message names the option and the missing project file or theme file argument, so the option does not swallow the
next option. This scenario is tested by `Context_Create_ProjectOrThemeFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_MetaFlag_SplitsAtFirstEqualsAndKeepsOrder**: `Context.Create` is called with three `--meta` options,
one whose value holds a second equals sign, one with spaces around the key, and one with an empty value; `Meta` holds
the pairs in command-line order, with the key trimmed, the value after the first equals sign kept as written, and the
empty value kept. This scenario is tested by `Context_Create_MetaFlag_SplitsAtFirstEqualsAndKeepsOrder`.

**Context_Create_MetaFlag_BadValue_ThrowsArgumentException**: `Context.Create` is called with a `--meta` value without
an equals sign, with an empty key, with a key of only white space, and with an option of the tool in place of the value;
an `ArgumentException` is thrown with the message `--meta requires key=value, not '{value}'` for the first three and the
missing argument message for the last. This scenario is tested by
`Context_Create_MetaFlag_BadValue_ThrowsArgumentException`.

**Context_Create_StrictFlag_SetsStrict**: `Context.Create` is called with `["--strict"]`; `Strict` is true. This
scenario is tested by `Context_Create_StrictFlag_SetsStrict`.

**Context_Create_SeverityOption_ParsesCodeAndLevel**: `Context.Create` is called with `--severity` and a value such as
`PM0027=info`, `pm0027=INFO`, `Pm0035=Warning`, and `PM0013 = Error`; `SeverityOverrides` has exactly one entry, with
the code in upper case and the severity of the level, whatever the letter case and the white space around the halves.
`Context_Create_NoSeverityOption_HasNoOverrides` proves that without the option the map is empty, and
`Context_Create_SeverityOption_RetiredCode_IsAccepted` that the retired `PM0008` is accepted. These scenarios are tested
by `Context_Create_SeverityOption_ParsesCodeAndLevel`, `Context_Create_NoSeverityOption_HasNoOverrides`, and
`Context_Create_SeverityOption_RetiredCode_IsAccepted`.

**Context_Create_SeverityOption_Repeated_KeepsEveryCodeAndTheLastLevelOfARepeatedOne**: `Context.Create` is called with
`--severity PM0027=info --severity PM0035=error --severity PM0027=error a.md`; the map has the two codes, `PM0027` has
the level of its last option, and `a.md` is the one input file. This scenario is tested by
`Context_Create_SeverityOption_Repeated_KeepsEveryCodeAndTheLastLevelOfARepeatedOne`.

**Context_Create_SeverityOption_BadValue_ThrowsArgumentException**: `Context.Create` is called with a value that has no
equals sign, no code (also only white space, or empty), a code that no release defines (`PM9999`, `PM0047`, `pm12`,
`nonsense`), a level that is none of the three words (`none`, empty, `loud`), or another option in its place; an
`ArgumentException` is thrown with the message that says what to write (`--severity requires CODE=level, not '...'`,
`Unknown diagnostic code '...'; see help errors/codes`, `--severity level must be info, warning, or error, not '...'`,
and `--severity requires a CODE=level argument`). `Context_Create_SeverityOption_WithoutValue_ThrowsArgumentException`
is the option at the end of the arguments. These scenarios are tested by
`Context_Create_SeverityOption_BadValue_ThrowsArgumentException` and
`Context_Create_SeverityOption_WithoutValue_ThrowsArgumentException`.

**Context_Create_DateOptions_ParseTheFormsAndKeepTheOffset**: `Context.Create` is called with `--creation-date` and
`--modification-date` and a date in UTC with `Z`, with a positive and a negative offset, as a plain date, and with
blanks around it; both properties are that instant with the offset that was written (the plain date is midnight UTC),
and not converted to the local time zone. `Context_Create_NoDeterminismOptions_HasNoValues` proves that without the
options the dates and the identifier are null, and `Context_Create_RepeatedDeterminismOptions_KeepTheLastValue` that a
later option replaces an earlier one. These scenarios are tested by
`Context_Create_DateOptions_ParseTheFormsAndKeepTheOffset`, `Context_Create_NoDeterminismOptions_HasNoValues`, and
`Context_Create_RepeatedDeterminismOptions_KeepTheLastValue`.

**Context_Create_BadDate_ThrowsArgumentExceptionNamingTheOptionAndValue**: `Context.Create` is called with a date with
no offset, with a fraction of a second, as a number of seconds, that does not exist (`2026-02-30`, month 13), with a
space instead of the `T`, in words, with no seconds, and empty; an `ArgumentException` is thrown whose message starts
with `{option} requires a date such as 2026-03-01T12:00:00Z` and ends with the value in quotes.
`Context_Create_DeterminismOptionWithoutValue_ThrowsArgumentException` is each of the three options at the end of the
arguments. These scenarios are tested by `Context_Create_BadDate_ThrowsArgumentExceptionNamingTheOptionAndValue` and
`Context_Create_DeterminismOptionWithoutValue_ThrowsArgumentException`.

**Context_Create_DocumentId_AcceptsThirtyTwoHexDigits**: `Context.Create` is called with `--document-id` and 32
hexadecimal digits in mixed case, in zeros, and in upper case with blanks around them; the property is the value as
written without the blanks. `Context_Create_BadDocumentId_ThrowsArgumentExceptionNamingTheOptionAndValue` is a value
that is empty, too short, too long, has a non-hexadecimal digit, braces, or hyphens (a GUID); the message is
`--document-id requires exactly 32 hexadecimal digits, not '...'`. These scenarios are tested by
`Context_Create_DocumentId_AcceptsThirtyTwoHexDigits` and
`Context_Create_BadDocumentId_ThrowsArgumentExceptionNamingTheOptionAndValue`.

**Context_Create_ThemeFlag_Repeated_KeepsThemeFilesInOrder**: `Context.Create` is called with two `--theme` options
around a Markdown file; the theme files are in command-line order, the Markdown file is the one input file, and no
project file exists, so a YAML theme file is never taken for a project. This scenario is tested by
`Context_Create_ThemeFlag_Repeated_KeepsThemeFilesInOrder`.

**Context_Create_PdfAFlag_KnownLevel_SetsLevel**: `Context.Create` is called with `--pdfa` and each of `none`, `a3a`,
`A3B`, and `a3U`; `PdfA` is the matching level, in any letter case. This scenario is tested by
`Context_Create_PdfAFlag_KnownLevel_SetsLevel`.

**Context_Create_PdfAFlag_UnknownOrMissingValue_ThrowsArgumentException**: `Context.Create` is called with an unknown
level and with the option at the end; an `ArgumentException` is thrown with the message that names the choices, and a
missing value is reported as a missing level argument. This scenario is tested by
`Context_Create_PdfAFlag_UnknownOrMissingValue_ThrowsArgumentException`.

**Context_Create_AttachSourcesFlag_SetsTrue**: `Context.Create` is called with `--attach-sources` and with no
arguments; `AttachSources` is true for the first and null for the second. This scenario is tested by
`Context_Create_AttachSourcesFlag_SetsTrue`.

**Context_Create_PandocBaseFlag_KnownBase_SetsChoice**: `Context.Create` is called with `--pandoc-base working` and
`--pandoc-base Defaults-File`, and with no arguments; `PandocBaseDefaultsFile` is false, true, and null. This scenario
is tested by `Context_Create_PandocBaseFlag_KnownBase_SetsChoice`.

**Context_Create_PandocBaseFlag_UnknownOrMissingValue_ThrowsArgumentException**: `Context.Create` is called with an
unknown base, with the option at the end, and with another option of the tool in the place of the value; an
`ArgumentException` is thrown that names the choices, or reports a missing base argument, and the last of a repeated
option wins. This scenario is tested by `Context_Create_PandocBaseFlag_UnknownOrMissingValue_ThrowsArgumentException`.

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

**Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException**: `Context.Create` is called with a `--log` path
that names an existing folder; an `InvalidOperationException` is thrown because a folder cannot be opened as a file.
This scenario is tested by `Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException`.

**Context_Create_LogFlag_PathWithNulCharacter_ThrowsInvalidOperationExceptionWrappingArgumentException**:
`Context.Create` is called with a `--log` path that contains a NUL character; an `InvalidOperationException` whose
message starts with `Failed to open log file` is thrown, and its inner exception is the argument exception
(`PathException`) of the file scope, so a malformed path and a path that cannot be opened reach the caller as one
exception type.
This scenario is tested by
`Context_Create_LogFlag_PathWithNulCharacter_ThrowsInvalidOperationExceptionWrappingArgumentException`.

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
through a link to its folder (a junction on Windows, a symbolic link elsewhere); an `InvalidOperationException` is
thrown and the input is unchanged. This scenario is tested by
`Context_Create_LogFlag_IsInputFileThroughLinkedFolder_ThrowsAndKeepsInput`.

**Context_Create_LogFlag_LogIsHardLinkToInput_ThrowsAndKeepsInput**: The `--log` path is a hard link to an input file;
an `InvalidOperationException` that says the file is also an input file is thrown and the input is unchanged. A hard
link needs no privilege, so this runs everywhere. This scenario is tested by
`Context_Create_LogFlag_LogIsHardLinkToInput_ThrowsAndKeepsInput`.

**Context_Create_LogFlag_LogIsSymbolicLinkToOutput_ThrowsAndKeepsOutput**: The `--log` path is a symbolic link to the
existing output file; the log is refused (the output file is also the log) and the output keeps its content. Skipped,
with the reason of FileScope, where the machine cannot create a symbolic link, and failed in CI, which requires it. This
scenario is tested by `Context_Create_LogFlag_LogIsSymbolicLinkToOutput_ThrowsAndKeepsOutput`.

**Context_Create_LogFlag_SamePathAsMissingOutput_Throws**: The `--log` path and an output file that does not exist yet
are the same path; the log is refused because the real paths are equal, although no file exists. This scenario is tested
by `Context_Create_LogFlag_SamePathAsMissingOutput_Throws`.

**Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent**: A log file from an earlier run exists; after a new
context wrote one entry, the log holds only the new entry. This scenario is tested by
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`.

**Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile**: The `--log` path is a hard link to a
file that is not an input or the output; the log holds the entry, and the file that it shared content with keeps its
content (the link was replaced as a name, never written through). This scenario is tested by
`Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`.

**Context_IsSameFile_DifferentNamesOfOneFile_ReturnsTrue**: One file is named with dot segments, through a hard link,
and through a link to its folder; every pair of names is the same file. This scenario is tested by
`Context_IsSameFile_DifferentNamesOfOneFile_ReturnsTrue`.

**Context_IsSameFile_DifferentFiles_ReturnsFalse**: Two files with the same content, and a file and a name that does not
exist, are different files; a missing name is the same as itself. This scenario is tested by
`Context_IsSameFile_DifferentFiles_ReturnsFalse`.

**Context_IsSameFile_MalformedPath_ThrowsArgumentException**: A path with a NUL character is reported as an argument
error (`PathException`). This scenario is tested by `Context_IsSameFile_MalformedPath_ThrowsArgumentException`.

**Context_FindPreflightConflict_InputProjectThemeOutputLogAndOther_NamesTheConflict**: With a Markdown file, a project
file, a theme file, an output, a log, and a results file, each file of the command line is reported as
`is also an input file named on the command line` for every output, the log is reported by the results file, the output
by the results file and the log, an output is not in conflict with itself, and an unrelated path collides with nothing.
This scenario is tested by `Context_FindPreflightConflict_InputProjectThemeOutputLogAndOther_NamesTheConflict`.

**Context_Create_NamedInputs_ProjectThemeAndMarkdown_AreInTheReadSet**: After `Context.Create`, the Markdown file, the
project file, and the theme file of the command line (and a hard link to the Markdown file) are in the read set, and an
unrelated and a missing file are not. This scenario is tested by
`Context_Create_NamedInputs_ProjectThemeAndMarkdown_AreInTheReadSet`.

**Context_Create_LogFlag_ExistingLog_StaysUntouchedUntilFinish**: A log from an earlier run exists; a new context writes
one entry and the run has not ended (the crash is simulated by not ending it before looking): the previous log is whole,
and one temporary file named by the pattern of FileScope holds the flushed entry. After the context is disposed the log
holds only the new entry and no temporary file is left. This scenario is tested by
`Context_Create_LogFlag_ExistingLog_StaysUntouchedUntilFinish`.

**Context_Finish_LogIsAFileTheRunRead_RefusesKeepsTheFileAndLeavesNoTemp**: The log path is a file that was added to the
read set (a picture that the run read); `Finish` replaces nothing, the file keeps its content, no temporary file is
left, and the exit code is 1. This scenario is tested by
`Context_Finish_LogIsAFileTheRunRead_RefusesKeepsTheFileAndLeavesNoTemp`.

**Context_Finish_ProjectRunEndedBeforeTheLoad_ExistingFileIsKeptAndNewLogIsCreated**: Two runs with a project file end
before the project is loaded: the one whose log path holds an existing file keeps that file and fails with exit code 1
(the file might be one that the project lists); the one whose log path is new writes its log. This scenario is tested by
`Context_Finish_ProjectRunEndedBeforeTheLoad_ExistingFileIsKeptAndNewLogIsCreated`.

**Context_Finish_ProjectRunAfterTheLoad_LogReplacesAFileThatWasNotRead**: Once `MarkReadsComplete` was called, the log
replaces an existing file that is not in the read set. This scenario is tested by
`Context_Finish_ProjectRunAfterTheLoad_LogReplacesAFileThatWasNotRead`.

**Context_Dispose_WithoutFinish_CommitsTheLogUnlessTheTargetWasRead**: Disposing a context without calling `Finish`
commits its log at a free path and refuses a log path that is a read file, without throwing and without leaving a
temporary file. This scenario is tested by `Context_Dispose_WithoutFinish_CommitsTheLogUnlessTheTargetWasRead`.

**Context_WriteOutputFile_TargetWasReadOrNot_RefusesOrReplaces**: `WriteOutputFile` onto a read file returns `false`,
keeps the file, reports the error (exit code 1), and leaves no temporary file; onto another existing file it replaces
the file and adds it to the read set. This scenario is tested by
`Context_WriteOutputFile_TargetWasReadOrNot_RefusesOrReplaces`.

**Context_Finish_LogIsTheOutputWrittenEarlier_IsRefusedAndKeepsTheOutput**: A log that names the path of an output that
`WriteOutputFile` wrote is refused at the end and the output keeps its content. This scenario is tested by
`Context_Finish_LogIsTheOutputWrittenEarlier_IsRefusedAndKeepsTheOutput`.

**Program_Execute_RunThrowsUnexpected_PdfUntouchedAndLogCommitted** and
**Program_Execute_RunThrowsIOException_PdfUntouchedAndLogCommitted**: A run that writes an entry and then ends in an
unexpected exception (rethrown) or an expected file-system failure (exit code 1) leaves the PDF file that existed before
untouched and writes its log, which holds the entry; no temporary file is left. These scenarios are tested by the tests
of the same names.

**StagedOutput_Open_CreatesTempBesideTargetNamedByTheFileScopePattern_AndTargetIsUntouched**,
**StagedOutput_TryCommit_TargetNotRead_ReplacesTarget**, **StagedOutput_TryCommit_TargetWasRead_RefusesAndRemovesTemp**,
**StagedOutput_TryCommit_TargetIsHardLinkOfARead_Refused**, **StagedOutput_Dispose_WithoutCommit_RemovesTemp**,
**StagedOutput_TryCommit_TargetMissing_Commits**, **StagedOutput_Open_MissingFolder_IsCreated**,
**StagedOutput_Open_ExistingFolderAsTarget_ThrowsAtOpen**, and
**StagedOutput_Open_PathOutsideTheRoots_ThrowsAndCreatesNothing**: the staged output creates its temporary file beside
the target with the stable name pattern and leaves the target untouched while it is written; a commit replaces a target
that was not read and leaves no temporary file; a commit onto a read file, also through a hard link, is refused, removes
the temporary file, and keeps the target; disposing without a commit removes the temporary file and keeps the target
(also when repeated); a missing target is created, and a missing folder is created with it; a folder at the target and a
path outside the roots of a contained scope are refused when the output is opened and create nothing. These scenarios
are tested by the tests of the same names.

**Context_Create_NoFileAccessOptions_ScopeIsTrustedOverWorkingDirectory**: `Context.Create` is called without file
access options; the scope follows links, has no roots, and has the working directory as its base. This scenario is
tested by `Context_Create_NoFileAccessOptions_ScopeIsTrustedOverWorkingDirectory`.

**Context_Create_FileAccessFlag_SelectsLinkMode**: `--file-access` is given with each of the three values in different
letter cases after an earlier `follow`; the last value decides the link mode of the scope. This scenario is tested by
`Context_Create_FileAccessFlag_SelectsLinkMode`.

**Context_Create_FileAccessWithin_WithoutRoot_RootIsWorkingDirectory**: `within` and `block` without a root and without
an input have one root, the working directory. This scenario is tested by
`Context_Create_FileAccessWithin_WithoutRoot_RootIsWorkingDirectory`.

**Context_Create_FileAccessWithin_MarkdownInput_FolderIsADefaultRoot**: A Markdown input in a folder other than the
working directory, with `within` and with `block` and no `--allow-root`: a file beside the input is read, a file in a
third folder is refused with `OutsideRoots`, and the scope has two roots. This scenario is tested by
`Context_Create_FileAccessWithin_MarkdownInput_FolderIsADefaultRoot`.

**Context_Create_FileAccessWithin_ProjectFile_FolderIsADefaultRoot**: A project file given as an argument, and one given
with `--project`, make the folder of the project a default root; a `--theme` file in another folder does not open its
folder. This scenario is tested by `Context_Create_FileAccessWithin_ProjectFile_FolderIsADefaultRoot`.

**Context_Create_ExplicitAllowRoot_ReplacesTheDefaultRoots**: With an input and an `--allow-root` for another folder,
only the explicit root is a root: its file is read, a file beside the input is refused. This scenario is tested by
`Context_Create_ExplicitAllowRoot_ReplacesTheDefaultRoots`.

**Context_Create_FileAccessWithin_MissingInputFolder_NamesTheSourceFile**: An input in a folder that does not exist,
with `within`, is refused with the fault `NotFound` and a message that names the input; an empty argument does not reach
FileScope and stays an input. This scenario is tested by
`Context_Create_FileAccessWithin_MissingInputFolder_NamesTheSourceFile`.

**Context_Create_AllowRootFlag_ImpliesWithinWithEveryRoot**: Two `--allow-root` options without `--file-access` give a
`within` scope with two roots. This scenario is tested by `Context_Create_AllowRootFlag_ImpliesWithinWithEveryRoot`.

**Context_Create_AllowRootFlag_File_AllowsExactlyThatFile**: `--allow-root` with a file: the file is read, its sibling,
its folder, and a path below it are refused with `OutsideRoots`, and writing it is refused with `Denied` and leaves it
unchanged. This scenario is tested by `Context_Create_AllowRootFlag_File_AllowsExactlyThatFile`.

**Context_Create_AllowRootFlag_FolderAndFile_AllowsBoth**: A folder root and a file root together allow the folder's
files and that file, and nothing else. This scenario is tested by
`Context_Create_AllowRootFlag_FolderAndFile_AllowsBoth`.

**Context_Create_AllowRootFlag_NestedRootThroughALink_IsRefusedWhenTheRunStarts**: A real nested folder is accepted in
either order; a nested root below a link inside the outer root that leaves it is refused by `within` (a
`PathAccessException` with the fault `OutsideRoots`) and by `block` (`LinkRefused`) when the context is created, each
with a message that names the root and the link (skipped where links cannot be created). This scenario is
tested by `Context_Create_AllowRootFlag_NestedRootThroughALink_IsRefusedWhenTheRunStarts`.

**Context_Create_FileAccessFlag_BadValue_ThrowsPathException**: An unknown mode gives exactly `Option value
'everything' is not valid; --file-access takes follow, within, or block.`, and a missing value gives `Option value
'--file-access' is not valid; it needs a mode: follow, within, or block.`. This scenario is tested by
`Context_Create_FileAccessFlag_BadValue_ThrowsPathException`.

**Context_Create_FileAccessFlag_LegacyValue_IsRefusedWithTheReplacement**: `any`, `ROOTS`, `no-symlinks`,
`roots,no-symlinks`, and `no-symlinks,roots` are each refused with the message of FileScope that names the value to
write instead (`block` for both comma forms). This scenario
is tested by `Context_Create_FileAccessFlag_LegacyValue_IsRefusedWithTheReplacement`.

**Context_Create_FileAccessFlag_OptionAfterOption_TakesTheNextArgumentAsItsValue**: `--file-access --silent` reports
`--silent` as an invalid mode, `--allow-root --silent` reports the root `--silent` as missing, and `--log --file-access`
is still a missing value of `--log`. This scenario is tested by
`Context_Create_FileAccessFlag_OptionAfterOption_TakesTheNextArgumentAsItsValue`.

**Context_Create_AllowRootFlag_WithFollowOrWithoutValue_ThrowsPathException**: `--allow-root` with
`--file-access follow`, in either order, gives exactly
`Option value '--allow-root' is not valid; it cannot be used with --file-access follow.`, and a missing value gives
`Option value '--allow-root' is not valid; it needs a folder or file.`. This scenario is tested by
`Context_Create_AllowRootFlag_WithFollowOrWithoutValue_ThrowsPathException`.

**Context_Create_AllowRootFlag_MissingFolder_ThrowsArgumentException**: A root that does not exist is refused by the
scope with a `PathException` whose fault is `NotFound` and whose message asks for an existing regular file or folder,
before any input is read. This scenario is tested by
`Context_Create_AllowRootFlag_MissingFolder_ThrowsArgumentException`.

**Context_Create_LogFlag_OtherFileThanInputAndOutput_OpensLogFile**: `Context.Create` is called with an input file, an
output name, and a different `--log` file; the log file is opened, `WriteLine` reaches it, and the input file is
unchanged, confirming that the check refuses only the files it names. This scenario is tested by
`Context_Create_LogFlag_OtherFileThanInputAndOutput_OpensLogFile`.

**Context_Finish_LogIsAFileTheRunRead_AfterThePdfWasWritten_SaysOnlyTheLogWasRefused**: A picture that the run read is
named as the log, and the PDF file was recorded with `MarkPdfWritten`; `Finish` reports that the PDF file was written
and only the log was refused, and that the entries are on the console, exits with 1, and leaves the picture and the PDF
file whole. When the log is the PDF file itself, or no PDF file was recorded, the short message of the log is used. This
scenario is tested by `Context_Finish_LogIsAFileTheRunRead_AfterThePdfWasWritten_SaysOnlyTheLogWasRefused`.
