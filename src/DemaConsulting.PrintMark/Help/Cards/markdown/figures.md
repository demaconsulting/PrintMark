---
title: Figures and diagrams
summary: 'Images and diagrams as numbered figures: size, alt text, kinds, and vector or pixels.'
tags:
  - authoring
  - markdown
children:
  - inline-images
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

`width` and `height` are a percentage (`40%`), a length in `in`, `mm`, `cm`, or `pt`, or pixels (a
number, with or without `px`; a pixel is 0.75 points). Without a size, the figure style of the theme decides; by default
it limits the height to 80 percent.

## Kinds

The kind comes from the extension of the file: PNG, JPEG, GIF, BMP, TIFF, SVG, `.mmd` (Mermaid), `.puml` (PlantUML), and
`.vl.json` (Vega-Lite). A fenced block with the language `mermaid`, `plantuml` (or `puml`), or `vega-lite` (`vegalite`,
`vl`) is a diagram too; it takes `caption=`, `alt=`, `width=`, and `height=` after the language, and the source stays
readable as code when the diagram cannot be drawn. The Pandoc form puts the language in braces as a class,
```` ```{.mermaid #fig:id caption="Flow" width=60%} ````, and is the same diagram: `{.mermaid}`, `{.plantuml}`,
`{.puml}`, and `{.vega-lite}` all work, with the label of the figure in the braces. The attributes that only a Pandoc
filter reads (`imageClass`, `format`, `background`) are ignored and reported as a note (`PM0014`, information that never
fails a strict build). A raster file may have at most {{maxRasterPixels}} pixels.

## Vector or pixels

Diagrams and SVG pictures are written into the PDF file as vector graphics: paths and real text, so they stay sharp at
any zoom and print resolution and their labels can be selected and searched. They sit inside the figure with its alt
text, at the same size and place as pixels would take. A picture is a vector drawing only when all of it can be drawn
exactly, else the whole picture is drawn as pixels and `PM0038` (warning; error in strict mode) says why. What falls
back: gradients,
patterns, masks, clip paths, filters other than a plain background behind a label, embedded images, style sheets, `use`,
the SVG 2 line joins `miter-clip` and `arcs`, text with a character that no bundled font has (for example Japanese),
and a picture of more than {{maxVectorOperations}} drawing operations. A PNG or JPEG is always used as made.

A diagram is exported through a private temporary folder of the library that is open under every file scope, so it is
written as vectors with no scope, a scope that confines files, or a trusted one; only a folder that cannot be made gives
pixels, and `PM0038` says so, see [[files]]. An SVG file is a vector drawing with any scope. The data file of a
Vega-Lite chart (`"data": {"url": "data.csv"}`) is looked for next to the chart (next to the Markdown file for a
fence) and is loaded where the file scope allows it: anywhere with `follow`, inside the allowed roots with a scope that
confines file access (`within`); a file that the scope refuses is reported as `PM0026` with a message that names the
confinement. The
`dpi` and `max-pixel-width` of the figure style, and the limit of {{maxVectorPixels}} pixels, apply only to
pictures drawn as pixels, see [[theme/figures]].

## Where files are searched

The folder of the Markdown file first, then the folders of `resource-path`, then the path as written. A host reads
images through its file scope, see [[files]]. Remote addresses are never fetched.

## Diagnostics

- `PM0002` (warning; error in strict mode): the image is not drawn (table cell, heading, link, empty or remote
  address); the alt text is written instead.
- `PM0024` (warning; error in strict mode): the file is not found or cannot be read, and a line such as
  `[Image: alt text]` takes its place. Fix the path or `resource-path`.
- `PM0025` (warning; error in strict mode): an unsupported kind, a damaged file, or a file over the size limit.
- `PM0026` (warning; error in strict mode): a diagram or chart cannot be drawn, so its source is shown as code: it has
  an error, or the data file of a chart is missing or refused by the file scope (the message names the confinement).
  Notes of a diagram renderer are information. A diagram in a footnote, which cannot hold a figure, is reported with it
  too.
- `PM0038` (warning; error in strict mode): a diagram or SVG picture is drawn as pixels, not as vectors; the message
  names the reason and the picture is complete, but a vector drawing was lost.

## Labels

`{#fig:name}` among the attributes after an image or a diagram (`![Caption](a.png){#fig:name width=50%}`) names the
figure, so that `@fig:name` can refer to its number, see [[markdown/references]].
