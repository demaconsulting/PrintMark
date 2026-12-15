### ProjectLoader

![Project Structure](ProjectView.svg)

The ProjectLoader unit loads a project. Its source file is `Project/ProjectLoader.cs`; the public front of the unit is
`PrintMarkProject.Load` and `LoadFiles` of the Compiler unit.

#### Purpose

The unit does everything between "a path and a scope" and "a project that can be compiled": it detects the kind of
project file, reads all files through the scope, expands patterns, layers metadata and theme, works out a safe output
path, reads attachments, and applies strict mode. It exists so that the caller makes one call and gets either a project
or a complete list of what is wrong.

#### Data Model

The unit is a stateless static class. It produces a `PrintMarkProject` (see *Compiler Design*) holding a `DocumentSpec`
(metadata, parts with their files, runs, typed theme, output, strictness), the `MarkdownSource` of each input file, the
PDF information, the theme files that were applied, the merged theme tree, the custom fonts, the images of the page
layers, the attachments, and the diagnostics. A set of reserved Windows device names is kept for the sanitizer.

#### Key Methods

##### ProjectLoader.Load(scope, path, overrides) and LoadFiles(scope, files, overrides)

`Load` reads the project file (a missing, refused, or empty file, or a root that is not a map, gives an error and a
project with no content), calls `ProjectFile.Parse` when the root has the key `printmark` and `PandocImport.Parse`
otherwise, and continues with `Build`. `LoadFiles` builds a model of one content part without a project file.

##### Build (private)

1. `strict` is the strict flag of the model or of the overrides.
2. For each part: parts other than content are kept; a content part expands its entries one at a time (a literal entry
   is kept as written; a pattern is globbed through the scope, in ordinal order, with a warning when it matches
   nothing), reads each file once through the scope (a file listed twice is an error; an unreadable file is an error),
   and gives the part the files that were read; with `each-file` one part per file is made (`{id}-{n}`, only the first
   restarts the run).
3. A project with no input file and no other error gets the error "The project has no input files."
4. `LayerMetadata`: level 1, the front matter of the input files (parsed with `MarkdownParser`, read with `YamlReader`
   at warning severity and the line offset of the block); level 2, the metadata files in order (error severity); level
   3, the language and the inline metadata of the project; level 4, the command line (each `Meta` entry set by dotted
   path, then `Title` and `Author`). `DocumentMetadata.Layer` merges the levels. The PDF information is derived and the
   language must be a language tag.
5. `BuildTheme`: the layers built-in, theme files of the project, theme files of the command line, heading numbering of
   the project, and the overrides are merged by `ThemeLayers.Layer` and typed by `ThemeBinder.Bind`; custom fonts are
   loaded through the scope (`CustomFonts.Load`), and the images that page layers name are read once so that a problem
   is reported when the layer is used.
6. `ResolveOutput`: a command-line output is used as given. Otherwise the template must be relative without `..`; its
   static fields are expanded with `FieldTemplate.Expand` using the metadata (the title falls back to the first heading,
   then the first file name) and `SanitizeFileNamePart` for each value (control and reserved characters become `-`, `..`
   becomes `-`, trailing dots and spaces are removed, and a reserved device name is prefixed with `_`); a late field is
   an error; the path is joined to the folder of the project and may not be an input file.
7. `LoadAttachments`: the project file and applied theme files (when `project-files`), then the extra files; names come
   from the name given or the path relative to the base folder of the scope (the file name for a path outside it); a
   name used twice or a file that cannot be read is an error; an extra file without a relationship has `Supplement`.
8. `ApplyStrict` turns every warning into an error when `strict`; the project is created.

#### Error Handling

Every problem is a diagnostic; the loader catches `PathException`, `IOException`, and `UnauthorizedAccessException` of
file operations (and uses the `Try` methods of the scope, whose refusals carry a decision with a message) and reports
them as errors that name the file. A project file that cannot be used gives a project with errors, never an exception.
Null scope arguments are rejected by the public front.

#### Dependencies

- **ProjectFile**, **PandocImport**, **YamlReader**, **DocumentMetadata**: parsing and metadata.
- **MarkdownParser**: the front matter of the sources.
- **ThemeLayers**, **ThemeBinder**, **FieldTemplate** (Theming); **CustomFonts**, **ImageLibrary** (Layout).
- **FileScope** (Shared Package): every read, the glob, and path normalization.
- **PdfKit** (Shared Package): the associated-file relationship of attachments.

#### Callers

`PrintMarkProject.Load` and `PrintMarkProject.LoadFiles` (the Compiler unit) call the loader; the command-line tool
calls those.
