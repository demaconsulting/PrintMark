---
title: Figures and diagrams
summary: Images and diagrams as numbered figures, their size and alt text, and the kinds that are supported.
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - project/schema
  - files
  - errors/codes
examples:
  - name: figures
    kind: source
    language: markdown
    save-as: figures.markdown
    description: A figure with a size and an alternative text, and a decoration without any text.
    content: |
      # Figures

      ![A blue circle in a frame](images/dot.svg){width=40% alt="A blue circle inside a pale frame"}

      ![](images/dot.svg){width=20mm}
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
A paragraph that holds one image and nothing else is a figure. It may be followed by `{width=.. height=.. alt=".."}`.
The caption is the alt text of the image, else its title; the attribute `alt=` changes only the text for accessibility,
not the caption. Captioned figures are numbered "Figure 1: ..." below the picture and listed by a `list-of-figures`
part. An image with neither alt text nor title is a decoration: it is not tagged and not listed. The document
[[#figures]] shows both, with the picture [[#picture]].

## Size

`width` and `height` are a percentage (`40%`), a length in `in`, `mm`, `cm`, or `pt`, or pixels (a
number, with or without `px`; a pixel is 0.75 points). Without a size, the figure style of the theme decides; by default
it limits the height to 80 percent.

## Kinds

The kind comes from the extension of the file: PNG, JPEG, GIF, BMP, TIFF, SVG, `.mmd` (Mermaid), `.puml` (PlantUML), and
`.vl.json` (Vega-Lite). A fenced block with the language `mermaid`, `plantuml` (or `puml`), or `vega-lite` (`vegalite`,
`vl`) is a diagram too; it takes `caption=`, `alt=`, `width=`, and `height=` after the language, and the source stays
readable as code when the diagram cannot be drawn. A raster file may have at most {{maxRasterPixels}} pixels, and a
vector picture or diagram is reduced to at most {{maxVectorPixels}} pixels.

## Where files are searched

The folder of the Markdown file first, then the folders of `resource-path`, then the path as written. A host reads
images through its file scope, see [[files]]. Remote addresses are never fetched.

## Diagnostics

- `PM0002` (warning): the address is empty or remote, or the image is inside running text; the alt text is
  written instead.
- `PM0024` (warning): the file is not found or cannot be read. Fix the path or `resource-path`.
- `PM0025` (warning): an unsupported kind, a damaged file, or a file over the size limit.
- `PM0026` (warning): a diagram has an error, and its source is shown as code. Notes of a diagram renderer are
  information.
