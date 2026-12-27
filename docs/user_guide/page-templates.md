# Page Templates and Numbering

A page template, also called a page master, describes one kind of page: its size, margins, header, footer, decoration,
and where the content flows. A theme defines as many templates as the document needs, and each part of a project picks
one by name. This chapter describes the templates, the layers that decorate a page, and how pages are numbered.

## Templates and Inheritance

The `page-templates` key of a theme is a map from the name of a template to its keys:

| Key | Meaning |
| ------------------ | ---------------------------------------------------------------------------------------- |
| `inherits` | The name of another template whose keys this one starts from; default `default` |
| `size` | `letter`, `a4`, `a5`, or a map with `width` and `height`; see below |
| `orientation` | `portrait` or `landscape` |
| `margins` | One length for all sides, or a map of `top`, `right`, `bottom`, `left`, `gutter`, `mirror` |
| `style` | The style of the text of the header and footer; default `furn` |
| `header-distance` | The distance from the top edge of the page to the header, default 36 points |
| `footer-distance` | The distance from the bottom edge of the page to the footer, default 36 points |
| `content` | `valign` of the flowing content, or `none` for a template without flowing content |
| `header`, `footer` | The running header and footer, see *Headers and Footers* |
| `background` | A page color and picture, see *Backgrounds* |
| `layers` | Rectangles, pictures, text, rules, and signature blocks, see *Layers* |
| `styles` | Styles that apply to the content of the pages of this template only |

Every template inherits the template `default` unless it names another with `inherits`, and `default` itself starts from
the built-in theme. A template merges over its parent by key, like a layer of a theme does, so a template needs to give
only what differs: the other keys, the cells of the header and footer, and the layers are inherited. Use the word `none`
to remove an inherited key: `header: none`, or `center: none` for one cell. An `inherits` that names an unknown template
is an error (`PM0023`), and templates that inherit each other in a circle are an error (`PM0020`).

The built-in theme defines the templates `default` (US Letter, one-inch margins, the title in the header and
"Page N of M" in the footer), `body` (the same), `cover` and `toc` (the same, without header and footer). A part uses
`body`, `cover`, or `toc` unless the theme's `defaults` or its own `template` key says otherwise, see *Themes*.

```yaml
page-templates:
  default:
    size: a4
    margins: {top: 25mm, bottom: 25mm, left: 25mm, right: 25mm}
  wide:
    inherits: default
    orientation: landscape
```

The `--page-size` option of the tool replaces the `size` of the template `default`, and the other templates that inherit
it follow, unless they set a `size` of their own.

## Page Size and Margins

`size` is `letter` (8.5 by 11 inches), `a4` (210 by 297 millimeters), `a5` (148 by 210 millimeters), or a map with a
`width` and a `height` that are lengths of 20 to 5000 points. `orientation: landscape` turns the longer side into the
width, and `portrait` into the height:

```yaml
size: {width: 6in, height: 9in}
```

A margin is a length: `72`, `1in`, `25mm`, or a percentage of the page. A single length, `margins: 1in`, sets all four
sides. In the map form the sides that you leave out stay at one inch, and two more keys help with bound documents:

| Key | Meaning |
| ---------- | ------------------------------------------------------------------------------------------------- |
| `gutter` | Extra space on the inside edge, for binding; it is added to the `left` margin |
| `mirror` | `true` swaps the inside and the outside on left-hand pages, so `left` is always the inside margin |

A template whose margins leave the content less than half an inch of width or height is an error. Every page of a
document may have its own size: a part that uses a landscape template makes landscape pages. The first-page template of
a part, and the template of the rest of the part, need the same content width (`PM0021`), because the text of one part
flows from one page into the next.

The figure shows where each of these keys acts on a US Letter page with the built-in values: the margins frame the
content area where the text flows, and the header and the footer stand in the margins at their own distances from the
page edge.

![The anatomy of a page: a US Letter sheet with 72-point margins on every side, a dashed content area in the middle,
a header row 36 points from the top edge with a rule below it, a footer row 36 points from the bottom edge with a rule
above it, and the key that sets each distance](page-anatomy.svg)

## Headers and Footers

