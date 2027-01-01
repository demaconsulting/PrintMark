### PandocImport

![Project Structure](ProjectView.svg)

The PandocImport unit reads a Pandoc defaults file into the project model. Its source files are
`Project/PandocImport.cs` and `Project/PandocImport.Frame.cs` (the frame and the merge).

#### Purpose

Existing documentation is built with Pandoc defaults files (`definition.yaml`). The unit maps what has a counterpart,
reports what has none, and gives the same `ProjectFile` model as a native project, so the rest of the pipeline does not
know where a project came from.

#### Data Model

The unit is a stateless static class with two key lists: the keys that only steer Pandoc and are ignored, and the keys
that are mapped (`input-files` and `input-file`, `metadata-files` and `metadata-file`, `metadata`, `variables`,
`resource-path`, `table-of-contents`, `toc`, `toc-depth`, and `number-sections`). `template` is not mapped: it is the
first of the ignored keys, because the theme replaces it. The ignored list is the set of keys of the defaults files that
the Pandoc user's guide documents (its section on defaults files), together with the older names that earlier releases
accept: filters (`filters`, `lua-filter`), readers and writers (`from`, `to`, `reader`, `writer`, `output-file`), the
PDF engine (`pdf-engine`, `pdf-engine-opt`, `pdf-engine-opts`), citations (`citeproc`, `bibliography`, `csl`,
`citation-abbreviations`, `cite-method`, `natbib`, `biblatex`), includes (`include-in-header`, `include-before-body`,
`include-after-body`), logging and behavior of Pandoc itself (`verbosity`, `log-file`, `trace`, `sandbox`,
`fail-if-warnings`, `data-dir`, `defaults`, `dump-args`, `ignore-args`, `no-check-certificate`), the formats of other
writers (`css`, `epub-*`, `slide-level`, `split-level`, `chunk-template`, `incremental`, `ipynb-output`, `typst-inputs`,
`list-of-figures`, `list-of-tables`, and the like), and the layout options that PrintMark takes from its theme
(`columns`, `dpi`, `wrap`, `tab-stop`, `highlight-style`, `syntax-highlighting`, and the like); the list is in
`PandocImport.cs` and is checked by a test that holds the whole documented set. The result is a `ProjectFile` with a
folder equal to the folder of the defaults file, the metadata, the paths, the heading numbering flag, and the parts.

#### Key Methods

##### PandocImport.Parse(root, path, diagnostics, defaultsFileBase, loadProject)

Parameters: `root` (`YamlMap`, the root map of the defaults file, not null), `path` (`string`, the path of the defaults
file as the scope knows it, used for the name of the file in diagnostics and for the folder of `${.}`, not null),
`diagnostics` (`List<Diagnostic>`, not null; receives every problem), `defaultsFileBase` (`bool?`, the choice of the
host for the base folder, default `null`), and `loadProject` (`Func<string, ProjectFile?>?`, reads the native project
file that `x-printmark.project` names, default `null`). Returns `ProjectFile?`.

Preconditions: the caller has read the file with `YamlReader` and got a map; an empty or non-map file is the caller's
case. `root`, `path`, and `diagnostics` are not null.

1. Reports keys: every key of the Pandoc defaults schema that is not mapped (`template`, `filters`, `css`, `pdf-engine`,
   the includes, and the rest of the list in `IgnoredKeys`) only steers Pandoc or its templates, which the theme
   replaces, so it is an Info (`PM0014`, never failing a strict build); any
   key that is neither mapped nor steering is an unknown key (`PM0013`) with the nearest key. Each report has the line
   of the key. The key `x-printmark` is free-form by its prefix and is read in steps 2 and 6.
2. Chooses the base folder: the host choice if given, else `x-printmark.base` (`working` or `defaults-file`; any other
   value is an error), else the working folder. Reads `x-printmark.anchors` (`first` or `report`, the default; any other
   value is an error) the same way, for the model (`ProjectFile.AnchorsFirst`).
3. Resolves `input-files` and `input-file`, `metadata-files` and `metadata-file`, and `resource-path` relative to that
   base (the working folder is the base
   folder of the scope, so Pandoc paths stay as written), with `${.}` for the folder of the defaults file.
4. Reads `variables` and `metadata` as metadata and layers them, variables first, so that metadata wins.
5. `number-sections: true` turns heading numbers on.
6. Checks both `table-of-contents` and `toc` (each must be `true` or `false`, whichever order they are written in, and
   an error for one is reported even when the other is true). When `x-printmark` holds more than `base` and `anchors`,
   it is a frame (see "Base Folder and Frame" below) and the result is the merge of the frame with what steps 3 to 6
   read. Otherwise, when either key is true, adds one table of contents part (`toc`) with its depth from `toc-depth` (1
   to 6), then one content part `body` with the input files; no input files is an error at the line where the map of the
   defaults starts. Every input file is Markdown whatever its extension: the part's `Entries` hold `FileEntry.Markdown`
   for each input, and the merge with a frame (`WithMarkdownInputs`) does the same for the files that replace
   `${input-files}`, so the types by extension of a native project (typed files) never apply to Pandoc inputs.

