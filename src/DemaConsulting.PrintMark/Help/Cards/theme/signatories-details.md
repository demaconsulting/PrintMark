---
title: Signatory columns and lines
summary: Columns, row sizes, empty text, and signing lines.
aliases:
  - signatory-lines
tags:
  - design
  - theme
see-also:
  - theme/signatories
  - signatures
  - revisions
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: details.theme.yaml
    description: A table layout with four columns, a taller row, a centered empty text, and the signing line.
    content: |
      printmark-theme: 1
      styles:
        sig-empty: {italic: true, color: "#6B7280"}
      signatories:
        layout: table
        column-headers: true
        row-height: 40
        columns:
          - {field: name, header: Signer, width: 3, align: left}
          - {field: role, header: Role, width: 2, align: center}
          - {field: signature, header: Signature, width: 4, align: right}
          - {field: date, header: Date, width: 2}
        empty-style: sig-empty
        empty-text: {align: center, inset: {left: 6, right: 6}, columns: [name, date]}
        line: {color: "#4B5563", width: 0.75, inset: 4, bottom-gap: 7, style: rule, length: 160, drop: 1.5}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a chapter and a signatory part.
    content: |
      printmark: 1
      strict: true
      theme: [details.theme.yaml]
      metadata:
        title: Sign-off Sheet
        author: [{name: Ada Quill, role: Author}]
      parts:
        - {id: plan, files: [plan.markdown]}
        - {id: sign, kind: signatories, groups: [authors], start: next}
  - name: plan
    kind: source
    language: markdown
    save-as: plan.markdown
    description: The text that the signer approves.
    content: |
      # Sign-off Sheet

      The plan is ready for sign-off.
---
The `signatories` section styles the table of signers, the widths in the rows of the stacked layout, the text of a
group without signers, and the line that a signature is written on. The theme [[#theme]] sets the
table, the empty text, and the line; [[#project]] applies it to [[#plan]]. The groups, the rows of
the stacked layout, and the page layer are in [[theme/signatories]].

## Columns

`columns` is a list of entries (the table layout; the revision history takes the same keys, see [[revisions]]):

- `field`: the field of the signer to show (`name`, `role`, `company`, `signature`, `date`, `group` for the heading of
  the group, `index` for the place in the group, `n` for the number over all groups, or any key of the
  signer; a key of the signer wins over these). Required.
- `header`: the header text; the default is the field with a capital first letter.
- `width`: a relative weight, 0.1 to 1000 (a number, or a number with `%`), default 1. The columns share the width
  of the block in proportion to their weights.
- `align`: `left`, `center`, or `right`; without it the column takes the `align` of the `table` style, then `left`.

The built-in columns are `name` (26), `role` (20), `company` (20), `signature` (24), and `date` (10). Two more keys
belong to the table:

- `column-headers`: `true` (default) shows the header row.
- `row-height`: 1 to 400 points, default 34: the least height of a signer row; a row grows when its text wraps.

## Empty text

`empty-text` places the text of a group that has no signer, styled by `empty-style`:

- `align`: `left`, `center`, or `right`; by default the alignment of the empty style.
- `inset`: 0 to 400 points, default 0: how far the text stays inside the block. Give one length for both sides, or
  `{left, right}` (a side that the map leaves out is 0). The unit is `pt`, `mm`, `cm`, or `in` (a plain number is
  points); `%` and `em` are errors.
- `columns`: two field names, the first and the last column that the text spans, as in `[name, date]`. By default the
  text spans the whole width. The stacked layout has no columns and ignores it.

## Signing line

`line` draws the line that a signature or a date is written on; its numbers are points:

- `color`: default `#333333`.
- `width`: 0.1 to 20 points, default 0.75.
- `inset`: 0 to 100 points, default 4: the space between the edge of the cell and the end of the line (table layout).
- `bottom-gap`: 0 to 100 points, default 7: the space between the line and the bottom of the row (table layout).
- `style`: `rule` (the default, a drawn rule) or `underscore` (underscore characters), for the stacked layout.
- `length`: 1 to 2000 points, default 160: the length of a line token such as `{signature-line}` that gives none. It
  is an absolute length (`pt`, `mm`, `cm`, `in`), never `%` or `em`.
- `drop`: 0 to 20 points, default 1.5: how far a `rule` hangs below the baseline of its row.

## Widths in rows

A field of a stacked row (see [[theme/signatories]]) takes a width after a colon, as in `{group:60pt}`,
`{name:30ch}`, or `{role:2in|n/a}` (a default follows the width): `pt` or no unit, `mm`, `cm`, `in`, or `ch` (the
width of "0" in the font of the row, a whole number from 1 to 200), more than 0 and at most 2000 points.
`{gap:60pt}` is that much empty space. Shorter text stands at the left of the width;
longer text wraps inside it, between words or characters, and is never cut, so the row grows taller. A width that is
not one (`{group:60xx}`, `{gap:0pt}`, `{group:2em}`, `{group:10%}`, `{name:3000pt}`, `{name:1.5ch}`) is `PM0016`:
the field is written without it, and a bad gap is left out.

A second colon after the width aligns the text inside it: `{group:80pt:right}` ends every label at the same place,
`center` centers it, and `left` is the default. Wrapped text is aligned line by line, and the signing line that follows
starts at the same place in every row. A word that is not `left`, `center`, or `right` (`{group:80pt:middle}`) is
`PM0016`, and the field stays at the left. The alignment needs a width, and a gap takes none.

## Continuation pages of a layer

The rest of the signers of a `signatories` layer continue in its box on the pages that follow, at its width and
left edge less the `padding`, with the vertical `padding` out of the room of each page. Keys of the layer:

- `continuation-title`: the title of each continuation page; default `title` and the marker.
- `continuation-title-position`: `inside` (default) or `above` the box, outside the border. Else `PM0012`.
- `continuation-border`: `{color, width}` or `none`, around the rows of each page; default `border`.

## Diagnostics

`PM0012`: a column without a `field`, an `align` or `style` that is not one of the choices, a number outside its
range, an `empty-text` with `columns` that are not two names, or a `%` or `em` where only an absolute length is
accepted. A wrong value is ignored and the earlier value stays. `PM0016` (an error with `strict`): a row width or gap
that is not a width, or an alignment word that is not `left`, `center`, or `right`. `PM0032` (a warning): a row wider
than the block even without its lines; it is still printed.