The `header` and `footer` keys hold up to three cells on a row: `left`, `center`, and `right`. A row has the width of
the content, and each cell has its own alignment. The row hangs from the top edge at `header-distance`, or stands on the
bottom edge at `footer-distance`, and the content area is shortened so that it never reaches into the row or its rule.

```yaml
header:
  style: furn
  rule: {style: double, color: "#4B5563", thickness: 3pt}
  all:
    left: "{title}"
    right: {text: "{section}", style: furn}
footer:
  odd: {left: "{company}", right: "Page {page} of {pages}"}
  even: {left: "Page {page} of {pages}", right: "{company}"}
  first: none
```

| Key | Meaning |
| ----------- | ----------------------------------------------------------------------------------------------- |
| `style` | The style of the text of the cells; a cell may set its own; default is the `style` of the template |
| `rule` | The line between the row and the content, see below; `none` for no line |
| `inset` | How far the row and its rule stand in from the content width: one length, or `{left: ..., right: ...}` |
| `valign` | `top` (the default), `middle`, or `bottom`: where the cells stand when they differ in height |
| `all` | The row for every page; also written as `left`, `center`, `right` directly on the header |
| `odd` | The row for right-hand pages, merged over `all` |
| `even` | The row for left-hand pages, merged over `all` |
| `first` | The row for the first page of each part, merged over `all`; `none` leaves the row out of those pages |

A row that is given for `odd` or `even` merges over `all`, so one cell can change without repeating the others. This
merging also reaches into the template that is inherited and into the built-in theme, whose footer has a center cell
`Page {page} of {pages}`. To remove a cell that a lower layer defines, write `center: none`. A page is right-hand when
its position in the file is odd, unless the project sets `layout: {first-page-side: verso}`. Without `odd` and `even`,
the row of `all` is used on every page. `first: none` leaves out the row of the first page of a part, and its rule with
it; the room that the row would take stays free, so the content starts at the same place as on the other pages.

The figure takes a header apart. It has three cells (the left one with two lines), the row stands on its bottom edge
(`valign: bottom`), and a rule below the row stands at an `offset` from it and leaves a `content-gap` before the text:

```yaml
header:
  valign: bottom
  rule: {style: single, color: "#2F6B3A", thickness: 1.5pt, offset: 5pt, content-gap: 12pt}
  all:
    left: ["Orchard Lane Press", "Planting notes"]
    center: "Draft"
    right: "Page {page} of {pages}"
```

![A header drawn by PrintMark and marked with the keys that make it: the three cells left, center, and right, the
bottom edge of the row where the short cells stand, and the distances of the rule above and below
it](header-anatomy.png)

A cell is a text, a list of texts for several lines, or a map:

| Key | Meaning |
| ----------- | ------------------------------------------------------------------------------------------------ |
| `text` | The text, or a list of lines; fields are filled in, see *Metadata and Fields* |
| `style` | The text style of this cell |
| `box` | A box around the cell: `background`, `padding`, `min-width`, `width`, `height`, `radius` |
| `rule` | A line under the text of this cell, with the keys of the rule of a row |
| `valign` | `top`, `middle`, or `bottom`: where this cell stands in the height of the row |
| `align` | `left`, `center`, or `right`: how the lines of this cell line up inside the width of the cell |

A line whose fields all expand to nothing is dropped, and the text is kept on one line: a cell that is too wide is cut
with an ellipsis. A cell with a `box` is how a page number gets a badge:

```yaml
right: {text: "{page}", style: badge, box: {background: "#16294D", padding: [4pt, 8pt], min-width: 30pt}}
```

### Character Styles in Cells

A piece of a line can have a character style of its own: write the piece in square brackets and follow it directly
with a class in braces, and define the class under `styles.spans`, see *Themes*:

```yaml
header:
  all:
    left: "[Document: ]{.label}{docnumber}"
    right: "[Page ]{.label}[{page}]{.number}"
```

The fields of every piece are filled in after the pieces are cut apart, so a piece may hold fields (`[{page}]` above),
and the value of a field can never write a span. The line is still one line: the pieces follow each other, the width of
the line is the sum of their widths, the cell aligns, shortens, and shares the width of the row by that width, white
space is folded across the pieces (a leading or trailing space of the line is dropped, a run of spaces is one space),
and a line that is too wide is cut from its end with an ellipsis that takes the style of the last piece that is kept. A
piece with a panel (`background`) draws it behind its text. The height of the line and the baseline are those of the
style of the cell, so a class that sets a much larger size needs a taller cell. Brackets without braces after them are
written as they are, and a class that the theme does not define is an error (`PM0012`) at the line of the text, because
a header or footer cell reads the classes of its page template (the classes of the theme and those that the template
adds under its own `styles`).

