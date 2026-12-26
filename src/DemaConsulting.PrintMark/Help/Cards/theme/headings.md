---
title: Headings and numbering
summary: Heading styles and heading numbers.
aliases:
  - heading-numbers
  - numbering
tags:
  - design
  - theme
see-also:
  - theme/typography
  - navigation
  - theme/toc
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: headings.theme.yaml
    description: Numbered headings with a gap per level, and a style for each of the six levels.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      heading-numbers:
        enabled: true
        depth: 4
        format: "{1}.{2}.{3}.{4}"
        gap: [28, 36, 44, 52]
        suffix: [".", "", "", ""]
        appendix: {prefix: "Appendix ", style: upper-alpha}
      styles:
        h1: {size: 24, color: $accent, align: left, start: next, keep-space-at-top: true}
        h2: {size: 17, font: Liberation Serif, space-before: 16, keep-with-next: true}
        h3: {size: 14, italic: true}
        h4: {size: 12.5}
        h5: {size: 11.5, bold: false}
        h6: {size: 11, italic: true, bold: false}
        revisions-title: {align: center, bold: true, color: "#000000"}
        signatories-title: {align: center, size: 16}
        list-title: {size: 14, align: left}
        list-of-figures-title: {size: 12}
        list-of-tables-title: {size: 12, italic: true}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [headings.theme.yaml]
      metadata: {title: Orchard Guide}
      files: [guide.markdown]
  - name: guide
    kind: source
    language: markdown
    save-as: guide.markdown
    description: A document with headings on six levels and a second chapter.
    content: |
      # Planting

      ## Rows

      ### Spacing

      #### Apples

      ##### Dwarf trees

      ###### Pruning

      # Harvest

      Pick the fruit in autumn.

      # Fruit varieties {.appendix}

      ## Apples

      Gala and Fuji.
---
Six heading styles, `h1`, `h2`, `h3`, `h4`, `h5`, and `h6`, are keys of `styles`. The theme
[[#theme]] styles all of them and numbers the headings; [[#project]] applies it to
[[#guide]], whose last chapter is an appendix.

## Numbers

`heading-numbers` is off until `enabled` is `true`. A project can switch it on too, see [[navigation]]. The keys:

- `depth`: the deepest numbered level, 1 to 6 (default 6).
- `format`: the number of a heading of level n is the format cut after `{n}`; the default is `{1}.{2}.{3}.{4}.{5}.{6}`.
  Other separators and text around the numbers are allowed.
- `gap`: the distance from the start of the number to the start of the heading text, one length or a list of one to
  six (a deeper level takes the last one), each 0 to 200 points. Without it a space follows the number.
- `suffix`: a list of text, one entry for each level, printed after the number of that level, such as `[".", "", ""]`
  for "1." then "1.1" and "1.1.1" (quote an empty entry). It is never put before the next number. A shorter list gives
  no text to the missing levels. It shows in the heading, the contents entry, and the bookmark, but a reference such as
  "Section 1" shows the bare number. Appendix numbers take it too. It belongs to a theme, not to the project.

## Appendices

A level-1 heading that ends in `{.appendix}`, or a part of a project with `appendix: true` (see
[[project/parts]]), is lettered A, B, C instead of numbered, and its sub-levels are A.1 and A.1.1. The first
level shows a prefix, so the heading reads "Appendix A Title". The sub-levels follow `format` with the letter in
place of the first number, and `depth` applies too. The keys of `appendix`:

- `prefix`: the text before the letter of a level-1 appendix heading (default `Appendix `, with the space); an
  empty text leaves the letter alone.
- `style`: `upper-alpha` (A, B, ... Z, AA; the default), `lower-alpha`, or `decimal` (1, 2, 3, a series of its own).

The contents page and the bookmarks list the appendices with the same label. Appendices need numbered headings:
with `heading-numbers` off the marker has no effect and is reported as `PM0042`. The tables and figures of an
appendix keep counting with the rest of the document (Table 5, not Table A.1).

## Heading styles

Each of `h1` to `h6` takes the block keys of [[theme/typography]]. These matter most for headings:

- `align`: `left`, `center`, `right`, or `justify`.
- `font`, `size`, `color`, `bold`, `italic`: the look; built in, Liberation Sans, sizes 26 down to 11.
- `keep-with-next`: `true` keeps the heading on the page of the text that follows it.
- `start`: `any`, `next` (a new page), `recto`, or `verso`.
- `keep-space-at-top`: keeps `space-before` when the heading is the first block of a page; by default it is dropped.

The contents page lists the headings with the styles `toc-1` to `toc-6`, see [[theme/toc]].

## Titles of generated parts

The title of a `revisions` or `signatories` part is a level-1 heading drawn with `h1`. These styles give a title its
own look; they take the block keys of [[theme/typography]], and a theme sets only what differs:

- `revisions-title` and `signatories-title`: start from `h1`.
- `list-title`: the title of a `list-of-figures` and a `list-of-tables` part; starts from `toc-title`, because the
  lists have always used it, so a theme that sets only `toc-title` styles them too.
- `list-of-figures-title` and `list-of-tables-title`: one list; start from `list-title`.

The title stays a level-1 heading: its tag, bookmark, and contents entry do not change.

## Diagnostics

`PM0012`: a `depth` outside 1 to 6, a `gap` that is not a list of one to six absolute lengths, a `suffix` that is not a
list of at most six texts, a wrong `start`,
an `appendix` that is not a map, or an appendix `style` that is none of the three. `PM0013`: an unknown key under
`appendix`.
