---
extends: project
examples:
  - name: build
    kind: command
    language: shell
    description: Build the project of this card.
    content: '{{tool}} --project printmark.yaml'
    expect: 'Wrote'
  - name: build-to
    kind: command
    language: shell
    description: Name the PDF file; the option wins over the output of the project.
    content: '{{tool}} printmark.yaml --output out/garden.pdf'
    expect: 'garden.pdf'
---

## Command line

Name a project as the argument that ends in `.yaml` or `.yml`, or with `--project <file>`; give Markdown files or one
project file, never both. `-o` or `--output <file>` replaces the `output` of the project (used as written) and is
required when the project has none; `--output-dir <folder>` sets only its folder (needs `output`). Native
paths are relative to the project folder, Pandoc paths to the working folder
(or to the defaults file with `--pandoc-base defaults-file`). See [[command-line]].

`--meta` keys may name a list index, counted from 0: `--meta revisions.1.version=2.0` sets a field of an item, and an
index equal to the length appends an item, so add it before you set its other fields; the options apply in the order
given. `--meta approver.0.name=Ada` creates the list when the project has none. A number on a map that already has that
key is just that key. Any other index is ignored with the
warning `PM0037`, which names the path and the reason; with `--strict` it is an error.
