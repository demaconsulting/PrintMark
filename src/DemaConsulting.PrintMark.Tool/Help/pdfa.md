---
extends: pdfa
examples:
  - name: pdfa
    kind: command
    language: shell
    description: Write PDF/A-3b instead of the level of the project, and make the project warnings errors.
    content: '{{tool}} --project printmark.yaml --pdfa a3b --strict --output record.pdf'
    expect: 'Wrote'
  - name: no-pdfa
    kind: command
    language: shell
    description: Write the file with no PDF/A claim, whatever the project says.
    content: '{{tool}} --project printmark.yaml --pdfa none --output record.pdf'
    expect: 'Wrote'
---

## Command line

`--pdfa <level>` is `a3a`, `a3b`, `a3u`, or `none`, and beats the `pdfa` key of the project. A `PM0034` finding is a
warning, or an error with `--strict`, and an error exits with 1. The creation date of the file comes from
`SOURCE_DATE_EPOCH` when the environment sets it. See [[command-line]].
