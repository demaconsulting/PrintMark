### ProjectFile

![Project Structure](ProjectView.svg)

The ProjectFile unit binds a native project file to the model of the project and resolves the paths in it. Its source
files are `Project/ProjectFile.cs` (the `ProjectPaths` helper and the `ProjectFile` model with its parser),
`Project/DocumentSpec.cs` (parts, page runs, output, and the specification the pipeline works from),
`Project/AttachmentFile.cs` (attachment types and helpers), `Project/FileEntry.cs` (the types of file and the entry of a
file list), and `Project/FileEntryReader.cs` (the map form of an entry).

#### Purpose

The unit turns the tree of a `printmark.yaml` file into typed values, and refuses what is wrong. It is the single place
that knows the keys, the kinds of parts, and the paths rules of the project format, so the loader and the pipeline work
with values and never with text.

#### Data Model

- **`ProjectPaths`** (static): resolves a path text against a folder (`${.}` is the folder of the file), normalizes to
  forward slashes, and tells whether a text is a glob pattern (`*`, `?`, or `[`).
- **`ProjectFile`** (record): `Path`, `Folder`, `Output` (template), `Language`, `MetadataFiles`, `Metadata`,
  `ThemeFiles`, `Overrides` (node tree), `ResourcePath`, `NumberHeadings`, `Runs`, `FirstPageSide`, `Strict`, and
  `Parts`, plus `HeadingDepth`, `TocDepth`, `TocTitle`, `HasPageRuns`, `LinkBaseUrl`, `DocumentWideLinks` (from
  `document-wide-links`, on by default), `AnchorsFirst` (set only by the `x-printmark.anchors` setting of a Pandoc
  defaults file, off otherwise), `LinkRootFolder`, `PdfA`,
  `Attachments`, and `SeverityOverrides` (from the `severity` key: a map from code to `DiagnosticSeverity`, empty when
  the file has none). The page runs and the layout are used by the compiler (the page labels and the side of the first
  page); the theme files, the `overrides` node tree, and the resource path are carried to the theme layering step.
- **`PartSpec`** (record): `Id`, `Kind` (`PartKind`: content, cover, back cover, table of contents, list of figures,
  list of tables, signatories, revisions), `Template`, `FirstTemplate`, `Start` (`PartStart`: any, next, recto, verso),
  `Run`, `Restart`, `Sources` (the entries as written, later the matched files), `Entries` (what the list says about
  each entry, see `FileEntry`), `EachFile`, `Numbered`, `InToc`
  (whether the headings of the part are listed in the generated table of contents; true when not written), and for
  generated kinds `Title`, `Depth`, `Groups`, `Anchors`, and `SignatureFields`. Every kind is laid out and rendered: a
  content part holds files, covers and back covers are template-only pages, and the generated kinds are built from the
  rest of the document (the comments of `DocumentSpec` say so).
- **`RunSpec`** (record): `Style` (`PageNumberStyle`), `Start`, `Blanks` (`BlankPolicy`), `Prefix`.
- **`FileKind`** (enum) and **`FileKinds`** (static): the type of a file of a part (`Markdown`, `Code`, `Text`,
  `Figure`). `FileKinds.Of(path)` is the extension map: code is
  `.cs .c .cpp .h .hpp .py .ps1 .sh .vhd .vhdl .js .ts .sql` and the data files `.json .yaml .xml` (with `LanguageOf`
  giving the language of the extension), text is `.log` and `.out`, a figure is every extension in
  `CanvasNetViewer.Extensions` (so `.vl.json` is a figure and `.json` is code), and everything else, including `.md`,
  `.markdown`, `.txt`, and an unknown extension, is Markdown, as it was before types existed. `TryParse` and `NameOf`
  read and write the names of `as`.
- **`FileEntry`** (record): what a list says about one entry of `Sources`: `Kind` (`as`, or `null` for the extension to
  decide), the listing options (`Language`, `Lines`, `Caption`, `Label`, `LineNumbers`, `Start`, `Highlight`), the
  figure options (`Width`, `Alt`, `Dpi`), and the `Source` file and `Line` where it is written, so that a problem found
  while the file is read names the line of the entry. `FileEntry.Markdown` is the entry of a file that is Markdown
  whatever its extension. `PartSpec.Entries` holds them by the entry text, for the entries that are not patterns the one
  file and for a pattern the options for every match.
- **`FileEntryReader`** (static): reads the map form of an entry (`path`, `as`, and the options) with the binder.
- **`OutputSpec`**, **`DocumentSpec`**: the output template and path; the metadata, parts, runs, theme, output, and
  strictness that the pipeline works from.
