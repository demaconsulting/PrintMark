### PageLayerPainter

![Layout Structure](LayoutView.svg)

The PageLayerPainter unit turns the layers and the header and footer of a page template into decoration and running text
for one page. Its source files are `Layout/PageLayerPainter.cs` (the layers) and `Layout/LayerPainters.cs` (the field
values of a page, and the header and footer rows with their rules).

#### Purpose

A page template describes its look as layers (rectangles, rules, images, text, watermarks, signatory blocks) and as
header and footer rows. The unit is the one place that knows how each of them is drawn, so that the paginator only
decides where a page begins and ends. Everything it makes is decoration (an artifact of the PDF file) except text and
signatory blocks that belong to the document, which are tagged content.

#### Data Model

The unit is two static classes without state, `PageLayerPainter` and `LayerPainters`, and these types of the same files:

- **`PageFieldContext`**: the field values of one page. It extends the field context of the field template with the late
  fields that only the finished flow can supply: `{page}` (the label of the page in its run), `{page.number}`, `{pages}`
  (the pages of the run), `{pages.total}` (the pages of the file), `{physical-page}`, `{section}` and `{section-number}`
  (the last level-1 heading that starts on or before the page), and `{part}` (the identifier of the part).
- **`FurnitureContext`**: what the painters need besides the page: the theme, the fonts, the block layouter (which makes
  text showable and lays out signatory rows), the list that receives diagnostics (the caller removes duplicates), and
  the images that layers draw. Its `MakeShowable(face, text)` is the one way furniture and layer text is made showable:
  it calls the layouter and forwards what the layouter reported about the text (characters replaced by a question
  mark, `PM0035`) to the diagnostics of the page, so that no character is replaced without a warning.
- **`CellSegment`** and **`CellLine`**: one line of a header or footer cell as its stretches in their styles, with the
  width of each and of the line (private to `LayerPainters`); with small capitals a stretch of text is several segments
  (the pieces of `SmallCaps.Split`).

`PageFieldContext` also takes the constants of the theme (an optional last constructor argument) and hands them to the
field context that it extends, so `{theme.name}` works in every text that is expanded with it: the cells of the header
and footer, the text of a text layer and of a watermark, the source of an image layer, and the condition of a layer
(which is expanded with the same context, so a constant that is set shows the layer and a constant that is not defined
with an empty default hides it).

The layers are the types of the page template: a layer has an identifier, whether it is behind or in front of the
content, the side it is on, a condition field, an opacity, and a box; rectangle, line, image, text, and signatories
layers add their own settings, and the header and footer of a template are lowered to row layers and rule layers.

#### Key Methods

##### PageLayerPainter.Paint(template, geometry, frame, side, fields, context, under, over)

Paints the layers of a page into two lists, the decoration behind the content and the decoration in front of it, each in
the order of the layers. A layer is skipped when it names a side other than the side of the page, or when its condition
field (`when`) expands to nothing. The box of a layer is resolved against the page or the content frame by `BoxMath`,
with a length in em taken against the size of the body text of the theme in force (that of the page template when it has
its own styles). Per kind:

- **Rectangle**: a `PlacedShape` with the fill, outline, outline width, corner radius, and opacity; nothing when it has
  neither fill nor outline or when its box has no area.
- **Line**: one `PlacedShape` for a single rule, two for a double rule, horizontal when the box is wider than it is
  high and vertical otherwise, centered in its box (a missing thickness is zero).
- **Image**: the source (with fields expanded) is looked up in the image library, which decodes it like the picture of a
  figure (`ImageLibrary.TryGet`), so a PNG with an alpha channel is drawn with its transparency. A picture that cannot
  be found or used (a damaged file) is reported as `PM0019` (Warning) with the reason that a figure
  would give, which names the layer and the template, and the layer is left out. Otherwise a `PlacedPicture` clips to
  the box and draws the whole picture in the rectangle that `BoxMath.FitImage` gives.
