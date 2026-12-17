---
extends: metadata
examples:
  - name: title-author
    kind: command
    language: shell
    description: Compile with another title and author; the options win over the project metadata.
    content: '{{tool}} --project printmark.yaml --title "Soil Survey" --author "A. Writer" --output survey.pdf'
    expect: 'Wrote'
  - name: meta
    kind: command
    language: shell
    description: Set metadata values by path, and the subject and language.
    content: '{{tool}} -o s.pdf --project printmark.yaml --meta version=2.0 --meta author.0.name=Ada --subject Survey'
    expect: 'Wrote'
---

## Command line

`--title`, `--author`, `--subject`, `--keywords` (comma-separated), and `--language` set the matching metadata.
`--meta <key=value>` sets any key by path, such as `author.0.name`; the text is split at the first `=`, and the last of
a repeated key wins. `--subject`, `--language`, and `--keywords` replace a `--meta` of the same key. All of them are
above the project in the metadata.

The environment variable `SOURCE_DATE_EPOCH` (seconds since 1970-01-01 UTC, 0 to 253402300799) sets the creation date
of the PDF file, so a rebuild gives the same bytes.
