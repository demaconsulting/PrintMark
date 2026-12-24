### PandocImport

![Project Structure](ProjectView.svg)

The PandocImport unit reads a Pandoc defaults file into the project model. Its source file is `Project/PandocImport.cs`.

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

##### PandocImport.Parse(root, path, diagnostics)

Parameters: `root` (`YamlMap`, the root map of the defaults file, not null), `path` (`string`, the path of the defaults
file as the scope knows it, used for the name of the file in diagnostics and for the folder of `${.}`, not null), and
`diagnostics` (`List<Diagnostic>`, not null; receives every problem). Returns `ProjectFile?`.

Preconditions: the caller has read the file with `YamlReader` and got a map; an empty or non-map file is the caller's
case. No argument is null.

1. Reports keys: every key of the Pandoc defaults schema that is not mapped (`template`, `filters`, `css`, `pdf-engine`,
   the includes, and the rest of the list in `IgnoredKeys`) only steers Pandoc or its templates, which the theme
   replaces, so it is an Info (`PM0014`, never failing a strict build); any
   key that is neither mapped nor steering is an unknown key (`PM0013`) with the nearest key. Each report has the line
   of the key.
2. Resolves `input-files` and `input-file`, `metadata-files` and `metadata-file`, and `resource-path` relative to the
   working folder (the base folder of the scope), with `${.}` for the folder of the defaults file.
3. Reads `variables` and `metadata` as metadata and layers them, variables first, so that metadata wins.
4. `number-sections: true` turns heading numbers on.
5. Checks both `table-of-contents` and `toc` (each must be `true` or `false`, whichever order they are written in, and
   an error for one is reported even when the other is true); when either is true, adds one table of contents part
   (`toc`) with its depth from `toc-depth` (1 to 6), then one content part `body` with the input files; no input files
   is an error at the line where the map of the defaults starts.

Postconditions: the result is null after an error (any error reported during this call); otherwise a model with the
implicit run `main`, no theme files, and no overrides, whose parts are an optional `toc` part followed by the `body`
part. Diagnostics that are not errors do not make the result null.

#### Error Handling

Problems are diagnostics added to the list the caller gives, with the file and line of the key. A value of the wrong
shape is an error reported by the binder. The unit never throws for the content of a file and reads no file itself (it
only resolves paths).

#### Dependencies

- **YamlReader** (`YamlBinder`): typed access and key checking.
- **ProjectFile**: the model and `ProjectPaths`.
- **DocumentMetadata**: the metadata trees of `metadata` and `variables`.
- **Compiler**: `Diagnostic`, `DiagnosticSeverity`, and `DiagnosticCodes` (`PM0013` unknown key and `PM0014` ignored
  Pandoc key) for the reports.

#### Callers

`ProjectLoader` calls `Parse` when a project file has no `printmark` key.
