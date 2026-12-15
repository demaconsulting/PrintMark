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
wrong level, an output path outside the project folder, a mistake without its file and line, an exception where a
diagnostic is expected, a file read outside the roots of the scope, or hostile YAML that is accepted is a failure.

### Test Scenarios

- `ProjectSubsystem_Load_NativeProject_ReadsFilesPartsMetadataThemeAndOutput`: a native project with parts, a page run,
  metadata, a theme file, heading numbers, and an output template loads without a diagnostic and gives the files in
  order, the parts and run, the metadata, the theme value of the theme file, and the resolved output path.
- `ProjectSubsystem_Load_PandocDefaults_ImportsIntoTheSameProject`: a defaults file in a subfolder with input files
  relative to the working folder gives a table of contents part before the body, the metadata and the title of the title
  file, heading numbers, the warning for the template, and the information for the filter key.
- `ProjectSubsystem_Load_MetadataLevels_HigherLevelsWinKeyByKey`: keys set at one to four levels have the value of the
  highest level that sets them, and the title and author of the PDF information come from the layered metadata.
- `ProjectSubsystem_Load_PartsOfEveryKind_KeepOrderAndExpandPatterns`: all eight kinds of parts in the order written, a
  pattern expanded in ordinal order, one part for each matched file with the settings of the part.
- `ProjectSubsystem_Load_OutputTemplate_ExpandsSafelyAndRefusesUnsafePaths`: a title with a slash is sanitized, a path
  that leaves the folder and a path equal to an input file are errors, and a path from the command line is used as
  given.
- `ProjectSubsystem_Load_Attachments_ReadTheProjectFilesAndExtraFiles`: the project file, the theme file, and two extra
  files are read with their names and media types; a missing extra file is an error.
- `ProjectSubsystem_Load_Mistakes_AreDiagnosticsWithFileAndLine`: an unknown key with the suggestion and its line, a
  missing input file, a null value rejected with advice at its line, and a missing project file; none throws.
- `ProjectSubsystem_Load_Strict_WarningsBecomeErrors`: the same project with a warning and a missing field loads in lax
  mode, and has only errors when strict is set in the file or on the command line.
- `ProjectSubsystem_Load_ScopeRefusal_IsADiagnosticAndPermittedFilesStillLoad`: a Markdown file and a metadata file
  outside the roots of a contained scope are errors, the permitted file still loads, and the refused metadata is not
  read.
- `ProjectSubsystem_Load_HostileYaml_IsRejectedWithDiagnostics`: an alias, a merge key, a duplicate key, nesting beyond
  the limit, and invalid syntax each give an error of the project file with a line and no exception.
