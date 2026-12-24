---
title: Project files
summary: A project file turns a list of files into one document.
tags:
  - authoring
  - project
children:
  - schema
  - parts
  - pandoc
  - api
see-also:
  - metadata
  - markdown
examples:
  - name: project-file
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project with an output template, a contents page, numbered headings, and one part per chapter file.
    content: |
      printmark: 1
      output: "build/{title}-{version}.pdf"
      language: en-GB
      metadata:
        title: Garden Notes
        version: "1.0"
        author: [{name: Sam Reed}]
        keywords: [garden, notes]
      heading-numbers: {enabled: true, depth: 2}
      toc: {depth: 2}
      parts:
        - {id: contents, kind: toc, title: Contents}
        - id: chapters
          files: [chapters/*.markdown]
          each-file: true
          start: next
  - name: soil
    kind: source
    language: markdown
    save-as: chapters/01-soil.markdown
    description: The first chapter file that the project names with a pattern.
    content: |
      # Soil

      Good soil is dark and crumbly.

      ## Testing

      Squeeze a handful.
  - name: water
    kind: source
    language: markdown
    save-as: chapters/02-water.markdown
    description: The second chapter file; it holds a table.
    content: |
      # Water

      Water early in the day.

      | Plant | Liters |
      |---|---|
      | Beans | 2 |
---
A project file turns a list of files into one document. It names the Markdown files, the parts of the document (a
cover, a contents page, chapters, signatures), the metadata, the themes, and the output settings. Without a project,
a list of Markdown files is joined in order, and the metadata comes from their front matter and the host.

**Detection.** A YAML file with the top-level key `printmark: 1` (on any line, not only the first) is a native
project; any other YAML file is read as Pandoc defaults (see [[project/pandoc]]). Without that key a native
project is misread, and the compiler reports `PM0013` for `parts` and `PM0012` for the missing `input-files`.
The example [[#project-file]] compiles without any diagnostic, with the chapters
[[#soil]] and [[#water]]. A Markdown file may have any extension; the examples end in `.markdown` only
because a card cannot save a file that ends in `.md`.

**Where things are.** The keys are in [[project/schema]], the kinds of parts in [[project/parts]], and the
loading and compiling from code in [[project/api]]. Paths are relative to the folder of the project file, and
files are read only through the file scope of the host (for plain sources, a resolver), see [[files]].
