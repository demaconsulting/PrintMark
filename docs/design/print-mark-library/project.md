## Project

![Project Structure](ProjectView.svg)

The Project subsystem describes one document as a project: the Markdown files in order, grouped into parts, with
metadata, theme files, page runs, an output name, and the files to embed. It reads this description from a native
`printmark.yaml` project file or from a Pandoc defaults file, reads every file it names through the (content) file scope
of the caller, and reports every mistake as a diagnostic with a file and a line. The root project file itself may be
read through a separate host scope (`PrintMarkProject.Load(hostScope, contentScope, ...)`), because it is chosen by
whoever runs the build and is not content: that is the one deliberate relaxation of confinement of the subsystem, and a
project file cannot widen what it may read, because everything it names still goes through the content scope. Its source
folder is `Project/`; the value types of the metadata (`MetaValue.cs`) and the public face of a loaded project
(`PrintMarkProject.cs`, `ProjectOverrides.cs`) are described in *DocumentMetadata Design* and *Compiler Design*.

### Overview

The subsystem has five units:

- **YamlReader**: reads the strict YAML 1.2 (Core schema) of project, metadata, and front matter files into a tree of
  nodes with positions (`YamlNode`), and gives typed access to the tree with diagnostics (`YamlBinder`).
- **ProjectFile**: binds the tree of a native project file to the model of the project (`ProjectFile`, `PartSpec`,
  `RunSpec`, `AttachmentSpec`) and resolves its paths (`ProjectPaths`); also holds the specification that the pipeline
  uses (`DocumentSpec`).
- **ProjectLoader**: the entry point of the subsystem. It detects the kind of file, reads everything the project names
  through the scope, expands the files, layers the metadata and the theme, works out the output path, reads the
  attachments, and applies strict mode.
- **PandocImport**: reads a Pandoc defaults file into the same model.
- **DocumentMetadata**: the metadata tree, its layering, and its mapping to the PDF document information.

The central design choice is that every file of a project is *data from outside the program*. The reader therefore
accepts YAML 1.2 with hard limits and gives a tree that the binders interpret; the binders never throw for
a mistake of the author but report it; and all file access goes through the `Scope` that the caller owns, so the
caller's link mode and roots govern what a project may read.

The limits of the reader are fixed numbers and each is inclusive: a text of at most 1,048,576 characters (1 MiB), a
nesting of at most 32 levels (the root map is level 1, and a scalar counts as a level), and at most 50,000 nodes (every
scalar, sequence, and map counts). A text, nesting, or node count of exactly the limit is accepted; one more is rejected
with a `PM0012` error that names the limit and the line, and no tree. Anchors and aliases are accepted within these
limits, because every node that an alias repeats counts against the node limit, so an alias bomb is stopped at the
limit; an alias of an unknown anchor, or of a node that contains it, is refused. The reader also refuses what a project
does not need and could use to hide content: tags, merge keys, duplicate keys, a second document with content, and the
null spellings `~`, `null`, `Null`, and `NULL` both as a value and as a key (a quoted spelling is text).

### Interfaces

Exposed publicly (through the Compiler unit): `PrintMarkProject.Load` and `LoadFiles`, `ProjectOverrides`, and on the
project `Diagnostics`, `HasErrors`, `Metadata`, `ResolvedOutputPath`, `InputFiles`, and `ConfigurationFiles` (the
project files, theme files, and files that themes extend, which the load read, for information) and the read log
(`ProjectOverrides.ReadLog`, which the load fills with every file that it reads, by file identity). Exposed internally:
the specification (`DocumentSpec` with its parts, runs, theme, output, and strictness), the sources that were read, the
PDF information, the layered theme tree, the loaded fonts, the images of the page layers, and the attachments.

Consumed: the file scope (FileScope), SharpYaml (through the reader only), `MarkdownParser` (to obtain the front matter
of the sources), the theme layering and binding of the Theming subsystem, `FieldTemplate` (to expand the output name),
`CustomFonts` and `ImageLibrary` (Layout), and `PrintMarkCompiler.IsLanguageTag`.

The `toc` key of a part reaches the rest of the program as `PartSpec.InToc` (internal, read by the compiler and handed
to the layout in `PartInput.InToc`), described under *The part key toc* below.

