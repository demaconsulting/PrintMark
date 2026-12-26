---
title: Signatures
summary: Signatory blocks, DocuSign anchors, signature fields, and layouts.
tags:
  - authoring
  - design
  - project
  - theme
see-also:
  - project/parts
  - metadata/fields
  - theme/signatories
  - theme/signatories-details
  - theme/layers
  - pdfa
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project with a signatory part for authors and approvers, with the signers in the metadata.
    content: |
      printmark: 1
      strict: true
      theme: [sign.theme.yaml]
      metadata:
        title: Release Approval
        author: [{name: Ada Quill, role: Author, company: Quill Ltd}]
        approver: [{name: Sam Reed, role: Manager, company: Quill Ltd}, B. Editor]
      parts:
        - {id: body, files: [release.markdown]}
        - {id: sign, kind: signatories, groups: [authors, approvers], signature-fields: true, start: next}
  - name: theme
    kind: source
    language: yaml
    save-as: sign.theme.yaml
    description: A stacked layout with DocuSign anchors and signature fields; single quotes keep the backslashes.
    content: |
      printmark-theme: 1
      signatories:
        title: Approvals
        layout: stacked
        rows: ["{group:60pt}{signature-line:36ch}  {date-line:120pt}", "{gap:60pt}{name}", "{gap:60pt}{role}"]
        signer-gap: 18
        anchors: {enabled: true, signature: '\s{n}\', date: '\d{n}\', color: "#FFFFFF", size: 3, offset-x: 0, offset-y: 0}
        signature-fields: {enabled: true, name: "Sign{n}", height: 24}
  - name: release
    kind: source
    language: markdown
    save-as: release.markdown
    description: The text that the signers approve.
    content: |
      # Release Approval

      Release 2.4 is approved for production.
---
A `signatories` part prints a heading and, for each group, a block for the signers: lines to sign and date, and the
names. The signers are not in the part but in the metadata, so one list can serve the PDF information and the
block. The project [[#project]] shows the part and the signers, [[#theme]] styles it, and
[[#release]] is the document.

## The part

The keys are the page keys of [[project/parts]], `title` (default `Signatures`), `groups`, `anchors`,
`signature-fields`, and `toc`; the heading has the destination `part:<id>` and the style `signatories-title` (see
[[theme/headings]]). `groups` names groups of the theme, and
a group that it names is printed even when it has no signer. Without `groups` the groups of the theme are used,
and the default groups are:

| Group id | Metadata key | When it has no signer |
| --- | --- | --- |
| `authors` | `author` | The text `N/A` |
| `reviewers` | `reviewer` | Left out (`show-empty: false`) |
| `approvers` | `approver` | The text `N/A` |

A signer is a text (the name) or a map with `name`, `role`, `company`, and any key that a column or row reads.
Another entry is left out with `PM0032`. Signers are numbered across all groups in the order of the groups, which
is the `{n}` of the anchors and the fields.

A part that has many signers rolls over to the next pages like a table: the heading of a group that continues, and its
column header, repeat on the next page as page decoration with the continued marker (`Approvers (continued)`), and a
signer is never split between pages. A hidden group heading (`group-headings: false`) is not repeated either.

The signatories layer of a cover continues the same way, so every signer always appears. The `height` of its box is
the room on the page of the layer: the signer blocks that fit are drawn there, whole, and the signers that do not fit
continue on the pages that follow, with the same layout, columns, and order. A group that was started in the box has
its heading marked as continued on the next page; the title (`Approvals (continued)`) stands on every one of those
pages, also when the headings are hidden. A box without a `height` is limited by the content area (see
[[theme/layers]]), and a layer that is not shown on a page adds no page. The continuation pages belong to the
same part and page run as the page of the layer, so they count in `{page}`, `{pages}`, the contents, and the page
labels, and later page runs are not disturbed. They use the page template `continuation-template` (see
[[theme/signatories]]) without its signatories layers, so a continuation page never continues again. The anchors
and tags move with their signer.

## Theme keys

`signatories` in the theme is described in [[theme/signatories]] and
[[theme/signatories-details]]. A stacked row may hold `{signature-line}`,
`{date-line:120pt}`, `{name}`, `{role}`, and `{company}`. The page layer of the same kind has no fields.

## Row fields

A stacked row has `{group}` (the group heading), `{index}` (the place in the group, from 1), and `{n}` (the number
over all groups), besides the keys of the signer, which win. A field that nothing defines is reported with `PM0015` (a
warning, an error with `strict`); write `{x|}` for a field that may be missing. `{group}` prints the heading even when
a theme hides the heading block.

A field can have a width (`{group:60pt}`, `{name:30ch}`): it takes exactly that width, and longer text wraps inside it
and is never cut, so signing lines start at one place. `{gap:60pt}` is empty space, as in `{gap:60pt}{name}`. A bad
width is `PM0016` (a warning, an error with `strict`).

## DocuSign anchors and signature fields

- `anchors` writes invisible text that DocuSign finds: `signature` (default `\s{n}\`) and `date` (`\d{n}\`), also
  with `{group}` and `{index}`; the `color` is white, the `size` 3 points (0.5 to 72), and `offset-x`, `offset-y`
  are 0 (-200 to 200). `date: none` writes no date anchor. Write the backslashes in single quotes.
- `signature-fields` (`enabled`, `name` default `Signature{n}`, `height` 1 to 200, default 22) adds an empty
  signature field at the first signature line of each signer. On the part both keys are `true` or `false`, and the
  part beats the theme.

## Diagnostics

- `PM0032`: a signer that is neither a name nor a map, a style that is not defined, a duplicate field name (the
  field is left out), or a stacked row wider than the block.
- `PM0032` is an error when a PDF/A level is set and the file has empty signature fields: they have no
  appearance, so the file is written without the PDF/A claim. See [[pdfa]].
- `PM0022`: a signer block is taller than a page and cannot be placed whole (a warning, an error with `strict`). Signers
  that do not fit the box of a page layer are not reported: they continue on the next page, see
  [[theme/signatories]].
