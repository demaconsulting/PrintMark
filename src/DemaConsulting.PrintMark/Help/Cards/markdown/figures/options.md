---
title: Picture options
summary: 'theme, scale, size, background, and parameters of a picture, and options that do nothing.'
aliases:
  - picture-options
tags:
  - authoring
  - markdown
see-also:
  - markdown/figures
  - markdown/figures/other-formats
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: options.markdown
    description: One diagram and one chart drawn with options, as attributes after the image and as a fragment.
    content: |
      # Options

      ![The flow in the dark theme](images/flow.mmd){theme=dark width=45%}

      ![The same flow at half size on a tint](images/flow.mmd){scale=0.5 background=#fff4d6}

      ![The flow in the forest theme](images/flow.mmd#theme=forest){width=45%}

      ![Bars above 4](images/bars.vl.json){param-cutoff=4 width=45%}
  - name: diagram
    kind: source
    language: text
    save-as: images/flow.mmd
    description: The Mermaid diagram that the document draws.
    content: |
      graph LR
        Draft --> Review --> Release
  - name: chart
    kind: source
    language: json
    save-as: images/bars.vl.json
    description: The Vega-Lite chart; its parameter cutoff is set by the document.
    content: |
      {
        "data": {"values": [{"name": "A", "count": 3}, {"name": "B", "count": 5}]},
        "params": [{"name": "cutoff", "value": 2}],
        "transform": [{"filter": "datum.count > cutoff"}],
        "mark": "bar",
        "encoding": {
          "x": {"field": "name", "type": "nominal"},
          "y": {"field": "count", "type": "quantitative"}
        }
      }
---
Attributes after an image or a diagram fence choose how CanvasNet draws it. The document
[[#document]] draws the diagram [[#diagram]]
and the chart [[#chart]] with them. The same names work as a fragment after the file name
(`flow.mmd#theme=dark`, `bars.vl.json#param.cutoff=4`); the fragment wins when both name an option.

| Option | Does | Kinds |
| ------ | ---- | ----- |
| `theme=NAME` | the Mermaid theme: `default`, `base`, `dark`, `forest`, `neutral` | Mermaid |
| `param-NAME=VALUE` | sets the chart parameter `NAME` (`param.NAME` in a fragment) | Vega-Lite |
| `define-NAME=VALUE` | sets a model variable | OpenSCAD |
| `display=block` or `inline` | the display mode of an equation | MathML |
| `page=N`, `slide=N`, `view=` | page, slide, or view; `azimuth=`, `elevation=`, `projection=` too | see below |
| `scale=FACTOR` | the natural size times the factor, from 0.001 to 8192 | every kind |
| `size=WxH` | the natural size in pixels; the picture is fitted into it | every kind |
| `background=COLOR` | a CSS color behind the picture, such as `#fff4d6`; `transparent` for none | every kind |
| `dpi=N` | the pixel resolution of a page, 36 to 1200; the size is unchanged | PDF, slide, Visio |

The page, slide, and view options are described in
[[markdown/figures/other-formats]]. `scale` and `size` change the
natural size, which the layout uses: a figure is placed at it unless `width=` or
`height=` is given, and a picture inside a sentence, which is as high as a line of text, keeps the size that they give.
Use one of them, not both. A vector picture stays vector. A PNG or JPEG file with only a `scale` is still used as made;
with a `size` or a `background` it is drawn again into pixels.

## Diagnostics

- `PM0044` (warning; error in strict mode): an option did nothing. An attribute that is neither PrintMark's (`width`,
  `height`, `alt`, `caption`, `#label`, `.class`) nor an option above, an option that the kind does not use (`theme`
  on a PDF page, `page=2` on a diagram), a chart parameter that the chart does not declare, a `dpi` that is not a number
  from 36 to 1200 or is on a picture that is not a PDF page, slide, or Visio page (the dpi of the figure style is
  used), or an option given twice
  with different values. The picture is still drawn; the message names the option.
- `PM0025` (warning; error in strict mode): a value that cannot be used (an unknown theme, `size` with `scale`, a color
  that is not CSS); the figure shows its alt text instead.
- `PM0014` (information): `imageClass` and `format` on a diagram fence in the Pandoc form have no meaning here.
