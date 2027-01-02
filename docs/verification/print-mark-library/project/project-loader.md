### ProjectLoader Verification

This document describes the unit-level verification strategy for the `ProjectLoader` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/ProjectLoaderTests.cs` and `Project/ProjectLoaderTypedFilesTests.cs` that
write the files of a project to a scratch
folder of the FileScope package (`ScratchDirectory`) and call it through the public `PrintMarkProject.Load` (and
`LoadFiles`), asserting on the loaded project and its diagnostics; the sanitizer is called directly. The units that the
loader uses (reader, project file, Pandoc import, metadata, theme layers) are documented dependencies and are used for
real; the file scope is real, with a contained scope for the refusal scenario. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner. The tests create and delete their files in a scratch folder below the
temporary folder of the machine.

#### Acceptance Criteria

All scenarios pass on every target framework. A file in the wrong order, a metadata value from the wrong level, an
output path that is unsafe, a refusal that throws, a strict project that has no errors (also when the project file
cannot be used), a lax project that has errors, a pattern that is reported twice or not at all, a file that is
repeated under another spelling and not found, an attachment name that depends on the working folder, a theme constant
in the output name that is not expanded, is not cleaned, or is not the one that the overrides give, or a missing
diagnostic is a failure.

#### Test Scenarios

- `ProjectLoader_Load_NativeProject_ExpandsEachEntryInPlaceKeepingOrder`: `z.md`, a pattern, and `a.md` load in that
  order, not in sorted order, with the pattern's matches in ordinal order.
- `ProjectLoader_Load_PandocDefaults_PathsAreWorkingFolderRelative`: a defaults file in a subfolder is detected, its
  paths are relative to the working folder, its title file is read, and the template gets a note, not a warning.
- `ProjectLoader_Load_MissingInputBesideDefaults_MessageHasHint` and
  `ProjectLoader_Load_PandocBaseKey_LoadsFromParentWorkingFolder`: a missing input that exists beside the defaults file
  gets the hint with the path found and both ways to fix it (one that exists nowhere gets none); the key and the
  override of the host load the same file from the parent folder, and the host can switch the key back to the working
  folder.
- `ProjectLoader_Load_ConfinedScopeInputBesideDefaults_MessageHasHint`: under a scope confined to `docs`, run from the
  folder above, a bare name that exists beside the defaults file gets the same "was not found" message with the hint as
  without confinement and no word about the roots, and the base loads it under the same scope.
- `ProjectLoader_Load_ConfinedScopeInputReallyOutside_KeepsOutsideRootsMessage` and
  `ProjectLoader_Load_ConfinedScopeBesideAlsoOutside_KeepsOutsideRootsMessage`: an input file that exists only outside
  the roots, a metadata file that is not an input file, and an input file whose twin beside the defaults file is outside
  the roots too, keep the "outside the allowed roots" message and get no hint.
- `ProjectLoader_Load_MissingFiles_ReportsWarningForPatternAndErrorForLiteral`: a pattern without match is a warning; a
  missing literal file and a missing metadata file are errors.
- `ProjectLoader_Load_PatternMatchingNothing_ReportsExactlyOneWarning` and
  `ProjectLoader_Load_OnlyPatternMatchesNothing_ReportsPatternOnceAndNoInputs` (bug B3): a pattern that matches nothing
  gives exactly one PM0012 warning that names the pattern and the part (not one from the file scope and one from the
  loader), and a project whose only pattern matches nothing has that one report plus the one error that it has no
  input files.
- `ProjectLoader_Load_PatternMatchingNameWithLeadingDots_StaysRelativeToTheBaseFolder`: a pattern that matches a file in
  the base folder whose name begins with two dots (`..notes.md`, a name and not the parent folder) gives the path
  relative to the base folder, like a name that does not, and not an absolute path.
- `ProjectLoader_Load_RepeatedAndEachFile_ReportRepeatAndMakeOnePartPerFile`: a file that is listed twice is an error
  and is read once; each-file gives one part per file with the settings, and only the first restarts the run.
- `ProjectLoader_Load_SameFileUnderOtherSpellings_IsReportedAsRepeated`,
  `ProjectLoader_Load_SpellingsDifferingInCase_FollowTheCaseRulesOfThePlatform`, and
  `ProjectLoader_Load_HardLinkToAnInput_IsTheSameFile` (finding ProjectLoader#1): a dot or parent segment gives the
  same file; spellings that differ only in case are one file on a case-insensitive platform (reported) and two names on
  a case-sensitive one (the second is a missing file, not a repeat); a hard link to an input is the same file, and an
  output that is such a link is refused (the hard link scenario is skipped where the machine cannot create one).
- `ProjectLoader_Load_MetadataLevels_HigherLevelWinsAndMapsMerge`: the four levels with maps that merge and lists that
  replace, a command-line value by dotted path reaching into a list, and the title option over `--meta title`.
- `ProjectLoader_Load_FrontMatterOnly_LaterFileWinsAndOriginIsKept` and
  `ProjectLoader_Load_BrokenFrontMatter_IsWarningWithFileLine`: a later file wins, the origin of a value is its file,
  and a broken block is a warning at its line in the file.
- `ProjectLoader_Load_DocumentationTitleText_ProvidesFrontMatterMetadata`: the front matter of a `title.txt` input of a
  documentation set (read through a Pandoc defaults file) provides the metadata of the document.
- `ProjectLoader_Load_MetaIndexOverrides_SetsAnItemOfAnExistingList`: in a project with three revisions and two
  keywords, the command-line values set a field of the second revision and the first keyword; only those change, and
  nothing is reported.
- `ProjectLoader_Load_MetaIndexOverrides_AppendsAnItemAtTheLengthOfTheList`: the values for the index after the last
  revision (version, then date) and the index after the last keyword append a fourth revision and a third keyword; the
  earlier items stay, and nothing is reported.
- `ProjectLoader_Load_MetaIndexOverrides_IndexZeroOfAbsentKey_CreatesAList`: the value for index 0 of a key that the
  metadata does not have creates a list of one item, and nothing is reported.
- `ProjectLoader_Load_MetaIndexOverrides_IndexThatCannotApply_WarnsAndIgnores`: an index past the end of the revisions,
  an index into the title text, a number on a map without that key, a nonzero index where nothing exists, and a word on
  a list give one PM0037 warning each, in order, with the path, the reason, and the project file as the source, and no
  other diagnostic; the lists, the map, and the text are as written, nothing is created, and the valid values before and
  after still apply.
- `ProjectLoader_Load_MetaIndexOverrides_NumericKeyOfExistingMap_IsSetAndMissingOneIsRefused`: in a project whose
  metadata holds a map with the keys 1 and 2, the values for the keys 1 (below it) and 2 are set as map keys with no
  diagnostic, and the value for the missing key 3 gives one PM0037 warning ("a map with no key '3'") and creates no key.
- `ProjectLoader_Load_MetaIndexOverrides_OrderOfTheEntries_DecidesWhetherAnIndexIsReached`: the indexes 3 and 4 given in
  that order are both applied, and given in the other order the index 4 is refused with one warning.
- `ProjectLoader_Load_MetaIndexOverrides_Strict_IsAnError`: the same refused index is an error, and the load has
  errors, with strict mode from the overrides and from the project file, and a warning without it.
- `ProjectLoader_LoadFiles_MetaIndexOverrides_WarnsWithoutSource`: for a list of Markdown files the refused index gives
  a PM0037 warning whose source is null (and not an exception), the appended keyword and the created list are applied,
  strict mode makes the warning an error, and a malformed key `a..b` is a PM0012 error with a null source.
- `ProjectLoader_LoadFiles_ProblemsOfTheList_AreReportedWithoutSource`: for a list of Markdown files a file listed twice
  (also as `./a.md`) is a PM0012 error, a pattern that matches nothing is one PM0012 warning that names the pattern
  (an error in strict mode), and a language that is not a language tag is a PM0012 error; each has a null source and
  none is an exception.
- `ProjectLoader_Load_OutputTemplate_ExpandsAndSanitizesFieldValues`,
  `ProjectLoader_SanitizeFileNamePart_Value_IsHarmless`, `ProjectLoader_Load_BadOutput_IsError`,
  `ProjectLoader_Load_OutputWithoutTitle_FallsBackToFirstHeading`, and
  `ProjectLoader_Load_OutputOverride_IsUsedLiterally`: hostile field values, reserved names, rooted and parent paths, a
  late field, an output that is an input, the title fallback (with a default for another field, so no report), and the
  literal command-line path.
- `ProjectLoader_Load_OutputDirectory_JoinsExpandedTemplateToTheFolder`,
  `ProjectLoader_Load_OutputDirectory_OutsideTheRootsOfAContainedScope_IsAccepted`,
  `ProjectLoader_Load_OutputDirectory_TemplateWithSubfolderAndDefault_StaysBelowTheFolder`,
  `ProjectLoader_Load_OutputDirectory_MissingField_IsAnErrorWithNoPath`,
  `ProjectLoader_Load_OutputDirectory_UnsafeTemplate_IsAnErrorWithNoPath` (a theory of a parent folder, a rooted path,
  and a drive),
  `ProjectLoader_Load_OutputDirectory_OutputThatIsAnInput_IsAnError`, and
  `ProjectLoader_Load_WithoutOutputDirectory_KeepsTheFolderOfTheProject`
  (`PrintMark-ProjectLoader-OutputDirectory`): the template of a shared project of a defaults file, expanded from the
  front matter and `Meta`, joined to a relative folder; an absolute folder outside the roots of a contained scope that
  does not exist is accepted with no diagnostic and is not created; a subfolder of the template and a default stay below
  the folder; a field without a value, and an unsafe template, are errors with no path; an expansion that is an input
  file is an error; and without a folder the path is below the project folder, with the literal output untouched.
- `ProjectLoader_Load_OutputDirectory_WithoutOutput_IsAnErrorWithNoPath` and
  `ProjectLoader_LoadFiles_OutputDirectory_IsAnErrorWithNoPath`
  (`PrintMark-ProjectLoader-OutputDirectoryNeedsOutput`): with an output folder, a Pandoc defaults file with a title and
  a native project without `output`, and a list of Markdown files (also with a title override), each have one `PM0012`
  error that names the folder and says that the project has no `output`, and no path, so no file name is made from the
  title; a list of files without a folder has no path and no error.
- `ProjectLoader_Load_OutputFieldWithoutValue_IsAnErrorAndResolvesNoPath`
  (`PrintMark-ProjectLoader-OutputNameMissingField`, a theory of lenient and strict mode): `{title}-{rev}.pdf` with no
  `rev`, and `{only}.pdf`, are each one `PM0012` error that names the field, the output, and the line of `output` in the
  project file and says that it is an error also without strict mode, there is no `PM0015` for the output, no output
  path is resolved, and the load has errors.
- `ProjectLoader_Load_OutputWithDefaultsOrUndefinedConstant_DefaultsResolveAndTheConstantIsAnError`:
  `{missing|fallback}` and `doc{missing|}` resolve to `fallback.pdf` and `doc.pdf` with no report, also in strict mode;
  an undefined theme constant is an error that names the constant; `out/{missing|}`, which names no file, is an error,
  and none of the refused outputs has a path.
- `ProjectLoader_Load_Strict_WarningsBecomeErrorsButInfoStays`: a lax project loads with a warning (an unknown key) and
  a note (a missing field of the `pdf-title` template); from the file or the command line, strict mode makes the
  unknown key an error, makes it have errors, and turns the note into a warning that stays a warning (PM0015 is never
  an error; the output name is the one exception and is covered above).
- `ProjectLoader_Load_MissingFieldWithMetadataFiles_IsReportedAtTheProjectFileNotTheSharedMetadata`,
  `..._MissingFieldWithFrontMatter_IsReportedAtTheFrontMatter`,
  `..._MissingFieldWithFrontMatterOnlyInALaterInput_IsReportedAtTheProjectFile` (the front matter of the second of two
  inputs is not the place when the first has none: the project file at line 1, with or without a `metadata` key),
  `..._MissingFieldBelowAnExistingKey_IsReportedAtTheLevelThatHoldsTheKey`,
  `..._MissingFieldWithOnlyCommandLineMetadata_IsReportedAtTheOption`,
  `..._MissingFieldInFramedPandocDefaults_IsReportedAtTheDefinitionFile`, and
  `..._MissingFieldInFrameThatNamesAProject_IsReportedAtTheDefinitionFile`
  (`PrintMark-ProjectLoader-MetadataPlace`): a `pdf-title` template that reads `{edition}`, which nothing defines, is
  reported (`PM0015`) at line 1 of the project file whether or not the project has a `metadata` key or metadata files
  (`files.yaml` and `both.yaml`), at line 2 of the Markdown file when a front matter has metadata (also when the
  project has a `metadata` key, which is not named), at `--meta` with no line when only `--meta` gave it, at line 1 of
  the defaults file for a plain defaults file and for a frame with or without a `metadata` key of its own, and at line
  1 of the native project that a frame names; and, for `{author.0.email}` and `{approver.0.email}`, a key that exists
  below, at the line of `author.0` in the front matter and at `--meta`, the files that wrote the nearest key.
- `ProjectLoader_Load_Strict_PandocOnlyTemplateAndFilters_StayInfoAndUnknownKeyBecomesError`: the definition of the
  issue (a template, filters, a contents page with a depth, and numbered sections) loads with no error under strict mode
  from the command line and only notes (`PM0014`), while an unknown key in a definition with a template is an error
  under strict mode.
- `ProjectLoader_Load_MalformedStrictProject_AppliesStrictToItsDiagnostics` (finding ProjectLoader#2): a project file
  that cannot be used (an unknown key and no content) reports the unknown key as an error when the root says
  `strict: true` or the command line asks for it, as a warning without strict, and `Spec.Strict` says the same.
- `ProjectLoader_Load_WithinScope_RefusesFilesOutsideRoots`: a file outside a contained scope is an error that names it
  and the permitted file still loads.
- `ProjectLoader_Load_UnusableProjectFiles_ReportErrors`: a missing file, an empty file, a list, and a bad language each
  give errors and no exception.
- `ProjectLoader_Load_ThemeInputs_AreLayeredAndApplied`: the theme files of the project, then of the command line, then
  the overrides, applied to the typed theme without a diagnostic.
- `ProjectLoader_Load_ThemeSources_LayerAfterThemeFilesAndBelowTheProjectOverrides`: with a project theme file, a theme
  file of the overrides, two theme sources, and an `overrides` key in the project, the later source wins for a key they
  share, a key that only a file and an earlier source set comes from the source, a key only a file sets comes from the
  file, the `overrides` key of the project beats a source, and there is no diagnostic.
- `ProjectLoader_Load_ThemeSources_InvalidTheme_IsALoadError`: a source without a header and an empty source are
  `PM0012` errors that name them, so the project has errors and cannot be compiled; a good source still applies, its
  unknown key is a warning that names it, and strict mode makes that warning an error.
- `ProjectLoader_LoadFiles_ThemeSources_AreApplied`: a plain list of files takes a source whose font is in the base
  folder: no diagnostic, the font path names the base folder, and the family is loaded.
- `ProjectLoader_LoadFiles_ThemeSourceImage_IsResolvedAgainstTheBaseFolder`: the layer image of a source with a base
  folder is looked for there first (a file of the same name in the base folder of the scope is not used): the path in
  the theme tree names the base folder, there is no diagnostic, and the compiled project draws the image.
- `ProjectLoader_Load_ThemeSourceImage_IsResolvedOnTheResourcePathOfTheProject`: an image that the base folder does not
  hold is found on the `resource-path` of the project: the path in the theme tree names the resource folder, and the
  compiled project draws the image.
- `ProjectLoader_LoadFiles_ThemeSourceImage_RefusedByScope_IsReportedAndNotRead`: with a scope contained in the project
  folder and a source whose base folder is outside it, the project loads without an exception or an error, the
  compilation reports the image as `PM0019` naming the file, and nothing is drawn.
- `ProjectLoader_Load_ThemeSources_AreNotAttached`: a project that attaches its project files embeds the project file
  and its theme file, and the same names with and without a theme source that has no file.
- `ProjectLoader_Load_HostAndContentScopes_RootFileIsHostAndEverythingItNamesIsContent`
  (`PrintMark-ProjectLoader-HostAndContentScopes` and `-ContentScopeReads`): a native project and a Pandoc defaults file
  outside the content root load through the host scope; a project that names a Markdown file outside the root, and one
  that names a theme file outside it, are refused (the sentinel text is never read); one scope for both gives the same
  result as the older overload, and a confined scope alone refuses the project file.
- `ProjectLoader_Load_HostAndContentScopes_ValidatesArgumentsAndSharedBaseFolder`
  (`PrintMark-ProjectLoader-HostScopeArguments`): a null host scope, a null content scope, and a blank path are
  rejected, and two scopes with different base folders are an `ArgumentException` for `contentScope` that names the
  shared base folder.
- `ProjectLoader_Load_HostThemeSource_AssetsComeFromTheThemeFolderAndTheFilesAreAttached`
  (`PrintMark-ProjectLoader-HostThemeAssets` and `-HostFilesAttached`): a host theme source in the overrides has its
  font loaded and its layer image read from its own folder with a confined content scope, and the project file (a host
  input) and the theme file are embedded with names relative to the project; a theme whose font path leaves its folder
  is a PM0018 error of the load.
- `ProjectLoader_IsRootFile_OtherSpellingsOfTheRootFile_AreDecidedByIdentity`,
  `ProjectLoader_IsRootFile_LinkToTheRootFile_IsTheRootFile`, and
  `ProjectLoader_IsRootFile_ShortNameOfTheRootFile_IsTheRootFile` (`PrintMark-ProjectLoader-HostFilesAttached`): whether
  a project file is the root project file is decided by file identity. `.` and `..` segments, a doubled or trailing
  separator, another letter case (where the file system ignores case), a symbolic link, a hard link, a folder link or
  junction, and an 8.3 short name each name the root file; a different file of the same name, a missing file, a path
  with a NUL character, and no root path do not (the decision fails closed and the confined reader is used). The link
  and short-name scenarios are skipped where the machine cannot create them and fail where the run requires links
  (`FILESCOPE_REQUIRE_LINKS=1`).
- `ProjectLoader_Load_RootProjectFileWithDotSegments_IsEmbeddedThroughTheHostScope`
  (`PrintMark-ProjectLoader-HostFilesAttached`): a root project file outside the content root and spelled with `.` and
  `..` segments is embedded through the host scope.
- `ProjectLoader_Load_ConfigurationFiles_ListProjectAndThemeFilesWithTheirChains`: the root project file, the theme file
  of the project and the file it extends, and a host theme source and its chain (one file that both chains extend counts
  once) are listed in the order they were read; a project with no theme lists its project file only; a host theme that
  cannot be read is listed and a theme given as text is not.
- `ProjectLoader_Load_ReadLog_EveryKindOfFileTheLoadReads_IsRecorded` (`PrintMark-ProjectLoader-ReadLog`): for a project
  that reads each kind of file that the load reads (the project, the project that a defaults file imports, a theme, a
  file that a theme extends, a metadata file, an attachment, a Markdown file, a theme font), the log of the overrides
  contains the file and does not contain a file that nothing read;
  `ProjectLoader_Load_ReadLog_FailedProject_StillRecordsItsReads`: a project file that is not a map of keys is an error,
  and its file is in the log.
- `ProjectLoader_Load_OverridesFontAndImagePaths_AreResolvedAgainstProjectFolderAndResourcePath` (bug B8): the font and
  image paths of the `overrides` are found beside the project file first, then on the resource path, a path that is
  built from a field keeps the project folder; the paths are read from the merged theme tree of the project.
- `ProjectLoader_Load_Attachments_ReadFilesWithUniqueNames`: the project file, the theme file, and two extra files with
  names, media types, descriptions, and relationships; the names are relative to the project folder; a name used twice
  and a missing file are errors.
- `ProjectLoader_Load_AttachmentNames_DoNotDependOnWorkingFolder` and
  `ProjectLoader_Load_ExplicitAttachmentName_IsUsedAsWritten` (bug B4): the same project loaded through scopes with two
  different base folders gives the same names (relative to the project folder, only the file name for a file outside
  it), and a name written in the project is used as written with forward slashes.
- `ProjectLoader_Load_AttachmentReachedThroughParentFolder_NameDoesNotDependOnWorkingFolder` (bug B4, the rest): a
  project that attaches a file beside its folder (`../other/n.txt`), a file that leaves the folder and comes back below
  it (`../p/sub/back.txt`), and a file below it, loaded through scopes whose base folder is above the project, the
  parent of the project, and the project folder itself, gives the same names (`n.txt`, `sub/back.txt`, `deep.txt`) every
  time.
- `ProjectLoader_CompilePlainFiles_AttachedSourceNames_DoNotDependOnWorkingFolder` and
  `ProjectLoader_CompileProject_AttachmentsAndSources_GiveIdenticalBytesFromTwoWorkingFolders` (bug B4): the embedded
  sources of a build without a project are named relative to the common folder of the inputs, and a project compiled
  from two working folders gives the same names and the same PDF bytes.
- `ProjectLoader_Load_OutputNameWithThemeConstant_ExpandsSanitizedAndOverridesWin`: an output name with `{theme.name}`
  takes the constant from the theme file, a constant of the overrides of the project wins over the file, a constant that
  holds a slash or another character that a file name cannot hold is cleaned like any field value, and a metadata map
  named `theme` changes nothing (it is reported as a warning).
- `ProjectLoader_Load_OutputNameWithConditionalGroup_WritesOrOmitsTheGroup`
  (`PrintMark-ProjectLoader-OutputNameConditionalGroups`): the output name `{title}{?-r{docrev}}.pdf` becomes
  `T-rB-1.pdf` for a revision `B/1` (the slash cleaned, the hyphen kept) and `T.pdf` without a revision, with no
  diagnostic in either case.

#### Typed files

The tests are in `Project/ProjectLoaderTypedFilesTests.cs`; they write files to a scratch folder and load them through a
trusted scope, and through a scope that confines file access for the refusal.

- `ProjectLoader_Load_FilesByExtension_AreListingsFiguresAndMarkdown` (`PrintMark-ProjectLoader-TypedFiles`): seven
  files (Markdown, C#, a log, a Mermaid diagram, `.txt`, an unknown extension, and VHDL) load in the order written with
  no diagnostic; the code is normalized to line feeds without trailing blank lines (the original text is kept), the log
  has no language, VHDL has its language, the diagram has no text and a picture whose path is the file name, and the
  Markdown files, including `.txt` and the unknown extension, are Markdown.
- `ProjectLoader_Load_EntryOptions_ReachTheContent`: `language`, `lines` (a choice of lines that gives the first line
  chosen), caption, label, line numbers, highlighted lines, `start` (which also turns the numbers on), and for a figure
  the width, the alternative text, the caption, and the label reach the content, a `dpi` is kept for a PDF, and code
  of an extension with no language is plain.
- `ProjectLoader_Load_AsOverridesTheTypeOfTheExtension`: a `.cs` file as Markdown, and a `.txt` file as code and as
  text.
- `ProjectLoader_Load_PatternEntry_TypesEachMatchAndKeepsTheOptions`: a pattern gives each file its own type, the
  options of the entry go to the code file and not to the Markdown match, and the files keep the order of the entries.
- `ProjectLoader_Load_PandocInputsAndFileLists_AreAlwaysMarkdown`: the inputs of a defaults file, with and without a
  frame, and the files of `LoadFiles` are Markdown whatever the extension, and a file that the frame lists itself is
  typed.
- `ProjectLoader_Load_SameFileTwice_IsReportedOnce`: a file listed twice, under two spellings and as two types, is one
  `PM0012` error, and is read once.
- `ProjectLoader_Load_MissingTypedFile_IsAnErrorAtTheEntry` (`PrintMark-ProjectLoader-TypedFileProblems`): a missing
  code file, text file, and picture are errors at the file and line of their entries, a missing Markdown file is still
  reported against the file, and only the file that exists is an input.
- `ProjectLoader_Load_TypedFileOutsideTheRoots_IsRefusedAtTheEntry`: a code file beside the folder of a project is
  refused by a scope that confines file access, as an error at the entry that names the refusal, and its text is in no
  source.
- `ProjectLoader_Load_LinesOutOfRange_IsAWarningAtTheEntryAndAnErrorWhenStrict`: a range that runs past the end is cut
  (and the first line is the first that exists), a range that chooses no line and a range that runs backwards show the
  whole file, each is one warning at the line of the entry, and the three are errors in a strict project.

#### Cancellation (`Project/ProjectLoaderCancellationTests.cs`)

The tests call the loader directly with a token. A token that is cancelled up front is the trigger for the entry check;
the check between the stages is provoked with the resolver of a theme source (`CancelOnOpenResolver`), which cancels the
token when the loader asks for the image that the theme draws on every page, so the cancel happens inside the load and
no timer is needed.

- `ProjectLoader_Load_CancelledBeforeTheLoad_ThrowsWhereALiveTokenLoads` (`PrintMark-ProjectLoader-Cancellation-Token`,
  `-BeforeRead`): `Load`, `Load` with two scopes, and `LoadFiles` throw an `OperationCanceledException` for a cancelled
  token, and return a project for a live one over the same files (so the cancelled call is not merely a failing load).
- `ProjectLoader_Load_CancelledByTheThemeStage_Throws` (`-Token`, `-NotADiagnostic`, `-BetweenStages`; for a project
  file and for a list of files): the resolver of the theme cancels the token when the image of the page layer is asked
  for, and the load ends with the cancellation, not with a project that has a diagnostic about the image.
- `ProjectLoader_Load_CancelledByTheFontStage_Throws` (`-NotADiagnostic`, `-BetweenStages`; for a project file and for a
  list of files): the theme has a font and no image, and the resolver of the theme cancels the token when the font file
  is asked for; the file is the last that the load reads, so the load ends with the cancellation only because the checks
  after the fonts stop it.
- `ProjectLoader_Load_CancelledAtThePartCheck_ReadsNoFileOfTheNextPart`
  (`PrintMark-ProjectLoader-Cancellation-AtParts`): a project of three parts of one file each; the token is live when
  the call starts, and an internal seam (the `checkpoint` parameter of `Load`, a `null` in every real call) cancels it
  when the check before the second part is reached. A load with no cancellation reaches the part check and the file
  check once for each part, in turn; the cancelled one reaches the part check, the file check of the first part, and the
  part check of the second, and stops there: no file of the second part is read, and nothing else is reached, so only
  the part check can have stopped it.
- `ProjectLoader_Load_CancelledAtTheFileCheck_ReadsNoFurtherFile` (`PrintMark-ProjectLoader-Cancellation-AtFiles`; for a
  project file and for a list of files): one part of three files; the seam cancels the live token when the check before
  the second file is reached. A load with no cancellation reaches the file check three times; the cancelled one reaches
  the part check and the file check twice and stops, so the third file is not read and only the file check can have
  stopped it.
- `ProjectLoader_Load_CancelledAtTheParserCheckOfTheMetadata_ParsesNoFurtherFile`
  (`PrintMark-ProjectLoader-Cancellation-Metadata`; for a project file and for a list of files): one part of three
  files, which the load reads before it layers the metadata; the seam cancels the live token when the parser, which the
  metadata stage runs over the front matter, reaches its check for the second file. A load with no cancellation reaches
  the parser check three times; the cancelled one reaches it twice, throws, and the log ends with it, so the third file
  is never parsed. A loader that did not give the token to the parser would see the seam, but the token it gave would
  never be cancelled, so the load would parse all three files and the test would fail.

The seam is the only trigger that can land between two files or two parts: the files are read through a FileScope scope,
which offers no hook that could cancel the token between two reads without a timer. Without the check, the seam is never
reached at the named point, the token stays live, and the tests fail.

#### Severity overrides

- `ProjectLoader_Load_UnknownKey_IsAWarningAndAnErrorWhenStrict` (`PrintMark-ProjectLoader-SeverityOverrides`): the
  baseline of the scenarios below: an unknown key is a warning, and an error in a strict project.
- `ProjectLoader_Load_SeverityOverride_LowersWhatStrictRaised` (`PrintMark-ProjectLoader-SeverityOverrides`): a strict
  project keeps the unknown key a warning when the overrides of the host name the code, has no errors, and compiles with
  a successful result; the `severity` key of the file cannot do that (the key stays an error, the project has errors,
  and one `PM0057` note is made).
- `ProjectLoader_Load_SeverityOverride_InfoInAStrictProject_OtherCodesFollowStrict`
  (`PrintMark-ProjectLoader-SeverityOverrides`): the named code is information while another `PM0012` warning of the
  same load (a pattern with no file) is an error as strict mode makes it.
- `ProjectLoader_Load_SeverityOverride_RaisesAWarningToAnError_ProjectIsNotCompiled`
  (`PrintMark-ProjectLoader-SeverityOverrides`): a project that is not strict has errors when the host or the file
  raises the unknown key to an error, and compiling it throws `InvalidOperationException`.
- `ProjectLoader_Load_SeverityOverride_HostOverridesWinOverTheProjectFile`
  (`PrintMark-ProjectLoader-SeverityOverrides`): the file raises one code and tries to lower another, the host lowers
  the first: the host wins for the first, the second stays the warning that it is (with one `PM0057` note), and the
  project has no errors.
- `ProjectLoader_Load_SeverityOverride_ErrorOfTheLoadIsNeverLowered` (`PrintMark-ProjectLoader-SeverityOverrides`; two
  rows): with `PM0012` set to warning and to info, a missing input file stays an error and the project is not compiled,
  while the `PM0012` warning for a pattern that matches nothing has the asked level.
- `ProjectLoader_Load_SeverityOverride_UnusableFile_KeepsItsErrors` (`PrintMark-ProjectLoader-SeverityOverrides`): a
  file that is not a map keeps its errors with `PM0012` set to info.
- `ProjectLoader_Load_SeverityKey_UnknownCode_IsAWarningAndAnErrorWhenStrict` and
  `ProjectLoader_Load_SeverityKey_BadLevel_IsAnError` (`PrintMark-ProjectLoader-SeverityOverrides`): a code that this
  version does not define is one warning, an error in a strict project, and a warning again when the host sets `PM0012`;
  a level that is not a word is an error.
- `ProjectLoader_Load_SeverityKey_InPandocFrameAndSharedProject_IsApplied` and
  `ProjectLoader_LoadFiles_SeverityOverride_IsApplied` (`PrintMark-ProjectLoader-SeverityOverrides`): the key of an
  inline frame and of the shared project that a frame names raises an unknown key to an error, the host lowers it again;
  a list of Markdown files takes the overrides of the host and still keeps the error of a missing file.
- `ProjectLoader_Load_ProjectFileLowering_WithoutStrict_IsRefusedAndReported`
  (`PrintMark-ProjectLoader-SeverityOverrides`, in `ProjectLoaderSeverityFloorTests.cs`): without any strict mode the
  `severity` key of the file cannot lower the unknown key to information; it stays a warning, the project has no
  errors, and one information `PM0057` at `printmark.yaml` says `sets PM0013 to info, but it stays warning`.
- `ProjectLoader_Load_ProjectFileLowering_UnderHostStrict_IsRefusedAndReported`
  (`PrintMark-ProjectLoader-SeverityOverrides`; two rows, `info` and `warning`): with `ProjectOverrides.Strict` the
  unknown key stays an error, the project has errors and compiling it throws, and one information `PM0057` at
  `printmark.yaml` says `sets PM0013 to <level>, but it stays error`.
- `ProjectLoader_Load_ProjectFileLowering_UnderProjectStrict_IsRefusedAndReported`: a project that is strict by its own
  `strict: true` is not let off either; the unknown key stays an error and one note is made.
- `ProjectLoader_Load_ProjectFileRaising_IsAllowedWithAndWithoutStrict`: the file raises a code under the strict mode
  of the host, raises with `strict: true` in the file next to a map, and raises a warning of the load to an error
  without strict mode, with no `PM0057` note.
- `ProjectLoader_Load_HostOverride_MayLowerAndWinsOverTheFile` (five rows, with and without the host's strict mode):
  the host's own override lowers the code to information or warning whatever the file says (error or info), with no
  note and no errors.
- `ProjectLoader_Load_ProjectFileLowering_ErrorOfTheLoad_IsRefusedAndReported` (two rows, with and without the host's
  strict mode) and `ProjectLoader_Load_HostOverride_ErrorOfTheLoad_IsNeverLowered`: a missing file stays an error when
  the file lowers `PM0012` and one note says so (for the most serious level of the code); the warning of the same code
  also keeps its level (a warning, an error under strict mode); a host override lowers the warning and leaves the
  error, with no note.
- `ProjectLoader_Load_RefusalNote_FollowsAHostOverrideOfItsOwnCode`: a host that sets `PM0057` to warning gets a
  warning.
- `ProjectLoader_Load_ProjectFileLowering_InPandocFrameAndSharedProject_IsRefused`: the same file lowering in an
  inline frame and in the shared project that a frame names stays a warning without the host's strict mode and an error
  with it (one note each), and is lowered when the host names the code, with and without its strict mode.
- `PrintMarkProject_Load_MarkdownFileThatIsNotUtf8_IsAWarningAndAnErrorWhenStrict`,
  `PrintMarkProject_Load_TypedFileThatIsNotUtf8_IsReportedAtItsEntry`, and
  `PrintMarkProject_Load_YamlFileThatIsNotUtf8_IsReported` (`PrintMark-ProjectLoader-TextInputs`, in
  `PrintMarkCompilerTextEncodingTests.cs`): a Markdown file of the issue is a `PM0055` warning at its file and line 2,
  and an error in a strict project (the project has errors); a text file with a NUL byte is reported at its entry in the
  project file with the file named; a metadata file, a theme file, and the project file with an invalid byte are each a
  warning that names the kind of file and line 1. Every kind of text that the loader reads goes through `ReadText` and
  the decoder.
