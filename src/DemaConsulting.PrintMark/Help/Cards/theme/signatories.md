---
title: Signatory styles
summary: Signatory groups, columns, rows, and lines.
aliases:
  - signatory-style
tags:
  - design
  - theme
see-also:
  - signatures
  - theme/layers
  - theme/tables
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: signing.theme.yaml
    description: A stacked layout with its own groups, rows, and lines, and two signatories layers on the cover.
    content: |
      printmark-theme: 1
      styles:
        sig-head: {size: 12, bold: true, color: "#2F6B3A"}
        sig-row: {size: 10}
        sig-empty: {italic: true, color: "#6B7280"}
      signatories:
        title: Sign-off
        layout: stacked
        groups:
          - {id: authors, key: author, heading: Written by, empty: None, show-empty: true}
          - {id: approvers, heading: Approved by, empty: Pending, show-empty: true}
        group-heading-style: sig-head
        empty-style: sig-empty
        repeat-headings: true
        rows: ["{signature-line:40ch} {date-line:100pt}", "{name}, {role}"]
        row-style: sig-row
        signer-gap: 16
        row-gap: 4
        line: {color: "#4B5563", width: 0.75, inset: 0, bottom-gap: 2, style: rule, length: 160, drop: 2}
      page-templates:
        cover:
          layers:
            - id: table-block
              kind: signatories
              box: {left: 1in, right: 1in, bottom: 3in, height: 1.6in}
              layout: table
              groups: [authors]
              columns: [name, role, signature, date]
              title: Prepared by
              title-style: sig-head
              anchors: false
              padding: 6
              border: {color: "#9CA3AF", width: 0.75}
            - id: stacked-block
              kind: signatories
              box: {left: 1in, right: 1in, bottom: 1in, height: 1.4in}
              layout: stacked
              groups: [approvers]
              rows: ["{signature-line:30ch}", "{name}"]
  - name: table-layout
    kind: snippet
    language: yaml
    save-as: table.theme.yaml
    description: The keys of the table layout, with column headers, a row height, and the empty text.
    content: |
      printmark-theme: 1
      styles:
        sig-empty: {italic: true}
      signatories:
        layout: table
        columns:
          - {field: name, header: Signer, width: 3, align: left}
          - {field: role, header: Role, width: 2, align: center}
          - {field: signature, header: Signature, width: 4, align: right}
          - {field: date, header: Date, width: 2}
        column-headers: true
        row-height: 40
        empty-text: {align: center, inset: {left: 6, right: 6}, columns: [name, date]}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a cover, a chapter, and a signatory part.
    content: |
      printmark: 1
      strict: true
      theme: [signing.theme.yaml]
      metadata:
        title: Release Plan
        author: [{name: Ada Quill, role: Author}]
        approver: [{name: Sam Reed, role: Manager}]
      parts:
        - {id: cover, kind: cover}
        - {id: plan, files: [plan.markdown], start: next}
        - {id: sign, kind: signatories, groups: [authors, approvers], start: next}
  - name: plan
    kind: source
    language: markdown
    save-as: plan.markdown
    description: The text that the signers approve.
    content: |
      # Release Plan

      Ship in spring.
---
The `signatories` key of a theme styles the signatory part and the signatories layers; what the part
holds and the DocuSign `anchors` and `signature-fields` are in [[signatures]]. The theme [[#theme]]
is applied by [[#project]] to [[#plan]]; [[#table-layout]] shows the other layout.

## Keys of the part

- `title`, `groups`, `layout` (`table` or `stacked`), and `repeat-headings` (`true` repeats a group
  heading when a group continues on the next page).
- `groups`: entries with `id`, `key` (the metadata key, default the `id`), `heading`, `empty` (the text
  for no signer, default `N/A`), and `show-empty` (`false` leaves an empty group out).
- `group-heading-style` and `empty-style`: names of styles under `styles`.
- `line`: the line to sign on, with `color`, `width` (0.1 to 20), `inset`, `bottom-gap`, `style`
  (`rule` or `underscore`), `length`, and `drop` (0 to 20).

## Table layout

`columns` entries have `field` (required), `header`, `width` (a weight), and `align`; the same keys
serve the revision history, see [[revisions]]. `column-headers` shows the header row and
`row-height` (1 to 400, default 34) sets the height of a signer row. `empty-text` has `align`,
`inset` (a length or `{left, right}`), and `columns`, the first and the last field that the text spans.

## Stacked layout

`rows` lists one to {{maxSignatoryRows}} templates, as in `{signature-line:44ch}`, `{date-line:120pt}`,
`{name}`. `row-style` names the style of the rows, `signer-gap` the distance between signers, and
`row-gap` the one between rows.

## Signatories layer

A layer of the kind `signatories` (see [[theme/layers]]) draws the signers in a box. Its keys are
`groups` and `columns` (lists of ids and field names), `title`, `title-style`, `anchors` (`true` or
`false`), `padding`, `border` (`{color, width}`), `layout`, and `rows`. It writes no signature fields.

## Diagnostics

`PM0012`: a `layout` or `style` that is not valid, a `rows` list of zero or too many templates, or a
group without an `id`. `PM0032`: a style that is not defined. `PM0022`: a layer that does not fit its box.
