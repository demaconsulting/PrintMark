---
title: Pages, slides, models, and equations
summary: 'PDF pages, slides, Visio pages, OpenSCAD models, equations, and the # fragment that chooses one.'
tags:
  - authoring
  - markdown
see-also:
  - markdown/figures
  - files
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: models.markdown
    description: A model drawn from a file with a view, from the attributes, and from a fence.
    content: |
      # Models

      ![The bracket seen from the front](images/bracket.scad#view=front){width=40%}

      ![The bracket seen from above](images/bracket.scad){view=top width=40%}

      ```{.openscad .draw view=iso caption="A block with a boss" width=40%}
      cube([20, 10, 5]);
      translate([2, 1, 5]) cube([6, 4, 8]);
      ```
  - name: model
    kind: source
    language: openscad
    save-as: images/bracket.scad
    description: The model that the document draws.
    content: |
      cube([30, 12, 4]);
      translate([3, 3, 4]) cylinder(h = 6, r = 3, $fn = 24);
---
PrintMark draws every kind of file that CanvasNet draws, so a document can show a page of a
specification, a slide, a Visio drawing, or a 3D model as a figure: `![Caption](spec.pdf#page=2)`.
The document [[#document]] draws the model [[#model]] three ways.

| File | What it shows | Fragment parameters | Written as |
| ---- | ------------- | ------------------- | ---------- |
| `.pdf` | a page | `page=N` | pixels |
| `.pptx` | a slide | `slide=N` | pixels |
| `.vsdx`, `.vsdm` | a page of a Visio drawing | `page=N` | pixels |
| `.scad` | an OpenSCAD model | `view=`, `azimuth=`, `elevation=`, `projection=` | pixels |
| `.mml` | an equation | `display=inline` or `block` | vectors |
| `.mmd`, `.puml`, `.vl.json`, `.svg` | a diagram, a chart, a drawing | `theme=`, `param.NAME=` | vectors |
| PNG, JPEG, GIF, BMP, TIFF, JPEG 2000 | a picture | none | pixels |

## The fragment and the attributes

The address ends in a fragment after the first `#`: `report.pdf#page=2`, `part.scad#view=top&azimuth=30`. The same
parameters may follow the image in braces: `![Page](report.pdf){page=2}`, where `define-NAME=` sets a model variable
and `param-NAME=` a chart parameter. Written both ways, the fragment wins. The file is looked for without the fragment,
so a `#` in a file name is written `%23`. A page, slide, or view that does not exist, and a value that cannot be used,
is `PM0025`; a parameter that the kind does not use is `PM0044` and is ignored. `scale=`, `size=`, `background=`, and
`theme=` work for every kind that uses them, see [[markdown/figures/options]].

## Models in a fence

A fence with the class `draw` is drawn: ```` ```{.openscad .draw view=top} ````, or `openscad draw` in the plain
form. Without it the block stays highlighted code. The attributes `caption=`, `alt=`, `width=`, and `height=`
work as for other diagrams.

## Equations in a fence

A fence with the language `mathml` (or `mml`) draws its MathML as an equation figure, like `![Caption](x.mml)`:
```` ```{.mathml caption="An equation" width=50%} ````, with `display=block` if wanted. Without `alt=` the text
is the caption, or "MathML equation". MathML that cannot be drawn is shown as code with `PM0026`.

## Vector or pixels

A page, a slide, a Visio page, a model, and a raster file are pixels by nature, so nothing is lost and no `PM0038` is
reported. They are drawn at the resolution of the figure style for the size they are placed at, within the
limit of {{maxVectorPixels}} pixels. Equations, diagrams, and SVG are vectors, see [[markdown/figures]].

## Files that a drawing links

An SVG may link files: `<image href="spec.pdf#page=2"/>`. They are read through the content resolver (a file
scope, or what the host provides) from the folder of the SVG, so a scope that confines file access refuses
one outside its roots (`PM0024`, drawn without it), see [[files]]. The linked files become images inside one
vector drawing whose text stays text, and nothing is reported for them. A link that is refused or missing is
`PM0024`, and the SVG is then drawn as pixels (`PM0038`).
