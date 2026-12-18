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
      heading-numbers: {enabled: true, depth: 4, format: "{1}.{2}.{3}.{4}", gap: [28, 36, 44, 52]}
      styles:
        h1: {size: 24, color: $accent, align: left, start: next, keep-space-at-top: true}
        h2: {size: 17, font: Liberation Serif, space-before: 16, keep-with-next: true}
        h3: {size: 14, italic: true}
        h4: {size: 12.5}
        h5: {size: 11.5, bold: false}
        h6: {size: 11, italic: true, bold: false}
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
---
Six heading styles, `h1`, `h2`, `h3`, `h4`, `h5`, and `h6`, are keys of `styles`. The theme
[[#theme]] styles all of them and numbers the headings; [[#project]] applies it to
[[#guide]].

## Numbers

`heading-numbers` is off until `enabled` is `true`. A project can switch it on too, see [[navigation]]. The keys:

- `depth`: the deepest numbered level, 1 to 6 (default 6).
- `format`: the number of a heading of level n is the format cut after `{n}`; the default is `{1}.{2}.{3}.{4}.{5}.{6}`.
  Other separators and text around the numbers are allowed.
- `gap`: the distance from the start of the number to the start of the heading text, one length or a list of one to
  six (a deeper level takes the last one), each 0 to 200 points. Without it a space follows the number.

## Heading styles

Each of `h1` to `h6` takes the block keys of [[theme/typography]]. These matter most for headings:

- `align`: `left`, `center`, `right`, or `justify`.
- `font`, `size`, `color`, `bold`, `italic`: the look; built in, Liberation Sans, sizes 26 down to 11.
- `keep-with-next`: `true` keeps the heading on the page of the text that follows it.
- `start`: `any`, `next` (a new page), `recto`, or `verso`.
- `keep-space-at-top`: keeps `space-before` when the heading is the first block of a page; by default it is dropped.

The contents page lists the headings with the styles `toc-1` to `toc-6`, see [[theme/toc]].

## Diagnostics

`PM0012`: a `depth` outside 1 to 6, a `gap` that is not a list of one to six absolute lengths, or a wrong `start`.