Postconditions: the result is null after an error (any error reported during this call); otherwise a model with the
implicit run `main`, no theme files, and no overrides, whose parts are an optional `toc` part followed by the `body`
part (without a frame), or the parts of the frame. The model records the resolved `input-files` and, when the working
folder is the base and the defaults file lies in a folder, that folder, for the hint of a missing file. Diagnostics
that are not errors do not make the result null.

#### Base Folder and Frame

**Base.** Pandoc resolves relative paths against the working folder and the unit keeps that as the default, so that
every defaults file that builds today builds the same. The folder of the defaults file is chosen, from highest to
lowest priority, by the host (`ProjectOverrides.DefaultsFileBase`, the option `--pandoc-base`), by `x-printmark.base`,
and otherwise it is not chosen. It applies to `input-files`, `metadata-files`, and `resource-path`; `${.}` always
means the folder of the defaults file. The loader adds a hint to the missing-file error of a Pandoc input that exists
beside the defaults file; nothing is guessed or switched silently.

**Frame.** The keys of `x-printmark` other than `base`, `anchors`, and `project` are keys of a native project file. They
are read by `ProjectFile.Parse` from a synthetic root map (`printmark: 1` plus those entries), so the schema, the
errors, the line numbers, and the unknown-key hints are those of a project file; their paths are relative to the folder
of the defaults file, which is the folder of the model. `x-printmark.project` names a native project file instead (a
path relative to the defaults file, read by the loader through the scope and handed in as `loadProject`); the two forms
cannot be combined, except for `files`. The model of that file keeps its own path and folder. `anchors` is a setting of
the defaults file, not a key of a native project (a project file reports it as an unknown key); it is set on the model
of the frame, also when `project` names the native file, and also when `x-printmark` holds only `base` and `anchors`
(which is not a frame).

**Files next to `project`.** `x-printmark.files` may be written beside `project` (`WithFrameFiles`, called by
`ReadFrame` for the native project that `loadProject` returned). The entries are read by `ProjectFile.ReadFileEntries`
(internal, the reader of a native part, with the token allowed so that it can be refused with its own message), relative
to the folder of the defaults file whatever `base` is, so the types (`as`), the options, and the messages are those of a
native part. They are appended to the `Sources` and the `Entries` of the one content part of the shared project that
lists `${input-files}`, after the token, so that `Merge` puts them after the input files. The token among them is an
error; a shared project without such a part is an error ("the project has none"); more than one such part is left to
`Merge`, which reports it; an empty list changes nothing. A path that the part lists already is found by the loader's
check for a file listed twice. Every other native key next to `project` is still an error
(`cannot be combined ... except 'files'`). Without `project`, the inline frame already read its own `files`, and that is
unchanged.

**Input.** The text `${input-files}` as an entry of the `files` of one content part stands for the `input-files`, in the
order written, among any other entries. A frame with neither `files` nor `parts` gets one `body` part with the token.
The token with no `input-files` is an error; the token used twice is an error; `input-files` that no part uses are a
`PM0012` warning (an error in a strict project). Without `input-files` and without the token, a frame is a complete
project on its own.

**Merge rules.** The frame supplies everything a native project has, and the Pandoc keys add to it, in this fixed order:
metadata levels are `variables`, then `metadata`, then the `metadata` of the frame, the last winning key by key;
`metadata-files` and `resource-path` list the Pandoc entries first, then those of the frame; heading numbers are on
when `number-sections` or the frame says so; `table-of-contents` sets the depth (`toc-depth`) of each
table-of-contents part of the frame that has none, or, when the frame has none, adds a table of contents before the
part that receives the input; every other setting (`theme`, `overrides`, `parts`, `page-runs`, `layout`, `output`,
`language`, `strict`, `link-base-url`, `pdfa`, `attachments`) comes from the frame. The merge is a pure function.

**Not built.** A `printmark migrate` command that writes a native project from a defaults file is not part of the unit;
the frame and the mapping table of the user guide are the documented way to move a definition by hand.

#### Error Handling

Problems are diagnostics added to the list the caller gives, with the file and line of the key. A value of the wrong
shape is an error reported by the binder. The unit never throws for the content of a file and reads no file itself (it
only resolves paths); the native project that `x-printmark.project` names is read by the caller's `loadProject`.

#### Dependencies

- **YamlReader** (`YamlBinder`): typed access and key checking.
- **ProjectFile**: the model, `ProjectPaths`, and `ProjectFile.Parse` for the keys of the frame.
- **DocumentMetadata**: the metadata trees of `metadata` and `variables`.
- **Compiler**: `Diagnostic`, `DiagnosticSeverity`, and `DiagnosticCodes` (`PM0012` project file problem, `PM0013`
  unknown key, and `PM0014` ignored Pandoc key) for the reports.

#### Callers

`ProjectLoader` calls `Parse` when a project file has no `printmark` key, with the base choice of the overrides and a
reader for the project file of a frame.
