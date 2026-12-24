---
title: Figures and diagrams
summary: 'Images and diagrams as numbered figures: size, alt text, kinds, and vector or pixels.'
tags:
  - authoring
  - markdown
children:
  - inline-images
  - options
  - other-formats
see-also:
  - markdown
  - project/schema
  - files
  - markdown/references
  - errors/codes
examples:
  - name: figures
    kind: source
    language: markdown
    save-as: figures.markdown
    description: Figures with a size and an alternative text, a decoration without any text, and a picture inside a sentence.
    content: |
      # Figures

      ![A blue circle in a frame](images/dot.svg){width=40% alt="A blue circle inside a pale frame"}

      ![](images/dot.svg){width=20mm}

      A small ![blue circle](images/dot.svg){height=1em} sits inside this sentence.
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
[[#figures]] shows both, with the picture [[#picture]]. An image inside the text of a paragraph is
drawn on the line, see [[markdown/figures/inline-images]].

## Size

`width` and `height` are a percentage (`40%`), a length in `in`, `mm`, `cm`, or `pt`, or pixels (a number, with or
without `px`; a pixel is 0.75 points). Without a size, the figure style decides; by default it limits the height to 80
percent. `scale=`, `size=`, `background=`, `theme=`, and `param-NAME=` change how a picture is drawn, see
[[markdown/figures/options]], which also tells what is reported when an option does nothing.

## Kinds

The kind comes from the extension of the file: PNG, JPEG, GIF, BMP, TIFF, JPEG 2000, SVG, `.mmd` (Mermaid), `.puml`
(PlantUML), `.vl.json` (Vega-Lite), `.mml` (MathML), and pages of `.pdf`, `.pptx`, `.vsdx`, and `.vsdm` files and
`.scad` models, which take a fragment such as `#page=2`, see [[markdown/figures/other-formats]]. A fence with the
language `mermaid`, `plantuml` (`puml`), or `vega-lite` (`vegalite`, `vl`), or `openscad` with the class `draw`, is a
diagram too; it takes `caption=`, `alt=`, `width=`, and `height=` after the language, and its source stays readable as
code when the diagram cannot be drawn. The Pandoc form puts the language in braces as a class,
```` ```{.mermaid #fig:id caption="Flow" width=60%} ````, and is the same diagram: `{.mermaid}`, `{.plantuml}`,
`{.puml}`, and `{.vega-lite}` all work, with the label of the figure in the braces. The attributes that only a Pandoc
filter reads (`imageClass`, `format`) are ignored and reported as a note (`PM0014`, information that never
fails a strict build). A raster file may have at most {{maxRasterPixels}} pixels.

## Vector or pixels

Diagrams, equations, and SVG pictures are written as vector graphics: paths and real text, sharp at any zoom, with
labels that can be selected and searched, at the size and place that pixels would take. A picture is a vector drawing
only when all of it can be drawn exactly, else the whole picture is drawn as pixels and `PM0038` (warning; error in
strict mode) says why. What falls back: gradients, patterns, masks, clip paths, filters other than a plain background
behind a label, embedded images, style sheets, `use`, the SVG 2 line joins `miter-clip` and `arcs`, text with a
character that no bundled font has, and more than {{maxVectorOperations}} drawing operations. A PNG or JPEG is used as
made. A page, slide, model, or raster file is pixels by nature and never `PM0038`.

A diagram is drawn in memory, so it is vector under every file scope. The data file of a chart, an include, and a file
that an SVG links to are read through the file scope from the folder of the picture, see [[files]]. The `dpi` and
`max-pixel-width` of the figure style and the limit of {{maxVectorPixels}} pixels apply only to pictures drawn as
pixels, see [[theme/figures]]. Files are searched in the folder of the Markdown file, then in `resource-path`.

## Diagnostics

- `PM0002` (warning; error in strict mode): the image is not drawn (cell, heading, link, empty or remote address); its
  alt text is written.
- `PM0024` (warning; error in strict mode): the file is missing, unreadable, or refused by the scope (the message says
  why), and `[Image: alt text]` takes its place. A refused file that a picture links to is reported too; the picture
  is drawn without it.
- `PM0025` (warning; error in strict mode): a kind that CanvasNet does not draw, a damaged or too large file, a page
  or fragment that does not exist, or an option value that cannot be used.
- `PM0026` (warning; error in strict mode): a diagram or chart cannot be drawn, so its source is shown as code: it has
  an error, or its data file or include is missing or refused. A diagram in a footnote is reported with it too.
- `PM0038` (warning; error in strict mode): a diagram or SVG picture is drawn as pixels, not as vectors; the message
  names the reason and the picture is complete, but a vector drawing was lost.
- `PM0044` (warning; error in strict mode): an option of the picture does nothing, see
  [[markdown/figures/options]].

## Labels

`{#fig:name}` among the attributes after an image or a diagram (`![Caption](a.png){#fig:name width=50%}`) names the
figure, so that `@fig:name` can refer to its number, see [[markdown/references]].
