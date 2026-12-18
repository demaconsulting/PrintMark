---
title: Page templates
summary: Page size, margins, header distances, backgrounds, and inheritance.
tags:
  - design
  - theme
see-also:
  - theme
  - theme/header-footer
  - theme/layers
  - theme/backgrounds
  - project/parts
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: pages.theme.yaml
    description: An A4 default template, a template without a header, and a landscape template for wide tables.
    content: |
      printmark-theme: 1
      page-templates:
        default:
          size: a4
          margins: {top: 25mm, bottom: 25mm, left: 25mm, right: 25mm, gutter: 8mm, mirror: true}
          header-distance: 12mm
          footer-distance: 12mm
          style: furn
          content: {valign: top}
          styles:
            body: {size: 10.5}
          header:
            all:
              left: "{title|Untitled}"
          footer:
            all:
              center: "Page {page} of {pages}"
        opening:
          inherits: default
          header: none
        wide:
          inherits: default
          orientation: landscape
        memo:
          inherits: default
          size: {width: 148mm, height: 210mm}
        blank:
          inherits: default
          header: none
          footer: none
      defaults:
        parts: {content: default, cover: opening, back-cover: opening, toc: default}
        blank-template: blank
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project whose first page uses the opening template and whose second chapter is landscape.
    content: |
      printmark: 1
      strict: true
      theme: [pages.theme.yaml]
      metadata: {title: Test Plan}
      parts:
        - {id: plan, files: [plan.markdown], first-template: opening}
        - {id: results, files: [results.markdown], template: wide, start: recto}
  - name: plan
    kind: source
    language: markdown
    save-as: plan.markdown
    description: The first chapter.
    content: |
      # Plan

      Check each valve.
  - name: results
    kind: source
    language: markdown
    save-as: results.markdown
    description: The second chapter, on its own landscape pages.
    content: |
      # Results

      All valves passed.
---
A page template says how a page looks: its size, its margins, and what it holds above, below, and behind the text.
Parts pick a template with `template` and `first-template`, see [[project/parts]]. The theme [[#theme]]
defines four templates, and the project [[#project]] uses them for [[#plan]] and
[[#results]].

## Built-in templates

`default` is US Letter, portrait, with 72-point margins, a header that shows the title, and a footer that shows the
page and the number of pages. `body` is empty, and `cover` and `toc` have no header or footer. The theme key
`defaults` has `parts`, which names the template of each kind of part (`content`, `cover`, `back-cover`, `toc`), and
`blank-template`, the template of a page that the layout inserts to reach a recto or verso page; without it a
template named `blank` is used, else the page is empty. An unknown name is `PM0023`. The theme [[#theme]] has a
`memo` template of A5 size.

## Keys of a template

| Key | Value and default |
| --- | --- |
| `inherits` | Another template (default `default`); an unknown name is `PM0023`, a cycle `PM0020`. |
| `size` | `letter`, `a4`, `a5`, or `{width, height}` of 20 to 5000 points. Default Letter. |
| `orientation` | `portrait` or `landscape`; the sides are swapped to match. |
| `margins` | One length, or `top`, `right`, `bottom`, `left`, `gutter`, `mirror`. Default 72 points. |
| `header-distance`, `footer-distance` | 0 to 1000 points from the page edge (default 36), or a percentage. |
| `style` | The style of the running text of the header and footer (default `furn`). |
| `content` | `valign` (`top`, `middle`, `bottom`) of the text; `none` leaves no flowing text. |
| `styles` | Styles for this template only; same keys as `styles` of the theme, and they win over it. |
| `header`, `footer` | The running header and footer; `none` removes one, and `inherit` keeps the inherited one. |
| `background` | `color`, `image`, `fit`, `focus`, `opacity`, under the text; see [[theme/backgrounds]]. |
| `layers` | Rectangles, images, text, and rules on the page. |

Headers and footers are described in [[theme/header-footer]], and layers in [[theme/layers]].

## Rules and diagnostics

- Margins that leave less than 36 points for the text revert to the defaults with a `PM0012` error.
- A `first-template` must have the same text width as the `template` of its part, or it is `PM0021`. Heights and the
  top and bottom margins may differ.
- `content.columns` is `PM0017`: PrintMark has no multi-column text.
- A header or footer that reads a field without a value is `PM0015`; see [[metadata/fields]].
