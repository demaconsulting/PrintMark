---
title: Tables
summary: Pipe, grid, and Pandoc tables, alignment, captions, and what is reported.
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
  - name: pandoc-tables
    kind: source
    language: markdown
    save-as: pandoc-tables.markdown
    description: A simple table with a header and a caption, a multiline table, and a headerless table, written the Pandoc way.
    content: |
      # Pandoc tables

        Name   Qty   Note
      -------- ---- ------
      Apples    12   red
      Pears      3   green

      Table: Fruit in stock

      ---------------------------
       Id   Description
      ---- ----------------------
       1    The first line of a
            description that goes on

       2    A short one
      ---------------------------

      ------- -------
      first    second
      third    fourth
      ------- -------
---
A table is written as a pipe table or a grid table. The first row is the header, and the header repeats on every page
that the table continues on. In the separator row of a pipe table, `:--` aligns a column left, `--:` right, and `:-:`
in the middle; when a source line is longer than 72 characters, the widths of the columns follow the dashes of the
separator. The document [[#tables]] has one table of each kind. The tables of Pandoc work too, see below.

## Captions

A paragraph that starts with `Table:` (in any case) or with a colon and a space, directly above or below the
table, is its caption. A trailing `{#tbl:id}` is removed. Captioned tables are numbered "Table 1: ..." in document
order and are listed by a `list-of-tables` part, see [[project/parts]]; a table without a caption is not numbered
and not listed.

A colon line also starts a definition (see [[markdown/lists]]), so the colon caption is a caption only next to a
table: below a pipe table after a blank line, or above a pipe or grid table with a blank line above the caption.
A colon line directly under a line of text is a definition of that text.

## Pandoc tables

The tables that Pandoc reads as "simple", "headerless", and "multiline" are real tables here, with the header cells as
header cells. The document [[#pandoc-tables]] has one of each. A table needs a blank line (or the start of the
file) before it, and is cut into columns at the middle of the gaps between its groups of dashes; the last column runs
to the end of the line.

- **Simple table**: a header line, a line of dash groups (at least two), and one line for each row. The table ends at
  a blank line, or at a closing line of dashes.
- **Headerless table**: a line of dash groups, the rows, and a closing line of dashes. It has no header row.
- **Multiline table**: a line of dashes, the header lines, a line of dash groups, the rows, and a closing line of
  dashes. A row may span lines and the rows are separated by blank lines; the lines of a cell are joined with a space.
  Without a header, the top line holds the dash groups, as in a headerless table.

The alignment follows the header text over the dashes: flush with both ends is the default, flush left or flush right
aligns that way, and anything else is centered. A headerless table takes it from its first row. A multiline table
always takes the widths of its columns from the length of its dashes, and a simple table only when a line is longer
than 72 characters. The cells are Markdown, so emphasis, links, code, spans, and `<br>` work in them. A caption is
written as for a pipe table. A table inside a list item, indented by the text of the item, works as well; tables in
block quotations and in code are not read.

A line of dashes alone is not a table: a single group under a line is a heading (`Title` and `-----`), and `- - -` is a
horizontal rule. Text that looks like a table but fits none of the forms is never turned into a heading or lost: it is
written as it is and reported as `PM0050`.

## Styling

The look of tables (fills, borders, padding, width, and the caption) comes from the `table` style of the theme.
Revision histories and signatory blocks are generated from metadata and not written as Markdown tables.

## Diagnostics

- `PM0001` (information): a row span is not supported, so the cell is written in one row; a cell with block
  content, such as a list or a code block, is written as plain text. A cell that spans columns works in a grid
  table.
- `PM0050` (warning, error in strict mode): text with a line of dash groups that is not a Pandoc table: no row follows
  the header, a multiline table has no closing line of dashes, or a word crosses the boundary of two columns, so the
  text is not aligned with the dashes. The text is written as ordinary Markdown. Complete the table, align its
  text with the dashes, or write a pipe table or a grid table.
- `PM0027` (warning): the columns are too narrow for their longest words, even though long words (test names,
  identifiers, paths) already break at their natural points, so words are broken between characters. Shorten the
  text, use fewer columns, or use a smaller font.

## Long words

A word that is wider than its column breaks after `_`, `.`, `/`, `\`, `-`, or `:`, and at a camelCase boundary
(`aB`, or `ABc` before the `Bc`); when a piece between two such points is still too wide, it breaks anywhere. No
hyphen is drawn, and copying or extracting the text gives the word back whole. Column widths take this into
account, so a table of long test names that fits when its words break is not reported. A word of 20 characters or
fewer, such as the id `REQ-001`, is never broken at a hyphen: its column is at least as wide as the whole id wherever
the table allows it (also when the dashes of the separator row give it less), and the columns of long words give up
width first. `break-tokens: false` in the `table` style lets a hyphenated word of more than 20 characters wrap after
its hyphens instead, see [[theme/tables]].

## Labels

`{#tbl:name}` at the end of the caption (`Table: Caption {#tbl:name}`) names the table, so that `@tbl:name` can refer
to its number, see [[markdown/references]].
