---
extends: files
examples:
  - name: allow-root
    kind: command
    language: shell
    description: Compile the project of this card and allow files only below the working folder; this implies within.
    content: '{{tool}} --project printmark.yaml --allow-root . --output site-visit.pdf'
    expect: 'Wrote'
  - name: block-links
    kind: command
    language: shell
    description: Refuse every link on the way to a file, so that only real paths below the working folder are read.
    content: '{{tool}} --project printmark.yaml --file-access block --output site-visit.pdf'
    expect: 'Wrote'
---

## Command line

The tool opens its scope with `Scope.Trusted`, which follows links. `--file-access follow` (the default), `within`, and
`block` choose the link mode: `within` follows a link only when its target is inside an allowed root, and `block`
refuses every link. Both require every path, the Markdown files, the PDF file, the log, and the results file, to be
inside a root. `--allow-root <folder>` names a root (repeatable; alone it implies `within`, and with `follow` it is an
error); the default root is the working folder. A refused path is an `Error:` and nothing is written. The PDF file, the
log, and the results file never replace an input, a project, a theme, or each other.
