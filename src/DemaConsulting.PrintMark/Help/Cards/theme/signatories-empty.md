---
title: Empty rows
summary: Rows of an empty group.
aliases:
  - empty-rows
tags:
  - design
  - theme
see-also:
  - theme/signatories
  - theme/signatories-details
  - signatures
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: empty-rows.theme.yaml
    description: A stacked layout whose empty group lines up with the signers, in the theme and in a cover layer.
    content: |
      printmark-theme: 1
      signatories:
        layout: stacked
        group-headings: false
        groups:
          - {id: authors, key: author, heading: "Author:"}
          - {id: approvers, key: approver, heading: "Approver:", empty: "N/A: {reason|none}"}
        rows: ["{group:99pt:right}{gap:20pt}{signature-line:160pt}", "{gap:119pt}{name}"]
        empty-rows: ["{group:99pt:right}{gap:20pt}{empty}"]
      page-templates:
        cover:
          layers:
            - id: sign
              kind: signatories
              box: {left: 1in, right: 1in, bottom: 1in, height: 2in}
              empty-rows: ["{group:99pt:right}{gap:20pt}[{empty}]{.note}"]
      styles:
        spans:
          note: {italic: true}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a cover, a chapter, and a signatory part with an empty group.
    content: |
      printmark: 1
      strict: true
      theme: [empty-rows.theme.yaml]
      metadata:
        title: Change Record
        reason: not needed for a minor change
        author: [{name: Ada Quill}]
      parts:
        - {id: cover, kind: cover}
        - {id: record, files: [record.markdown], start: next}
        - {id: sign, kind: signatories, start: next}
  - name: record
    kind: source
    language: markdown
    save-as: record.markdown
    description: The text that the signers approve.
    content: |
      # Change Record

      The change touches only the documentation.
---
A group that has no signer prints its `empty` text as one paragraph at the left edge. The stacked layout can lay it
out like a signer instead: `empty-rows` lists one to {{maxSignatoryRows}} row templates, in the `signatories` key
of the theme or in a `signatories` layer, which wins.
[[#project]] applies the theme [[#theme]] to [[#record]].

## Rows of an empty group

A template has the syntax and the fields of `rows` (see [[theme/signatories]]): a width and an alignment after a
colon, `{gap:20pt}`, conditional groups, character classes, and the metadata and `{part.x}` and `{theme.x}` fields.
The field `{empty}` is the `empty` text of the group, with its fields filled in and its character classes taken off. The
rows are set in the `row-style` with the `row-gap` between them, so `["{group:99pt:right}{gap:20pt}{empty}"]` ends the
label at the same place as the labels of the signers, and the text starts where their signing lines start. A group
and its rows stay together on a page, and on the pages that continue a layer they stand in its box.

- Only the stacked layout reads `empty-rows`; the table layout ignores it, and so does a group with
  `show-empty: false` that is left out. The `align` and `inset` of `empty-text` do not apply to a group that has
  `empty-rows`, and its `columns` belong to the table layout only.
- Without the key every group is as before, one paragraph of `empty-style`.
- An empty group never gets a signature or date line, a DocuSign anchor, or a signature field.

## Diagnostics

`PM0012`: an `empty-rows` list of zero or too many templates, a row that is not text. `PM0015` (information; a warning
with `strict`, never an error): a field that only a signer has (`{name}`, `{role}`, `{index}`, `{n}`) in `empty-rows`,
and `{empty}` in `rows`, and an `empty` text such as `N/A: {reason}` whose field has no value; write `{name|}` to say
it is optional. `{empty}`, `{index}`, and `{n}` are reserved: a metadata key of the same name does not give them a
value or satisfy the check, so `PM0015` is reported anyway. `PM0032`: a
`{signature-line}` or `{date-line}` in `empty-rows`, which is left out. `PM0016`: a bad width or alignment word, as in
`rows`.
