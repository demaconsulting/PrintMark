### ProjectFile Verification

This document describes the unit-level verification strategy for the `ProjectFile` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/ProjectFileTests.cs` and `Project/TocPartTests.cs` that read YAML text
with `YamlReader` and call `ProjectFile.Parse` (and `ProjectPaths` directly), asserting on the model and on the
diagnostics. The reader is a documented dependency and is used for real; nothing is mocked, and no file is read, because
the unit only binds a tree and resolves paths.

#### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

#### Acceptance Criteria

All scenarios pass on every target framework. A key that does not reach the model, a path that resolves differently, a
mistake that is accepted, a valid file that is refused, or a diagnostic with the wrong severity or line is a failure.

#### Test Scenarios

- `ProjectFile_Parse_CompleteFile_BindsAllKeysAndResolvesPaths`: a project that uses most keys gives the folder, output,
  language, metadata files (including one with the file folder token), theme files, resource path, heading numbers,
  strictness, overrides, inline metadata, and a part with paths resolved against the project folder.
- `ProjectFile_Paths_Resolve_RelativeTokenAndEmpty`: parent segments are normalized, the file folder token and a root
  folder, an empty text is refused, and the helpers for the folder of a path and for patterns.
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
- `ProjectFile_Parse_PdfALevel_ReadsLevelsAndRejectsOthers`: the four levels, no level when absent, and an error
  otherwise.
- `ProjectFile_Parse_Attachments_ReadSwitchesRelationshipAndFiles`: the switches, the default relationship, and the
  extra files as a path or as a map, and the errors for a missing path, a bad relationship, and an unknown key.
- `ProjectFile_Parse_UnknownKey_WarnsWithSuggestion`: an unknown key warns at its line with the nearest key, and an `x-`
  key does not.
- `ProjectFile_Parse_Mistakes_AreErrors`: a wrong version, no content, files and parts together, a repeated part id, a
  value that is not true or false, a content part without files, an unknown kind, and a bad page-run style.