The `rule` has these keys:

| Key | Meaning |
| ------------- | --------------------------------------------------------------------------------------------- |
| `style` | `single` (the default), `double`, or `none` |
| `color` | The color of the line; gray by default |
| `thickness` | The thickness, 0.1 to 50 points; the default is 0.75 for a single line and 3 for a double one |
| `gap` | The gap between the two lines of a double rule; it is at most 80% of the thickness |
| `offset` | The distance from the row to the rule, 0 to 200 points; the default is 3 (a cell rule: 2) |
| `content-gap` | The space between the rule of a header or footer and the body, 0 to 200 points; the default is 3 |

### Rule Distance and Row Width

By default the rule stands 3 points from its row (the bottom of a header row, the top of a footer row) and, like the
row, is as wide as the content. Two keys change that. `rule: {offset: 10pt}` moves the rule to 10 points from the row;
the room that the header or footer takes grows or shrinks with it, so the content never meets the rule. The 3 points on
the content side of the rule stay unless `content-gap` changes them. On the rule of a cell, `offset` replaces the 2
points between the cell and its rule. `inset` on the `header` or `footer` sets the row and its rule in from the content
width by one length for both sides, or `{left: 6pt, right: 6pt}` for each side; a negative value reaches beyond the body
text, for example `left: -6pt` lets a banner start 6 points left of the text. The cells share the width that is left,
and the content does not move. The header and the footer have an inset each. An `offset` and an `inset` take absolute
units (`pt`, `mm`, `cm`, `in`), an offset is from 0 to 200 points and an inset from -200 to 200 points; a percentage,
`em`, or a value out of range is an error (`PM0012`).

```yaml
header:
  rule: {color: "#2F6B3A", thickness: 1pt, offset: 8pt}
  inset: {left: -8pt, right: 12pt}
  all:
    left: {text: ["Orchard Lane", "Planting notes"], align: right}
    right: "Page {page}"
```

`align` on a cell lines up each of its lines inside the width the cell is given: the cell is as wide as its longest line
(or its `box` width), so `align: right` on a two-line cell makes the short line end where the long one does. A cell that
says nothing lines up by its position (the left cell on the left, the center cell centered, the right cell on the
right, a cell with a `box` centered in its padding). `justify` is not allowed.

`content-gap` is the space between the rule and the body on the content side of the rule: below the rule of a header and
above the rule of a footer. It is 3 points when it is not written; `rule: {content-gap: 0}` lets the body start at the
rule and `rule: {content-gap: 12pt}` leaves 12 points. The room that the header or footer takes grows or shrinks with
it, the rule itself does not move, and the key has no effect when the header or footer has no rule. It takes an absolute
unit from 0 to 200 points (`PM0012` otherwise) and belongs to the rule of a header or footer: the rule of a cell and the
rule of a `kind: rule` layer do not have it (an unknown key, `PM0013`). A key that is not written leaves the 3 points
(the gap that a lower theme layer or the template it inherits wrote stays when the key is not written again), a value of
`0` is a gap of zero, and a wrong value is reported with its file and line and is not used: the 3 points apply, also
over a gap of a lower layer or of the inherited template, because the layers are merged key by key before the values are
read.

```yaml
footer:
  rule: {color: "#2F6B3A", thickness: 1pt, content-gap: 10pt}
  all:
    right: "Page {page}"
```

### Vertical Alignment of Cells

The cells of a row may differ in height: a cell of two lines is taller than a cell of one. The height of the row is that
of the tallest cell, and `valign` says where each of the others stands in it: `top` (the default) at the top of the
row, `middle` centered, or `bottom` at the foot. The box, the text, and the rule of a cell move together. A footer
stands on the bottom edge of the page, so `bottom` puts the last line of every cell on the same bottom line. The
row, its rule, and the room that it takes do not change, and neither does the tagging of the PDF file: the cells stay
artifacts, as before.

