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

A defaults file has no `output`, no `theme`, and no `pdfa` of its own, so give the output with `--output` (or set
`output` in a shared project or an `x-printmark` frame, and choose the folder with `--output-dir`), and the look
with `--theme` (PrintMark uses its built-in theme otherwise), or put the settings in an `x-printmark` frame, see
*One Defaults File for a Full Document*. The other options of the tool, such as `--meta`, `--strict`, and `--pdfa`,
apply as they do for a native project.

## Where Relative Paths Start

Pandoc resolves the relative `input-files`, `metadata-files`, and `resource-path` against the working folder, and so
does PrintMark by default, so a defaults file that builds with Pandoc builds the same with PrintMark. Some repositories
write the paths the other way: bare names (`title.txt`, `generated/intro.md`) that are meant to be relative to the
folder of the defaults file. Run from the repository root, such a file fails with `PM0012 Input file 'title.txt' was not
found`, and the message adds where the file was found: `It was found beside the defaults file as
'docs/x/title.txt'`. The same message is given when `--file-access within` confines the paths (for example with
`--allow-root docs`), because the cause is the base and not the roots; an input that is really outside the allowed
roots is still reported as `outside the allowed roots`. Choose the folder of the defaults file in one of two ways:

- Write `x-printmark: {base: defaults-file}` in the defaults file. The values are `working` (the default) and
  `defaults-file`.
- Pass `--pandoc-base defaults-file` (or `working`) to `printmark`. The option beats the key, so a documentation build
  can switch every defaults file with one change to its command, without editing a file.

The base applies to `input-files`, `metadata-files`, and `resource-path` of the defaults file. `${.}` is always the
folder of the defaults file, with either base, and a native project is not affected. The default is not changed to
`defaults-file` because the same file is correct under Pandoc when it is run from its own folder. A host that uses the
library sets `ProjectOverrides.DefaultsFileBase` (`true`, `false`, or `null` to let the file decide).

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

A file that you name in `input-files` is an ordinary Markdown source, whatever its extension: the types by extension of
a native project (a `.cs` file as a listing, a `.log` file as text) do not apply to a defaults file, so a Pandoc build
is read as it always was. The `title.txt` of a Pandoc build is a Markdown file whose only content is a YAML block, so it
adds its values to the metadata and adds no text to the document. Because the path of every entry is relative to the
working folder (unless you choose the defaults file as the base), write `${.}` where you want a path that starts at the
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

## Pandoc Markdown That Is Read

The Markdown files of a Pandoc build are read as they are. Besides CommonMark, PrintMark reads these Pandoc constructs:
lists with letters, roman numerals, and parentheses (`(a)`, `iv.`, `#.`; a marker that could start a sentence is a list
only when a second item follows it), heading attributes (`{-}`, `{.unnumbered}`,
`{.unlisted}`), page breaks (`\newpage`, `\pagebreak`, `<pagebreak/>`), line blocks (lines that start with a bar),
simple, headerless, and multiline tables, and bracketed spans with attributes. See *Pandoc Syntax* in *Writing Markdown*
for the rules. A Pandoc attribute that PrintMark does not use is reported as `PM0051`, which is information, so a build
that is run with `--strict` does not fail on it.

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
filter reads (`imageClass`, `format`) are ignored and reported as a note (`PM0014`) that never fails a
strict build. The options of `canvasnet.lua` (`theme`, `scale`, `size`, `background`, `param-NAME`) are applied.

Pandoc makes one document of all the input files, so the identifier of a heading in one file may be the target of a link
`[text](#id)` in another. PrintMark follows that rule for a defaults file (and for every other document, unless a native
project sets `document-wide-links: false`): there is no key to import, because Pandoc has no way to turn it off. An
anchor that several files have is reported (`PM0043`, naming the file that Pandoc would pick, the first in document
order); write `x-printmark: {anchors: first}` in the defaults file to link to that file with no report, see *Anchors in
Other Files* in *Links, Contents, and Bookmarks*. The values are `report` (the default) and `first`; any other value is
a `PM0012` error. Native projects do not have the key.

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

## One Defaults File for a Full Document

A defaults file has no cover, signatories, revision history, theme, or `output`. The key `x-printmark` (the `x-` prefix
is free-form, so Pandoc ignores it) carries them, so one file can drive the whole document. Every key of the frame other
than `base`, `anchors`, and `project` is a key of a native project file (see *Project Files*), read with the same checks
and the same messages; its paths are relative to the folder of the defaults file. The text `${input-files}` as an entry
of `files` stands for the `input-files` of the defaults file, in the order written:

