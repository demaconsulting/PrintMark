---
title: Footnotes
summary: Footnotes and inline notes.
aliases:
  - footnote
  - notes
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/tables
  - markdown/lists
  - theme/footnotes
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: notes.markdown
    description: A note with a definition of two paragraphs, an inline note, and notes in a table and a list; it is compiled strict.
    content: |
      # Field Report

      The unit passed the test.[^test] It was then shipped.^[By road, in one lot.]

      [^test]: The test ran for 48 hours at 60 °C.

          The log is kept with the report.

      | Check | Result |
      | --- | --- |
      | Seal | Intact[^seal] |

      [^seal]: Checked by a second person.

      - Hand over the unit.^[Signed on delivery.]
---
A footnote is a number in the text and a note at the bottom of the same page, above a short rule. The document
[[#document]] uses all the forms.

## Writing notes

- `[^label]` is the reference, and `[^label]: text` the definition, anywhere in the file; the label is not printed.
  Text that is indented four spaces under the definition is more paragraphs, lists, or code of the same note.
- `^[text]` is an inline note: the text is the note.
- A reference works in paragraphs, headings, lists, quotations, admonitions, table cells, and captions. Each reference
  is a note of its own, so a definition used twice gives two notes. A definition belongs to the file that holds it.

## Numbers and pages

The notes are numbered in reading order, for the whole document or, with `numbering: part`, again in every part, see
[[theme/footnotes]]. The number is a link to the note and the number of the note links back.

A page holds the notes of the lines on it. A line near the bottom whose note does not fit moves to the next page with
its reference. A note that does not fit even at the top of a page is split between lines, and the rest is the first
note of the next page. The notes may take only part of a page (`max-height`), so text always goes on.

Assistive technology reads the notes as `Note` elements with the label as a link, and the number in the text as a
reference that holds a link.

## What is reported

`PM0005` is for a footnote that cannot be placed: a note inside a note (the inner one is written as text), a definition
that no reference uses (left out), and a heading, table, figure, or admonition in a note (written as a paragraph of
its text). See [[errors/codes]].