- **Text**: the paragraphs of the layer (each in its style, or the style of the template) have their fields expanded,
  change their letters as the `text-transform` of the style says, are made showable through
  `FurnitureContext.MakeShowable` (so that a replaced character is reported), split at line feeds, and broken into lines
  by `LineBreaker` at the width of the box less its padding (the run style of an entry carries the letter spacing of its
  style, so the lines are broken by the spaced width and the placed runs carry the spacing). An entry that holds spans
  (`[text]{.class}`, see `FieldTemplate.SplitSpans`) is cut into pieces before any field is expanded; each piece is
  expanded and made showable in the face of its own style (`LayerPainters.SpanRun` applies the character style of the
  class, from the theme of the page template, with `BlockLayouter.ApplySpan`), with the transform of that style, and the
  pieces go to the line breaker as items of different run styles, so one paragraph wraps as one text and a line can hold
  several runs; the line height, the baseline, and the alignment stay those of the style of the entry. The placed run
  carries its own panel color. An entry without a span is built exactly as before. The height of the box is
  the given height or the height of the text plus the padding; the text is placed from the top, middle, or bottom of the
  box by its vertical alignment, each paragraph aligned left, center, or right, with the gap of the layer between
  paragraphs. A line that begins at or below the bottom of the box is left out and the text is clipped to the box by the
  renderer; when text was left out, a line is wider than the box, or the box has no width or no height at all (the text
  would vanish without a trace), the layer is reported as `PM0022` (Warning). The text is never shrunk. The lines of a
  layer that belongs to the document carry their own paragraph element (role content); a layer marked as an artifact or
  a watermark has role decoration and no element. An optional background becomes a shape behind the text. A rotated text
  is wrapped to the diagonal of its reference when it has no width.
- **Signatories**: the signatory blocks (the groups, columns, anchors, and title that the layer selects, otherwise those
  of the theme) are laid out as rows by the block layouter at the inner width of the box and placed with the row
  placement of the paginator, as content of the document. The one place that decides which rows are drawn on the page of
  the layer is `PlanSignatories`; both `PaintSignatories` (pass 2) and `PlanRollover` (pass 1, called by the paginator
  for each page it makes) call it, so the two passes cannot disagree. The room is the inner height of the box when the
  box has a height; a box without a height is limited by `BoxMath.AutoHeightLimit`: the content frame below the top of a
  box that is fixed at its top (or has no vertical edge), the content frame above the bottom of a box that is fixed at
  its bottom (the edge itself is not moved), the space between the edges for a box with a top, a bottom, and
  `height: auto`, or its `max-height` in place of the frame. The rows that fit are kept and the others are handed on,
  except that a signer block is whole or not at all: a row that stays with the next row (the rows of one stacked signer,
  the heading of a group, the header of a table group) and a line of a paragraph that is cut in the middle are not kept
  without the row they go with. A stacked layer therefore keeps the signer blocks that fit completely (with the heading
  of its group before the first block) and draws nothing when not even the first block fits. Nothing is left out and
  nothing is reported here: `PlanRollover` returns, for every signatories layer that is shown on the page (the same `on`
  and `when` gate as `Paint`), the request that draws the signers that remain (`BlockLayouter.RestAfter`), and the
  paginator puts them on pages that follow (see *Paginator Design*). A layer with no signers left adds nothing. The box
  of a layer without a height is found after the cut, from the rows that are kept (raised to `min-height`, never beyond
  the limit), and resolved with the automatic height, so a box that is fixed at its bottom ends there however many rows
  it keeps. An optional border is drawn around that whole box, and not at all when nothing is kept. The layer hands its
  own layout (table or stacked), row templates, and empty-row templates (for a group without signers), when it has them,
  to the block layouter in the request, so that a
  cover can stack its signers while the part stays a table (or the reverse); the signer numbers, the anchors, and the
  signature fields are those of the part. A layer whose box has signers but no inner width (a zero width, or padding as
  wide as the box) has no plan: `PlanSignatories` adds one `PM0032` Error (any mode; the layer and the template are
  named), because the signers cannot be placed and would be left out without a word; a layer without signers has none.
  A box that is lower than one signer keeps no row, and `PlanRollover` hands on every signer.

##### Layer-relative edges (`PageLayerPainter.Edges.cs`)

The `top` of an edge box may be placed `below` another layer of the template and its `bottom` `above` one (`LayerEdge`:
the id and a gap). `Paint` and `PlanRollover` both call `ResolveEdges` first, with the same arguments, so that the plan
of the signers that continue and the painting of the page place the layers alike. A template without such an edge is
returned unchanged. Otherwise an `EdgeResolver` visits the layers in the order of the template, and before a layer it
visits (depth first) the layer that it is placed against; a layer that is visited again while it is being resolved is a
circle. The actual rectangle of a visited layer is measured, with its own edges resolved: a signatories layer is the box
of its plan (`PlanSignatories`, after the cut), a text layer the box of `MeasureText` (the height of its text), a line
or any other layer its resolved box, and a layer that is not drawn on the page (`on`, `when`) or has nothing to show a
box without height at its anchor edge (the bottom edge for a box fixed at its bottom, the top edge otherwise). The
measuring runs on a scratch copy of the context, so that its problems are not reported twice; the layer reports them
when it is painted or planned itself. The edge becomes a distance in points from the reference of the dependent box (the
edge of the other layer plus or minus the gap, less the edge of the reference), and the layer is replaced by a copy with
that distance and no `LayerEdge`. A signatories rollover keeps the original layer, so the paginator compares what
continues. An unknown id, a layer placed against itself, and a circle (which the binder already refuses in a theme file)
are reported as `PM0012` (Error) and the edge is left out. The result is deterministic: the order is that of the
template and ids are compared by ordinal comparison. `ForContinuation` makes the template of the continuation pages of a
signatories layer from the chosen one: it removes the signatories layers (a continuation page never rolls over again)
and clears every `LayerEdge` of the other layers that names a removed layer, so that the edge resolves as if it was not
written (the edge of the box itself; a box with no other vertical edge stands at the top of its reference) and the
absence is not an unknown id, which is reported at bind time. Nothing is reported for it.

