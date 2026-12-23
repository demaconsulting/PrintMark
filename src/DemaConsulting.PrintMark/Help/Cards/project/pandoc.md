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
    description: A Pandoc defaults file with a contents page, numbered sections, and metadata.
    content: |
      input-files:
        - title.txt
        - intro.txt
      table-of-contents: true
      toc-depth: 2
      number-sections: true
      metadata:
        author: A. Writer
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
matter, with the input files [[#title]] and [[#intro]]. The example file is named `definition.yaml`,
the name that Pandoc documents conventionally use.

## Keys that are read

| Key | Meaning |
| --- | --- |
| `input-files` | Required. The files, joined into one content part with the id `body`. |
| `metadata-files`, `resource-path` | As in a native project. |
| `metadata`, `variables` | Metadata maps; `variables` has the lower priority. |
| `number-sections` | Numbers the headings, like `heading-numbers`. |
| `table-of-contents` or `toc` | Adds a contents part with the id `toc` before the body. |
| `toc-depth` | Depth 1 to 6; read only when the contents page is on. |

## Keys that are ignored or unknown

Every other key of the Pandoc defaults schema only steers Pandoc or its templates, and the theme replaces it. That
includes `template`, `filters`, `lua-filter`, `css`, `pdf-engine`, `pdf-engine-opt`, `include-in-header`,
`include-before-body`, `include-after-body`, `standalone`, `embed-resources`, `from`, `to`, `wrap`, `citeproc`,
`bibliography`, `highlight-style`, `reference-doc`, `columns`, and `shift-heading-level-by`. Each is reported once as
`PM0014` information and never fails a strict build, so a definition written for Pandoc builds strictly without
being edited, and a theme takes over the look. The entries of `variables` are metadata: a variable that only a Pandoc
template uses is harmless metadata. Any other key is the warning `PM0013`, except keys that start with `x-`. A
defaults file cannot set `output`, `theme`, `pdfa`, `language`, `strict`, or `attachments`; a host sets them through
its options.

## Paths

Paths in a defaults file are relative to the working folder of the host (the base folder of its file scope), not to the
folder of the defaults file. `${.}` is the folder of the defaults file. A host that needs another base folder creates
its file scope with that folder.

## Links between files and diagrams

As in Pandoc, a link `[text](#id)` may name a heading in another input file when exactly one other file has the anchor;
several files with it is `PM0043`, see [[markdown/links]]. A diagram fence in the Pandoc brace form
(`{.mermaid caption="x" imageClass=mermaid}`) is drawn like the plain form, and its filter-only attributes are `PM0014`
information, see [[markdown/figures]].

## Diagnostics

A defaults file without `input-files` is a `PM0012` error. A file whose root is not a map is a `PM0012` error. In strict
mode the warnings become errors and the information (every ignored Pandoc key, `template` included) stays information.
