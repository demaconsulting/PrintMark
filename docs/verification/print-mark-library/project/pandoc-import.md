### PandocImport Verification

This document describes the unit-level verification strategy for the `PandocImport` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/PandocImportTests.cs` and `Project/TocPartTests.cs` that read YAML text
with `YamlReader` and call `PandocImport.Parse`, asserting on the model and the diagnostics, and by a scenario that
imports the frozen `definition.yaml` files of the documentation sets (copied to `Fixtures/PandocDocs`) with the expected
diagnostics. The reader is a documented dependency and is used for real; nothing is mocked, and the unit reads no file.

#### Test Environment

No setup beyond the standard test runner. The fixtures are copied to the output folder of the test project.

#### Acceptance Criteria

All scenarios pass on every target framework. A mapped key that does not reach the model, a path resolved against the
wrong folder, a key that is not reported, a report with the wrong severity, or a definition that has an error is a
failure.

#### Test Scenarios

- `PandocImport_Parse_DocumentationDefinition_ImportsWithExpectedDiagnostics`: the definitions of the documentation sets
  import without an error and with exactly the expected template warning and the steering-key information.
- `PandocImport_TitleText_DocumentationSet_ProvidesFrontMatterMetadata`: the title file of a documentation set is read
  as metadata.
- `PandocImport_Parse_Paths_AreWorkingFolderRelativeWithFileFolderToken`: relative paths stay relative to the working
  folder and `${.}` is the folder of the defaults file.
- `PandocImport_Parse_VariablesAndMetadata_MetadataWins`: variables sit below metadata and a metadata value wins.
- `PandocImport_Parse_IgnoredUnknownAndMissingKeys_AreReported`: an Info for a steering key, a warning with a suggestion
  for a mistyped key, no part for `toc: false`, and an error for defaults without input files.
- `PandocImport_Parse_TableOfContentsAndDepth_MakeTocPartBeforeBody` and `PandocImport_Parse_TocForms_AreHandled`: the
  table of contents part before the body with its depth, `toc: true` like `table-of-contents`, `false` adding none, and
  a bad depth.
