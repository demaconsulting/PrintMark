---
title: Pandoc defaults
summary: Which Pandoc defaults keys PrintMark reads, which it ignores, and how paths work.
tags:
  - authoring
  - project
see-also:
  - project/schema
  - metadata
  - errors/codes
examples:
  - name: defaults
    kind: source
    language: yaml
    save-as: definition.yaml
    description: A defaults file with a contents page, metadata, and a frame with a cover, theme, and signatories.
    content: |
      input-files:
        - title.txt
        - intro.txt
      table-of-contents: true
      toc-depth: 2
      number-sections: true
      metadata:
        author: A. Writer
        approver:
          - {name: C. Approver, role: Manager}
      x-printmark:
        base: defaults-file
        theme: [brand.theme.yaml]
        parts:
          - {id: cover, kind: cover}
          - {id: body, files: ["${input-files}"], start: next}
          - {id: sign, kind: signatories, start: next}
  - name: brand
    kind: source
    language: yaml
    save-as: brand.theme.yaml
    description: The theme that the frame names; its path is relative to the defaults file.
    content: |
      printmark-theme: 1
      typography:
        justify: true
  - name: title
    kind: source
    language: markdown
    save-as: title.txt
    description: An ordinary input file whose front matter is the lowest level of the metadata.
    content: |
      ---
      title: Imported Guide
      ---
  - name: intro
    kind: source
    language: markdown
    save-as: intro.txt
    description: The Markdown text of the document.
    content: |
      # Introduction

      Pandoc defaults files are also projects.
---
A YAML file without the top-level key `printmark: 1` is read as a Pandoc defaults file, so that a document built with
Pandoc can move to PrintMark without a new project file. The example [[#defaults]] shows the keys that
matter, with the input files [[#title]] and [[#intro]].

## Keys that are read

| Key | Meaning |
| --- | --- |
| `input-files` | One body part; every file is Markdown. Required unless a frame lists files. |
| `metadata-files`, `resource-path` | As in a native project. |
| `metadata`, `variables` | Metadata maps; `variables` has the lower priority. |
| `number-sections` | Numbers the headings, like `heading-numbers`. |
| `table-of-contents` or `toc` | Adds a contents part with the id `toc` before the body. |
| `toc-depth` | Depth 1 to 6; read only when the contents page is on. |

## Keys that are ignored or unknown

Every other Pandoc key only steers Pandoc or its templates; the theme replaces it: for
example `template`, `filters`, `css`, `pdf-engine`, the include keys, `standalone`, `embed-resources`, `from`, `to`,
`citeproc`, and `highlight-style`. Each is reported once as `PM0014` information and never fails a strict build, so a
definition written for Pandoc builds strictly without being edited. Any other key is the warning `PM0013`, except keys
that start with `x-`. A defaults file cannot set `output`, `theme`, `pdfa`, `language`, `strict`, or `attachments`; a
host sets them through its options, or the file sets them in its `x-printmark` frame (below).

## Paths

By default, paths in a defaults file (`input-files`, `metadata-files`, `resource-path`) are relative to the working
folder of the host, as in Pandoc. `${.}` is the folder of the defaults file, under
either base. To resolve them against the defaults file instead, choose the base `defaults-file`: the host's choice
(`ProjectOverrides.DefaultsFileBase`, or the tool option) beats the key `x-printmark: {base: defaults-file}`,
which beats the default `working`. When an input file is not found, or a confined file scope puts it outside the
roots, but it exists beside the defaults file, the `PM0012` message names where it was found and how to choose the
base; nothing is guessed.

## The x-printmark frame

The key `x-printmark` (free-form to Pandoc) turns a defaults file into a full project, as the example
[[#defaults]] with the theme [[#brand]] does. Its keys other than `base`, `anchors`, and `project`
are the keys of a native project (see [[project/schema]]), checked with the same messages (an unknown key
is `PM0013`); their paths are relative to the folder of the defaults file.

- **Input.** `${input-files}` as an entry of the `files` of one content part stands for the `input-files`, in order. A
  frame with no `files` and no `parts` has one body part for them. Unused `input-files` are a `PM0012` warning (an
  error in strict mode); the token without `input-files`, used twice, or outside a frame is a `PM0012` error.
- **A shared project.** `x-printmark: {project: ../printmark.yaml}` loads that native project (relative to the defaults
  file) instead. It keeps its own folder and holds `${input-files}` in its `files`; add only `files`: typed
  entries after the input (relative to the defaults file).
- **Merge.** Metadata: `variables`, then `metadata`, then the `metadata` of the frame; the last wins key by key.
  `metadata-files` and `resource-path`: the Pandoc entries, then the frame's. Heading numbers: on if `number-sections`
  or the frame says so. `table-of-contents` and `toc-depth`: set the depth of each `toc` part of the frame that has
  none, or add a `toc` part before the part that receives the input. Everything else comes from the frame.

## Pandoc defaults to a native project

There is no `migrate` command; move a definition by hand, with the keys at the top level of the project:

| Defaults file | Native project |
| --- | --- |
| `input-files` | `files`, or the `files` of a content part |
| `metadata`, `variables` | `metadata` (variables first, then metadata) |
| `number-sections` | `heading-numbers: {enabled: true}` |
| `table-of-contents`, `toc-depth` | A part `{id: contents, kind: toc, depth: N}` before the body |
| `x-printmark.<key>` | `<key>` |
| `template`, `filters`, `css`, ... | Nothing: the theme replaces them |

`metadata-files` and `resource-path` keep their names; paths become relative to the project file.

## Links between files and diagrams

As in Pandoc, a link `[text](#id)` may name a heading in another input file when exactly one other file has the anchor;
several files with it is `PM0043`, see [[markdown/links]]; `x-printmark: {anchors: first}` links to the first
one, as Pandoc does. A diagram fence in the Pandoc brace form (`{.mermaid caption="x"}`) is drawn like the plain
form, see [[markdown/figures]].

## Diagnostics

A defaults file without `input-files` is a `PM0012` error unless a frame supplies the content. A file whose root is not
a map is a `PM0012` error. In strict mode the warnings become errors and the information (every ignored Pandoc key,
`template` included) stays information.
