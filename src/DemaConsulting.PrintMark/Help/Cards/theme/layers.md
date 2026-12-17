---
title: Page layers
summary: Rectangles, images, text, rules, and watermarks on a page.
tags:
  - design
  - theme
see-also:
  - theme/page-templates
  - metadata/fields
  - theme/typography
  - signatures
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: cover.theme.yaml
    description: A cover with a colored band, a title block, and a watermark that shows only for drafts.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      styles:
        cover-title: {size: 34, bold: true, color: $accent, line-height: 1.1, text-transform: uppercase}
        cover-sub: {size: 14, color: "#4B5563", font-variant: small-caps}
      page-templates:
        cover:
          layers:
            - {id: band, kind: rect, fill: $accent, box: {left: 0, right: 0, top: 0, height: 1in}}
            - id: title
              kind: text
              box: {left: 1in, right: 1in, top: 3in, height: 2.4in}
              valign: bottom
              text:
                - {style: cover-title, text: "{title|Untitled}"}
                - {style: cover-sub, text: "{subtitle|}"}
            - {id: draft, kind: watermark, text: DRAFT, when: "{draft|}"}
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
| `signatories` | A signature block, see [[signatures]]. It writes no signature fields. |

## Boxes

A `box` has either edges (`left`, `right`, `top`, `bottom`, `inset`) or an `anchor` with `x` and `y`, not both. On
each axis it takes at most two of the edges and the size (`left`, `right`, `width`; `top`, `bottom`, `height`).
`of` is `page` (default) or `content`; `width` and `height` may not be negative. The anchors are `top-left`,
`top`, `top-right`, `left`, `center`, `right`, `bottom-left`, `bottom`, and `bottom-right`. With no box a layer
covers the page. Images are found next to the theme file, then in `resource-path`.

## Diagnostics

- `PM0019` (warning): the image is missing or cannot be read; the layer is dropped.
- `PM0022` (warning): the text does not fit its box and is clipped.
- `PM0012`: a missing or unknown `kind`, a missing `fill`, `src`, or `text`, or a bad box.