- **`AttachmentSpec`**, **`AttachmentEntry`**, **`AttachmentFile`**: the `attachments` key, one extra file of it, and a
  file that is read (name, bytes, media type, description, relationship); `AttachmentFile.NameOf`, `NameIn`,
  `CommonFolder`, `FullPath`, `IsValidName`, `MediaTypeOf`, and `TryParseRelationship` are its helpers (`NameIn`,
  `FullPath`, and `CommonFolder` make names relative to a folder, and are used by the loader and the compiler;
  `IsValidName` is used by the parser). `IsValidMediaType`, `NormalizeMediaType`, and `ToPdf` serve the attachments that
  a host holds in memory (`AttachmentSource`, see *Compiler Design*): the media type rule is not applied to the
  `media-type` of a project file, which stays free text.

Invariants: every path of a `ProjectFile` is resolved; a model exists only when the file had no error; a model has at
least one content part with files; the part ids are non-empty and unique; every part joins a run that exists (the
implicit run `main` always does); every attachment name that was written is a relative name.

#### Key Methods

`ProjectFile` records the one-based line of the `output` key (`OutputLine`), which `ProjectLoader` uses as the place of
the output template in a report. The place of the `metadata` key is kept by the `metadata` map itself (the place of its
key, see `DocumentMetadata.FromEntry`), for a Pandoc defaults file the `metadata` or `variables` key, which a report of
a missing field does not name (a key that is set in no file is located at the metadata source of the document itself,
see `DocumentMetadata.PlaceOfMetadata`).

##### ProjectFile.Parse(root, path, diagnostics, frame)

Reads the map with a `YamlBinder`: warns about unknown keys, checks `printmark` is `1`, reads each top-level key
(output, language, strict, severity, link base address, metadata files, theme files, resource path, inline metadata,
heading numbers and their depth, page runs, layout, parts or files, toc defaults, `pdfa`, and `attachments`), and
applies the top-level `toc` defaults to the table of contents parts. It reports an error for a part that joins an
undefined run. A project without usable content is an error (see *ReadParts*). When any error was added by this call it
returns null; otherwise the model. The parameter `frame` (default `false`) is true when `PandocImport` reads the
`x-printmark` frame of a Pandoc defaults file, or the project file that the frame names: the text `${input-files}` is
then a valid entry of `files` (kept as written, for the merge) and a map with neither `files` nor `parts` gets one
`body` part with it. In every other read the token is a `PM0012` error that says it belongs to the frame of a defaults
file.

`ReadSeverity` reads the `severity` key: a map whose keys are diagnostic codes (`SeverityPolicy.IsWellFormedCode`: `PM`
and four digits, upper case) and whose values are the lower-case words `info`, `warning`, and `error`
(`SeverityPolicy.TryParseLevel`; a quoted word is text and is accepted, a number, a flag, a list, or a map is not). A
key that is not written as a code, a level that is not one of the words, a value that is not text, and a value of
`severity` that is not a map are `PM0012` errors at the value. A key that is written as a code that
`DiagnosticCatalog` does not define is only a `PM0012` warning at the value and the entry is left out, because a file is
written against other versions of the library (an error in a strict project, like an unknown key); a retired code is
defined and is read. The key is read in every read of `Parse`, so the frame of a Pandoc defaults file and the native
project that the frame names carry it (the merge keeps it); a defaults file without a frame has none. It is not a theme
key: a shared theme must not change what fails a build.

##### ReadParts

Reads `files` or `parts` (both, or neither, is an error). The shorthand `files` list makes one content part named
`body`; an empty list is the error "The project has no content: 'files' lists no file". With `parts`, every part is
read; because generated parts (contents, lists, signatories, revisions) and covers need something to list or frame, at
least one content part with files is required, and a list of parts without one is the error "The project has no
content: 'parts' needs at least one content part with files". Both errors are PM0012 at the line of the list, so a
project with nothing to print is refused here once, and the loader does not have to guess.

##### ReadPart

Reads one part: the kind (default content), then every key valid for some kind but not this one is an error that names
the kind, then unknown keys warn. A generated kind (toc and the lists) reads `start`, `restart`, `title`, `depth`; a
signatories or revisions part reads its own keys; a content part needs `files`, and reads `each-file`, `numbered`, and
`appendix` (`true` makes its headings appendices; `false` when it is not written; a value that is not a switch is a
`PM0012` error, and the key on another kind is the error that names the kind; `PartSpec.Appendix` is kept by
`ProjectLoader` for each file of an `each-file` part and copied to `PartInput.Appendix`).
A content, signatories, or revisions part also reads `toc` (`ReadInToc`: `true` or `false`, true when it is not written;
a value that is not one is a `PM0012` error at the value, and the key on a cover, back cover, table of contents, or list
is the existing error that names the kind), and `ProjectLoader` keeps it when it expands an `each-file` part.
A revisions part also reads `show-empty` (`true` or `false`, true when it is not written; `PartSpec.ShowEmpty`): `false`
asks the compiler to leave the part out when the document has no revisions. A value that is not a switch is a `PM0012`
error at the value, and the key on any other kind of part is the existing `PM0012` error that names the kind; the key
is never an unknown key (`PM0013`). `ProjectLoader` copies the part unchanged, so the key survives loading.
A missing `id` becomes `part-{index}`; an `id` that is empty or only white space is an error at the line of the `id`
(an empty identifier could not name the part in diagnostics or fields), and a repeated `id` is an error.

