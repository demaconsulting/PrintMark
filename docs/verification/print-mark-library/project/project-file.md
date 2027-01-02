### ProjectFile Verification

This document describes the unit-level verification strategy for the `ProjectFile` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/ProjectFileTests.cs`, `Project/TocPartTests.cs`, and
`Project/ProjectFileTypedEntryTests.cs` that read YAML text
with `YamlReader` and call `ProjectFile.Parse` (and `ProjectPaths` directly), asserting on the model and on the
diagnostics. The reader is a documented dependency and is used for real; nothing is mocked, and no file is read, because
the unit only binds a tree and resolves paths.

#### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

#### Acceptance Criteria

All scenarios pass on every target framework. A key that does not reach the model, a path that resolves differently, a
mistake that is accepted (a project without content, an empty part identifier, an unsafe attachment name), a valid file
that is refused, or a diagnostic with the wrong severity or line is a failure.

#### Test Scenarios

- `ProjectFile_Parse_CompleteFile_BindsAllKeysAndResolvesPaths`: a project that uses most keys gives the folder, output,
  language, metadata files (including one with the file folder token), theme files, resource path, heading numbers,
  strictness, overrides, inline metadata, and a part with paths resolved against the project folder.
- `ProjectFile_Paths_Resolve_RelativeTokenAndEmpty`: parent segments are normalized, the file folder token and a root
  folder, an empty text is refused, and the helpers for the folder of a path and for patterns.
- `ProjectFile_Paths_Resolve_RootedPathIsKeptAndMalformedIsRefused`: a rooted path is kept as written for the scope to
  judge, and a path with a NUL character is refused as a problem of the file, not thrown.
- `ProjectFile_Parse_FilesShorthand_MakesOneBodyPart`: the top-level list is one part named body with the implicit main
  run.
- `ProjectFile_Parse_CoverAndTocParts_AreKeptWithoutDiagnostics`: page runs (style, start, blanks), the side of the
  first page, and cover, table of contents, and chapter parts with their settings.
- `ProjectFile_Parse_UndefinedRun_IsError`: a part that joins an undefined run is an error that lists the runs.
- `ProjectFile_Parse_GeneratedParts_ReadKindsAndKeys`: the generated kinds with their keys and no diagnostic.
- `ProjectFile_Parse_KeyInvalidForKind_IsErrorNamingKind` and `ProjectFile_Parse_KeyNotValidForKind_IsError`: a key of
  another kind is an error that names the kind.
- `ProjectFile_Parse_TopLevelToc_SuppliesDefaults`, `ProjectFile_Parse_TocDepthOutOfRange_IsError`, and
  `ProjectFile_Parse_TopLevelTocBadKeys_AreReported`: the defaults of the tables of contents, the part that wins, a
  depth out of range, and an unknown key.
- `ProjectFile_Parse_LinkBaseUrl_IsReadAndValidated`: an absolute web address is accepted with its root folder, a
  relative text is an error.
- `ProjectFile_Parse_DocumentWideLinks_IsReadAndDefaultsOn` (`PrintMark-ProjectFile-DocumentWideLinks`):
  `document-wide-links` is on when absent or true, off when false, and a value that is not a switch is an error that
  names the key.
- `ProjectFile_Parse_PdfALevel_ReadsLevelsAndRejectsOthers`: the four levels, no level when absent, and an error
  otherwise.
- `ProjectFile_Parse_Attachments_ReadSwitchesRelationshipAndFiles`: the switches, the default relationship, and the
  extra files as a path or as a map, and the errors for a missing path, a bad relationship, and an unknown key.
- `ProjectFile_Parse_UnknownKey_WarnsWithSuggestion`: an unknown key warns at its line with the nearest key, and an `x-`
  key does not.
- `ProjectFile_Parse_Mistakes_AreErrors`: a wrong version, no content, files and parts together, a repeated part id, a
  value that is not true or false, a content part without files, an unknown kind, and a bad page-run style; no model
  results from any of them.
- `ProjectFile_Parse_NoUsableContent_IsErrorWithDiagnostic`: an empty `files` list, an empty `parts` list, and parts
  that are all generated or template-only each give no model and one PM0012 error with a line that says the project has
  no content (finding ProjectFile#1); `ProjectFile_Parse_OneContentPartAmongGeneratedParts_IsAccepted`: one content part
  among generated parts is enough, in any order, with no diagnostic.
- `ProjectFile_Parse_EmptyOrRepeatedPartId_IsError` and `ProjectFile_Parse_MissingPartId_IsNamedByPosition`: an empty or
  white-space `id` is an error at its own line, a repeated one is an error, and a missing one is named `part-{n}` by
  its position (finding ProjectFile#3).
- `ProjectFile_Parse_InvalidAttachmentName_IsErrorWithLine` and `ProjectFile_Parse_RelativeAttachmentName_IsAccepted`:
  a rooted, drive-relative, parent, empty-part, or colon or control-character name is a PM0012 error at the line of the
  name when the file is read, with no model; a relative name is kept as written (finding ProjectFile#2).
- `AttachmentFile_IsValidMediaType_*` and `AttachmentFile_NormalizeMediaType_WritesLowerCase`
  (`PrintMark-ProjectFile-AttachmentMediaType`, in `AttachmentFileMediaTypeTests.cs`): the usual types
  (`application/json`, `application/vnd.api+json`, `image/svg+xml`, `text/plain`, and a type in capitals) are valid;
  empty and white space text, a text without a slash, with more than one slash, with an empty part, with parameters,
  with white space inside or at an end, with a non-ASCII or control character, a part that starts with a symbol, and a
  part of 128 characters are not; 127 characters are; null is a mistake of the program; the type is written in lower
  case.
- `ProjectFile_Parse_HeadingNumbersAndTocDefaults_AreBoundAndRangeChecked`: the heading numbers and their depth, the
  default depth and title of the contents and the part that overrides them, and the refusals of a heading depth of 0,
  a contents depth of 7, and a quoted heading depth, each with the message "whole number from 1 to 6" (finding
  ProjectFile#4).
- `ProjectFile_Parse_PageRunsAndLayout_BindEverySettingAndCheckBoundaries`: every setting of a page run (style, start,
  blanks, prefix), the implicit main run, the boundaries of the first number (1 and 100000 accepted, 0 and 100001
  refused), and the two sides of the layout key with an error for another value (finding ProjectFile#4).
- `ProjectFile_Parse_ContentPartSettings_AreBoundWithDefaults`: every setting of a content part (template, first
  template, start, run, restart, each-file, numbered) and the defaults when they are absent.
- `ProjectFile_Parse_QuotedNumber_IsRefusedWhereANumberIsNeeded`: a plain number is read, a quoted one is text and is
  refused where a whole number is needed.
- `ProjectFile_Parse_PartTocKey_ReadsContentSignatoriesAndRevisions` (in `Project/TocPartTests.cs`): `toc: false` on a
  content, signatories, and revisions part is read as not in the contents, `toc: true` and no key as in it.
- `ProjectFile_Parse_PartTocKey_OnOtherKinds_IsError` (in `Project/TocPartTests.cs`): `toc` on a table of contents, a
  list of figures, a list of tables, a cover, and a back cover is one error that names the kind with the line, and a
  value of `0` is an error at its line that says the value must be true or false.
- `PandocFrame_InputFilesToken_ReplacedByInputFiles`, `PandocFrame_NoPartsInFrame_ImplicitBody`, and
  `PandocFrame_TokenInNativeProject_Error` (in `Project/PandocFrameTests.cs`): `${input-files}` is kept as an entry in
  the frame mode and a map without `files` and `parts` gets one body part with it; in a native project it is an error
  that names the `x-printmark` frame.

#### Comments of the Source

The XML documentation of `DocumentSpec` and `ProjectFile` states what the code does now: the page runs and the layout
are used by the compiler, and every kind of part, not only the content kind, is laid out and rendered (finding
ProjectFile#5). This is checked by review of the source comments, as no test can observe a comment.

#### Revisions show-empty key

- `ProjectFile_Parse_RevisionsShowEmpty_IsReadAndDefaultsToTrue` (`PrintMark-ProjectFile-RevisionsShowEmpty`):
  `show-empty: false` and `show-empty: true` on revisions parts are read as written with no diagnostic (the key was an
  unknown key, `PM0013`, before), a revisions part without the key and a signatories part hold true.
- `ProjectFile_Parse_RevisionsShowEmpty_BadValueOrOtherKind_IsErrorWithLine`
  (`PrintMark-ProjectFile-RevisionsShowEmpty`): `maybe`, a quoted `"false"`, and `0` are one `PM0012` error at the line
  of the value, and the key on a content, signatories, cover, or contents part is the one `PM0012` error that names the
  kind; there is no `PM0013`, and no project results.

#### Appendix key

- `ProjectFile_Parse_AppendixKey_IsReadForContentParts` (`PrintMark-ProjectFile-PartAppendix`, in
  `Project/ProjectFileAppendixTests.cs`): `appendix: true` is read on a content part, a part without the key and a part
  with `appendix: false` are not appendices, and nothing is reported.
- `ProjectFile_Parse_AppendixKey_WrongValueAndWrongKind_AreReported` (`PrintMark-ProjectFile-PartAppendix`): a value of
  `maybe` is reported with the key, the key on a cover is the error that names the kind, and neither gives a project.

#### Typed entries

The tests are in `Project/ProjectFileTypedEntryTests.cs` and use only in-memory text, like the others.

- `FileKinds_Of_Extension_GivesTheTypeOfTheMap` (`PrintMark-ProjectFile-TypedEntries`): 34 paths give the type of the
  map of the issue: the code extensions (including the data files `.json`, `.yaml`, and `.xml`, and a path in capitals
  with a folder), `.log` and `.out` as text, the pictures that CanvasNet draws (including `.vl.json`, which is a figure
  and not code), and `.md`, `.markdown`, `.txt`, `title.txt`, an unknown extension, no extension, and `.yml` as
  Markdown.
- `FileKinds_LanguageOf_Extension_GivesTheLanguage`: the language of `.cs`, `.h`, `.hpp`, `.vhd`, `.sh`, and `.json`,
  and none for `.log` and `.md`.
- `ProjectFile_Parse_TypedEntries_AreReadWithTheirOptionsAndLines`: a list of seven entries (plain, text with caption
  and label, code with `as`, `language`, `lines`, `line-numbers`, `highlight`, and `start`, a figure with caption,
  label, width, and alt, a page with `dpi`, and Markdown with `as`) gives the paths in order and an entry for each with
  its options and the file and line where it is written, with no diagnostic.
- `ProjectFile_Parse_TypedEntriesInParts_AreReadAndPatternsKeepTheirOptions`: an entry of a part of the `parts` list is
  read the same way, and the options of a pattern entry are kept under the pattern.
- `ProjectFile_Parse_MarkdownMapEntryAndInputFilesToken_AreHandled`: a Markdown map entry with no options reports
  nothing, and the input-files token as the path of a map entry is the error of a native project.
- `ProjectFile_Parse_MistakesInATypedEntry_AreErrorsAtTheLine` (`PrintMark-ProjectFile-TypedEntryProblems`): an unknown
  `as`, an `as` that is a list, a map with no `path`, an entry that is a list, a number for `line-numbers`, a word for
  `start`, and a list for `path` are each a `PM0012` error at the file and line of the value, and no project results.
- `ProjectFile_Parse_UnusableValue_IsAWarningAtTheLineAndIsIgnored`: a `lines` that runs backwards, a `highlight` that
  is a word, an unknown `language`, a label with the prefix of another type (both ways), a `width` that is no length, a
  `dpi` out of range, and a `dpi` on a PNG are each one `PM0012` warning at the line, whose text names the effect, and
  the model is given with the option left out.
- `ProjectFile_Parse_OptionOfAnotherType_IsAWarningNamingWhatTheTypeTakes`: `width` on code, `language` on text, `lines`
  on a figure, and `caption` on Markdown are warnings that name what the type takes, and an entry that is a pattern with
  no `as` is not checked.
- `ProjectFile_Parse_UnknownKeyOfAnEntry_IsPM0013WithASuggestion`: `captions` is `PM0013` with "Did you mean 'caption'?"
  at its line, and a key that starts with `x-` is not reported.
- `ProjectFile_Parse_SeverityKey_IsReadByCode` (`PrintMark-ProjectFile-SeverityKey`): three codes with the three words
  are read into the map by code with no diagnostic (the key is a known key), and a file without the key has an empty
  map.
- `ProjectFile_Parse_SeverityKey_QuotedLevelAndRetiredCodeAreAccepted` (`PrintMark-ProjectFile-SeverityKey`): a quoted
  level is text and is read, and the retired `PM0008` is a defined code.
- `ProjectFile_Parse_SeverityKey_UnknownButWellFormedCode_IsAWarningAndIgnored` (`PrintMark-ProjectFile-SeverityKey`):
  `PM9999` is one `PM0012` warning at the line of the value, it is named in the message, it is not in the map, and the
  other entry is kept.
- `ProjectFile_Parse_SeverityKey_BadShape_IsAnError` (`PrintMark-ProjectFile-SeverityKey`; eight rows): a lower-case
  code, a short code, a level with a capital or another word, a list or a map for a level, and a list or a text for the
  key are each one `PM0012` error whose message names the problem, and no project results.