`ContinuationBox(layer, continuation, side, em)` resolves the box of a signatories layer on a continuation page: the
same `BoxMath.Resolve` as the layer's own page, against the page and the content frame of the continuation template on
the given side (the original layer is used, so a relative edge only moves the box vertically and does not change its x
or width). `ContinuationBorderOf(layer)` is the border of such a page: the `continuation-border` of the layer when it
has one (none when its color is unset), else the `border`; no color or a width of zero is no border. `BorderShape` makes
the stroked shape of a layer border and is used by `PaintSignatories` and by the paginator for the continuation pages,
so the two borders are made one way. The placement of the continued rows is the paginator's (see *Paginator Design*).

##### LayerPainters.Lower(template, side, role) and LayerPainters.Paint(layers, template, frame, fields, context)

`Lower` turns the header and the footer of a template into layers for one page: a row layer for the row that the side
and role of the page select (the first-page, right-hand, or left-hand row) and a rule layer for the rule, header first,
then footer. `Paint` paints them in that order. A first page of a part whose slot is `first: none`
(`SlotSet.SuppressFirst`) gets neither the row nor the rule of that slot (the rule belongs to the row); the height that
the slot reserves stays, so the content starts at the same place on every page of the template. A row has up to three
cells (left, center, right) of one or more lines. For each line the fields are expanded, white space is folded to single
spaces so that the line stays on one line, the letters change as the `text-transform` of the style of the cell says (the
fields are expanded first, so the text that is shown is what changes), the text is made showable through
`FurnitureContext.MakeShowable`, and a line that is empty is dropped. The row spans the content width of the page frame
(a mirrored gutter moves it), hangs from the top edge at the header distance or stands on the bottom edge at the footer
distance, and is as high as its highest cell. Each cell is a block made of its box, its lines of text, and its rule; the
free height of a cell is the row height less the height of its block (the lines at the line height of the cell style,
the box padding or the fixed box height, and the cell rule with its gap). The cell block moves down by nothing for
`top`, by half the free height for `middle`, and by all of it for `bottom`, where the alignment is the `valign` of the
cell, else of the row, else top: the box background, every text line, and the cell rule are placed from the same shifted
top, so the block moves as one. In a footer, which stands on the bottom edge, `bottom` therefore puts the last line of
every cell on the bottom line of the footer. Only positions change: the row height, the space that is reserved, the
widths, the clearing of the center cell, and the rule of the row are as without the alignment, and a cell without a
`valign` is placed exactly as before. The *inset* of the header or footer (`SlotSet.Inset`) narrows the content frame on
the left and right for that row and its rule (`InsetFrame`; a negative value widens it), so the width budget, the
centering of the center cell, the edges of the left and right cells, and the rule all use the narrowed frame, and the
space that is reserved at the page edge does not change. The *alignment* of a cell (`SlotCell.Align`, else the position
of the cell: left, centered, or right, and centered for a cell with a box) places each line inside the width of the
cell, or inside its padding for a boxed cell; for the default alignments this is the same arithmetic as before, so the
placed items are identical. The *offset* of the rule of a header or footer is the distance from the row to the rule (3
points when it is not written) on the row side, and the rule of a cell has its own offset under the cell (2 points when
it is not written); `ReservedHeight` and the height of a cell block include the offset, so the content never meets the
rule. The *letter spacing* of the style of a cell is added to the width of every character of its lines
(`TextMeasure.Width`): the natural width of the cell, the shortening of a text that is too long (`FitToWidth` measures
each candidate with the spacing), the alignment inside the cell, and the width of the placed line all use the spaced
width, and the placed run carries the spacing. A line of a cell that holds spans is one `CellLine` of `CellSegment`s
(the text, face, size, color, panel, and spacing of each piece): the template is cut into pieces before the fields are
expanded, each piece is expanded, white space is folded across the pieces (`CollapseAcross`: a run of white space
becomes one space that stays with the piece where it began, and the ends of the line are trimmed, as for a line of one
style), and each piece is made showable in its own face and takes the transform of its style. The width of the line is
the sum of the widths of its segments and the line is placed as one `PlacedText` with one `PlacedRun` for each segment,
so the natural width of the cell, the alignment inside the cell, and the placement use the width that is drawn. A line
that is too wide is cut from its end across the segments (`FitCellLine`) and the ellipsis takes the style of the last
segment that is kept; a line of one segment is shortened by `FitToWidth` as before. The height and the baseline of the
line stay those of the style of the cell, whatever the size of a span. When the style of the cell has small capitals
(the variant of the cell style, or of a span class that turns it on or resets it), `CellSegments` makes the segments of
a stretch of text from the pieces of `SmallCaps.Split` (see *LineBreaker Design*) instead of one segment: the capitals
at the small size and the other characters at the full size, each as wide as it is drawn, so that a cell of small
capitals is always a cell of several segments, which `FitCellLine` cuts across (the ellipsis takes the style, and so the
size, of the last segment that is kept) and the placement draws as one `PlacedRun` for each segment. A cell without the
variant makes one segment as before. A text layer builds the run style of its entry with the variant of its style
(`furn`, or the style named by the layer or the entry) and hands the items to the line breaker, which splits them as it
does for the text of a page, so the lines of a layer wrap by the widths that are drawn. A class that the theme does not
define (the binder rejects one, but a theme built in code can lose it) is reported as `PM0036`, once for each class in a
layout (`FurnitureContext.ReportUnknownSpan` hands it to the layouter, which remembers the classes it reported, the body
text included, until `Reset`), and drawn as the text around it. The styles of the cells, their span classes, and
`ReservedHeight` come from the theme of the page template (`PageTemplate.ScopedTheme`, the theme with the `styles` of
the template applied) when the template has styles of its own, else from the theme of the document, so that the size,
letter spacing, and classes that a template states are those of its header and footer (`LayerPainters.Scoped` gives both
`PaintRow` and `ReservedHeight` that theme). The cells share *one width budget*, the content width less a gap of 12
points between neighboring cells (`AllocateWidths`): when the natural widths of the cells (the width its text needs, and
for a box the padding around the text, with a minimum or a fixed width) fit the budget each cell keeps its own; when
they do not, the widest cells give way first until the widths together equal the budget, and no cell goes below the
minimum width of its box unless even the minimums do not fit (they then share the budget in proportion). The left and
right cells stand at the edges of the frame; the center cell is centered unless that would run into a neighbor, and then
moves just clear of it (`CenterClear`), which the budget always allows. A text that is wider than its cell is shortened
with an ellipsis. A cell with a box draws its background as a shape behind the text and centers the text in it, and a
cell may have a rule under its text. The row text becomes `PlacedText` with the role header or footer and no structure
element, and rules become `PlacedRule`, so that the renderer draws them as page decoration (vertical alignment keeps the
roles). The rule of the row lies on the content side of the row, a small padding away from the text of the row (or where
the row would have been when it is empty).

