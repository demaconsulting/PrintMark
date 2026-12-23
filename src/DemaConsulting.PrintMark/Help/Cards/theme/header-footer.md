---
title: Headers and footers
summary: Running headers and footers, with slots, cells, rules, and boxes.
tags:
  - design
  - theme
see-also:
  - theme/page-templates
  - metadata/fields
  - theme/typography
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: running.theme.yaml
    description: A header with a rule, mirrored footers with a boxed page number, and a plain first page.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      styles:
        spans:
          label: {bold: true, color: $accent}
        badge: {size: 9, bold: true, color: "#FFFFFF"}
      page-templates:
        default:
          header:
            style: furn
            valign: middle
            inset: {left: 6pt, right: 6pt}
            rule: {color: $accent, thickness: 1pt, gap: 1pt, offset: 4pt, content-gap: 6pt}
            left: "[Doc: ]{.label}{title|Untitled}"
            center: "{theme.owner}"
            right:
              text: "{section|-}"
              align: right
              valign: middle
              rule: {style: single, color: "#C9CED6", thickness: 0.5pt, gap: 1pt, offset: 2pt}
            all: {valign: bottom}
          footer:
            rule: {style: double, color: "#4B5563", thickness: 3pt}
            odd:
              left: "{theme.owner}"
              right: {text: "{page}", style: badge, box: {background: $accent, padding: [3pt, 8pt], width: 30pt, height: 14pt, radius: 3pt}}
            even:
              left: {text: "{page}", style: badge, box: {background: $accent, padding: [3pt, 8pt], min-width: 24pt}}
              right: "{theme.owner}"
            first: {center: "Page {page} of {pages}", left: none, right: none}
      constants: {owner: Orchard Lane Press}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [running.theme.yaml]
      metadata: {title: Orchard Notes}
      files: [notes.markdown]
  - name: notes
    kind: source
    language: markdown
    save-as: notes.markdown
    description: The text of the document.
    content: |
      # Orchard Notes

      Water the young trees weekly.
---
A header or footer is part of a page template, see [[theme/page-templates]]. The theme [[#theme]]
gives a mirrored footer and a ruled header; [[#project]] applies it to [[#notes]].

## Slots and pages

A header or footer has a row for each kind of page: `all`, `odd`, `even`, and `first`. Cells written directly on
the slot (`left`, `center`, `right`) are the base of `all`; `odd` and `even` merge over `all`, and `first` is used
only when it is a map, and `first: none` leaves the first page without the row. The slot itself can be `none`. Keys
of a slot are `style`, `rule`, `valign`, `inset`, and the rows. A row has `valign` too, which its cells follow unless
they set their own.

## Cells

A cell is text, a list of lines, or a map with `text` and the keys `style`, `box`, `rule`, `valign` (`top`,
`middle`, `bottom`), and `align` (`left`, `center`, `right`; `justify` is an error). `center: none` removes a
cell. The text may use fields, see [[metadata/fields]], and spans such as `[Doc: ]{.label}`, whose class is
defined under `styles.spans`; an unknown class is a `PM0012` error. A conditional group drops the text that goes
with an unset field: `"{docnumber}{? Rev {docrev}}"` is `TBD00000 Rev B` with a revision and `TBD00000` without
one. A cell that is too wide is cut with an
ellipsis.

## Box, rule, and inset

- `box`: `background`, `padding` (1, 2, or 4 lengths, 0 to 1000), `min-width`, `width`, `height` (0 to 2000), and
  `radius`.
- `rule`: `style` (`single`, `double`, `none`), `color` (default `#808080`), `thickness` (0.1 to 50, default 0.75
  or 3), `gap` (0 to 50), `offset` (3), and, on the header or footer only, `content-gap` (3).
- `inset`: one absolute length, or `{left, right}`, from -200 to 200 points; `%` and `em` are rejected.

## Diagnostics

- `PM0015`: a field has no value; write `{name|default}` or `{name|}`.
- `PM0016`: a bad field, a conditional group that is nested or never closed, or a late field such as `{page}` in a
  static place.
- `PM0012`: a style that is not defined under `styles`, a cell with no `text`, or a bad value.
