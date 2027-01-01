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
(metadata, parts with their files, runs, typed theme, output, strictness), the `MarkdownSource` of each input file (for
a code, text, or picture file a source whose `Content` is the listing or the figure, see *Compiler Design*), the PDF
information, the theme files that were applied, the merged theme tree, the custom fonts, the images of the page layers,
the attachments, and the diagnostics. A set of reserved Windows device names is kept for the sanitizer.

#### Key Methods

##### ProjectLoader.Load(scope, path, overrides), Load(hostScope, contentScope, path, overrides), and LoadFiles(scope, files, overrides)

`Load(scope, ...)` is `Load(scope, scope, ...)`. With two scopes the unit reads the root project file (and nothing else,
and in the same way as before) through the *host* scope, which is a host input chosen by whoever runs the build, and
every file that the project names (the Markdown files, metadata files, the theme files of the project, attachments, the
frame project of a Pandoc defaults file, the files for the glob, the fonts and the layer images of the overrides, and
the files that the compilation reads for the document) through the *content* scope with exactly its confinement, so a
project file cannot widen what it may read. The public `PrintMarkProject.Load(hostScope, contentScope, ...)` checks that
both scopes share the base folder (the paths of the project are relative to it) and throws `ArgumentException`
otherwise.

`Load` reads the project file (a missing, refused, or empty file, or a root that is not a map, gives an error and a
project with no content), calls `ProjectFile.Parse` when the root has the key `printmark` and `PandocImport.Parse`
otherwise (with the `DefaultsFileBase` of the overrides and a reader for the native project file that the `x-printmark`
frame of the defaults may name, which goes through the content scope like every other file that a document names and is
reported as an error when it is missing or has no `printmark` key), and continues with `Build`. `LoadFiles` builds a
model of one content part without a project file. When an input file of a Pandoc defaults file is not found against the
working folder but exists beside the defaults file, the error adds that path and the two ways to resolve paths against
the defaults file (the key `x-printmark: {base: defaults-file}` and the option `--pandoc-base defaults-file`); a file
that is nowhere gets no hint, and nothing is guessed. A confined file scope refuses a name that the working folder
resolves outside its roots with the fault `OutsideRoots` before it asks whether the file exists, so `ReadText` asks for
the hint in that case too: when the file is an input file that exists beside the defaults file, inside the roots, the
error is the same "was not found" text with the hint, because the base and not the roots is the cause. A file that is
really outside the roots (no such file beside the defaults file, or one that is outside the roots as well) keeps the
"cannot be read: ... outside the allowed roots" error.

Every text that `ReadText` returns is decoded by `TextDecoder` from the bytes that `Scope.TryReadAllBytes` gives (the
project file, a defaults file and the project file of its frame, a metadata file, a Markdown file, and a code or text
file of a part; see *Text inputs* of the Compiler design). A file that is not clean UTF-8 text adds `PM0055` to the
diagnostics of the load, and a converted UTF-16 or UTF-32 file adds the note `PM0056`: in the file at the line of the
fault, or, for a code or text file of a part, at the entry in the project file that lists it with the file named in the
message. The text is still used, with U+FFFD for each invalid byte, so the load goes on; strict mode and the severity
overrides then apply to the codes like to any other diagnostic of the load.

##### Build (private)

`Build` is the one staged pipeline behind both kinds of load; it is kept in one place so that every project is read,
checked, and reported the same way. Its intent is documented on the method (why the stages exist, the inputs and
outputs, the diagnostics, and the strict rule). The stages run in this order because each needs the result of the one
before:

1. `strict` is the strict flag of the model or of the overrides. `severities` is the layered map of the severity
   overrides: the `severity` key of the model, with `ProjectOverrides.SeverityOverrides` on top of it.
