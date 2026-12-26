---
title: Revision history
summary: A revision history table from metadata, and the theme keys for it.
tags:
  - authoring
  - design
  - project
  - theme
see-also:
  - project/parts
  - metadata
  - theme/tables
  - signatures
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project with a revisions part before the body; the entries are in the metadata key `changes`.
    content: |
      printmark: 1
      strict: true
      theme: [log.theme.yaml]
      metadata:
        title: Pump Manual
        changes:
          - {version: "1.0", date: 2026-01-10, description: First release, author: A. Writer}
          - {version: "1.1", date: 2026-03-02, description: Added the repair chapter, author: S. Reed}
      parts:
        - {id: history, kind: revisions, show-empty: false}
        - {id: manual, files: [manual.markdown], start: next}
  - name: theme
    kind: source
    language: yaml
    save-as: log.theme.yaml
    description: A theme that reads the list from another key, shows the newest entry first, and has three columns.
    content: |
      printmark-theme: 1
      revisions:
        title: Change Log
        key: changes
        empty: No changes yet.
        newest-first: true
        columns:
          - {field: version, header: Rev, width: 10, align: center}
          - {field: date, header: Date, width: 18, align: left}
          - {field: description, header: Change, width: 50, align: left}
  - name: manual
    kind: source
    language: markdown
    save-as: manual.markdown
    description: The text of the manual.
    content: |
      # Pump Manual

      Install the pump before use.
---
A `revisions` part prints a table of the changes of the document. The entries are metadata, so they can live in a
project, a metadata file, or the front matter, see [[metadata]]. The project [[#project]] has two
entries, the theme [[#theme]] shapes the table, and [[#manual]] is the document.

## The part

The keys are the page keys of [[project/parts]], `title` (default `Revision History`), `toc`, and `show-empty`.
The heading is a destination of the document, so it appears in the contents and the bookmarks. It is a level-1
heading drawn with `h1`; the style `revisions-title` gives it its own look, see [[theme/headings]].

`show-empty: false` leaves the part out when the document has no revisions (no key, or an empty list at the metadata
key): the part then has no page, heading, contents entry, or bookmark, and the page count, `{pages}`, and the page
numbers follow the pages that remain. With at least one revision the part is kept, and with `show-empty: true` or no
key an empty history prints the heading and the `empty` text, as before. The project [[#project]] says it; its
history has two entries, so the part stays.

## The entries

The entries are the list at the metadata key `revisions`, or at the key that the theme names in `revisions.key`.
An entry is a map: `version`, `date`, `description`, and `author` are the default fields, and every other key is
kept, so a column may show it. A value that is a list or a map is joined with a comma and a space. An entry that
is text becomes the `description`, or the first column's field when no column has `description`. A text with
line breaks (`\n`) becomes lines in its cell.

## Theme keys

`revisions` in the theme has:

| Key | Value and default |
| --- | --- |
| `title` | The heading, default `Revision History`. |
| `key` | The metadata key of the list, default `revisions`. |
| `columns` | Entries of `field` (required), `header`, `width` (a weight), `align`; default: the four fields. |
| `align` of a column | Without it the `align` of the `table` style applies, then `left`. |
| `empty` | The paragraph for no entry, default `No revisions recorded.`; no table is written then. |
| `newest-first` | `true` reverses the list; default `false`. |

The table uses the `table` style, see [[theme/tables]]. It has no caption, so a `list-of-tables` part does not
list it.

## Diagnostics

- `PM0013`: an unknown key under `revisions`.
- `PM0012`: a `columns` entry with no `field`, a value of the wrong kind, a `newest-first` that is not a
  boolean, or a `show-empty` of the part that is not `true` or `false` (or the key on a part that is not a
  `revisions` part).