##### LayerPainters.ReservedHeight(slots, template, context)

The height from the page edge to the content side of the rule that a header or footer reserves, over all three rows of
the set (first, odd, and even); 0 when there is none. The paginator uses it to keep content from overlapping the
furniture. For a rule the height is the row, the offset of the rule (3 points when it states none), the thickness, and
the *content gap* of the rule (`RuleSpec.ContentGap`, 3 points when it states none, zero being a gap): the space between
the rule and the body, so a header or footer with a rule that states a gap moves the body by the difference of the gaps
and nothing else moves; `PaintRule` places the rule from the row and does not read the gap.

#### Error Handling

Nothing here fails because of a theme or a document: a layer whose picture cannot be used, or whose text does not fit,
is reported as a warning (`PM0019`, `PM0022`) and drawn as far as possible or left out; fields that expand to nothing
drop their line or layer; a box without area draws nothing. A missing field is reported by the field template. All
diagnostics are added to the list of the context, from which the paginator removes duplicates (the furniture of every
page reports the same problem). Null arguments are not checked: the paginator is the only caller and passes values it
has made.

#### Dependencies

- **PageTemplate** (Theming): the layers, slots, rules, and boxes. **Theme**: text styles and the signatory style.
- **BoxMath**: the rectangles of boxes and the fit of pictures.
- **LineBreaker**: the lines of text layers, and `SmallCaps.Split` for the segments of the cells. **FontLibrary**: faces
  and measuring.
- **BlockLayouter** and **SignatoryModel**: showable text, and the rows of signatory blocks.
- **FieldTemplate** and **DocumentMetadata**: the expansion of fields and the metadata they come from.
- **ImageLibrary**: the pictures of image layers.
- **PageLayout**: the placed items it creates. **Compiler**: the `Diagnostic` type and its codes.
- **Paginator**: the placement of rows (`PlaceRows`), which the paginator also calls (so the units call each other).

#### Callers

`Paginator`, in pass 2 of the layout, once per page.
