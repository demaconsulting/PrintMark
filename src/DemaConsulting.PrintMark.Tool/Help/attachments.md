---
extends: attachments
examples:
  - name: attach-sources
    kind: command
    language: shell
    description: Embed the Markdown sources of a document without a project file.
    content: '{{tool}} survey.markdown --attach-sources --output survey.pdf'
    expect: 'Wrote'
  - name: project-attachments
    kind: command
    language: shell
    description: Build the project of this card, which lists its attachments.
    content: '{{tool}} --project printmark.yaml --output survey.pdf'
    expect: 'Wrote'
---

## Command line

`--attach-sources` embeds the Markdown sources as associated files, also for Markdown files without a project, and it
beats the `sources` key of the project. The other attachments are keys of the project file. The date of the
attachments is the creation date, which `SOURCE_DATE_EPOCH` sets. See [[command-line]].
