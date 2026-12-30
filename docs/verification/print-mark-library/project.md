## Project Verification

This document describes the subsystem-level verification strategy for the Project subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Project/ProjectSubsystemTests.cs` that use its units together through
the public `PrintMarkProject.Load` API, the way the compiler and the command-line tool consume them: each test writes
the files of a project (project file, metadata files, theme files, Markdown files, attachments) to a scratch folder,
loads the project through a real file scope, and asserts on the loaded project (its input files, parts, runs, metadata,
PDF information, theme, output path, attachments, and diagnostics). Nothing is mocked: the YAML library, the Markdown
parser (for front matter), the theme binder, and the file scope are the real ones, and the files are real files in a
scratch folder of the FileScope package (`ScratchDirectory`). The units themselves are verified in their own unit tests.

### Test Environment

No setup beyond the standard test runner. The tests create and delete their files in a scratch folder below the
temporary folder of the machine; they need no network.

### Acceptance Criteria

All scenarios below pass on every target framework. A setting that does not reach the project, a metadata value from the
wrong level, an output path outside the project folder or with a field that is known only after layout, an output name
whose theme constant is not the one that the theme files and overrides give, a mistake
without its file and line, an exception where a diagnostic is expected, a file read outside the roots of the scope
(including a theme file, an attachment, or the project file itself), or hostile YAML (including a null, a tag, an
anchor, or a size, depth, or node count over its limit) that is accepted is a failure.

The rules of the units that the subsystem tests do not reach (the YAML limits and their inclusive edge, the strict
handling of a project file that cannot be used, the use of file identity to find a file listed twice, the report of a
pattern that matches nothing once, attachment names that do not depend on the working folder, and the resolution of the
font and image paths of the overrides against the project folder and the resource path) are verified in the unit tests
of `YamlReader`, `ProjectFile`, and `ProjectLoader`, which are listed in their own verification documents.

### Test Scenarios

- `ProjectSubsystem_Load_NativeProject_ReadsFilesPartsMetadataThemeAndOutput`: a native project with parts, a page run,
  metadata, a theme file, heading numbers, and an output template loads without a diagnostic and gives the files in
  order, the parts and run, the metadata, the theme value of the theme file, and the resolved output path.
- `ProjectSubsystem_Load_PandocDefaults_ImportsIntoTheSameProject`: a defaults file in a subfolder with input files
  relative to the working folder gives a table of contents part before the body, the metadata and the title of the title
  file, heading numbers, and the information for the template and for the filter key (no warning).
- `ProjectSubsystem_Load_PandocDefaults_BaseChoiceAndHint`: bare names beside a defaults file loaded from the folder
  above are an error with the hint that names the file found, and load with the key `base: defaults-file` and with the
  choice of the host.
- `ProjectSubsystem_Load_PandocDefaultsUnderConfinedScope_KeepsBaseHintAndOutsideMessage`: under a scope confined to
  `docs`, bare names beside a defaults file loaded from the folder above are an error with the same hint and no word
  about the roots, load with the choice of the host, and an input that is really outside the roots is reported as
  outside the allowed roots with no hint.
- `ProjectSubsystem_Load_PandocDefaults_FrameDrivesTheProject`: a frame gives the parts (cover, contents, body at the
  token, signatories), the theme, and the output; the metadata of the frame beats the metadata of the defaults; a frame
  that names a project file takes its structure from that file and the input from the defaults.
- `ProjectSubsystem_Load_MetadataLevels_HigherLevelsWinKeyByKey`: keys set at one to four levels have the value of the
  highest level that sets them, and the title and author of the PDF information come from the layered metadata.
- `ProjectSubsystem_Load_MetaIndexOverrides_SetsAnItemOfAnExistingList`: with real files, command-line values for an
  index within the revisions and the keywords of a project set that field and that keyword; the other items are as
  written and nothing is reported.
- `ProjectSubsystem_Load_MetaIndexOverrides_AppendsAnItemAtTheLengthOfTheList`: command-line values for the index after
  the last revision and after the last keyword append them, the earlier items stay, and nothing is reported.
- `ProjectSubsystem_Load_MetaIndexOverrides_IndexZeroOfAbsentKey_CreatesAList`: a command-line value for index 0 of a
  key that the metadata does not have creates a list of one item, and nothing is reported.
- `ProjectSubsystem_Load_MetaIndexOverrides_NumericKeyOfExistingMap_IsSetAsThatKey`: command-line values whose number
  names a key of a map of the project set that key at depth; no report, and the map keeps its keys and stays a map.
- `ProjectSubsystem_Load_MetaIndexOverrides_AreAppliedInTheOrderGiven`: the index after the last revision and then the
  next is applied without a report; the same values in the other order give one PM0037 warning for the one that comes
  first and append the other.
- `ProjectSubsystem_Load_MetaIndexOverrides_IndexThatCannotApply_IsWarnedAndIgnored`: four indexes that cannot be
  applied (past the end of a list, into a text, a number on a map without that key, above 0 where nothing exists) are
  four PM0037 warnings that name their paths, with the project file as the source, and the metadata is as written.
- `ProjectSubsystem_LoadFiles_MetaIndexOverrides_IndexThatCannotApply_WarnsWithoutSource`: for a list of Markdown files
  the refused index is one PM0037 warning without a source, the valid value is applied, and the list has no extra item.
- `ProjectSubsystem_Load_MetaIndexOverrides_Strict_IsAnError`: in strict mode the refused indexes are errors for a
  project and for a list of Markdown files, and the metadata is as written.
- `ProjectSubsystem_Load_MetaOverridesWithoutIndex_BehaveAsBefore`: command-line values with no index create a key and
  nested maps and replace a text by a map, with no report.
- `ProjectSubsystem_MetadataWith_IndexThatCannotApply_ThrowsArgumentException`: the metadata of a loaded project, set by
  the public method, applies an index that can be applied and throws an argument exception for an index past the end and
  for an index into a text; the metadata of the project is unchanged.
- `ProjectSubsystem_Load_PartsOfEveryKind_KeepOrderAndExpandPatterns`: all eight kinds of parts in the order written, a
  pattern expanded in ordinal order, one part for each matched file with the settings of the part.
- `ProjectSubsystem_Load_OutputTemplate_ExpandsSafelyAndRefusesUnsafePaths`: a title with a slash is sanitized, a path
  that leaves the folder and a path equal to an input file are errors, and a path from the command line is used as
  given.
- `ProjectSubsystem_Load_OutputDirectory_SharedProjectOfADefaultsFile_NamesTheFileInTheFolder`
  (`PrintMark-Project-OutputDirectory`): a Pandoc defaults file that imports a shared project from another folder, with
  an output folder and `version` from `Meta`, gets the path `docs/overview/generated/` plus the name that the shared
  template makes from the front matter; without `version` the project has an error and no path; a template that leaves
  the folder is an error and gives no path; without a folder the name is joined to the folder of the shared project, as
  before.
- `ProjectSubsystem_Load_OutputDirectory_ProjectWithoutOutput_IsAnErrorWithNoPath`
  (`PrintMark-Project-OutputDirectoryNeedsOutput`): a Pandoc defaults file whose shared project has no `output`, loaded
  with an output folder, has one `PM0012` error that names the folder and says that the project has no `output`, and no
  path; without the folder it has no error and no path.
- `PrintMark-Project-MetadataPlace` has no test of its own: it is proved by the tests of its child, the `ProjectLoader`
  unit (`PrintMark-ProjectLoader-MetadataPlace`: a report of a field without a value names the file and line of the
  nearest key that exists, and for a key that is set in no file the front matter, the command-line option, or the
  project or defaults file of the document itself, never the shared `metadata` key of the project).
- `ProjectLoader_Load_OutputNameWithConditionalGroup_WritesOrOmitsTheGroup`
  (`PrintMark-Project-OutputNameConditionalGroups`): a group in the output name is part of the name only when a field in
  it has a value.
- `ProjectSubsystem_Load_Attachments_ReadTheProjectFilesAndExtraFiles`: the project file, the theme file, and two extra
  files are read with their names and media types; a missing extra file is an error.
- `ProjectSubsystem_Load_Mistakes_AreDiagnosticsWithFileAndLine`: an unknown key with the suggestion and its line, a
  missing input file, a null value rejected with advice at its line, and a missing project file; none throws.
- `ProjectSubsystem_Load_Strict_WarningsBecomeErrorsExceptMissingField`: the same project with a warning and a missing
  field loads in lax mode; when strict is set in the file or on the command line, the warning is an error and the
  missing field is a warning (PM0015 is never an error).
- `ProjectSubsystem_Load_Strict_FailedProjectAndPandocTemplate_TemplateStaysInfo`: strict mode leaves the ignored Pandoc
  template and the note for another ignored key as notes (no error, no warning), and a project file that cannot be used
  reports its unknown-key warning as an error when strict is asked for and as a warning otherwise.
- `ProjectSubsystem_Load_AttachmentNames_DoNotDependOnWorkingFolder`: the same project loaded through scopes with two
  base folders gives the same attachment names (the project file, a theme file, an extra file, and an explicit name).
- `ProjectSubsystem_Load_YamlLimits_AreInclusiveAndNameTheLimit`: a project file of exactly 1,048,576 characters, with
  exactly 50,000 nodes, and nested to exactly 32 levels is read without a limit problem, and one more of each gives a
  `PM0012` error that names the limit and has a line.
- `ProjectSubsystem_Load_ScopeRefusal_IsADiagnosticAndPermittedFilesStillLoad`: a Markdown file and a metadata file
  outside the roots of a contained scope are errors, the permitted file still loads, and the refused metadata is not
  read.
- `ProjectSubsystem_Load_ScopeRefusal_AppliesToThemeFilesAndAttachments`: in a contained scope, a theme file and an
  attachment outside the roots are errors that name the file, and only the permitted attachment is embedded.
- `ProjectSubsystem_Load_RefusedProjectFile_IsAnErrorWithoutParts`: a project file outside the roots of the scope gives
  a project with an error, no parts, and no input files, and no exception.
- `ProjectSubsystem_Load_HostAndContentScopes_RootProjectIsHostAndNamedFilesAreContent`
  (`PrintMark-Project-HostAndContentScopes` and `-ContentScopeReads`): a project outside the content root, read through
  a trusted host scope, loads and compiles the Markdown inside the root with its inline metadata; a project that names a
  Markdown file, a metadata file, and a theme file outside the root has each refused as an error that names it, with no
  source read and no metadata taken from the refused file.
- `ProjectSubsystem_Load_HostAndContentScopes_InvalidScopesAndPath_AreRejectedWithExceptions`
  (`PrintMark-Project-HostScopeArguments`): through the public API, a missing host scope, a missing content scope, a
  blank path, and two scopes with different base folders are each rejected with an exception.
- `ProjectSubsystem_Load_HostThemeSource_FontAndImageComeFromTheThemeFolder` (`PrintMark-Project-HostThemeAssets`):
  through the public API, a host theme given in the overrides has its font and its layer image read from the folder of
  the theme file while the content scope is confined to another folder, with no diagnostic, and a font path that leaves
  the folder of the theme is a font error of the load.
- `ProjectSubsystem_Load_ConfigurationFiles_ListsProjectAndThemeFilesWithTheirChains`: through the public API, a project
  with a theme that extends a theme and a host theme that extends another lists its project file, both themes, and both
  parents in `ConfigurationFiles`, each once.
- `ProjectSubsystem_Load_ReadLog_ProjectWithThemeChainMetadataAndAttachment_RecordsEveryFileTheLoadRead`
  (`PrintMark-Project-ReadLog`): through the public API, a project with a theme chain, a metadata file, an attachment,
  and a host theme that extends another fills the log of the overrides with each of those files and the project file and
  its input, and not with a file that nothing reads.
- `ProjectSubsystem_Load_HostileYaml_IsRejectedWithDiagnostics`: an alias, a merge key, a duplicate key, a tag, an
  anchor, a null value, a null key, nesting beyond the limit, more nodes than the limit, a text over the size limit,
  and invalid syntax each give an error of the project file with a line and no exception.
- `ProjectSubsystem_Load_OutputWithPageTimeField_IsRefusedWithoutAPath`: an output name with a field that is known only
  after layout (`{page}`, `{pages}`) gives a `PM0016` error that names the field and no resolved path, while a name
  with a static field is accepted.
- `ProjectSubsystem_Load_PartSettings_ReachEveryExpandedPart`: the template, first template, run, title, depth, start,
  and restart settings of a generated part and of a pattern expanded into several parts reach every part (the restart
  only the first file), the page run has its style, start, blank policy, and prefix, and the heading numbering and the
  side of the first page reach the project.
- `ProjectSubsystem_Load_AttachmentSettings_AreCarriedAndNamesAreUnique`: the description, relationship, media type, and
  explicit name of an attachment are carried, the defaults differ between the project files and the extra files, the
  names are relative to the project folder, and two attachments with one name are an error.
- `ProjectSubsystem_Load_OutputTemplate_ExpandsThemeConstants`: an output name with `{theme.name}` is expanded with the
  constant of a theme file of the project, a constant of the overrides of the project wins over the file, the
  characters of a constant that a file name cannot hold (a slash, a colon, and a double dot) are replaced so that the
  resolved path is `Doc-a-b-c-d.pdf` for the value `a/b:c..d`, and an undefined constant with a default takes the
  default without a diagnostic.
- `ProjectSubsystem_Load_PartToc_ContentRevisionsSignatories_AreReadAndOthersRejected`: the `toc: false` of a content
  part (also when an each-file pattern expands it into two parts), of a signatories part, and of a revisions part
  reaches every part, a part without the key and a part with `toc: true` (also each-file parts, expanded into two parts
  each) are in the contents, and `toc` on a cover and a value of `sometimes` on a content part are two errors with the
  code `PM0012`, the file, and the line (3 and 4).

#### Appendices

- `ProjectSubsystem_Appendices_PartKey_IsReadAndKeptForEachFile` (`PrintMark-Project-PartAppendixKey`, in
  `Project/ProjectSubsystemAppendixTests.cs`): a project of a body part and an each-file part with `appendix: true`
  loads without a report, the each-file part becomes two parts (`annex-1` and `annex-2`) that are both appendix parts,
  and the body part is not.