### Design

`ProjectLoader.Load(hostScope, contentScope, path, overrides)` (with one scope for both when the caller gives one) reads
the project file as text through the host scope, hands it to `YamlReader`, and looks at the
root: a map with the key `printmark` goes to `ProjectFile.Parse`, any other map goes to `PandocImport.Parse`; both give
the same `ProjectFile` model or null after an error. The loader then reads the Markdown files part by part (expanding
patterns), layers the four levels of metadata (front matter through `MarkdownParser`, then metadata files read with
`YamlReader`, then the project, then the command line) with `DocumentMetadata`, layers and binds the theme, expands the
output name, reads the attachments, and returns a `PrintMarkProject`.

A project must have something to print. `ProjectFile.Parse` reports an error when `files` is empty, when `parts` has no
content part with files (generated and template-only parts alone are not enough), and when a part has an empty or
white-space `id`; a part with no `id` is named by its position. The `name` of an attachment is checked when the file is
read, so a rooted, drive-relative, empty, or `..` name, or a name with `:` or a control character, is a `PM0012` error
at its line before any file is touched. Both kinds of project file reach the same model, and the Pandoc importer maps
`table-of-contents` and `toc` (each is validated whichever order they come in; one table of contents part results when
either is true) and ignores the keys of the Pandoc defaults schema that steer Pandoc or its templates only (`template`
included), as the information `PM0014`.

Reading the files is done with these rules:

- A pattern in `files` is expanded in ordinal order. A pattern that matches nothing is reported once, as one `PM0012`
  warning that names the pattern and the part; the file scope's own "no match" report is not repeated.
- A file that is listed twice is reported once, whatever its spelling. Two paths name one file when they have the same
  file identity (volume and file index, which links and hard links share), else the same real path; the comparison
  follows the case rules of the platform. The output file is compared with the inputs in the same way, so an output that
  is an input under another spelling is refused.
- The names of the attachments are relative to the folder of the project file, with forward slashes; a file outside the
  folder keeps only its file name, and an explicit `name` is used as written. The folder and the file are compared as
  full paths, so a path that goes up with `..` and comes back into the folder is below it, and a name never depends on
  the working folder: the same project gives identical bytes from any working folder. Two extra files that have the same
  name (for example `n.txt` in two folders outside the project folder) are the error for a name used twice; give one of
  them a `name`. When the compiler embeds the sources of plain files, with no project, the names are relative to the
  common parent folder of the inputs (compared as full paths too).
- The `overrides` of a project name fonts and images relative to the project folder; they are resolved with
  `ThemeLayers.ResolveResources` against the folder of the project file and then the resource path, which is the rule
  that a theme file gets against its own folder, so a font or image of the overrides is found where the project file
  is and not where the program was started.
- An output name that uses a field that is known only after the pages are laid out (`{page}`, `{pages}`) is refused
  with a `PM0016` error and gives no resolved path.
- A caller can choose the folder of the output with `ProjectOverrides.OutputDirectory` (the `--output-dir` option of the
  tool): the name is worked out exactly as above (so the shared project of many Pandoc defaults files can keep the
  naming convention) and joined to that folder instead of the folder of the project. A project without an `output` has
  no file name for the folder to hold, and none is invented (not from the title): the load reports a `PM0012` error
  that names the folder and the missing `output`, and gives no path. The folder is the caller's, so the loader does not
  confine or create it, and it is refused,
  with `ArgumentException` at the public entry points (`PrintMarkProject.Load` and `LoadFiles`, before any file is
  read), when it is empty or white space or when `Output` is set as well.
- The output name may also read the constants of the theme as `{theme.name}`. The loader layers and binds the theme
  before it expands the output name, so the constants are those of the theme files, the `--theme` file, and the
  `overrides` of the project, layered in that order (a higher layer wins by name); it hands them to the field context
  of the output name, and it hands over no metadata for the `theme.` prefix, so no metadata source (front matter,
  metadata files, the project, or `--meta`) can change a constant. Like every other field value, the value of a
  constant is sanitized as a file name part (characters that a file name cannot hold become `-`, and the value cannot
  contain `..`), and a constant that is not defined is a missing field (`PM0015`, an information, expanded to its
  default or to nothing), not an error (a note, or a warning in strict mode); the exception is the output name, where
  a field without a value and a constant that is not defined are an error in every mode (a `PM0012` that names the field
  and the line of `output`, and no path), because the output name decides where the file is written (see *ProjectLoader
  Design*, step 6).

