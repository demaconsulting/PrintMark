---
title: Navigation
summary: Contents, lists, bookmarks, heading numbers, and page numbers.
tags:
  - authoring
  - design
  - markdown
  - project
  - theme
see-also:
  - project/parts
  - project/schema
  - markdown/links
  - theme/toc
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A cover, a contents page and a list of figures in lower-case Roman numbers, and a numbered body.
    content: |
      printmark: 1
      strict: true
      metadata: {title: Site Guide, author: A. Writer}
      heading-numbers: {enabled: true, depth: 2}
      toc: {depth: 2}
      page-runs:
        front: {style: lower-roman}
        main: {style: arabic, start: 1}
      parts:
        - {id: cover, kind: cover}
        - {id: contents, kind: toc, start: next, run: front}
        - {id: figures, kind: list-of-figures, run: front}
        - {id: guide, files: [guide.markdown], start: next, run: main, restart: true}
  - name: guide
    kind: source
    language: markdown
    save-as: guide.markdown
    description: The body; the captioned figure is the entry of the list of figures.
    content: |
      # Site

      ## Layout

      ![The site plan](plan.svg)

      ## Access

      Use the east gate.
  - name: plan
    kind: source
    language: xml
    save-as: plan.svg
    description: The picture of the figure.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="120" height="60" viewBox="0 0 120 60">
        <rect x="5" y="5" width="110" height="50" fill="#cde" stroke="#036"/>
      </svg>
---
The contents page, the lists, the bookmarks, the numbers of the headings, and the numbers of the pages are all derived
from the headings and the captions of the document; there is nothing to maintain by hand. The project
[[#project]] shows every part; its body is [[#guide]], with the picture [[#plan]].

## Contents and lists

A `toc` part prints the headings up to its `depth` (its own, else the project `toc`, else the theme's `navigation.toc`,
by default 3). `list-of-figures` and `list-of-tables` list only the figures and tables that have a caption. The titles
are `Contents`, `List of Figures`, and `List of Tables` unless the part, the project `toc`, or the theme sets
one. A part with `toc: false` stays out of the contents but keeps its bookmarks and its numbers.

## Bookmarks and heading numbers

Every heading is a bookmark of the PDF file, except the headings of the contents and the lists. The theme key
`navigation.bookmarks` has `enabled` (default `true`), `depth` (1 to 6, default 6), and `open-depth` (0 to 6, default
1). Heading numbers are off by default: `heading-numbers` of the project or the theme has `enabled` and `depth`, and
the theme adds the `format` and the `gap`; see [[theme]].

## Appendices

A part with `appendix: true`, or a level-1 heading that ends in `{.appendix}` (and the rest of its part), is an
appendix: its headings are lettered A, B, C with sub-levels A.1 and A.1.1, and the level-1 heading shows the prefix
"Appendix A" (`heading-numbers.appendix`, see [[theme/headings]]). The contents page, the bookmarks, and the page
furniture show the same label, the link anchor of a heading is still the slug of its title, and the numbers of tables
and figures keep counting through the appendices. Appendices need `heading-numbers`; without it `PM0042` reports
that the marker has no effect.

## Page runs

A run numbers its pages with its own `style`, `start`, `blanks`, and `prefix`, see [[project/schema]]. Roman
numbers stop at {{maxRoman}}, and larger numbers are written as digits. The alphabetic styles run `a` to `z`, then
`aa` to `zz`, then `aaa`. The printed number is also the page label of the PDF file, so the contents show `iv` or
`A-2`.

## Defaults, links, and diagnostics

Cross-file links and anchors, `{#id}`, are in [[markdown/links]]. The look of the entries is in
[[theme/toc]].

- `PM0029`: the page numbers of the contents did not settle within {{maxTocPasses}} passes; the last one is printed.
  Shorten the contents or start the body on `start: next` after it.
- `PM0030` (information): the contents or a list has no entry.
- `PM0012`: a depth outside 1 to 6, a `toc` key on a cover, or an unknown run style.
