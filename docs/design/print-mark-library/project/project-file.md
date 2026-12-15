### ProjectFile

![Project Structure](ProjectView.svg)

The ProjectFile unit binds a native project file to the model of the project and resolves the paths in it. Its source
files are `Project/ProjectFile.cs` (the `ProjectPaths` helper and the `ProjectFile` model with its parser),
`Project/DocumentSpec.cs` (parts, page runs, output, and the specification the pipeline works from), and
`Project/AttachmentFile.cs` (attachment types and helpers).

#### Purpose

The unit turns the tree of a `printmark.yaml` file into typed values, and refuses what is wrong. It is the single place
that knows the keys, the kinds of parts, and the paths rules of the project format, so the loader and the pipeline work
with values and never with text.

#### Data Model

- **`ProjectPaths`** (static): resolves a path text against a folder (`${.}` is the folder of the file), normalizes to
  forward slashes, and tells whether a text is a glob pattern (`*`, `?`, or `[`).
- **`ProjectFile`** (record): `Path`, `Folder`, `Output` (template), `Language`, `MetadataFiles`, `Metadata`,
  `ThemeFiles`, `Overrides` (node tree), `ResourcePath`, `NumberHeadings`, `Runs`, `FirstPageSide`, `Strict`, and
  `Parts`, plus `HeadingDepth`, `TocDepth`, `TocTitle`, `HasPageRuns`, `LinkBaseUrl`, `LinkRootFolder`, `PdfA`, and
  `Attachments`.
- **`PartSpec`** (record): `Id`, `Kind` (`PartKind`: content, cover, back cover, table of contents, list of figures,
  list of tables, signatories, revisions), `Template`, `FirstTemplate`, `Start` (`PartStart`: any, next, recto, verso),
  `Run`, `Restart`, `Sources` (the entries as written, later the matched files), `EachFile`, `Numbered`, and for
  generated kinds `Title`, `Depth`, `Groups`, `Anchors`, and `SignatureFields`.
- **`RunSpec`** (record): `Style` (`PageNumberStyle`), `Start`, `Blanks` (`BlankPolicy`), `Prefix`.
- **`OutputSpec`**, **`DocumentSpec`**: the output template and path; the metadata, parts, runs, theme, output, and
  strictness that the pipeline works from.
- **`AttachmentSpec`**, **`AttachmentEntry`**, **`AttachmentFile`**: the `attachments` key, one extra file of it, and a
  file that is read (name, bytes, media type, description, relationship); `AttachmentFile.NameOf`, `MediaTypeOf`, and
  `TryParseRelationship` are its helpers.

Invariants: every path of a `ProjectFile` is resolved; a model exists only when the file had no error; the part ids are
unique; every part joins a run that exists (the implicit run `main` always does).

#### Key Methods

##### ProjectFile.Parse(root, path, diagnostics)

Reads the map with a `YamlBinder`: warns about unknown keys, checks `printmark` is `1`, reads each top-level key
(output, language, strict, link base address, metadata files, theme files, resource path, inline metadata, heading
numbers, page runs, layout, parts or files, toc defaults, `pdfa`, and `attachments`), and applies the top-level `toc`
defaults to the table of contents parts. It reports an error for a part that joins an undefined run. When any error was
added by this call it returns null; otherwise the model.

##### ReadPart

Reads one part: the kind (default content), then every key valid for some kind but not this one is an error that names
the kind, then unknown keys warn. A generated kind (toc and the lists) reads `start`, `restart`, `title`, `depth`; a
signatories or revisions part reads its own keys; a content part needs `files`, and reads `each-file` and `numbered`.
Missing `id` becomes `part-{index}`.

##### ProjectPaths.TryResolve(text, baseFolder, fileFolder, out resolved, out problem)

An empty or white-space text is a problem. The token `${.}` is replaced by the folder of the file (or `.`); a text that
contained the token, or that is rooted, is not joined to the base folder; the result is normalized with FileScope's
`FsPath` and written with forward slashes. A `PathException` is a problem that names the text.

#### Error Handling

All problems are diagnostics added to the list the caller gives: errors for values that are wrong (shape, range, allowed
words, missing files in a content part, duplicate ids, an undefined run), warnings for unknown keys. The parser never
throws for the content of a file. A `ProjectFile` is not created after an error, so later steps cannot work on a model
that differs from what was written.

#### Dependencies

- **YamlReader**: the node tree and the binder.
- **DocumentMetadata**: the inline `metadata` key becomes a metadata tree.
- **LinkTargets** (Navigation): `LinkTargets.IsValidBaseUrl` checks the link base address.
- **Compiler**: `PdfALevel`, `Diagnostic`, and `DiagnosticCodes`.
- **PdfKit** (Shared Package): the associated-file relationship type; **FileScope** (Shared Package): `FsPath`.

#### Callers

`ProjectLoader` calls `Parse` and uses the model; `PandocImport` creates the same model; `MarkdownParser` uses
`ProjectPaths` to resolve link paths; the Compiler unit reads parts, runs, and attachment settings from the model.
