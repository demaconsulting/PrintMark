---
title: Table style
summary: Table text, fills, borders, padding, widths, header, and caption position.
tags:
  - design
  - theme
see-also:
  - markdown/tables
  - theme/typography
  - theme/figures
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
          font: Liberation Sans
          size: 9.5
          color: "#1F2328"
          line-height: 1.3
          weight: regular
          bold: false
          italic: false
          header-fill: $accent
          header-color: "#FFFFFF"
          header-bold: true
          header-size: 10
          header-align: center
          align: left
          stripe-fill: "#F6F7F9"
          stripe-start: odd
          borders: grid
          border-color: "#C9CED6"
          border-width: 0.5
          outer-border-color: "#4B5563"
          outer-border-width: 1
          header-rule-color: "#1F2328"
          header-rule-width: 1.5
          padding: [3, 6]
          width: 80%
          valign: middle
          space-before: 8
          space-after: 12
          repeat-header: true
          caption: below
          number: true
          label: "Table {n} - "
          text-transform: none
          letter-spacing: 0.01em
          font-variant: normal
          small-caps-size: 80%
          break-tokens: true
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
The `table` style under `styles` controls every table; how to write a table is in [[markdown/tables]].
The theme [[#theme]] restyles the tables of [[#rows]], which [[#project]] compiles.

## Keys and defaults

Besides the text keys `font`, `size`, `color`, `line-height`, `weight`, `bold`, and `italic` of
[[theme/typography]] (default
Liberation Sans 9.5 points, line height 1.3), the table takes `text-transform`, `letter-spacing`, `font-variant`, and
`small-caps-size` as they are described there:

| Key | Value and default |
| --- | --- |
| `header-fill`, `stripe-fill` | A color or `none`; defaults `#E8ECF1` and `#F6F7F9`. |
| `header-color`, `header-bold`, `header-size` | The header text: the text color, `true`, and the cell size. |
| `header-align`, `align` | `left`, `center`, or `right`; neither is set by default, see Alignment below. |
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

## Alignment

A column that the Markdown aligns (`:--`, `--:`, `:-:`, see [[markdown/tables]]) keeps that alignment in its data
cells. `align` aligns the data cells of the other columns; without it they are left. `header-align` aligns every
header cell, also in a column the Markdown aligns; a header cell without it follows the cells of its column. The
revision history and the signer table take both keys, and the `align` of one of their columns counts like a Markdown
marker.

## Long words

`break-tokens` (`true` by default) lets a word in a cell that is wider than its column (a test name, an identifier,
a path) go down a strict ladder, only as far as it needs: your break hints (`<wbr>`, U+200B, `&shy;`, see
[[markdown/spans]]); then `_ . / \ - :` and camelCase boundaries (never between a hyphen and a digit); then, if a
piece is still too wide, a short id such as `SYS_REQ-001` at all its natural points; last between characters. The
columns are sized for it (a column needs only its widest piece between hints). A word of 20 characters or fewer stays
whole at every separator while the table allows it and breaking it saves no line: its column is at least as wide as the
word wherever there is room, also when the dashes of a pipe table give it less, and the columns of long words give up
width first (a wrapping table takes narrower ids when that saves a line). A word of more
than 70 characters needs only its widest piece between natural points, so one very long name does not shrink the other
columns. Dashes set a ratio only in a pipe table line over 72 characters (Pandoc sizes shorter ones by content);
else columns follow their content (longest word at least, one line at most, the rest to the columns that wrap most).
When even one
character per line is too much, the widest columns are cut first. With `true` a longer hyphenated word stays whole
while it fits a line. `false` skips the natural points and the id points, not the hints nor the standard Unicode
(UAX #14) wrap after a hyphen: a hyphenated word of more than 20 characters wraps after its hyphens (never before a
digit), and any other word that is too wide breaks between characters, so text never overflows.

## Captions

The caption text is styled by the `caption` style, see [[theme/figures]]. A table with a caption is listed by a
`list-of-tables` part, see [[navigation]]; the revision history table has no caption and is not listed.

## Diagnostics

- `PM0012`: a value outside its range or set, such as `borders: lines`, `align: justify`, or a `width` above 100%.
- `PM0027` (warning): words in a table are broken between characters, or the table has so many columns that its text
  is scaled down ("cannot fit one character per line in every column"); shorten the text, use fewer columns, or a
  landscape part.
