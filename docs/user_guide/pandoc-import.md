# Importing Pandoc Defaults Files

A repository that builds documents with Pandoc already has a defaults file, usually named `definition.yaml`, that lists
the input files, and a `title.txt` with a YAML metadata block. PrintMark reads such a file directly, so you can build
the same sources with `printmark` while you decide whether to move to a native project. This chapter lists what is
imported, what is ignored, and how the order of the metadata differs from Pandoc.

## Using a Defaults File

Name the defaults file as you would name a project file. A YAML file that has no top-level `printmark` key is read as
Pandoc defaults. Because Pandoc paths are relative to the working folder, run the tool from the folder that the defaults
file expects, which is the repository root for the files of this repository:

```bash
printmark docs/user_guide/definition.yaml --output guide.pdf --theme docs/theme/dema.theme.yaml
```

A defaults file has no `output`, no `theme`, and no `pdfa`, so give the output with `--output`, and the look with
`--theme` (PrintMark uses its built-in theme otherwise). The other options of the tool, such as `--meta`, `--strict`,
and `--pdfa`, apply as they do for a native project.

## Example

```yaml
resource-path:
  - docs/user_guide
  - docs/images
input-files:
  - docs/user_guide/title.txt
  - docs/user_guide/introduction.md
template: template.html
table-of-contents: true
toc-depth: 2
number-sections: true
embed-resources: true
filters:
  - docs/filters/canvasnet.lua
metadata:
  version: "1.2"
```

The run reports what it does not use, and still writes the PDF file:

```text
Info: docs/user_guide/definition.yaml:8: PM0014: The Pandoc key 'template' has no effect in PrintMark and is ignored: the
theme lays pages out.
Info: docs/user_guide/definition.yaml:12: PM0014: The Pandoc key 'embed-resources' has no effect in PrintMark and is
ignored.
Info: docs/user_guide/definition.yaml:14: PM0014: The Pandoc key 'filters' has no effect in PrintMark and is ignored.
Wrote out/guide.pdf (2 pages)
```

## What Maps to What

| Pandoc key | PrintMark |
| ---------------------- | ----------------------------------------------------------------------------- |
| `input-files` | One content part with the id `body`, with the files in the order given |
| `metadata-files` | The metadata files of the project |
| `metadata` | The inline metadata of the project |
| `variables` | Metadata, at a lower level than `metadata` |
| `resource-path` | The resource path of the project |
| `number-sections` | `heading-numbers: {enabled: true}` |
| `table-of-contents`, `toc` | A `toc` part with the id `toc` before the body |
| `toc-depth` | The `depth` of that contents part, 1 to 6 |

A file that you name in `input-files` is an ordinary Markdown source. The `title.txt` of a Pandoc build is a Markdown
file whose only content is a YAML block, so it adds its values to the metadata and adds no text to the document.
Because the path of every entry is relative to the working folder, write `${.}` where you want a path that starts at the
folder of the defaults file instead.

Pandoc's heading attributes carry over: a heading that ends in `{#id .appendix}` (or `{.appendix}`) in a source of a
Pandoc build starts the lettered appendices in PrintMark too, when the headings are numbered (`number-sections`); the
`appendix: true` key of a native part does the same for a whole part, see *Moving to a Native Project*.

The cross-references of the pandoc-crossref filter work without the filter: `@fig:id`, `@tbl:id`, `@sec:id`, `@eq:id`,
`@lst:id`, the group `[@fig:a; @fig:b]`, the capitalized `@Fig:id`, and the suppressed prefix `[-@fig:id]`, with the
labels `{#fig:id}`, `{#tbl:id}`, `{#lst:id}`, and `{#sec:id}` on their targets, see *Cross-References* in *Writing
Markdown*. The words of the references (`figPrefix`, `tblPrefix`, `secPrefix`, `eqnPrefix`, `lstPrefix` in the metadata
of a Pandoc defaults file) are not read from the metadata: set them in the `cross-references` section of a theme, see
*Themes*. The metadata keys stay available as fields and are never an error.

