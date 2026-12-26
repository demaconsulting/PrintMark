---
title: Figures and captions style
summary: Figure placement, numbering, and captions.
aliases:
  - captions
  - images-style
tags:
  - design
  - theme
see-also:
  - markdown/figures
  - theme/tables
  - navigation
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: figures.theme.yaml
    description: Figures at the right with the caption above, a figure label, and an italic centered small caps caption.
    content: |
      printmark-theme: 1
      styles:
        figure:
          align: right
          max-height: 3in
          caption: above
          number: true
          label: "Fig. {n} - "
          space-before: 10
          space-after: 14
          dpi: 150
          max-pixel-width: 1600
        caption:
          font: Liberation Serif
          size: 9
          color: "#3F4752"
          line-height: 1.3
          weight: regular
          bold: false
          italic: true
          space-before: 4
          space-after: 6
          align: center
          letter-spacing: 0.02em
          text-transform: none
          font-variant: small-caps
          small-caps-size: 90%
          label-bold: true
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [figures.theme.yaml]
      metadata: {title: Orchard Map}
      files: [map.markdown]
  - name: map
    kind: source
    language: markdown
    save-as: map.markdown
    description: A document with one captioned figure.
    content: |
      # Orchard Map

      ![The orchard plan](images/dot.svg){width=50%}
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
A figure is a picture, diagram, or equation on a line of its own, see [[markdown/figures]]. The
`figure` style places it, and the `caption` style styles the caption text. The theme [[#theme]] changes both;
[[#project]] applies it to [[#map]], which shows [[#picture]].

## Figure

- `align`: `left`, `center` (default), or `right`, for a picture narrower than the content.
- `max-height`: the tallest a picture may be, a length (`3in`, `150mm`) or a percentage of the content height up to
  100%; default 80%.
- `caption`: `above` or `below` (default); `number`: `true` (default) numbers the captions; `label`: the text before
  the caption, default `Figure {n}: `.
- `space-before` and `space-after`: 0 to 1000 points; default 8 and 12.
- `dpi` (36 to 1200, default 300): the resolution of a picture that is drawn as pixels, at the size it is placed at. A
  PDF page, slide, or Visio page can set its own with `dpi=` after the picture ([[markdown/figures/options]]).
- `max-pixel-width` (64 to 8192, default 3600): the most pixels across for such a picture, which is also limited to 8192
  pixels on a side and {{maxVectorPixels}} in all; a note (`PM0026`, information) tells when a limit lowers the
  resolution.

Diagrams and SVG pictures are vector graphics when they can be, so these two keys do not change them. They
apply only to a picture that falls back to pixels (`PM0038`, warning), see [[markdown/figures]]; a PNG or
JPEG is used as made.

## Caption

`caption` takes the block keys of [[theme/typography]] without `start`, `keep-with-next`, and
`keep-space-at-top`: `font`, `size`, `color`, `line-height`, `weight`, `bold`, `italic`, `space-before`,
`space-after`, `align`, `letter-spacing`, `text-transform`, `font-variant`, and `small-caps-size`.
It adds `label-bold` (`true` by default), which makes the
label bold. The captions of tables use the same style; the position and label of a table are keys of its own
style, see [[theme/tables]]. Captioned figures are listed by a `list-of-figures` part, see [[navigation]].

## Diagnostics

`PM0012`: an `align` of `justify`, a `max-height` that is not positive, a `dpi` or `max-pixel-width` out of range.
