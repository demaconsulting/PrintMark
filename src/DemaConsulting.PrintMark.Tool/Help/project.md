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
required when the project has none. Native paths are relative to the project folder, Pandoc paths to the working
folder. A project with an error exits 1 and writes no PDF file. See [[command-line]].