```yaml
footer:
  all:
    left: ["Confidential", "Template: OI-TPL-2207 Rev D"]
    right: "Page {page} of {pages}"
    valign: bottom
```

The page number now stands on the second line, level with the template identity. `valign` may be written in a cell
(`right: {text: "Page {page} of {pages}", valign: bottom}`), in a row (`all`, `odd`, `even`, or `first`), or on the
`header` or `footer` itself as a shorthand for the base row. The most specific wins: a cell, then the row (`first`,
`odd`, or `even` merged over `all`), then `all`, then the `valign` of the `header` or `footer`, then `top`. A `valign`
on the `footer` itself belongs to the base that `all` merges over, so `all: none` takes it away with the rest of the
row; write the `valign` in `odd` and `even` then. A value other than the three is an error (`PM0012`).

The figure shows one header, with a cell of two lines on the left (right-aligned with `align: right`), a short cell in
the middle, and a page number on the right, for each of the three values of `valign`. Only the two short cells move.

![The same header drawn three times: the short cells stand at the top of the row, in the middle of it, and on the last
line of the row, level with the second line of the left cell](gallery-hf-valign.png)

## Layers

A layer is a piece of decoration on a page: a rectangle, a picture, text, a line, a watermark, or a block of signatures.
Layers are listed in `layers`, and are painted in order, those with `z: under` (the default) before the content of the
page and those with `z: over` after it.

```yaml
layers:
  - {id: band, kind: rect, fill: "#1D3557", box: {left: 0, right: 0, top: 0, height: 1in}}
  - id: logo
    kind: image
    src: images/logo.png
    fit: contain
    box: {right: 0.5in, top: 0.3in, width: 1.1in, height: 0.45in}
  - {id: draft, kind: watermark, text: DRAFT, when: "{draft}"}
```

The watermark is drawn only when the metadata has a non-empty `draft` value, because of its `when`. A logo is an image
layer, and a layer on `default` shows on every page that inherits it.

The figure shows the order in which a page is painted. The background goes first, then the layers with `z: under`, then
the text of the page (the content, the header, and the footer), and last the layers with `z: over`, so a watermark with
`z: over` stands in front of the text, and a band with the default `z` stands behind it:

![The four things that a page is painted from, as four sheets stacked from the bottom to the top: the background, the
layers under the text, the text, and the layers over the text with a watermark](layers-anatomy.svg)

Every layer has these keys:

| Key | Meaning |
| ----------- | ----------------------------------------------------------------------------------------------- |
| `id` | A name; a layer of a theme or template with the same `id` merges over a lower one |
| `kind` | `rect`, `image`, `text`, `rule`, `watermark`, or `signatories`; required |
| `box` | Where the layer is, see below |
| `z` | `under` (the default) or `over` |
| `on` | `all` (the default), `recto`, or `verso` for the side of the page |
| `when` | A field text; the layer is drawn only when it expands to something |
| `enabled` | `false` switches the layer off, which is how a lower layer is removed |
| `opacity` | From 0 (invisible) to 1 (opaque); 0.15 for a watermark |

A layer without an `id` cannot be changed by another theme. The keys of each kind are:

| Kind | Keys |
| ------------- | ------------------------------------------------------------------------------------------------ |
| `rect` | `fill` and `stroke` (`{color, width}`), at least one of them; `radius` for rounded corners |
| `image` | `src`, `fit` (`cover`, `contain`, or `stretch`), `focus` (`{x, y}` percentages), `rotate` |
| `text` | `text`, `style`, `align`, `valign`, `gap`, `background`, `padding`, `rotate`, `artifact`, `radius` |
| `rule` | `style`, `color`, `thickness`, `gap` (as a header rule, but no `offset`: the `box` places the layer) |
| `watermark` | The keys of `image` or of `text`; a text watermark is turned 45 degrees and is an artifact |
| `signatories` | `groups`, `columns`, `title`, `title-style`, `anchors`, `padding`, `border`, `layout`, `rows` |

### Boxes

A `box` places a layer relative to the page, or relative to the content frame with `of: content`. It is either edges or
an anchor:

