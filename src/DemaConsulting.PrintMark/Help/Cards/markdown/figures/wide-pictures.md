---
title: Wide and tall pictures
summary: A picture is judged by the size it is placed at, so a very wide SVG is drawn, never dropped.
aliases:
  - wide-svg
tags:
  - authoring
  - markdown
see-also:
  - markdown/figures
  - theme/figures
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: wide.markdown
    description: The same very wide picture with no width, with a width in pixels, and at the full width.
    content: |
      # Wide

      ![The whole design](images/wide.svg)

      ![The whole design](images/wide.svg){width=600px}

      ![The whole design](images/wide.svg){width=100%}
  - name: picture
    kind: source
    language: xml
    save-as: images/wide.svg
    description: A drawing 12000 units wide, with a marker on its line and a label on a flat background.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="12000" height="600" viewBox="0 0 12000 600">
        <defs>
          <marker id="m" markerWidth="10" markerHeight="7" refX="10" refY="3.5" orient="auto">
            <polyline points="0 0, 10 3.5, 0 7" fill="none" stroke="#000"/>
          </marker>
          <filter id="bg" x="0" y="0" width="1" height="1">
            <feFlood flood-color="#ffc"/><feComposite in="SourceGraphic" operator="over"/>
          </filter>
        </defs>
        <rect x="10" y="10" width="11980" height="580" fill="#fff" stroke="#036"/>
        <line x1="100" y1="300" x2="11000" y2="300" stroke="#000" marker-end="url(#m)"/>
        <text x="6000" y="280" text-anchor="middle" font-size="40" filter="url(#bg)">Wide</text>
      </svg>
---
Diagram tools write SVG files that are tens of thousands of units wide. Such a picture is judged by the size
it has on the page, never by its natural size, so it is not dropped for being large.
The document [[#document]] places the picture [[#picture]] three ways; each is scaled to
the width asked for, or to the width of the page, with its proportions kept.

## How it is drawn

A picture that can be drawn exactly is a vector drawing, whatever its size. One that cannot (`PM0038`) is drawn as
pixels once, at the placed width times the `dpi` of the figure style, and never at its natural size. The pixels are also
limited by `max-pixel-width`, by 8192 pixels on a side (a very tall picture too), and by {{maxVectorPixels}} pixels in
all, see [[theme/figures]]. A picture of extreme proportions, for example 1 unit across and 10000 high, is drawn
one pixel across and 8192 high (a very flat one is one pixel high), never dropped for its shape. When a limit lowers
the resolution, a note (`PM0026`, information) says so; it never fails a strict build.

## Diagnostics

Only a picture that declares more than 8000000 units on a side is refused (`PM0025`); correct its `width`, `height`,
or `viewBox`. A smaller width does not help, because the picture is placed at the width you ask for. Each figure that
fails is reported with its own file and line, so three figures that fail alike are three diagnostics.
