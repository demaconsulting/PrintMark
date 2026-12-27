---
title: Page layers
summary: Rectangles, images, text, rules, and watermarks on a page.
tags:
  - design
  - theme
see-also:
  - theme/page-templates
  - theme/backgrounds
  - theme/signatories
  - metadata/fields
  - theme/typography
  - signatures
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: cover.theme.yaml
    description: A cover with a band, a frame, a title block, a rule, a note, and a watermark that shows only for drafts.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      styles:
        cover-title: {size: 34, bold: true, color: $accent, line-height: 1.1, text-transform: uppercase}
        cover-sub: {size: 14, color: "#4B5563", font-variant: small-caps}
      page-templates:
        cover:
          layers:
            - id: band
              kind: rect
              enabled: true
              fill: $accent
              stroke: {color: "#1F4D2B", width: 2}
              radius: 4
              box: {left: 0, right: 0, top: 0, height: 1in}
            - {id: frame, kind: rect, stroke: {color: "#9CA3AF"}, opacity: 0.8, box: {inset: [0.4in, 0.5in]}}
            - id: title
              kind: text
              box: {left: 1in, right: 1in, top: 3in, height: 2.4in}
              style: cover-title
              align: left
              valign: bottom
              gap: 6
              background: "#F6F7F9"
              padding: [6, 10]
              rotate: 0
              artifact: false
              radius: 6
              text:
                - {text: "{title|Untitled}", align: left}
                - {style: cover-sub, text: "{subtitle|}", align: right}
            - {id: line, kind: rule, style: double, color: $accent, thickness: 2, gap: 1, box: {of: content, bottom: 2in}}
            - id: byline
              kind: text
              text: Planting notes for the orchard
              box: {left: 1in, right: 1in, top: {below: title, gap: 6pt}, min-height: 0.25in, max-height: 0.5in}
            - {id: stamp, kind: text, text: Approved for planting, align: right, box: {left: 1in, right: 1in, bottom: {above: line, gap: 6pt}}}
            - id: note
              kind: text
              text: Orchard Lane Press
              z: over
              on: recto
              box: {anchor: bottom-right, x: 0.6in, y: 0.6in, width: 3in, height: 0.3in}
              align: right
            - {id: draft, kind: watermark, text: DRAFT, when: "{draft|}", z: over, opacity: 0.2}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with a cover and one chapter; the metadata `draft` turns the watermark on.
    content: |
      printmark: 1
      strict: true
      theme: [cover.theme.yaml]
      metadata: {title: Orchard Plan, subtitle: Planting notes, draft: DRAFT}
      parts:
        - {id: cover, kind: cover}
        - {id: plan, files: [plan.markdown], start: next}
  - name: plan
    kind: source
    language: markdown
    save-as: plan.markdown
    description: The chapter.
    content: |
      # Orchard Plan

      Plant the rows in spring.
---
A layer is a shape, a picture, or a text that a page template paints on the page, see [[theme/page-templates]].
The theme [[#theme]] paints a cover; [[#project]] and [[#plan]] use it.

## Order and common keys

A page template lists `layers`, each a map; layers with the same `id` merge across themes. They are painted in
the order listed: `z: under` (default) before the text, `z: over` after it. Every layer has `kind` (`rect`,
`image`, `text`, `rule`, `watermark`, `signatories`), `id`, `box`, `z`, `on` (`all`, `recto`, `verso`), `when`,
`enabled`, and `opacity` (0 to 1; default 1, and 0.15 for a watermark). A layer with `when` is drawn only when
that field text is not empty, so use `{name|}` to avoid `PM0015` for a missing value.

## Kinds

| Kind | Own keys |
| --- | --- |
| `rect` | `fill`, `stroke` (`color`, `width`), `radius`; needs a `fill` or a `stroke`. |
| `image` | `src` (required, may use fields), `fit` (`cover`, `contain`, `stretch`), `focus`, `rotate`. |
| `text` | `text` (required; text, lines, or `{text, style, align}`), `style`, `align`, `valign`, `gap`. |
| `text`, more | `padding`, `background`, `radius`, `rotate` (-360 to 360), `artifact` (not tagged for readers). |
| `rule` | `style`, `color`, `thickness`, `gap`; the box gives the place. |
| `watermark` | The keys of `image` or `text`; centered, rotated 45 degrees, `artifact` on by default. |
| `signatories` | The signers, see [[theme/signatories]]; what does not fit goes on the next page. |

## Boxes

A `box` has either edges (`left`, `right`, `top`, `bottom`, `inset`) or an `anchor` with `x` and `y`, the
offsets inward from the anchor, not both. `inset` is one length, two (vertical, horizontal), or four. On
each axis a box takes at most two of the edges and the size (`left`, `right`, `width`; `top`, `bottom`,
`height`). `of` is `page` (default) or `content`; `width` and `height` may not be negative. The anchors
are `top-left`, `top`, `top-right`, `left`, `center`, `right`, `bottom-left`, `bottom`, and
`bottom-right`. With no box a layer covers the page. Pictures are described in [[theme/backgrounds]].

`min-height` and `max-height` (not negative; `min-height` may not exceed `max-height`) bound the height of
a box of any layer, a fixed `height` included; where they disagree `max-height` wins. A `text` layer or a
`signatories` layer without a `height` takes the height of its content. A `signatories` layer without a
`height` is also limited, by the content area: a box fixed at its top stops at the bottom of the
content area, a box fixed at its bottom (`bottom`, no `top`) grows up only to the top of the content area
and never moves its bottom, and what does not fit continues on the next page. An explicit `max-height`
replaces that limit. With `top`, `bottom`, and `height: auto` the box takes the height of its content,
stays on its `bottom`, and stops at its `top`.

A `top` or a `bottom` may place the box against another layer of the same template, by its `id`, instead of
a length: a `top` map takes `below` and `gap`, a `bottom` map takes `above` and `gap`.
`bottom: {above: id, gap: 6pt}` puts the bottom of the box `gap` (default 0) above the top of
that layer and `top: {below: id, gap: 6pt}` puts the top `gap` below its bottom. The edge used is the
one the other layer actually has on that page: a `signatories` layer after it has cut its rows, a `text`
layer at the height of its text. A layer that is not drawn on the page, or has nothing to show, counts as
a box without height at its own anchor edge. Layers may not be placed against themselves, against a
layer that does not exist or is disabled, or in a circle (`PM0012`). On the continuation pages of a `signatories`
layer, a layer placed against a `signatories` layer that the page leaves out is placed as if that edge was not
written, with no report. The rows of a `signatories` layer stay in its box there (see
[[theme/signatories-details]]). Lengths that are written as a
map are for `edges` boxes only, not for an `anchor`.

## Diagnostics

- `PM0019` (warning): the image is missing or cannot be read; the layer is dropped.
- `PM0022` (warning, an error with `strict`): the text does not fit its box and is clipped.
- `PM0012`: a missing or unknown `kind`, a missing `fill`, `src`, or `text`, a bad box, or a layer that is placed
  against an unknown or disabled layer, against itself, or in a circle (the message names the layers).
