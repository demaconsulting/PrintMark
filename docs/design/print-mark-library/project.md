## Project

![Project Structure](ProjectView.svg)

The Project subsystem describes one document as a project: the Markdown files in order, grouped into parts, with
metadata, theme files, page runs, an output name, and the files to embed. It reads this description from a native
`printmark.yaml` project file or from a Pandoc defaults file, reads every file it names through the file scope of the
caller, and reports every mistake as a diagnostic with a file and a line. Its source folder is `Project/`; the value
types of the metadata (`MetaValue.cs`) and the public face of a loaded project (`PrintMarkProject.cs`,
`ProjectOverrides.cs`) are described in *DocumentMetadata Design* and *Compiler Design*.

### Overview

The subsystem has five units:

- **YamlReader**: reads the restricted YAML of project, metadata, and front matter files into a tree of nodes with
  positions (`YamlNode`), and gives typed access to the tree with diagnostics (`YamlBinder`).
- **ProjectFile**: binds the tree of a native project file to the model of the project (`ProjectFile`, `PartSpec`,
  `RunSpec`, `AttachmentSpec`) and resolves its paths (`ProjectPaths`); also holds the specification that the pipeline
  uses (`DocumentSpec`).
- **ProjectLoader**: the entry point of the subsystem. It detects the kind of file, reads everything the project names
  through the scope, expands the files, layers the metadata and the theme, works out the output path, reads the
  attachments, and applies strict mode.
- **PandocImport**: reads a Pandoc defaults file into the same model.
- **DocumentMetadata**: the metadata tree, its layering, and its mapping to the PDF document information.

The central design choice is that every file of a project is *data from outside the program*. The reader therefore
accepts a small subset of YAML with hard limits and gives a tree that the binders interpret; the binders never throw for
a mistake of the author but report it; and all file access goes through the `Scope` that the caller owns, so the
caller's link mode and roots govern what a project may read.

### Interfaces

Exposed publicly (through the Compiler unit): `PrintMarkProject.Load` and `LoadFiles`, `ProjectOverrides`, and on the
project `Diagnostics`, `HasErrors`, `Metadata`, `ResolvedOutputPath`, and `InputFiles`. Exposed internally: the
specification (`DocumentSpec` with its parts, runs, theme, output, and strictness), the sources that were read, the PDF
information, the layered theme tree, the loaded fonts, the images of the page layers, and the attachments.

Consumed: the file scope (FileScope), YamlDotNet (through the reader only), `MarkdownParser` (to obtain the front matter
of the sources), the theme layering and binding of the Theming subsystem, `FieldTemplate` (to expand the output name),
`CustomFonts` and `ImageLibrary` (Layout), and `PrintMarkCompiler.IsLanguageTag`.

### Design

`ProjectLoader.Load(scope, path, overrides)` reads the project file as text, hands it to `YamlReader`, and looks at the
root: a map with the key `printmark` goes to `ProjectFile.Parse`, any other map goes to `PandocImport.Parse`; both give
the same `ProjectFile` model or null after an error. The loader then reads the Markdown files part by part (expanding
patterns), layers the four levels of metadata (front matter through `MarkdownParser`, then metadata files read with
`YamlReader`, then the project, then the command line) with `DocumentMetadata`, layers and binds the theme, expands the
output name, reads the attachments, and returns a `PrintMarkProject`.

Every diagnostic of every unit uses the code `PM0012` for a problem of a file, `PM0013` for an unknown key, `PM0014` for
a Pandoc key that is ignored, and `PM0015` for a field with no value. A problem found by `YamlReader` has the file and
line of the YAML; a problem of a value found by a binder has the file and line of the node; front matter has the line
offset of the block so that the line is the line of the Markdown file. The last step of loading applies strict mode:
when the project or the command line asks for it, every warning becomes an error, and a missing field becomes a warning
first.

The units depend only downward: `ProjectLoader` uses `ProjectFile`, `PandocImport`, `YamlReader`, and
`DocumentMetadata`; `ProjectFile` and `PandocImport` use `YamlReader` and `DocumentMetadata`; `YamlReader` uses only the
YAML library. The subsystem keeps no state between calls; each call works on its own data, so loading is safe from
several threads.