2. Expand the content parts to files and read every file. Parts other than content are kept. A content part expands its
   entries one at a time (a literal entry is kept as written; a pattern is globbed through the scope, in ordinal order).
   A pattern that matches nothing gives exactly one PM0012 warning that names the pattern and the part: the loader drops
   the `NoMatch` report of the file scope, so the same fact is never reported twice. Each file is read once through the
   scope; an unreadable file is an error. A file that is listed twice is an error, where "twice" is decided by the
   identity of the file, not by the text of the path: `IdentityKey` uses the file identity of the scope (volume and file
   index, the same for a link and a hard link) when it is available, else the real path, and the keys are compared with
   `PathIdentity.Comparer`, which follows the case rules of the platform (case-insensitive on Windows, case-sensitive on
   Linux). With `each-file` one part per file is made (`{id}-{n}`, only the first restarts the run). `ReadSource` types
   each file: the type is the `as` of the entry, else the type of the extension (`FileKinds.Of`), and `ExpandFiles`
   gives each matched file the `FileEntry` of the entry that matched it. A Markdown file is read as before (its problems
   are reported against the file). A code or text file is read through the scope, its text is made line feeds only
   without the trailing blank lines, `LineSpec.Select` chooses the lines of `lines` (a range past the end, or a choice
   of no line, is a PM0012 warning at the entry, and the whole file or the lines that exist are shown), and the source
   holds the original text (for `attachments: sources`) and a `ListingContent` with the chosen lines, the language (of
   the entry, else of the extension for code, none for text), the first line chosen (the line of a diagnostic about the
   text), and the `CodeOptions` of the entry (line numbers, which `start` also turns on, highlighted lines, caption,
   label). A picture file is only checked (it must exist and be readable through the scope; it is read when the figure
   is laid out) and its source holds a `FigureContent` whose `PictureRef` names the file by its name, so that it is
   looked for next to the source, with the width, the `dpi` (kept only for a picture that has a resolution), the
   alternative text (the entry's `alt`, else its caption, else the file name), the caption, and the label. A missing or
   refused code, text, or picture file is a PM0012 error at the file and line of the entry (`ReadText` takes the place
   to report at), where a Markdown file is still reported against the file itself. The input files of a Pandoc defaults
   file and the files of `LoadFiles` have the entry `FileEntry.Markdown`, so they are Markdown whatever the extension.
3. A project with no input file and no other error gets the error "The project has no input files."
4. `LayerMetadata`: level 1, the front matter of the input files (parsed with `MarkdownParser`, read with `YamlReader`
   at warning severity and the line offset of the block); level 2, the metadata files in order (error severity); level
   3, the language and the inline metadata of the project; level 4, the command line (each `Meta` entry set by dotted
   path in the order of the dictionary, then `Title` and `Author`). `SetFromCommandLine` sets an entry with
   `MetaMap.TryWith`: an index within a list sets the item, the index equal to the length appends, and index 0 where the
   key has no list creates one, and a number that names a key a map already has is just that map key; any other index
   leaves the metadata unchanged and adds a PM0037 warning, "The metadata override '{key}' was ignored: {reason}. The
   metadata is unchanged.", and a malformed key (an empty segment) adds the PM0012 error. The source of both is the
   project file, or null for a list of Markdown files, whose model has an empty path (a diagnostic never has an empty
   source); every other problem about the project as a whole (a file listed twice, a pattern that matches nothing, no
   input file, a language that is not a language tag, an output problem, a name used twice for an attachment) takes its
   source the same way, through `SourceOf`. `DocumentMetadata.Layer` merges the levels. The PDF information is derived
   and the language must be a language tag. After the theme is typed (step 5), `DocumentMetadata.ExpandPdfInformation`
   expands the `pdf-title` template with the theme constants into `PdfInfo.PdfTitle`, unless `ProjectOverrides.Title` is
   set, and the `pdf-author`, `pdf-subject`, and `pdf-keywords` templates into `PdfInfo.PdfAuthor`, `PdfSubject`, and
   `PdfKeywords` (always: `--author` is the metadata key `author`, so it does not stop `pdf-author`, and the compiler
   lets its own options win). `LayerMetadata` also chooses the place of the metadata
   (`DocumentMetadata.PlaceOfMetadata`: for a key that is set in no file the metadata source of the document itself, the
   first front matter block, else the command-line option `--meta`/`--title`/`--author`, else the project file at
   line 1; never the `metadata` key of the project, which other documents may share, or a metadata file),
   which the loader hands to the `pdf-*` expansions and keeps as `PrintMarkProject.MetadataPlace` for the
   compiler: a report of a missing field (PM0015) is located at the nearest key that exists (every key keeps the file
   and line it was written at when the levels are layered; `--meta`, `--title`, and `--author` values have the option as
   their file and no line), else there.
5. `BuildTheme`: the layers built-in, theme files of the project, theme files of the command line, the theme sources of
   the command line (`ProjectOverrides.Themes`, read by `ThemeLayers.FromSources` with the scope and the resource path
   of the project and a `ThemeAssets` that collects the references that host themes name), heading numbering of the
   project, and the overrides are merged by `ThemeLayers.Layer` and typed by `ThemeBinder.Bind`. A theme source that
   cannot be used adds a `PM0012` error that names it, so the project has errors; a source that has no file (text or a
   stream) is not added to the files that `LoadAttachments` embeds, because it has no path in the project, while a host
   file (`ThemeSource.FromHostFile`) is (see step 7). A host theme is read through its own host scope with its assets
   confined to the folder of its file (see *ThemeLayers Design*). The `overrides` first pass through
   `ThemeLayers.ResolveResources` with the project folder and the resource path, the resolver that theme files use, so
   that a font or image path written in the project is found beside the project file, then on the resource path, and a
   field path keeps the project folder. Custom fonts are loaded through the scope (`CustomFonts.Load`, through
   `ThemeAssets.In(scope)`, so the fonts of a host theme come from the folder of its file), and the images that page
   layers name are read once (the `ImageLibrary` of the project is given the same layered resolver for the images of the
   layers only) so that a problem is reported when the layer is used. The path of every theme file that was read, with
   the files of its `extends` chain, is collected on the way (the project file and the native project file of a Pandoc
   defaults file first) and becomes `PrintMarkProject.ConfigurationFiles`, each path once, for information; a host theme
   that cannot be read is listed too, and a theme given as text is not. What protects an output is the read log, not
   this list: the load records the identity of every file that it reads in `ProjectOverrides.ReadLog` (or a log that the
   project keeps when the overrides give none) at the primitives that read (`ReadText` for the project file, the project
   that a defaults file imports, the Markdown, code, and picture files, and the metadata files; `ReadBytes` for the
   attachments; `ThemeLayers.TryRead` and the load of a host theme for the theme files and their chains), and through
   the resolvers that read the fonts and the images of the layers (`FileReadLog.Watch`); a file that exists is noted
   before it is read, so it is in the log also when it cannot be read, and the log of a project that failed to load
   keeps what was read. The early check of `ResolveOutput` (an output name that is also an input file) is a diagnostic
   that needs no log.
6. `ResolveOutput`: a command-line output (`ProjectOverrides.Output`) is used as given. Otherwise the template is the
   `output` of the project; with none the project has no output path, and when the overrides carry an output folder
   (`ProjectOverrides.OutputDirectory`) that is a `PM0012` error that names the folder and says that the project has no
   `output` (no file name is invented from the title). The template must
   be relative without `..`; its
   static fields are expanded with `FieldTemplate.Expand` using the metadata (the title falls back to the first heading,
   then the first file name) and the constants of the theme built in step 5 (`{theme.name}`), and `SanitizeFileNamePart`
   for each value, a constant included (control and reserved characters become `-`, `..` becomes `-`, trailing dots and
   spaces are removed, and a reserved device name is prefixed with `_`); a late field is an error; a field of the
   template that has no value (no default, and not left out by a conditional group), and a theme constant that is not
   defined, are an error with or without strict mode, a `PM0012` that names the field, the output, and the line of the
   `output` key, and no path is resolved (the `FieldContext.MissingFields` collector gives the names, and the `PM0015`
   reports of the expansion are dropped): the output decides where the file is written, so it is the one field without a
   value that is not a note (a name such as `.pdf` would hide a file or replace one); an expansion that names no file
   (empty, or ending at a folder) is an error too; the path is joined to the output folder when the overrides give one,
   else to the folder of the project (`FsPath.Join`, normalized, with forward slashes), and may not be an
   input file (compared by `IdentityKey`, so a link or hard link to an input counts). The output folder is a path that
   the host chose, so it is neither checked nor created here and may lie outside the roots of a contained scope: the
   template, which comes from data, keeps every protection that it has below the project folder (it cannot be rooted
   or contain `..`, so it cannot leave the folder), and `IdentityKey` uses the lexically resolved path when the scope
   refuses to examine a path outside its roots (no input can lie there, because the inputs are read through that scope,
   so this is only a pre-check); the tool compares the file that results
   with the inputs through the host scope, which the roots do not confine, and the scope that writes the file decides
   whether it may be written and creates the missing folders. A folder that is not a path
   (a NUL character, a drive-relative form) is reported as an invalid output path with the folder named, an error.
7. `LoadAttachments`: the project file and applied theme files (when `project-files`), then the extra files. The root
   project file is read through the host scope when it is a host input, and so is a theme source made by
   `ThemeSource.FromHostFile` (through the scope that it carries); every other file, including the frame project of a
   Pandoc defaults file, is read through the content scope. Whether a project file is the root project file is decided
   by `IsRootFile`, by file identity and never by path text: `hostScope.TryIsSameFile(path, rootPath)` compares the
   volume and file index, so a link, a hard link, a letter-case variant, an 8.3 short name, a trailing separator, or a
   path with `.` and `..` segments still names the root file, and the decision fails closed (the file is read through
   the content scope with its confinement) when the host scope cannot tell. A name is the name written (used as written,
   with forward slashes) or else made by `AttachmentFile.NameIn(scope, folder, path)` from the folder of the project
   file and the path, both made full paths first: the path below the project folder with forward slashes, or only the
   file name for a file outside it (a path that leaves the folder with `..` and comes back is below it, so the answer is
   the same from every base folder). A name therefore never depends on the working folder of the build, and the same
   project gives the same names and the same PDF bytes from any folder. For a build without a project file, the embedded
   sources are named relative to the common folder of the inputs (`AttachmentFile.CommonFolder`). A name used twice or a
   file that cannot be read is an error; an extra file without a relationship has `Supplement`.
8. `Settle` gives the diagnostics their final severity: `ApplyStrict` turns every warning into an error when `strict`,
   except PM0015 (a missing field), which stays a warning in strict mode and is never an error (the output file name is
   the one exception and was refused in step 6, with `PM0012`), and except a code that has a severity override, which
   is left for the override; then `SeverityPolicy.Apply` with `loadStage` true gives each named code the asked severity.
   The project is created with the diagnostics, and it keeps `severities` for the compilation.

##### Failed(overrides, diagnostics, rootStrict)

A project file that cannot be used (missing, refused, empty, not a map, or invalid) gives a project with no parts and
the errors. The strict rule still applies: `ReadModel` reports whether the root of the file said `strict: true`
(`rootStrict`, read from the plain scalar even when the rest of the file is unusable), and `Failed` applies `Settle` to
the diagnostics, with only the overrides of the host (the `severity` key of a file that could not be read is not
pre-read), so a warning such as an unknown
key is an error in a malformed strict project as it is in a good one. The `Spec.Strict` flag of the failed project
says the same.

#### Strict Mode

Strict mode turns every Warning of the load into an Error and leaves Info as it is: an unknown project key (PM0013), a
pattern that matches nothing, a broken block of front matter, a metadata override whose list index cannot be applied
(PM0037), and a missing field is not among them: PM0015 is Info, and a Warning in strict mode (reported so by the
`pdf-*` expansions, left alone by `ApplyStrict`), never an Error. The one exception is a field of the output file name
that has no value, which is an Error in every mode (`PM0012`, no output path) because the name decides where the file is
written. The ignored Pandoc keys
(PM0014), the `template` included, are Info and never fail a strict load. It applies to a usable project and to a
project file that cannot be used. Warnings that the layout finds later (for example PM0031) are not produced by the
loader and keep their severity.

#### Severity Overrides

A per-code override replaces the severity of the diagnostics of the code it names, and it beats strict mode in both
directions. There are two kinds. The overrides of the host (`ProjectOverrides.SeverityOverrides`) may set any code to
any level, because the host chose them. The `severity` key of the file is content, ranks below the host, and may raise a
code but may lower one only as far as the host allows: **the strict mode of the host (`ProjectOverrides.Strict`) is a
floor that the file cannot lower**, and an `Error` of the load is never lowered by the file either. A project that is
strict by its own `strict: true` is not under the floor (the file may lower what its own strict mode raised). `Settle`
decides each diagnostic at once (`SeverityPolicy.Settle`), from the severity that the stage reported: the strict level
(`StrictLevel`, a warning becomes an error) applies when the project or the host is strict; a code of the host map gets
the host's level; a code of the file map gets its level, but not below the floor, which is the strict level when
`HostStrict` and `Error` for an error of the load. An entry of the file that would have lowered a code below the floor
is reported once for each code as the note `PM0057` (Info, never escalated; `SeverityOverrideRefused`), at the end of
the diagnostics, at the project file; a host override of `PM0057` decides the note too. The final pass never lowers an
`Error` of the load (`loadStage`), because the load flow depends on errors (a project with an error is not compiled, and
the error may stand for a model that is missing or partial: `ReadModel`, `Failed`, and the `errorsBefore` counters of
the stages decide by them before the final pass, and the final pass cannot make the project usable by lowering one). An
override that raises a warning or note to an `Error` makes `HasErrors` true, so the project is not compiled. A code that
the file names and this version does not define is a `PM0012` warning from `ProjectFile`, and is subject to the same
rules as any other `PM0012` warning. Every shape of project gets the same rules, because the frame of a Pandoc defaults
file and the shared project that it names both reach the loader as one `ProjectFile` model. `PrintMarkProject` keeps the
two maps (`ContentSeverityOverrides`, `HostSeverityOverrides`) and `HostStrict` for the compilation, so the compiler
applies the same floor to its own diagnostics.

##### Cancellation

`Load`, `Load` with two scopes, and `LoadFiles` take a `CancellationToken` from `PrintMarkProject` (its twins that
end with the overrides and the token; the 0.1.x overloads give `CancellationToken.None`, see *Compiler Design*) and
check it with `ThrowIfCancellationRequested` at these boundaries: at entry, before the first read; after `ReadModel`
(the project file and the Pandoc defaults); in `Build` before each part, before each file of a part (the read of the
file is the unit of work), and after each of the stages that read more files (the metadata, the theme, the font files,
the output path, and the attachments); the token is also given to the `ImageLibrary` that the loader makes (its
`Cancellation` property), so the pictures and layer images that are read while the project loads stop too. The metadata
stage parses the front matter of the input files with `MarkdownParser.Parse`, and the loader gives that parser the
token and the checkpoint seam, so the parser's check before each source ends a cancelled load there, with the files
that follow never parsed (`PrintMark-ProjectLoader-Cancellation-Metadata`). Nothing is
caught: the `catch` clauses of the loader name the file and path exceptions they handle, so the cancellation reaches the
caller as an `OperationCanceledException` and never as a diagnostic about the file that was being read. A load has no
parts or pages to report, so it takes no progress callback. A cancelled load returns no project. The checks before each
part and before each file are two of the five checkpoints with a name: `Load`, `LoadFiles`, and `Build` have an optional
`Action<string>? checkpoint` (internal, `null` in every real call) that is called with
`CompileControl.Checkpoints.LoadPart` and `LoadFile` just before those checks, so a test can cancel exactly there.

#### Error Handling

Every problem is a diagnostic; the loader catches `PathException`, `IOException`, and `UnauthorizedAccessException` of
file operations (and uses the `Try` methods of the scope, whose refusals carry a decision with a message) and reports
them as errors that name the file. A project file that cannot be used gives a project with errors, never an exception.
Null scope arguments are rejected by the public front.

#### Dependencies

- **ProjectFile**, **PandocImport**, **YamlReader**, **DocumentMetadata**: parsing and metadata; `FileKinds` and
  `FileEntry` (ProjectFile) for the type and the options of a file.
- **MarkdownParser**: the front matter of the sources, and `LineSpec` for the lines of a listing.
- **ThemeLayers**, **ThemeBinder**, **FieldTemplate** (Theming); **CustomFonts**, **ImageLibrary** (Layout).
- **FileScope** (Shared Package): every read, the glob, path normalization, the file identity, and `PathIdentity`
  (the comparer that follows the case rules of the platform).
- **PdfKit** (Shared Package): the associated-file relationship of attachments.

#### Callers

`PrintMarkProject.Load` and `PrintMarkProject.LoadFiles` (the Compiler unit) call the loader; the command-line tool
calls those.