```yaml
box: {left: 1in, right: 1in, top: 3in, height: 2.5in}       # edges
box: {of: content, anchor: top, y: 1.1in, width: 100%}      # an anchor with offsets
box: {inset: 0}                                             # the whole page
```

| Key | Meaning |
| -------------------------- | ------------------------------------------------------------------------------------- |
| `of` | `page` (the default) or `content` |
| `left`, `right`, `top`, `bottom` | The distance of an edge from the same edge of the reference; may be negative |
| `width`, `height` | The size; a box takes at most two of `left`, `right`, and `width`, and the same for the vertical |
| `inset` | One length, two (vertical, horizontal), or four (top, right, bottom, left) for the edges not given |
| `anchor` | One of `top-left`, `top`, `top-right`, `left`, `center`, `right`, `bottom-left`, `bottom`, `bottom-right` |
| `x`, `y` | The offset from the anchor; only with `anchor` |
| `min-height`, `max-height` | The least and greatest height, not negative; the greatest wins |
| `height: auto` | With `top` and `bottom`: fits its content at the `bottom`, stops at the `top` |

A length is in points, or has a unit (`in`, `mm`, `cm`, `pt`) or is a percentage of the reference. A box with an
`anchor` may not have edges. Without a `box`, a layer fills the page, and a watermark is centered.

A `text` layer or a `signatories` layer without a `height` takes the height of its content. A `signatories` layer is
also kept in the content area: a box fixed at its `top` stops at the bottom of the content area (a behavior that
changed: it used to run to the edge of the page, over the footer), and a box fixed at its `bottom` grows upward only to
the top of the content area while its bottom stays where it is. What does not fit continues on the next page. A
`max-height` replaces the content area as the limit, and `min-height` raises the box (empty space inside the border) but
never beyond the limit.

The `top` or the `bottom` of a box can be placed against another layer of the same template by its `id`, instead of a
length: `bottom: {above: approvals, gap: 6pt}` puts the bottom of the box 6 points above the top of the layer
`approvals`, and `top: {below: title, gap: 12pt}` puts the top 12 points below the bottom of the layer `title`. The gap
is not negative and is 0 when it is not written. The edge of the other layer is where it really is on the page: a
signatories layer after it has cut its rows to what fits, a text layer at the height of its text. A layer that is not
drawn on the page, or that has nothing to show, counts as a box without height at its own anchor edge. A layer may not
be placed against itself, against an `id` that no layer of the template has (a layer that is disabled has none), or in a
circle: each is a `PM0012` error with the line of the edge. A continuation page of a signatories layer (made from the
page template named by `continuation-template`, for example the cover itself) has no signatories layer, so a layer of
that template whose `top` or `bottom` was placed against such a layer is placed on the continuation page as if that edge
was not written (at the other edge or the size of its own box, or at the top of its reference when it has no other
vertical edge), and nothing is reported: the target is absent on purpose. An `id` that no layer of the template has is
still an error. The rows that a `signatories` layer continues on those pages stand in the box of that layer, with its
padding and border (see *Signatories* in the chapter on signatories, revisions, and attachments). The cover of a
controlled document, with the approvals at the foot, a Date line right above the block that follows it, and the block
stopped below the title, is:

```yaml
layers:
  - {id: title, kind: text, box: {left: 72, right: 72, top: 150, height: 60}, text: ["{title}"]}
  - id: approvals
    kind: signatories
    box: {left: 1.25in, right: 1.25in, top: {below: title, gap: 12pt}, bottom: 66, height: auto}
    border: {color: "#333333", width: 0.75}
  - {id: date, kind: text, box: {left: 1.25in, right: 1.25in, bottom: {above: approvals, gap: 6pt}}, text: ["Date:"]}
```

### Text, Images, and Rectangles

A `text` layer holds one text or a list of entries, and each entry is a text or a map with `text`, `style`, and `align`.
Fields are filled in. The entries are stacked, with `gap` points between them, in the box. The text is wrapped to the
width of the box less its `padding` (one length, two, or four), and placed at the top, the middle, or the bottom
(`valign`). Text that does not fit the box is cut, and a warning says so (`PM0022`, an error in a strict build): there
is no automatic shrinking. The text of a layer is part of the document and is tagged as paragraphs, unless
`artifact: true` marks it as decoration that assistive technology skips. An entry may hold character styles, written
`[text]` with a class in braces after it, as in a header cell (see *Character Styles in Cells*): the pieces are wrapped
together as one paragraph, a line may hold several styles, and the layer reads the classes of its own template, which
may add to those of the theme (see *Content Placement and Scoped Styles*). A list of maps in `text` is still a list of
paragraphs; spans are how styles are mixed inside one.

