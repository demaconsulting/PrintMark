---
extends: theme
examples:
  - name: page-size
    kind: command
    language: shell
    description: Build the project on US Letter pages; the option beats the A4 size of the theme.
    content: '{{tool}} --project printmark.yaml --page-size letter --output orchard.pdf'
    expect: 'Wrote'
  - name: file-theme
    kind: command
    language: shell
    description: Style a Markdown file with the theme, justified and with numbered headings.
    content: '{{tool}} plan.markdown --theme orchard.theme.yaml --justify --number-headings --output plan.pdf'
    expect: 'Wrote'
---

## Command line

`--theme <file>` adds a theme file after the themes of the project (repeatable). `--page-size letter` or `a4` sets
the page template `default`, `--justify` sets `typography.justify`, and `--number-headings` turns on
`heading-numbers`; these three beat the themes and the project. See [[command-line]].
