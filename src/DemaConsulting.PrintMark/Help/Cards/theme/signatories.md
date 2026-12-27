---
title: Signatory styles
summary: Signatory groups, rows, and layers.
aliases:
  - signatory-style
tags:
  - design
  - theme
see-also:
  - theme/signatories-details
  - signatures
  - theme/layers
  - theme/tables
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: signing.theme.yaml
    description: A stacked layout with its own groups, rows, and spacing, and two signatories layers on the cover.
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
          - {id: approvers, heading: Approved by, empty: Pending, show-empty: true, show-heading: true}
        group-heading-style: sig-head
        group-headings: false
        empty-style: sig-empty
        repeat-headings: true
        continued-marker: "(cont.)"
        continuation-template: sign-more
        rows: ["{group:60pt}{signature-line:36ch} {date-line:100pt}", "{gap:60pt}{name}, {role}"]
        row-style: sig-row
        signer-gap: 16
        row-gap: 4
      page-templates:
        sign-more:
          inherits: body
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
              continuation-title: Prepared by (page 2)
              anchors: false
              padding: 6
              border: {color: "#9CA3AF", width: 0.75}
              continuation-border: {color: "#2F6B3A", width: 1}
              continuation-title-position: above
            - id: stacked-block
              kind: signatories
              box: {left: 1in, right: 1in, bottom: 1in, height: 1.4in}
              layout: stacked
              groups: [approvers]
              continuation-template: body
              rows: ["{signature-line:30ch}", "{name}"]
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
is applied by [[#project]] to [[#plan]]. The columns, the row height, the empty text, and the
signing line are in [[theme/signatories-details]].

## Keys of the part

- `title`: the heading of a `signatories` part that gives none, default `Signatures`.
- `layout`: `table` (default) or `stacked`.
- `repeat-headings`: `true` (default) repeats a group heading, marked as continued, on the next page.
- `continued-marker`: the text after a heading that continues, default `(continued)`; `""` turns it off.
- `continuation-template`: the page template of the continuation pages of a layer, default `body`; an unknown
  name is `PM0023`.
- `group-heading-style` (default `h3`), `empty-style` (default `body`), and `row-style` (default `body`): names of
  styles under `styles`.
- `group-headings`: `false` hides every group heading, also the repeated one; `{group}` still prints it.
- `groups`: entries with `id` (required, once each), `key` (the metadata key, default the `id`), `heading` (default
  the `id` with a capital first letter), `empty` (the text for no signer, default `N/A`), `show-empty` (default
  `true`), and `show-heading` (over `group-headings`). The built-in groups are `authors`, `reviewers`
  (`show-empty: false`), and `approvers`.

## Empty groups

`show-empty: false` leaves a group out when it has no signer, but only when the groups are chosen by the theme.
A part of the project (see [[project/parts]]) or a layer that names its `groups` prints every group that it
names, even an empty one, whatever the `show-empty` of the group says.

## Stacked layout

`rows` lists one to {{maxSignatoryRows}} templates, as in `{signature-line:44ch}`, `{date-line:120pt}`, `{name}`;
the default is four rows: both lines, `{name}`, `{role}`, and `{company}`. A row may use a conditional group that
disappears with an empty field, as in `{name}{?, {role}}` (see [[metadata/fields]]); a row that has only a group
that is left out is not drawn. A row may also use `{group}` (the group heading), `{index}` (the place in the group, from
1), and `{n}` (the number over all groups); a field that nothing defines is reported with `PM0015` (see
[[signatures]]). A field takes a width (`{group:60pt}`) and `{gap:60pt}` is empty space; see
[[theme/signatories-details]]. Two numbers space the blocks, each an absolute length (a plain
number is points; `%` and `em` are errors):

- `signer-gap`: 0 to 200 points, default 14: the distance between signers.
- `row-gap`: 0 to 200 points, default 0: the distance between rows of one signer.

## Signatories layer

A layer of the kind `signatories` (see [[theme/layers]]) draws the signers in a box. Besides the keys
that every layer has, it takes the settings below; everything else (columns, row height, lines, empty text,
spacing, and styles) comes from the `signatories` section of the theme, which a layer cannot change. It writes no
signature fields.

Signers that do not fit the box continue, whole, on the pages that follow, in the box (see
[[signatures]]). A box without a `height` takes the height of its signers and stays in the content area (a box
fixed at its `bottom` grows up to the top of the area). `min-height` and `max-height` bound it, and `top` or `bottom`
may be placed against another layer; see [[theme/layers]].

- `groups`: a list of group ids; the layer prints each of them, even when empty. Without it the layer follows the
  theme, with `show-empty`.
- `columns`: a list of field names for the table layout. A name that the theme lists keeps its header, weight, and
  alignment; any other name gets a capitalized header, weight 1, and `left`.
- `title` and `title-style`: a text above the groups (character classes allowed) and the name of its style; the
  default style is that of the group headings.
- `continuation-title`, `continuation-title-position`, `continuation-border`: see [[theme/signatories-details]].
- `continuation-template`: the page template of the continuation pages of this layer.
- `anchors`: `true` or `false`; by default the `anchors` setting of the theme (on).
- `padding`: one, two, or four lengths, each 0 to 1000 points, default 0.
- `border`: `{color, width}` or `none`; there is no border by default. In a map the `color` defaults to `#808080` and
  the `width` (0 to 100 points) to 0.75.
- `layout` and `rows`: as in the part, and by default those of the theme.

## Diagnostics

`PM0012`: a `layout` or `style` that is not valid, a `rows` list of zero or too many templates, or a
group without an `id`. `PM0032`: a style that is not defined, or a box with signers but no room for one (a zero width,
or `padding` as wide as the box), an error with or without `strict`. `PM0023`: a `continuation-template` that the theme
does not define. `PM0022` (an error with `strict`): a signer block taller than a page; it is split, never dropped.
