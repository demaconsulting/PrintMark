---
title: Footnotes
summary: Footnote numbers, notes, and rule.
aliases:
  - footnote-style
tags:
  - design
  - theme
see-also:
  - markdown/footnotes
  - theme/typography
  - theme/inline
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: notes.theme.yaml
    description: Notes numbered again in every part, smaller notes with a hanging label, and a shorter rule.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      footnotes:
        numbering: part
        reference: {scale: 0.7, rise: 0.4, color: $accent, bold: true, link: true}
        text: {font: Liberation Sans, size: 8.5, color: "#374151", line-height: 1.3, weight: regular, bold: false, italic: false, letter-spacing: 0, text-transform: none, font-variant: normal, small-caps-size: 85%, indent: 0}
        label: {format: "{n}.", scale: 1, rise: 0, gap: 4}
        rule: {color: $accent, width: 0.75, length: 40%, space-before: 8, space-after: 4}
        gap: 3
        max-height: 0.3
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [notes.theme.yaml]
      metadata: {title: Orchard Sources}
      files: [sources.markdown]
  - name: sources
    kind: source
    language: markdown
    save-as: sources.markdown
    description: A document with a note and an inline note.
    content: |
      # Orchard Sources

      The yield doubled in 2024.[^yield] Frost came late.^[Recorded by the weather station.]

      [^yield]: Measured in crates per tree.
---
The `footnotes` section of a theme styles the notes of [[markdown/footnotes]]. The theme [[#theme]]
is applied by [[#project]] to [[#sources]]. Every key is optional; a key left out keeps the built-in
value.

## Numbering

`numbering` is `document` (default: one run of numbers for the whole document) or `part` (the numbers start again at 1
in every part of the project).

## The number in the text

`reference` styles the number in the text: `scale` is its size as a multiple of the text around it (0.7), `rise` how
far it is raised, as a multiple of that size (0.35), `color` its color (default: the link color), `bold`, and `link`
(default `true`), which makes it a link to the note.

## The notes

`text` is the style of the notes: the text keys of [[theme/typography]] (`font`, `size`, `color`, `line-height`,
`weight`, `bold`, `italic`, `letter-spacing`, `text-transform`, `font-variant`, `small-caps-size`) and `indent`, the
distance
of the notes from the left edge of the content. Without it the notes are the body text at 85 percent of its size.

`label` is the number in front of a note: `format` (`{n}` stands for the number, as in `{n}.`), `scale` and `rise` as
for the reference, and `gap`, the space after the label. The text of a note hangs after its label, and the label links
back to the reference. `gap` of `footnotes` is the space between two notes, and between two paragraphs of one note.

## The rule

`rule` is the line between the text and the notes of a page: `color`, `width` (0 draws no rule), `length` (a length or a
percentage of the content width), `space-before`, and `space-after`.

## How much of a page

`max-height` is the most of the content area that the notes of one page may take, as a fraction (default 0.4). A note
that does not fit continues on the next page, so the rest of the page always holds text.
