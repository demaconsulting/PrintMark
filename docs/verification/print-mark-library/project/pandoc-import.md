### PandocImport Verification

This document describes the unit-level verification strategy for the `PandocImport` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/PandocImportTests.cs`, `Project/PandocFrameTests.cs`, and
`Project/TocPartTests.cs` that read YAML text with `YamlReader` and call `PandocImport.Parse`, asserting on the model
and the diagnostics, and by a scenario that
imports the frozen `definition.yaml` files of the documentation sets (copied to `Fixtures/PandocDocs`) with the expected
diagnostics. The reader is a documented dependency and is used for real; nothing is mocked, and the unit reads no file
(the frame scenarios that name a project file load it through the scope, in the ProjectLoader unit's path).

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

- `PandocImport_Parse_BaseDefaultsFile_ResolvesInputsMetadataFilesAndResourcePath`,
  `PandocImport_Parse_BaseWorking_IsTheDefault`, `PandocImport_Parse_BaseInvalidValue_Error`,
  `PandocImport_Parse_HostOverrideBeatsTheKey`, and `PandocImport_Parse_DollarDot_StillWorksWithEitherBase`: the base
  `defaults-file` resolves the three path lists against the folder of the defaults file (and the root of links), the
  working folder is the default and the key `working`, any other value is an error, the host choice beats the key in
  both directions, and `${.}` is the same under either base.
- `PandocFrame_InlineFrame_ThemeCoverSignatoriesRevisions`, `PandocFrame_NoPartsInFrame_ImplicitBody`, and
  `PandocFrame_BaseOnly_IsNotAFrame`: native keys of the frame give the theme files, the output, and the parts with
  their paths relative to the defaults file; a frame without parts has one body part; a frame with only a base is the
  plain import.
- `PandocFrame_ProjectPointer_LoadsNativeProject` and `PandocFrame_ProjectAndInlineKeys_Error`: the project file that
  `project` names is read relative to the defaults file and receives the input at its token, with the metadata of the
  defaults merged in; `project` with native keys, a file that is not a native project, and a missing file are errors.
- `PandocFrame_ProjectWithFiles_AddsTypedEntriesAfterTheInputFiles`,
  `PandocFrame_ProjectWithFiles_ReportsWhatCannotBeAdded`,
  `PandocFrame_ProjectWithEmptyFiles_LeavesTheSharedProjectAsItIs`, and
  `PandocFrame_InlineFilesWithToken_StillReadAsBefore` (`PrintMark-PandocImport-FrameProjectFiles`): the typed `files`
  of a frame next to `project` (a code listing with a caption and a range, and a plain Markdown file) follow the input
  files and the files of the shared project, in order, with their options, relative to the defaults file; a shared
  project with no token part, a token in the frame `files`, a path that the part lists already, and another native key
  next to `project` are errors; an empty list changes nothing; the inline frame is read as before.
- `PandocFrame_InputFilesToken_ReplacedByInputFiles`,
  `PandocFrame_FrameWithoutToken_InputFilesUnused_WarningErrorInStrict`,
  `PandocFrame_TokenWithoutInputFilesOrUsedTwice_Error`, and `PandocFrame_TokenInNativeProject_Error`: the token is
  replaced in place and in order; unused input is a `PM0012` warning that strict mode makes an error; a token without
  input, a token used twice, and a token in a native project are errors with guidance.
- `PandocFrame_MetadataPrecedence_VariablesMetadataFrame`, `PandocFrame_TocFlagWithFrameTocPart_SetsDepth`, and
  `PandocFrame_TocFlagWithoutFramePart_AddsBefore`, `PandocFrame_UnknownFrameKey_PM0013`: the merge rules (metadata
  levels, Pandoc entries before frame entries, heading numbers, the table of contents) and the unknown-key report with
  its hint and the line of the defaults file.
- `PandocFrame_AnchorsKey_IsReadAlone_WithNativeKeysAndWithProjectPointer` and
  `PandocFrame_AnchorsKey_BadValueIsPM0012_AndNativeProjectsHaveNoSuchKey`: `anchors: first` is read alone (which is
  not a frame), with native keys and `base`, and with a `project` pointer, `report` and no key leave it off, and none
  of it is reported; any other value is a `PM0012` error at the value, and a native project file reports the key as
  unknown and has it off.

The title file of a documentation set, which is read as front matter metadata through the file scope, is not a scenario
of this unit: it is verified by `ProjectLoader_Load_DocumentationTitleText_ProvidesFrontMatterMetadata` in
`Project/ProjectLoaderTests.cs`, which belongs to the ProjectLoader unit.
