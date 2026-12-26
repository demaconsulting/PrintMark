---
title: Contents and bookmarks style
summary: Contents leaders, indents, connectors, entry styles, and bookmarks.
tags:
  - design
  - theme
see-also:
  - navigation
  - theme/typography
  - theme/headings
  - project/parts
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: toc.theme.yaml
    description: A contents page with spaced dots, wider indents, glyph connectors, a style for each level, and bookmarks.
    content: |
      printmark-theme: 1
      navigation:
        toc:
          depth: 3
          leader: {glyph: ".", spacing: 4}
          indent: 18
          page-gap: 8
          title: Table of Contents
          page-numbers: true
          connector: {glyph: "-", style: glyph, color: "#6B7280", levels: [2, 3]}
          number-gap: 8
        bookmarks: {enabled: true, depth: 3, open-depth: 2}
      styles:
        toc-title: {size: 20}
        toc-1:
          font: Liberation Serif
          size: 11
          color: "#1F2328"
          line-height: 1.3
          weight: bold
          bold: true
          italic: false
          space-before: 8
          space-after: 2
          align: left
          keep-with-next: false
          start: any
          letter-spacing: 0.01em
          text-transform: none
          font-variant: normal
          small-caps-size: 80%
          keep-space-at-top: false
          indent: 0
        toc-2: {size: 10.5, indent: 14}
        toc-3: {size: 10, indent: 28}
        toc-4: {size: 9.5, indent: 40}
        toc-5: {size: 9, indent: 50}
        toc-6: {size: 9, italic: true, indent: 60}
      heading-numbers: {enabled: true, depth: 3}
  - name: line-connector
    kind: snippet
    language: yaml
    save-as: connector.theme.yaml
    description: A hairline connector instead of a glyph; it cannot be mixed with a glyph in one theme.
    content: |
      printmark-theme: 1
      navigation:
        toc:
          connector: {style: line, width: 0.5, length: 6, color: "#6B7280", levels: [2, 3]}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a contents page and one chapter.
    content: |
      printmark: 1
      strict: true
      theme: [toc.theme.yaml]
      metadata: {title: Handbook}
      parts:
        - {id: contents, kind: toc}
        - {id: handbook, files: [handbook.markdown], start: next}
  - name: handbook
    kind: source
    language: markdown
    save-as: handbook.markdown
    description: The chapter, with headings on three levels.
    content: |
      # Setup

      ## Tools

      ### Wrenches

      Keep them clean.

      ## Parts

      # Use
---
The `navigation` key of a theme has `bookmarks` and `toc`. They style the bookmarks and the contents pages; what
goes into them is described in [[navigation]]. The theme [[#theme]] is applied by
[[#project]] to
[[#handbook]]; the snippet [[#line-connector]] shows the other kind of connector.

## Bookmarks

`navigation.bookmarks` has `enabled` (`true`), `depth` (1 to 6, default 6), and `open-depth` (0 to 6, default 1: the
levels that start expanded).

## The contents page

`navigation.toc` has these keys; the others are `PM0013`.

| Key | Value and default |
| --- | --- |
| `depth` | 1 to 6; default 3, used when no part or project sets one. |
| `title` | The heading text when no part or project sets one. |
| `leader` | One printable character (default `.`), or `{glyph, spacing}`, with the spacing in 0 to 50 points. |
| `indent` | The indent per level, 0 to 200 points (default 14). |
| `page-gap` | The gap before the page number, 0 to 200 points (default 6). |
| `page-numbers` | `false` leaves out the leader and the page numbers, in the lists too. |
| `number-gap` | The gap after an entry number: 1 to 6 absolute lengths, 0 to 200. |
| `connector` | `none`, or `{glyph, color, levels, style, width, length}`. |

A connector draws a mark before the entries of the listed levels. `style` is `glyph` (default; needs one printable
character as `glyph`) or `line` (a hairline with `width` 0.1 to 5 points and `length` 1 to 100 points, and no
`glyph`); `color` colors the mark; `levels` lists the levels, 1 to 6, default 2 to 6. A wrong member keeps the
previous connector, and every wrong member is reported.

## Entry styles

`toc-title` is the style of the title, and `toc-1`, `toc-2`, `toc-3`, `toc-4`, `toc-5`, and `toc-6` are the styles of
the entries of each level. They take the keys of [[theme/typography]] (`font`, `size`, `color`,
`line-height`, `weight`, `bold`, `italic`, `space-before`, `space-after`, `align`, `keep-with-next`, `start`,
`letter-spacing`, `text-transform`,
`font-variant`, `small-caps-size`, `keep-space-at-top`), and the entry styles add `indent`: the offset of the entries
of the level from the left edge, 0 to 400 points (default: the step of the level). By default `toc-title` is `h1`
with space after 12, and each entry is body text, bold with space before 6 on level 1. The titles of a
`list-of-figures` and a `list-of-tables` part use `toc-title` unless `list-title` styles them, see
[[theme/headings]].

## Diagnostics

- `PM0012`: a depth, gap, or connector value outside its range, or a leader of more than one character.
- `PM0029` (warning): the page numbers did not settle within {{maxTocPasses}} passes.