##### ReadFileEntries and FileEntryReader

`ReadFileEntries` reads the `files` of a part: a single text, or a list whose entries are a text or a map. Each entry
gives the path text (resolved against the folder of the project, a pattern kept as a pattern) and a `FileEntry` with the
file and line of the entry; an entry of another shape is a `PM0012` error at the entry. `FileEntryReader.Read` reads a
map: it checks the keys (`PM0013` for an unknown key, `x-` keys are free), requires `path`, reads `as` (an unknown name
is a `PM0012` error), and reads each option into the entry. The type that decides which options apply is `as`, else the
type of the extension of the path when the path is one file; for a pattern with no `as` the type is not known, so its
options are not checked against a type. An option that the type does not take (`width` on code, `language` on text, any
option on Markdown) is a `PM0012` warning at the value that names what the type takes and is ignored. A value that
cannot be used is also a warning and is ignored: `lines` and `highlight` that `LineSpec.TryParse` refuses (the whole
file is shown, no line stands out), a `language` the highlighter does not know (`CodeHighlighter.IsKnown`), a `label`
that has not the prefix of its target (`lst:` for code and text, `fig:` for a figure), a `width` that
`PictureRef.ReadSize` cannot read, a `dpi` that is not 36 to 1200 or is on a picture that has no resolution. A value of
the wrong kind (`line-numbers: 3`) is an error through the binder. The input files of the frame of a Pandoc defaults
file are given the entry `FileEntry.Markdown` by `PandocImport`, so they stay Markdown.

##### ReadAttachments

Reads the switches, the default relationship, and the extra files (a path, or a map with `path`, `name`, `description`,
`media-type`, `relationship`). A `name` is checked with `AttachmentFile.IsValidName` when the file is read: an empty
name, a rooted or drive-relative name, a name with an empty part, `.`, or `..` part, and a name with `:` or a control
character is a PM0012 error at the line of the name, so such a name never reaches the file scope or the PDF file and
cannot raise an exception later. A relative name is kept as written.

##### ProjectPaths.TryResolve(text, baseFolder, fileFolder, out resolved, out problem)

An empty or white-space text is a problem. The token `${.}` is replaced by the folder of the file (or `.`); a text that
contained the token, or that is rooted, is not joined to the base folder; the result is normalized with FileScope's
`FsPath` and written with forward slashes. A `PathException` is a problem that names the text.

#### Error Handling

All problems are diagnostics added to the list the caller gives: errors for values that are wrong (shape, range, allowed
words, a number written as text, missing files in a content part, a project without content, empty or duplicate ids, an
unsafe attachment name, an undefined run), warnings for unknown keys. The parser never throws for the content of a
file. A `ProjectFile` is not created after an error, so later steps cannot work on a model that differs from what was
written. Numbers are read only from plain scalars: a quoted number is text and is refused where a number is needed.

#### Dependencies

- **YamlReader**: the node tree and the binder.
- **MarkdownParser**: `LineSpec` reads the ranges of `lines` and `highlight`.
- **CodeHighlighter**: `CodeHighlighter.IsKnown` tells a language that is known.
- **DocumentModel**: `PictureRef.ReadSize`, `PictureRef.TryReadDpi`, and `LineRange`.
- **CanvasNet** (Shared Package): `CanvasNetViewer.Extensions` is the list of the picture extensions.
- **DocumentMetadata**: the inline `metadata` key becomes a metadata tree.
- **LinkTargets** (Navigation): `LinkTargets.IsValidBaseUrl` checks the link base address.
- **Compiler**: `PdfALevel`, `Diagnostic`, and `DiagnosticCodes`.
- **PdfKit** (Shared Package): the associated-file relationship type; **FileScope** (Shared Package): `FsPath`.

#### Callers

`ProjectLoader` calls `Parse` and uses the model; `PandocImport` creates the same model (and calls `Parse` for the keys
of its frame); `MarkdownParser` uses `ProjectPaths` to resolve link paths; the Compiler unit reads parts, runs, and
attachment settings from the model.
