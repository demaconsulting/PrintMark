---
title: Pictures inside a sentence
summary: A local image inside the text of a paragraph is drawn on the line.
aliases:
  - inline-image
tags:
  - authoring
  - markdown
see-also:
  - markdown/figures
  - markdown
  - errors/codes
examples:
  - name: sentence
    kind: source
    language: markdown
    save-as: sentence.markdown
    description: A picture inside a sentence, once as high as the text and once with a size.
    content: |
      # Inline pictures

      A ![blue circle](images/dot.svg) in a sentence, and a ![large circle](images/dot.svg){height=2em} one.
  - name: picture
    kind: source
    language: xml
    save-as: images/dot.svg
    description: The picture that the document shows.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="120" height="60" viewBox="0 0 120 60">
        <rect x="5" y="5" width="110" height="50" fill="#cde" stroke="#036"/>
        <circle cx="60" cy="30" r="15" fill="#369"/>
      </svg>
---
A local image inside the text of a paragraph (also of a list item or a quotation) is drawn on the line:
`text ![x](logo.svg) text`. The document [[#sentence]] shows it with the picture
[[#picture]]. Without a size it is as high as a line of text; `{width=.. height=..}` after it (same units as a
figure, see [[markdown/figures]]) sets the size, and it is never wider than the text. Its bottom stands on the
baseline, and a taller picture makes its line grow upward. A `scale=` or `size=` gives it a size of its own, see
[[markdown/figures/options]]. It is a figure inside its paragraph with the alt text (else
the title), in the order of the sentence, and a decoration with neither; it is not numbered or listed.

## Diagnostics

Problems are reported as for a figure (`PM0024`, `PM0025`, `PM0038`, `PM0044`). An image in a table cell, a heading, a
caption, a line block, or a link, or with an empty or remote address, is not drawn: its alt text is written with
`PM0002`.
