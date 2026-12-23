---
title: Tables
summary: Pipe and grid tables, alignment, captions, and what is reported when a table is too narrow.
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - project/parts
  - markdown/references
  - errors/codes
examples:
  - name: tables
    kind: source
    language: markdown
    save-as: tables.markdown
    description: A pipe table with alignment and a caption below it, and a grid table with a column span and a caption above.
    content: |
      # Timing

      | Step     | Time  | Note         |
      | :------- | ----: | :----------: |
      | Reset    | 1 ms  | Hardware     |
      | Watchdog | 2 ms  | Starts first |

      Table: Boot timing {#tbl:boot}

      Table: Limits

      +----------+-----------+
      | Name     | Value     |
      +==========+===========+
      | Voltage  | 12 V      |
      +----------+-----------+
      | Shared across both   |
      +----------+-----------+
---
A table is written as a pipe table or a grid table. The first row is the header, and the header repeats on every page
that the table continues on. In the separator row of a pipe table, `:--` aligns a column left, `--:` right, and `:-:`
in the middle; when a source line is longer than 72 characters, the widths of the columns follow the dashes of the
separator. The document [[#tables]] has one table of each kind.

## Captions

A paragraph that starts with `Table:` (in any case) or with a colon and a space, directly above or below the
table, is its caption. A trailing `{#tbl:id}` is removed. Captioned tables are numbered "Table 1: ..." in document
order and are listed by a `list-of-tables` part, see [[project/parts]]; a table without a caption is not numbered
and not listed.

A colon line also starts a definition (see [[markdown/lists]]), so the colon caption is a caption only next to a
table: below a pipe table after a blank line, or above a pipe or grid table with a blank line above the caption.
A colon line directly under a line of text is a definition of that text.

## Styling

The look of tables (fills, borders, padding, width, and the caption) comes from the `table` style of the theme.
Revision histories and signatory blocks are generated from metadata and not written as Markdown tables.

## Diagnostics

- `PM0001` (information): a row span is not supported, so the cell is written in one row; a cell with block
  content, such as a list or a code block, is written as plain text. A cell that spans columns works in a grid
  table.
- `PM0027` (warning): the columns are too narrow for their longest words, even though long words (test names,
  identifiers, paths) already break at their natural points, so words are broken between characters. Shorten the
  text, use fewer columns, or use a smaller font.

## Long words

A word that is wider than its column breaks after `_`, `.`, `/`, `\`, `-`, or `:`, and at a camelCase boundary
(`aB`, or `ABc` before the `Bc`); when a piece between two such points is still too wide, it breaks anywhere. No
hyphen is drawn, and copying or extracting the text gives the word back whole. Column widths take this into
account, so a table of long test names or requirement ids that fits when its words break is not reported.
`break-tokens: false` in the `table` style switches it off, see [[theme/tables]].

## Labels

`{#tbl:name}` at the end of the caption (`Table: Caption {#tbl:name}`) names the table, so that `@tbl:name` can refer
to its number, see [[markdown/references]].
