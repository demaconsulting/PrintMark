---
title: Pandoc syntax
summary: Fancy lists, heading attributes, page breaks, line blocks, spans, and tables as in Pandoc.
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/spans
  - markdown/tables
  - project/pandoc
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: pandoc.markdown
    description: A document that uses fancy lists, heading attributes, a page break, a line block, and a simple table; it is compiled strict.
    content: |
      # Preface {-}

      This preface has no number and is in the contents.

      # Procedure

      (a) Prepare the unit
      (b) Check the cable
      (c) Switch it on

      i. First roman item
      ii. Second roman item

      #. Automatic number
      #. Another automatic number

      \newpage

      # Address {.unlisted}

      | Example Corporation
      |   Building 7, Room 12
      | 100 Main Street

        Name   Qty
      -------- ----
      Apples    12
      Pears      3

      <pagebreak/>

      # Last page
---
Documents written for Pandoc use a few constructs that CommonMark does not have. PrintMark reads the ones below, so
the same files compile without changes. The document [[#document]] uses all of them and is compiled in strict
mode.

## Ordered lists

The marker of an ordered list may be a number, a letter, or a roman numeral, with a period, a closing parenthesis, or
parentheses around it: `(a)`, `a)`, `a.`, `A.`, `(i)`, `iv)`, `I.`, `(1)`, and the automatic `#.` (also `#)`). The
first item sets the style and the start of the list (`(c)` starts at c); later items only need the same kind of marker
and are counted on from there, whatever they are written as. The marker is printed in the style of the first item.
A list of numbers with a period or a parenthesis and no parentheses around them (`1.`, `1)`) is the ordinary Markdown
list and is printed as `1.`, `2.`.

The Pandoc rules apply, and PrintMark is stricter in one place, so that ordinary text is never turned into a list:

- The first item needs a blank line before it (or the start of the file, a heading, or the item that holds the list).
- An uppercase letter with a period needs two spaces after it, so that `B. Russell` stays text.
- A lone `i` or `I` is a roman numeral, every other lone letter is a letter, and a longer word is a numeral only
  when it is one.
- A marker that could start a sentence (`(a)`, `a)`, `A.`, `i.`, `(1)`, `(iv)`) starts a list only when a second item
  follows with the next value, at the same indent and with the same delimiter style (`(a)` then `(b)`). Pandoc itself
  turns the paragraph `(a) is a sentence.` into a list; PrintMark keeps it text. The automatic `#.` is a list on its
  own.
- Lists in block quotations, code blocks, and front matter are left alone.

## Heading attributes

A heading may end in `{-}` or `{.unnumbered}` to leave out its section number, and in `{.unlisted}` to leave it out of
the table of contents. An unnumbered heading does not advance the numbers; it stays in the contents and the bookmarks.
An unlisted heading stays in the bookmarks. `{#custom-id}` names the heading for links, see
[[markdown/links]]. The attributes can be combined, as in `{#intro .unnumbered .unlisted}`, and
are never printed. Braces that are not attributes, such as `## Fill in {Name}`, stay text.

Any other class and every `key=value` pair of a heading are ignored and reported once for each name as `PM0051`, which
is information only.

## Page breaks

A paragraph that holds nothing but `\newpage`, `\pagebreak`, `\clearpage`, `<pagebreak/>`, or
`<pagebreak></pagebreak>` (in any case, with white space inside the tag) starts the next block on a new page. Two
breaks in a row are one, and a break at the end of a part makes no blank page. A marker that is part of a longer
paragraph stays text.

## Line blocks

Lines that start with `| ` keep their line breaks, and spaces after the bar keep the indent. A line that does not start
with a bar continues the line before it, and a lone `|` is an empty line. Inline formatting works inside a line.

## Tables

Simple tables (a header line over a line of dash groups), headerless tables, and multiline tables (cells that span
lines) are real tables: the header cells are header cells, the alignment follows the header text, and the cells are
Markdown. The rules, the forms, and the report `PM0050` for text that looks like a table and is not one are in
[[markdown/tables]].

## Spans with attributes

A bracketed span takes an attribute list: `[text]{.term}` uses the theme class `term`, see
[[markdown/spans]]. When the list has other attributes (`#id`, `key=value`, `style="..."`, a
second class) they are ignored and reported as `PM0051`; the text of the span stays. A list without
a class, such as `[text]{style="color:red"}`, is not a span: the text is printed as it is. Braces
without a class, an identifier, or a pair, such as `[x]{field}`, stay text.