```yaml
input-files: [title.txt, introduction.md]
table-of-contents: true
toc-depth: 2
number-sections: true
metadata:
  revisions:
    - {version: "1.0", date: 2026-01-02, description: First release., author: Ann}
  approver:
    - {name: Carol Approver, role: Manager}
x-printmark:
  base: defaults-file
  theme: [../theme/dema.theme.yaml]
  output: "out/{title}.pdf"
  parts:
    - {id: cover, kind: cover}
    - {id: body, files: ["${input-files}"], start: next}
    - {id: rev, kind: revisions, start: next}
    - {id: sign, kind: signatories, start: next}
```

A frame with neither `files` nor `parts` has one body part for the input files, so `x-printmark: {theme: [dema.yaml]}`
alone styles a defaults file. To keep the settings in a native project that other documents share, name it instead:
`x-printmark: {project: ../printmark.yaml}`, a path relative to the defaults file, whose `files` entry (or part) holds
`${input-files}` where the input goes. `project` cannot be combined with the other keys of the frame, except `files`,
and the project file keeps its own folder, so its paths are relative to it. The `output` of the shared project is
expanded from the metadata of each document, so every document that imports it is named by the same convention; the
project folder is where that file lands by default, so a shared project in another folder needs `--output-dir <folder>`
to choose the folder (see *Output Name and Output Folder* in *Project Files*):

```yaml
input-files: [title.txt, overview.md]
x-printmark: {project: ../theme/shared.yaml, base: defaults-file}
```

A collection can add typed files of its own to the shared project with `files` next to `project`. The entries are the
same as in a native part (a path, or a map with `as`, `lines`, `caption`, `label`, ...), their paths are relative to the
defaults file, and they are added after the input files, to the part of the shared project that lists `${input-files}`:

```yaml
input-files: [title.txt, overview.md]
x-printmark:
  project: ../theme/shared.yaml
  base: defaults-file
  files:
    - {path: rules/limits.inc, as: code, caption: The limits of this collection}
    - appendix.md
```

The shared project must have exactly one content part with `${input-files}` (without it the frame is an error, because
there is nowhere to add the files), the token cannot be listed in the frame `files`, and a path that the part lists
already is the usual error for a file listed twice. Any other key of the frame, such as `theme` or `parts`, still
belongs in the shared project (or in a frame without `project`).

The two sources are merged by fixed rules:

| What | Rule |
| ------------------------------- | ------------------------------------------------------------------------------ |
| Metadata | `variables`, then `metadata`, then the frame `metadata`: the last wins, key by key |
| `metadata-files`, `resource-path` | The entries of the defaults file first, then those of the frame |
| Heading numbers | On when `number-sections` is true or the frame turns them on |
| `table-of-contents`, `toc-depth` | The depth of each frame `toc` part without one, else a new `toc` part |
| Everything else | From the frame (`theme`, `parts`, `output`, `page-runs`, `pdfa`, `strict`, ...) |

Input files that no part uses are a warning (`PM0012`, an error with `--strict`), and `${input-files}` without
`input-files`, or used twice, is an error. Outside a frame, the token is an error that says where it belongs.

## Moving to a Native Project

There is no command that writes a native project from a defaults file; the move is a manual edit, and the frame above
is its first step, because it keeps the one file working while you add keys. When you want a native
project, write a `printmark.yaml` that lists the same files and use this table:

| Defaults file | Native `printmark.yaml` |
| ------------------------------------ | ------------------------------------------------------------ |
| `input-files` | `files`, or the `files` of a content part (paths relative to the project file) |
| `metadata-files` | `metadata-files` |
| `metadata`, `variables` | `metadata` (put `variables` first, then `metadata`, into one map) |
| `resource-path` | `resource-path` |
| `number-sections` | `heading-numbers: {enabled: true}` |
| `table-of-contents`, `toc-depth` | A part `{id: contents, kind: toc, depth: N}` before the body |
| `x-printmark.<key>` | `<key>` at the top level of the project |
| `template`, `filters`, `css`, and the other keys that only steer Pandoc | Nothing: the theme replaces them |
| the output file you pass to Pandoc | `output` |

The conversion is mechanical:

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
