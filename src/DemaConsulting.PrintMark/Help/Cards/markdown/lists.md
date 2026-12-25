---
title: Definition lists, task lists, and scripts
summary: Definition lists, task lists with boxes, and superscript and subscript.
aliases:
  - definition-lists
  - task-lists
  - superscript
  - subscript
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/tables
  - theme/blocks
  - theme/typography
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: terms.markdown
    description: A glossary as a definition list, a release checklist as a task list, and units with superscript and subscript; it is compiled strict.
    content: |
      # Terms and Checks

      ## Glossary

      PDF/UA
      : The accessibility standard for PDF files (ISO 14289).

      Tagged PDF
      : A PDF file whose content has a logical structure.
      : A requirement of PDF/UA.

      ## Release checklist

      - [x] Build the sources
      - [x] Run the tests
      - [ ] Sign the release

      ## Units

      The area is 4 m^2^, water is H~2~O, and ~~old~~ text is struck.
---
Three Pandoc extensions are on, in addition to the constructs of [[markdown]].
The document [[#document]] uses all of them.

## Definition lists

A term is a line of text, and each definition under it starts with a colon and a space (a `~` works too).
The definitions are set indented below the term, which is bold. A term can have several definitions, and a
definition can hold several paragraphs, lists, and other blocks when they are indented under it. Several
lines of terms share the definitions that follow them. A blank line may separate a term from its first
definition.

A line that starts with a colon is also the caption of a table, see [[markdown/tables]].
Every other colon line below a paragraph is a definition.

Assistive technology reads a definition list as a list: one item for each definition, the term as the label of
the first item of a term, and the definition as its body. The look is the `definitions` style, see
[[theme/blocks]].

## Task lists

A list item that starts with `[ ]` or `[x]` is a task: it shows a box (`☐` or `☑`) in place of its bullet or
number. The boxes are drawn with the fallback fonts, and the `list` style of the theme changes them, see
[[theme/blocks]]. A list may mix tasks and ordinary items.

## Superscript and subscript

`x^2^` raises its text and `H~2~O` lowers it, in a smaller size (`script-scale`, see [[theme/typography]]).
Between the markers there must be no white space; to put a space in, escape it with a backslash (`P~a\ cat~`),
which makes it a no-break space. A pair of markers that holds a blank is written as typed.

The HTML tags `<sup>x</sup>` and `<sub>x</sub>` draw exactly the same way, also in table cells, headings, link text, and
emphasis, with nested content kept and no diagnostic; white space inside them is fine. `<del>`, `<s>`, and `<strike>`
draw as strikethrough, also without a diagnostic. An unpaired tag of these is dropped and reported (`PM0004`).

A single tilde is a subscript, as in Pandoc; strikethrough is two tildes (`~~old~~`). A document written for an
earlier release that used a single tilde for strikethrough must change those to two.
