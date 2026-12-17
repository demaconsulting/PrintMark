---
title: Contents and bookmarks style
summary: Contents leaders, indents, connectors, and bookmarks.
tags:
  - design
  - theme
see-also:
  - navigation
  - theme/typography
  - project/parts
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: toc.theme.yaml
    description: A contents page with spaced dots, wider indents, connectors, and bookmarks to level 3.
    content: |
      printmark-theme: 1
      navigation:
        toc:
          depth: 3
          leader: {glyph: ".", spacing: 4}
          indent: 18
          page-gap: 8
          title: Table of Contents
          connector: {glyph: "-", levels: [2, 3]}
          number-gap: 8
        bookmarks: {enabled: true, depth: 3, open-depth: 2}
      styles:
        toc-title: {size: 20}
        toc-1: {bold: true, space-before: 8}
      heading-numbers: {enabled: true, depth: 3}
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
The `navigation` key of a theme styles the contents pages and the bookmarks; what goes into them is described in
[[navigation]]. The theme [[#theme]] is applied by [[#project]] to [[#handbook]].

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
character) or `line` (a hairline with `width` 0.1 to 5 points and `length` 1 to 100 points, no glyph); `levels`
lists the levels, 1 to 6, default 2 to 6. A wrong member keeps the previous connector, and every wrong member is
reported.

## Entry styles

`toc-title` and `toc-1` to `toc-6` are styles, see [[theme/typography]]. By default `toc-title` is `h1` with
space after 12, and each entry is body text, bold with space before 6 on level 1; the `toc-N` styles also take
`indent`.

## Diagnostics

- `PM0012`: a depth, gap, or connector value outside its range, or a leader of more than one character.
- `PM0029` (warning): the page numbers did not settle within {{maxTocPasses}} passes.
