---
title: SVG pictures as vectors
summary: What an SVG may use and still be vector graphics, what a filter does, and what falls back to pixels.
tags:
  - authoring
  - markdown
see-also:
  - markdown/figures
  - errors/strict
  - errors/codes
  - limits
examples:
  - name: document
    kind: source
    language: markdown
    save-as: spacing.markdown
    description: A picture with spaced text, a keyword font size, and a drop shadow, with its width and its alt text.
    content: |
      # Spaced label

      ![A label with a shadow](images/label.svg){width=60% alt="A spaced label on a card with a shadow"}
  - name: picture
    kind: source
    language: xml
    save-as: images/label.svg
    description: Letter spacing, the font size `large`, and a drop shadow on the card, which is the only part drawn as pixels.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="240" height="80" viewBox="0 0 240 80">
        <defs>
          <filter id="shadow"><feDropShadow dx="3" dy="3" stdDeviation="2"/></filter>
        </defs>
        <rect x="10" y="8" width="200" height="50" rx="8" fill="#eef" stroke="#336" filter="url(#shadow)"/>
        <text x="24" y="40" font-size="large" letter-spacing="3">SPACED LABEL</text>
      </svg>
---
An SVG picture is written into the PDF file as vector graphics (lines, shapes, and real text) whenever all
of it can be drawn exactly. The document [[#document]] shows
the picture [[#picture]]. What follows applies to
SVG files and to the SVG of diagrams. A picture that cannot be a vector drawing is drawn as pixels as a whole,
with `PM0038` (warning; error in strict mode), see [[markdown/figures]].

## What stays vector

- Style sheets (type, class, and id selectors), clip paths, `use`, linear and radial gradients, embedded PNG and JPEG
  images, and the files that an SVG links to (read through the content resolver).
- Text with `letter-spacing` and `word-spacing` (a number, `px`, `pt`, or `em`, also negative), and font sizes written
  as `initial`, a keyword (`small`, `x-large`), `larger`, `smaller`, an `em`, or a percentage. A `font-weight` (1 to
  1000, `bold`, `bolder`, or `lighter`) picks the nearest face of the family: 300 is Montserrat Light, and 501 to 599
  is the bold face of a regular and bold family (it was Regular). A weight that the family lacks is never reported
  (no `PM0052`), also in strict mode.
- Any `preserveAspectRatio`: `none`, and every alignment with `meet` or `slice`. A transform that scales the axes
  unevenly or skews stretches the strokes too, as a browser draws them.
- The natural size of the picture is the `width` and `height` of the root element when both are absolute (a number,
  `px`, `pt`, `pc`, `mm`, `cm`, or `in`) and have other proportions than the `viewBox`, as in a browser: `width="300"
  height="100" viewBox="0 0 100 100" preserveAspectRatio="none"` is 225 by 75 points with the square stretched. A
  percentage, a width alone, or the same proportions as the `viewBox` give the size of the `viewBox`; `size=` and
  `scale=` decide the size when given.

## A filter on an element

A filter on a shape, a group, text, or an image (a drop shadow, a blur) is a computation on pixels, so only that
element is drawn as pixels, clipped to the region of the filter, at four times the resolution of the drawing. The rest
of the picture stays vector. The PDF file has one image for the element, and a note (`PM0026`, information) says so;
it never fails a strict build. A filter that only puts a flat color behind a label stays vector.

## What falls back

A picture with one of these is drawn as pixels as a whole (`PM0038`): a pattern or a mask; a filter that is not
defined, a CSS filter function such as `blur(2px)`, or a filter inside a `use` or a marker; more than
{{maxFilteredElements}} elements with a filter, or one whose region would get less than one pixel for four units
(an element has at most {{maxElementPixels}} pixels); an image that is a file or a web address; a gradient on an
outline or on text; a percentage as spacing; a style sheet construct that is not a simple selector; the SVG 2 joins
`miter-clip` and `arcs`; text with a character that no bundled font has; and more than {{maxVectorOperations}} drawing
operations. The message names the reason, so the picture can be changed if the vector drawing matters.
