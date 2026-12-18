---
title: Backgrounds and picture layers
summary: Page background color and picture, and picture layers.
aliases:
  - background
  - watermark-image
tags:
  - design
  - theme
see-also:
  - theme/layers
  - theme/page-templates
  - markdown/figures
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: paper.theme.yaml
    description: A tinted page, with the same tint at half strength on the cover.
    content: |
      printmark-theme: 1
      page-templates:
        default:
          background: {color: "#FFFBEB", opacity: 1}
        cover:
          background: {color: "#FFFBEB", opacity: 0.5}
  - name: pictures
    kind: snippet
    language: yaml
    save-as: pictures.theme.yaml
    description: A background picture and a tilted picture layer; the PNG files are not part of the card.
    content: |
      printmark-theme: 1
      page-templates:
        default:
          background:
            image: images/paper.png
            fit: cover
            focus: {x: 30%, y: 70%}
            opacity: 0.4
        cover:
          layers:
            - id: stamp
              kind: image
              src: images/stamp.png
              fit: contain
              focus: {x: 50%, y: 0%}
              rotate: -10
              box: {right: 1in, top: 1in, width: 2in, height: 1in}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a cover and one chapter.
    content: |
      printmark: 1
      strict: true
      theme: [paper.theme.yaml]
      metadata: {title: Orchard Paper}
      parts:
        - {id: cover, kind: cover}
        - {id: plan, files: [plan.markdown], start: next}
  - name: plan
    kind: source
    language: markdown
    save-as: plan.markdown
    description: The chapter.
    content: |
      # Orchard Paper

      Plant the rows in spring.
---
A page can have a color and a picture behind the text. The theme [[#theme]] tints the pages and
[[#project]] applies it to [[#plan]]. The snippet [[#pictures]] adds pictures; it is checked
as a theme but not compiled, because the picture files (PNG or JPEG) are not part of the card.

## Background of a template

`background` of a page template is `none` or a map. Both parts are painted under the text, the color first:

- `color`: the page color, `#RRGGBB` or `$name`.
- `image`: the file of a PNG or JPEG picture; it is found next to the theme file, then in `resource-path`. A file that
  is missing or of another kind is `PM0019` (a warning) and the picture is left out.
- `fit`: `cover` (default, fills the page and crops), `contain` (whole picture), or `stretch`.
- `focus`: `{x, y}`, percentages that say which part of a cropped picture stays visible, default 50% each.
- `opacity`: 0 to 1, default 1; it applies to the color and the picture.

## Image layer

A layer of the kind `image` is a picture in a box of the page, see [[theme/layers]] for `box`, `z`,
and `opacity`. Its keys are `src` (required), `fit`, `focus` (`x` and `y` as above), and `rotate`
(-360 to 360 degrees). Pictures inside the text are figures, see [[markdown/figures]].

## Diagnostics

- `PM0012`: a `fit` that is not `cover`, `contain`, or `stretch`, a `focus` that is not a percentage, or an image
  layer without `src`.
- `PM0019` (warning): the picture is missing or cannot be read; the background or layer is left out.
