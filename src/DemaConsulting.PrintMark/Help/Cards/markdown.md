---
title: Markdown
summary: Which Markdown PrintMark renders, and what it reports instead.
tags:
  - authoring
  - markdown
children:
  - tables
  - figures
  - code
  - spans
  - links
  - lists
see-also:
  - project
  - errors
examples:
  - name: document
    kind: source
    language: markdown
    save-as: one.markdown
    description: A document with headings, nested lists, a quotation, an admonition, and a rule; it is compiled strict.
    content: |
      # Field Notes

      Plain text with *emphasis*, **strong text**, ~~strikethrough~~, and `code`.

      ## Checklist

      - Charge the battery
        - Check the cable
      - Reset the unit

      1. First
      2. Second

      > A quoted line.

      ::: warning
      Do not power off during a write.
      :::

      ---

      ::: tip title="Short cut"
      Press the reset button twice.
      :::
---
PrintMark reads CommonMark with a small set of extensions: strikethrough, superscript and subscript, autolinks, pipe
tables, grid tables, definition lists, task lists, footnotes (only to report them), custom containers, and YAML front
matter. Nothing else is enabled, so there are no smart quotes or dashes and no
generic attributes (PrintMark reads the `{...}` after an image, a heading, a fence, or a caption itself). The document
[[#document]] uses the common constructs.

## Constructs

- Headings 1 to 6. A custom anchor is written `## Title {#custom-id}` and is not printed; see [[markdown/links]].
  Numbering is a setting of the project or theme (`heading-numbers`), not Markdown.
- Paragraphs, soft line breaks (a space) and hard line breaks, emphasis, strong text, strikethrough (`~~text~~`), and
  inline code.
- Bulleted and numbered lists, nested up to {{nestingDepth}} levels (see [[limits]]); a numbered list may start at any
  number.
- Block quotations that hold other blocks, horizontal rules, and fenced or indented code, see [[markdown/code]].
- Tables, figures, spans, and links: [[markdown/tables]], [[markdown/figures]], [[markdown/spans]],
  [[markdown/links]].
- Task lists, definition lists, superscript and subscript: [[markdown/lists]].

## Admonitions

An admonition is a container: `::: kind`, optionally `::: kind title="Own title"`, `::: {.kind title="X"}`, or
`::: {custom-style="Name"}`, closed by `:::`. The kinds are `note` (default), `tip`, `important`, `warning`, and
`caution`, with the aliases `info` (note), `hint` (tip), `attention` (important), and `danger` and `error` (caution).
An unknown kind is drawn like a note with its own name as the title. A theme can add kinds under `styles.admonitions`.

## What is reported

Markdown that PrintMark cannot render is replaced by readable text, never by a failure:

| Code | Construct and result |
| --- | --- |
| `PM0003` | An HTML block: its text is kept (comments are dropped without a diagnostic). |
| `PM0004` | Inline HTML: known tags are dropped (`<br>` breaks the line); others, like `<file>`, show as text. |
| `PM0005` | A footnote: the label is written in brackets and the definition becomes a paragraph. |
| `PM0007` | Another unknown construct, or nesting deeper than {{nestingDepth}} levels. |

Front matter is read as metadata, see [[metadata]]. A document with no content is one blank page with `PM0009`.