The metadata that PrintMark writes into the PDF file comes from the keys of the combined metadata, see *Metadata and
Fields*: `title`, `author`, `subject` (else `description`), `keywords`, and `language` (else `lang`). Every other key is
available as a field.

## What Is Ignored

The Pandoc keys that only steer Pandoc or its templates have no effect and are reported as a note (`PM0014`, severity
Info) that never fails a strict build: `template`, `filters`, `lua-filter`, `css`, `pdf-engine`, `pdf-engine-opt`,
`include-in-header`, `include-before-body`, `include-after-body`, `embed-resources`, `self-contained`, `standalone`,
`from`, `to`, `reader`, `writer`, `output-file`, `verbosity`, `data-dir`, `defaults`, `shift-heading-level-by`,
`highlight-style`, `top-level-division`, `columns`, `dpi`, `eol`, `wrap`, `tab-stop`, `preserve-tabs`,
`strip-comments`, and the other keys of the Pandoc defaults schema (the full list is in `printmark help project
pandoc`). The `template` key is a note like the others, because a Pandoc template decides the look of a Pandoc document
and PrintMark decides it with a theme, so a definition written for Pandoc builds strictly without being edited. Any
other key is an unknown key (`PM0013`), a warning, with a suggestion when a known key is close. A defaults file with no
`input-files` is an error (`PM0012`).

Diagrams that a Pandoc filter draws, such as a `canvasnet.lua` filter, are drawn by PrintMark itself from the fenced
blocks of the Markdown, see *Writing Markdown*, so the filter is not needed. This includes the brace form that the
`mermaid-filter` convention uses (a fence opened with `{.mermaid caption="..." imageClass=mermaid format=svg}`, and
`{.plantuml}`, `{.puml}`, `{.vega-lite}`): it is the same figure as the plain form, and the attributes that only a
filter reads (`imageClass`, `format`, `background`) are ignored and reported as a note (`PM0014`) that never fails a
strict build.

Pandoc makes one document of all the input files, so the identifier of a heading in one file may be the target of a link
`[text](#id)` in another. PrintMark follows that rule for a defaults file (and for every other document, unless a native
project sets `document-wide-links: false`): there is no key to import, because Pandoc has no way to turn it off. An
anchor that several files have is reported (`PM0043`), see *Anchors in Other Files* in *Links, Contents, and Bookmarks*.

## Metadata Precedence Differs from Pandoc

The levels of metadata are the same ideas as in Pandoc, but they are stacked in a different order, on purpose. From the
lowest to the highest level, a value that is written in more than one place is taken from:

1. The YAML front matter of the Markdown input files, in the order of the files; a later file replaces an earlier one.
2. The `metadata-files`, in order.
3. The `variables` of a defaults file, and the `language` of a native project; each is below the next level.
4. The `metadata` of the defaults file, or the `metadata` of the native project.
5. The command line: `--meta`, then `--subject`, `--language`, `--keywords`, and last `--title` and `--author`.

In Pandoc, the metadata block that is written inside a document beats a `--metadata-file`. In PrintMark, the front
matter of the input files is the lowest level, and the metadata files and the project override it. The reason is that a
project is the place where a document is configured, while the front matter that travels with a Markdown file is a
default that the file brings with it: a project can then fix the document number, the version, or the title of a
document without editing the files that other documents share. Maps merge by key at every level, and a scalar or a
list replaces the value below it. When you move a Pandoc build to PrintMark and a value in a front matter block is
also set in a metadata file, expect the metadata file to win, and remove the duplicate if you want the value of the
front matter.

## Moving to a Native Project

A defaults file does not have parts, page runs, a theme, a cover, signatures, or attachments. To use them, write a
native project that lists the same files, and add the keys that you need. The conversion is mechanical:

```yaml
---
printmark: 1
output: guide.pdf
theme: [../theme/dema.theme.yaml]
resource-path: [../images]
heading-numbers: {enabled: true, depth: 3}
parts:
  - {id: contents, kind: toc, title: Contents, depth: 2}
  - id: guide
    start: next
    files: [title.txt, introduction.md]
```

The paths of a native project are relative to the project file, and the project has its own `output`, so a native
project builds with `printmark printmark.yaml` from any folder.