#### The part key toc

The `toc` key of a part says whether the headings of the part are listed in the generated table of contents. The
contract is:

- **Allowed kinds**: a content part, a signatories part, and a revisions part (these can have headings). The key on any
  other kind (a cover, a back cover, a table of contents, a list of figures, or a list of tables) is a `PM0012` error
  with the file and the line of the key that names the kind of the part.
- **Value and default**: `true` or `false` (the booleans of the YAML 1.2 Core schema, also written `True`, `TRUE`,
  `False`, or `FALSE`; `yes` and the other booleans of YAML 1.1 are text); a value that is neither is a `PM0012` error
  with the file and line of the value, and the part stays listed (it is never hidden by a value that was not
  understood). A part that does not write the key is listed (`true`).
- **Propagation**: `ProjectFile` stores the value as `PartSpec.InToc`; an each-file part is expanded into one part per
  file and every expanded part carries the value of the part it came from (also when the key is not written, which gives
  `true`). The compiler copies `InToc` into `PartInput.InToc`, and the Paginator leaves the heading marks of a part
  whose `InToc` is false out of the generated contents while it still lays the part out in full, with its destinations,
  outline entries, and its figures and tables in the lists (*Paginator Design*).
- **Interface**: `InToc` is internal. It is not a public property of the project; the only observable effects are the
  entries of the generated contents.

Every diagnostic of every unit uses the code `PM0012` for a problem of a file, `PM0013` for an unknown key, `PM0014` for
a Pandoc key that is ignored, and `PM0015` for a field with no value. A problem found by `YamlReader` has the file and
line of the YAML; a problem of a value found by a binder has the file and line of the node; front matter has the line
offset of the block so that the line is the line of the Markdown file.

The last step of loading applies strict mode, which is asked for by `strict: true` in the project file or by the command
line. Every warning of the loading stages becomes an error: an unknown key (`PM0013`), a pattern that matches nothing,
and the like, except a missing field (`PM0015`), which is Info, and a Warning in strict mode, and never an Error (the
`ApplyStrict` step leaves it alone; the output name is the one exception: a field of it without a value is refused with
`PM0012` in every mode before that step). Info stays Info (the ignored Pandoc keys, `PM0014`, `template`
included, are Info and never fail a strict load),
and the warnings of the layout stage are not seen by the loader and stay warnings (the compiler makes the image problems
of that stage errors in a strict project, see *Compiler Design*); in strict mode the Markdown parser makes an unresolved
link (`PM0006`) and a missing link target (`PM0028`) errors, which is described in *MarkdownParser Design*. A project
file that cannot be used at all still gets the strict rule for its diagnostics: the loader reads `strict` from the root
of the file (or the command line) before it gives up, and returns the failed project with its warnings made into errors.

A per-code severity override (the `severity` key of the project file, then `ProjectOverrides.SeverityOverrides`) is the
last step of loading, after strict mode: the code that it names has the asked severity, whatever strict mode made of
it, in both directions, and the loader keeps the maps for the compilation. The overrides of the host may set any level;
the key of the file is content, so the strict mode of the host is a floor under it (the file may raise a code, and may
lower one only without `ProjectOverrides.Strict`, with the note `PM0057` for an entry that was refused). An error of
loading is never lowered, because a project with an error is not compiled and the error may stand for a model that is
missing; a warning raised to an error makes the project have errors. See *ProjectLoader Design* and *ProjectFile
Design*.

The units depend only downward: `ProjectLoader` uses `ProjectFile`, `PandocImport`, `YamlReader`, and
`DocumentMetadata`; `ProjectFile` and `PandocImport` use `YamlReader` and `DocumentMetadata`; `YamlReader` uses only the
YAML library. The subsystem keeps no state between calls; each call works on its own data, so loading is safe from
several threads.