```yaml
- id: title
  kind: text
  box: {left: 1in, right: 1in, top: 3in, height: 2.4in}
  valign: bottom
  text:
    - {style: cover-title, text: "{title|Untitled}"}
    - {style: cover-sub, text: "{subtitle|}"}
```

An `image` layer draws a picture of the kind PNG or JPEG. A PNG may have an alpha channel (transparency) or be
interlaced: the layer reads it the way a figure does. A picture that is missing, cannot be read or decoded, or cannot be
embedded leaves the layer out with a warning (`PM0019`), which is an error in a strict build. The file is looked for
relative to the theme file when it is written in a theme (relative to the project file when it is written in the
`overrides` of a project), then in the `resource-path`, see *Paths and File Access*, and `src` may contain a field such
as `{part.hero}`. With `fit: cover` the picture fills the box and is cropped around the `focus`, which is
`{x: 50%, y: 50%}` by default; `contain` shows the whole picture; `stretch` changes its proportions. `rotate` turns the
layer by up to 360 degrees in either direction.

A `rect` layer draws a filled or outlined rectangle, which is how a band, a stripe, or a scrim is made:

```yaml
- {id: photo, kind: image, src: images/cover.png, fit: cover, box: {inset: 0}}
- {id: scrim, kind: rect, fill: "#0B1020", opacity: 0.3, box: {inset: 0}}
```

A `watermark` is a `text` or `image` layer that is centered and 15% opaque. A text watermark is turned by 45 degrees and
is an artifact. A `signatories` layer prints signature blocks on any page, see *Signatories, Revisions, and
Attachments*.

## Backgrounds

The `background` key paints the whole page behind everything else. It is shorthand for a full-page rectangle and a
full-page image:

```yaml
background: {color: "#0F766E"}
background: {image: images/paper.jpg, fit: cover, focus: {x: 50%, y: 50%}, opacity: 0.5}
```

The keys are `color`, `image`, `fit`, `focus`, and `opacity`, and a template with a `background` of its own replaces
only the keys that it gives.

## Content Placement and Scoped Styles

The flowing content of a part sits in the frame that the margins leave. `content: {valign: middle}` centers the content
of each page in the frame vertically, and `bottom` puts it at the bottom, which suits a divider page with one heading.
`content: none` says that a template has no flowing content: its pages are made by their layers, as for a cover that is
a picture with a title, and the frame is only a reference for the boxes of the layers. The key is valid, and no warning
is given for it. It does not stop a part from flowing text into the template: Markdown content that a part places on
such a template is still laid out in the frame, so use `content: none` for templates of parts that have no content, such
as `kind: cover` and `kind: back-cover` parts. A `styles` key in a template changes the styles for the pages of that
template only, so a divider page can have white text on a dark background without changing the rest of the document:

```yaml
page-templates:
  divider:
    margins: {top: 25mm, bottom: 25mm, left: 25mm, right: 25mm}
    header: none
    footer: none
    content: {valign: middle}
    background: {color: "#0F766E"}
    styles:
      h1: {size: 40, color: "#FFFFFF", space-after: 14}
      body: {size: 14, color: "#FFFFFF"}
```

## Covers

A part with `kind: cover` is one page that is built from its template alone. Its template has no header or footer
(unless it asks for them, see *Showing the Header and Footer on a Cover*), and
its layers make the design, so a cover is only a page template with layers. The built-in `cover` template has no layers,
so a cover is a blank page until a theme gives it some. A cover with a full-page picture, a scrim,
and the title taken from the metadata:

```yaml
page-templates:
  splash:
    size: a4
    margins: 0
    content: none
    header: none
    footer: none
    layers:
      - {id: photo, kind: image, src: images/cover.png, fit: cover, box: {inset: 0}}
      - {id: scrim, kind: rect, fill: "#0B1020", opacity: 0.3, box: {inset: 0}}
      - id: title
        kind: text
        box: {left: 70, right: 70, top: 235}
        text:
          - {style: cover-title, text: "{title}"}
          - {style: cover-sub, text: "{subtitle}"}
```

