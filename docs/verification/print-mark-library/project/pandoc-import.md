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
  import without an error or warning and with exactly the expected information for the template and the steering keys,
  the complete
  input and resource-path sequences as written in the definition, the heading numbers, and the table of contents part
  before the body.
- `PandocImport_Parse_AllMappedKeys_ProduceTheCompleteModel`: a defaults file with every mapped key (several inputs,
  metadata files, and resource paths, `${.}`, variables and metadata, a table of contents with depth, and
  number-sections) gives every entry in order, the metadata, the heading numbers, the folder, and no diagnostic.
- `PandocImport_Parse_Paths_AreWorkingFolderRelativeWithFileFolderToken`: relative paths stay relative to the working
  folder and `${.}` is the folder of the defaults file.
- `PandocImport_Parse_VariablesAndMetadata_MetadataWins`: variables sit below metadata and a metadata value wins.
- `PandocImport_Parse_TocAliases_AreEachValidatedAndOnePartResults`: `table-of-contents` and `toc` are each checked
  whichever order they are written in (a bad value is an error even when the other key is true, and no model results),
  and one table of contents part results when either is true.
- `PandocImport_Parse_PandocOnlyKeys_AreIgnoredNotUnknown`: citation, include, and PDF-engine keys are ignored with an
  Info (`PM0014`), a key that is not on any list is still an unknown key (`PM0013`).
- `PandocImport_Parse_TemplateFiltersAndOtherPandocOnlyKeys_AreInfoOnly`: the definition of the issue (a template, a
  filter, a contents page with a depth, and numbered sections) imports with Info diagnostics only, and so does a
  definition with the template, filters, `lua-filter`, `css`, the PDF engine and its options, the three include keys,
  `standalone`, `embed-resources`, and a `variables` map (eleven notes, no warning).
- `PandocImport_Parse_UnknownNonPandocKey_StaysAWarning`: a key that no Pandoc schema has is still the warning
  `PM0013`, next to the note for the template.
- `PandocImport_Parse_Diagnostics_NameTheLineOfTheirKey`: the exact line of an ignored key, the template (an Info), an
  unknown key, and the error for defaults without input files.
- `PandocImport_Parse_IgnoredUnknownAndMissingKeys_AreReported`: an Info for a steering key, a warning with a suggestion
  for a mistyped key, no part for `toc: false`, and an error for defaults without input files.
- `PandocImport_Parse_TableOfContentsAndDepth_MakeTocPartBeforeBody` and `PandocImport_Parse_TocForms_AreHandled` (both
  in `Project/TocPartTests.cs`): the table of contents part before the body with its depth, `toc: true` like
  `table-of-contents`, `false` adding none, and a bad depth.

The title file of a documentation set, which is read as front matter metadata through the file scope, is not a scenario
of this unit: it is verified by `ProjectLoader_Load_DocumentationTitleText_ProvidesFrontMatterMetadata` in
`Project/ProjectLoaderTests.cs`, which belongs to the ProjectLoader unit.
