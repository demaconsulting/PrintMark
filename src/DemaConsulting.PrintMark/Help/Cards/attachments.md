---
title: Attachments
summary: Files embedded in the PDF file, such as the sources and your own data.
tags:
  - authoring
  - project
see-also:
  - pdfa
  - project/schema
  - metadata
  - files
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project that embeds its Markdown source, a data file, and a described spreadsheet export.
    content: |
      printmark: 1
      strict: true
      metadata: {title: Soil Survey, date: 2026-02-01}
      attachments:
        sources: true
        files:
          - readings.csv
          - {path: data/export.csv, name: export-2026.csv, description: Raw export, relationship: data}
      files: [survey.markdown]
  - name: survey
    kind: source
    language: markdown
    save-as: survey.markdown
    description: The text of the document.
    content: |
      # Soil Survey

      The readings are attached to this file.
  - name: readings
    kind: source
    language: text
    save-as: readings.csv
    description: A file that is attached under its own name.
    content: |
      site,ph
      north,6.4
  - name: export
    kind: source
    language: text
    save-as: data/export.csv
    description: A file that is attached under another name, with a description.
    content: |
      site,ph
      south,5.9
---
An attachment is a file that the PDF file carries inside it, so a reader can extract the sources or the data
next to the document. The project [[#project]] lists the attachments of the document [[#survey]], with
the files [[#readings]] and [[#export]]. The key is `attachments` in the project; Markdown files given
without a project have no such key, and a host gives them through its options (see below).

## Keys

| Key | Value and default |
| --- | --- |
| `sources` | `true` embeds the Markdown files as UTF-8 text; default `false`. |
| `project-files` | `true` embeds the project file and the theme files that were applied; default `false`. |
| `relationship` | `source` (default), `data`, `supplement`, `alternative`, or `unspecified`; see below. |
| `files` | Entries: a path, or a map of `path`, `name`, `description`, `media-type`, and `relationship`. |

A path is relative to the project folder. The name inside the PDF file is `name`, else the path relative to the
project folder with `/` as the separator (a file outside the folder keeps only its file name). A name must not be
empty, rooted, or contain `.` or `..` parts, `:`, or control characters. The media type comes from the extension
(Markdown, YAML, JSON, text, CSV, XML, PNG, JPEG, and PDF are known), else `application/octet-stream`. The
relationship of a file in `files` is `supplement` unless it names one; the project `relationship` is for the sources
and the project files, and the sources are described as "Markdown source".

## Date and PDF/A

The date of the attachments is the document date. A project that sets none gets the fixed date 1970-01-01 and the
information `PM0033`; set the metadata `date`, see [[metadata]]. A PDF/A-3 file allows attachments, see
[[pdfa]].

## From code

A host that holds a record in memory gives `CompileOptions.Attachments`, a list of `AttachmentSource` (name, bytes,
optional `MediaType`, `Description`, and `Relationship`, which is `Supplement` unless set; `FromStream` and
`FromFile(scope, path, name)` read now). It works with or without a project, and a list is embedded even when
`AttachSources` is `false`. The order is: the Markdown sources, then the files of the project, then the list; the
first file with a name keeps it. The media type is `type/subtype` without parameters, written in lower case, else it
comes from the extension. The date is the document date, so the same input gives the same file.

## Diagnostics

- `PM0012`: a name that is not valid or used twice, an entry with no `path`, or a file that is missing or unreadable.
- `PM0013`: an unknown key in `attachments` or in an entry.
- `PM0032` (warning): a source and a project file with the same name; the second one is left out.
- `PM0033` (information): no document date.
- `PM0058` (error): an entry of the host list has a bad name (same rule as above) or media type, or a name that is
  already used; it is left out, the PDF file is still written, and a host may set the code in `SeverityOverrides`.