By default the cover counts as page 1 of the first run. A cover that should not count, or that should have its own
numbers, joins a run of its own, see *Page Numbers*. A `back-cover` part works the same way and closes the document.
A part that follows a cover starts on a new page.

### Showing the Header and Footer on a Cover

The built-in `cover` and `toc` templates say `header: none` and `footer: none`. Because a theme merges its templates
over the built-in ones by name, a theme template named `cover` that inherits the body template keeps that `none`. A
template that wants the header and footer of the template it inherits says so with the word `inherit`:

```yaml
page-templates:
  body:
    header: {all: {left: "{title}"}}
    footer: {all: {right: "Page {page}"}}
  cover:
    inherits: body
    header: inherit
    footer: inherit
    layers:
      - {id: title, kind: text, box: {left: 72, right: 72, top: 200}, text: "{title}"}
```

`header: inherit` takes the header, and `footer: inherit` the footer, of the parent template, and the cover (or contents
page) then shows them like every other page. A template that does not say it keeps having none, so every theme written
before this key renders as it did. The word needs a parent that can supply a header or footer: on the `default`
template, on a template whose parent is not defined, or on a template whose parent has no header (or footer) of its
own or says `none` for it, it is an error (`PM0012`) at the `inherit` entry.

## Landscape, Appendices, and Choosing a Template

A part uses the template that its `template` key names, or the default of its kind. The `first-template` key names the
template of the first page of the part, which is how a chapter opens with a banner, and the rest of the part uses
`template`:

```yaml
parts:
  - {id: chapters, files: [chapters/*.md], each-file: true, template: body, first-template: opener, start: recto}
  - {id: tables, files: [wide-tables.md], template: landscape, start: next}
  - {id: appendix, files: [appendix.md], template: appendix, start: next, run: appendix}
```

A template that is named but not defined is an error (`PM0023`) that lists the names that the theme has. A part that
uses another template than the part before it starts on a new page. The parts of the kinds `signatories` and `revisions`
take a `template` like any other part, so a theme can give them templates of their own, called `signatory` and
`revision` for instance, with another header or page size.

## Blank Pages and Start Rules

A part that starts on a given side (`start: recto` or `verso`), or a heading style with such a `start`, may need a blank
page before it. PrintMark inserts one that uses the template of `defaults.blank-template`, else a template named
`blank`, else an empty page of the size of the page before it. A blank page counts in the page numbers unless its run
says `blanks: skip`.

## Page Numbers

Every page is numbered in the run that its part joins, see *Project Files* for the `page-runs` key. The field `{page}`
prints the number of the page in the style and with the prefix of its run, and `{pages}` the number of pages of the run.
A book has Roman numbers for the front matter, and its first chapter restarts at 1 in Arabic:

```yaml
page-runs:
  front: {style: lower-roman, start: 1}
  main: {style: arabic, start: 1}
parts:
  - {id: cover, kind: cover, template: book-cover, run: front}
  - {id: preface, files: [front-preface.md], template: front, run: front, start: recto, numbered: false}
  - {id: chapters, files: [chapters/*.md], each-file: true, run: main, restart: true, start: recto}
```

The cover, the blank page, and the preface are numbered i, ii, iii, and the first chapter is page 1. The PDF page
labels match what the pages print.

## Example: Mirrored Pages with a Badge

A manual that is printed on both sides, with a page number in a badge on the outer edge:

```yaml
page-templates:
  default:
    size: a4
    margins: {top: 26mm, bottom: 21mm, left: 24mm, right: 24mm, gutter: 6mm, mirror: true}
    header-distance: 11mm
    header:
      rule: none
      odd:
        left: {text: "{title} REV. {status}", style: furn-caps}
        right: {text: "{page}", style: badge-num, box: {background: "#16294D", padding: [4pt, 8pt], min-width: 30pt}}
      even:
        left: {text: "{page}", style: badge-num, box: {background: "#16294D", padding: [4pt, 8pt], min-width: 30pt}}
        right: {text: "{title} REV. {status}", style: furn-caps}
```
