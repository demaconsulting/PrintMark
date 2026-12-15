### ProjectLoader Verification

This document describes the unit-level verification strategy for the `ProjectLoader` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/ProjectLoaderTests.cs` that write the files of a project to a scratch
folder of the FileScope package (`ScratchDirectory`) and call it through the public `PrintMarkProject.Load` (and
`LoadFiles`), asserting on the loaded project and its diagnostics; the sanitizer is called directly. The units that the
loader uses (reader, project file, Pandoc import, metadata, theme layers) are documented dependencies and are used for
real; the file scope is real, with a contained scope for the refusal scenario. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner. The tests create and delete their files in a scratch folder below the
temporary folder of the machine.

#### Acceptance Criteria

All scenarios pass on every target framework. A file in the wrong order, a metadata value from the wrong level, an
output path that is unsafe, a refusal that throws, a strict project that has no errors, a lax project that has errors,
or a missing diagnostic is a failure.

#### Test Scenarios

- `ProjectLoader_Load_NativeProject_ExpandsEachEntryInPlaceKeepingOrder`: `z.md`, a pattern, and `a.md` load in that
  order, not in sorted order, with the pattern's matches in ordinal order.
- `ProjectLoader_Load_PandocDefaults_PathsAreWorkingFolderRelative`: a defaults file in a subfolder is detected, its
  paths are relative to the working folder, its title file is read, and the template gets a warning.
- `ProjectLoader_Load_MissingFiles_ReportsWarningForPatternAndErrorForLiteral`: a pattern without match is a warning; a
  missing literal file and a missing metadata file are errors.
- `ProjectLoader_Load_RepeatedAndEachFile_ReportRepeatAndMakeOnePartPerFile`: a file that is listed twice is an error
  and is read once; each-file gives one part per file with the settings, and only the first restarts the run.
- `ProjectLoader_Load_MetadataLevels_HigherLevelWinsAndMapsMerge`: the four levels with maps that merge and lists that
  replace, a command-line value by dotted path reaching into a list, and the title option over `--meta title`.
- `ProjectLoader_Load_FrontMatterOnly_LaterFileWinsAndOriginIsKept` and
  `ProjectLoader_Load_BrokenFrontMatter_IsWarningWithFileLine`: a later file wins, the origin of a value is its file,
  and a broken block is a warning at its line in the file.
- `ProjectLoader_Load_OutputTemplate_ExpandsAndSanitizesFieldValues`,
  `ProjectLoader_SanitizeFileNamePart_Value_IsHarmless`, `ProjectLoader_Load_BadOutput_IsError`,
  `ProjectLoader_Load_OutputWithoutTitle_FallsBackToFirstHeadingAndReportsMissingField`, and
  `ProjectLoader_Load_OutputOverride_IsUsedLiterally`: hostile field values, reserved names, rooted and parent paths, a
  late field, an output that is an input, the title fallback and the note for a missing field, and the literal
  command-line path.
- `ProjectLoader_Load_Strict_WarningsBecomeErrorsButInfoStays`: a lax project loads with a warning and a note; from the
  file or the command line, strict mode makes it have errors and leaves no note.
- `ProjectLoader_Load_WithinScope_RefusesFilesOutsideRoots`: a file outside a contained scope is an error that names it
  and the permitted file still loads.
- `ProjectLoader_Load_UnusableProjectFiles_ReportErrors`: a missing file, an empty file, a list, and a bad language each
  give errors and no exception.
- `ProjectLoader_Load_ThemeInputs_AreLayeredAndApplied`: the theme files of the project, then of the command line, then
  the overrides, applied to the typed theme without a diagnostic.
- `ProjectLoader_Load_Attachments_ReadFilesWithUniqueNames`: the project file, the theme file, and two extra files with
  names, media types, descriptions, and relationships; a name used twice and a missing file are errors.
