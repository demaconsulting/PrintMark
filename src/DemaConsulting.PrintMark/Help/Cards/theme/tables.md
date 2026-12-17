---
title: Table style
summary: Table fills, borders, padding, widths, and captions.
tags:
  - design
  - theme
see-also:
  - markdown/tables
  - theme/typography
  - navigation
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: tables.theme.yaml
    description: A grid table with a colored header, odd stripes, narrower width, and a caption below the table.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      styles:
        table:
          borders: grid
          header-fill: $accent
          header-color: "#FFFFFF"
          stripe-start: odd
          padding: [3, 6]
          width: 80%
          caption: below
          label: "Table {n} - "
        caption: {size: 9, space-before: 4}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [tables.theme.yaml]
      metadata: {title: Row Plan}
      files: [rows.markdown]
  - name: rows
    kind: source
    language: markdown
    save-as: rows.markdown
    description: A document with a captioned table.
    content: |
      # Row Plan

      | Row | Tree |
      | --- | --- |
      | 1 | Apple |
      | 2 | Pear |
      | 3 | Plum |

      Table: Trees by row
---
The `table` style under `styles` controls every table; how to write a table is in [[markdown/tables]]. The theme
[[#theme]] restyles the tables of [[#rows]], which [[#project]] compiles.

## Keys and defaults

Besides the text keys of [[theme/typography]] (default Liberation Sans 9.5 points, line height 1.3):

| Key | Value and default |
| --- | --- |
| `header-fill`, `stripe-fill` | A color or `none`; defaults `#E8ECF1` and `#F6F7F9`. |
| `header-color`, `header-bold`, `header-size` | The header text: the text color, `true`, and the cell size. |
| `stripe-start` | `even` (default) or `odd`: the first striped row. |
| `borders` | `horizontal` (default), `grid`, `box`, `vertical`, or `none`. |
| `border-color`, `border-width` | `#C9CED6` and 0.5 points (0 to 20). |
| `outer-border-color`, `outer-border-width` | The frame; 0.75 points by default. |
| `header-rule-color`, `header-rule-width` | The rule under the header: `#1F2328` and 1 point. |
| `padding` | One, two (vertical, horizontal), or four numbers in points; default 3 and 5. |
| `width` | `full` (default), `auto`, or a percentage above 0 and up to 100. |
| `valign` | `top` (default), `middle`, or `bottom`. |
| `space-before`, `space-after` | 0 to 1000 points; default 8 and 12. |
| `repeat-header` | `true`: the header row is repeated on each page. |
| `caption`, `number`, `label` | `above` (default) or `below`; `true`; the label, default `Table {n}: `. |

## Captions

The `caption` style (the block keys without `start`, `keep-with-next`, and `keep-space-at-top`) styles the caption: 9.5
points, `#3F4752`, space before 4 and after 6, and `label-bold` (`true`). A table with a caption is listed by a
`list-of-tables` part, see [[navigation]]; the revision history table has no caption and is not listed.

## Diagnostics

- `PM0012`: a value outside its range or set, such as `borders: lines` or a `width` above 100%.
- `PM0027` (warning): the columns of a table are too narrow, so words are broken; shorten the text.
