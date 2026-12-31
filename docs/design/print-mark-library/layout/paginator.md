### Paginator

![Layout Structure](LayoutView.svg)

The Paginator unit places the rows of the parts of a document on pages and adds the page furniture. Its source file is
`Layout/Paginator.cs`, which also holds the two small types of its interface (`PartInput` and `LayoutOptions`). It is
the entry point of the Layout subsystem.

#### Purpose

All decisions about where pages end are made here: how much room a page has, which rows may be separated, where a part
starts, which page template a page has, how pages are numbered, what repeats on every page, and where each box lies on
the page. The unit combines the rows of the block layouter with the page templates of the theme into the `PageLayout`
that the renderer draws.

#### Data Model

The unit is a static partial class with no state (`Paginator.cs`, and `Paginator.Notes.cs` for the footnotes). Its
inputs are:

- **`PartInput`** (record): one part of a document: its identifier and index, the name of its page template (null for
  the default of the theme), whether it must start a new page, and its content (a `Document`). Further properties give
  its kind (content, cover, back cover, or a generated part such as a table of contents or a list of figures or tables),
  the template of its first page, where it starts (any page, the next page, a right-hand page, or a left-hand page), the
  name of its numbering run and whether the run restarts at the part, the title and depth of a generated part, whether
  its headings take section numbers, whether its headings are listed in the generated table of contents (`InToc`, true
  by default), its static fields, and for a signatories part the groups, anchors, and
  signature-field settings.
- **`LayoutOptions`** (record): the numbering runs by name (style, start number, blank-page policy, and prefix), the
  side of the first physical page, whether page labels are written, the images that layers draw, and the number of
  passes after which the page numbers of a generated part are given up as unstable (5 by default), and the place of the
  metadata source of the document itself (`MetadataPlace`: file and line), which every `FieldContext` of the layout
  carries (with the `TemplateOrigins` of the theme) so that a report of a missing field in the page furniture, a page
  layer, or a signatory block is located at the metadata and names the theme template. `LayoutOptions.Default` is one
  arabic run `main` whose first page is a right-hand page, with no page labels. The rule for page labels is one rule:
  every page is numbered in its run (a document without runs is one arabic run in which a cover counts as page 1), and
  the ranges of PDF page labels are written from those runs exactly when the options ask for labels (a project with page
  runs does); otherwise no labels are written and the viewer shows the physical order.

Internally an `Entry` is one row with its part, the template of the page it would start, whether it forces a break, and
the side it must start on; a `PartPlan` is one part with the templates, content width, and rows that pass 1 decided; a
`PageBuild` is one physical page while the layout is resolved (its rows, template, part, role, run, whether it restarts
the run or is blank, whether it takes a number, its number, and the stretch of the run since the last restart, and the
stretches of footnotes at its bottom); a `NotePiece` is a whole note, or some of its rows (first rows, or the rows that
carried over); a `NotePlan` is the notes of a page while it fills (the stretches, the carry, and the height of the
strip). The
widow and orphan limits come from the theme. The unit defines the tolerance for deciding that a row still fits (0.001
points) and the tolerance for comparing the content widths of two templates (0.01 points). Its result is the
`PageLayout` of the *PageLayout Design*: pages of placed items with their identity and geometry, the label ranges, the
outline, and the diagnostics.

#### Key Methods

##### Paginator.Paginate(document, theme, fonts, title)

A convenience for one document: makes one content part from the document and a metadata map with the title, and calls
the form below. Preconditions: no argument is null (`title` may be empty).

##### Paginator.Paginate(parts, theme, fonts, metadata, strict, options)

`Paginate` creates the `BlockLayouter` and runs `PaginateRun` (the work described below, one layout of the whole
document), repeating it while the layouter says `NeedsAnotherRun` (see *Repeated runs for cross-references*). The
layout works in two passes. **Pass 1** (flow) chooses the page template of each part,
asks the layouter for the rows of each part, joins the parts into one stream of rows, and fills pages top to bottom,
recording which heading starts on which page. **Pass 2** (resolve) gives every page its identity, computes the late
fields from what pass 1 recorded, places the rows, and paints the furniture and the layers. Pass 1 never reads a late
field, so there is no cycle. Preconditions: no argument but `strict` and `options` is null. Postconditions: at least one
page, every row placed exactly once in order, and a result that depends on the arguments only.

##### Choosing the page template

A part uses the template it names; a part that names none uses the template that the theme names for its kind (content,
cover, back cover, or table of contents; the template `default` when that one does not exist). A name that the theme
does not define is reported as `PM0023` (Error, naming the templates that exist) and the default is used. A cover with
no template of its own gets a copy of the default without header and footer. The first-page template of a part is chosen
the same way; when its content width differs from that of the template of the part by more than the tolerance the
difference is reported as `PM0021` (Error), because the rows of one part are laid out once, at one width. A theme
without page templates (the shape of a theme from before page templates) is laid out through a template made from its
page setup and its furniture, so there is one code path.

##### Pass 1: flow

Each content or cover part is laid out once, so that section numbers and caption numbers run once; a cover is one empty
row of its template. The rows of a generated part (table of contents, list of figures, list of tables) depend on the
page labels of the headings and captions they list, so they are laid out in the settling loop (see below). The entries
of all parts are then built: the first row of a part forces a page break when the part asks to start on a new page or on
a given side, when it has a first-page template, when it is a cover or follows one, when it is the first of a run of
generated parts, when a generated part follows a part of another kind, or when its template differs from that of the
part before; consecutive generated parts share a page unless one asks for a new page. A row forces a break when the
style of its heading says to start a new page or side. The start rule of a part and that of a heading style on its first
row are one rule, so a part and its first heading cause one break and at most one blank page. The destinations that a
generated part can list (`NavMark`s of the rows, in document order) are collected from the rows of all parts that were
laid out, except that the heading marks of a part whose `InToc` is false (`toc: false`) are left out, and so are the
headings that the author marked as unlisted (`NavMark.Listed` false, `{.unlisted}`); its figures and
tables are still listed, and its rows, destinations, and entries of the outline are not changed.

The rows are then split over pages. A page starts with its first row (always placed, even if it is taller than the
content area, so that layout progresses) and takes the following rows while `used + gap + height` fits and no row forces
a break. A page that continues a table starts with the repeated header rows of the table (decoration copies), which take
their room first; the row that continues the table then stands below them with its own space above (the space above the
first row of a page is dropped only when no header is carried), and `used` counts that space. The space above the first
row of a page is `FlowRow.TopSpace` instead when the style of its block keeps it there (`keep-space-at-top`, 0
otherwise, which is the old behavior): `used` of the first row counts `TopSpace` (so a page holds the rows that the kept
space still leaves room for) where no header is carried. If rows remain, the break is chosen as the latest position, not
after the first row that does not fit, at which a break is allowed: the row before the break must not ask to stay with
the next row (headings do, and so do all rows but the last of a stacked signer block, which the block layouter writes as
a chain), and when the break lies inside a group of lines (a paragraph or a code block) at least as many lines as the
orphan setting must stay above it and as many as the widow setting must move below it (two each by default). When no
position is allowed the break is placed where the content stops fitting, so that layout always ends and no row is
dropped. A chain of rows that stay together is therefore moved whole to the next page when it does not fit the rest of
the page (a signer block, with the group heading before the first block), and is split where the content stops fitting
only when no page can hold it: a signer block, or the headings with the first block, taller than the whole content area
is placed row by row, in order, and nothing is reported, like every other chain that is taller than a page (this is the
documented overflow policy; there is no separate atomic group). A row taller than the whole content area is placed alone
at the top of a page and extends beyond the bottom of the content area; it is the only content that may leave the area.
An empty document gets one empty page, which is the first page of its first part and so has the first-page template of
that part when the part names one.

The content area of a template lies between its margins; where its header or footer (with its rule) would reach into the
margin area, the area is reduced at that edge so that content never overlaps it (`LayerPainters.ReservedHeight` gives
the reserved height). The height of a figure is limited by the smaller content height of the first template and the
template of its part.

##### Pass 1b and 1c: physical pages and numbers

A row that starts on a given side but would land on the other side of the book gets a blank page in front of it. The
blank page uses the template that `defaults.blank-template` names (a template named `blank`, or else an empty copy of
the template of the page before it, without header, footer, or layers), so a blank page carries exactly the header,
footer, and layers that the blank template defines (a theme may mark its blank pages on purpose) and no content; an
undefined blank template is reported once as
`PM0023`. The side of a physical page follows from its index and the side of the first page. Pages are numbered by run:
the first page of a run, and a page of a part that restarts the run, take the start number of the run; each further page
takes the next number; a blank page takes no number when the blank policy of its run is to skip blanks. A run that the
project does not define counts like the default arabic run.

###### Continuation pages of a signatories layer

After the page build of a page whose template has a signatories layer is added, the paginator asks
`PageLayerPainter.PlanRollover` which signers do not fit the box of each layer on that page. The identity of the page is
that of the page in the last pass (its side, part, and run are known, and so are its label, the pages of its run, the
page count, and its section), or provisional in the first pass (the label and the counts are not known). Because the
`when` condition, the title, and the row templates of a layer may read a late field, the plan is checked once the pages
are numbered: `RolloverSignature` of what was planned for each page is compared with `PlanRollover` asked with the final
identity of the page, and when any page differs the pages are laid out again with the page states of the last pass (the
same loop that settles the page labels of the contents, within the same `MaxTocPasses`), so that the plan agrees with
the paint. A plan that does not settle (a layer that shows or hides itself depending on a page number that it changes
itself), and a signatories layer on a page that is not planned (an inserted blank page), is reported as the error
`PM0032`: no signer is silently dropped. For each layer with signers left, the page template of the continuation is
chosen (the `continuation-template` of the layer, else of the `signatories` of the theme, else
`defaults.content-template`; a name that the theme does not define is reported as `PM0023` and the content template is
used) and copied by `PageLayerPainter.ForContinuation` without its signatories layers, so a continuation page never
continues again, and without the relative edges (`top: {below: id}`, `bottom: {above: id}`) of the other layers that
named one of the removed layers: such a layer is placed as if the edge was not written and nothing is reported (the
target is absent by design; an id that never existed is refused at bind time). The rest request is laid out by
`BuildSignatoryLayout` in the styles of the page of the layer at the inner width of the box of the layer on the
continuation template (see *The box of a continued layer* below), with the title (the `continuation-title` of the layer,
else the `title` followed by the continued marker; the plain `title` when nothing was drawn on the first page, as the
headings then do not continue anything), the same text as `RepeatTitle` (the plain `title` when the marker is empty,
nothing when there is no title), and the height of the content area less the vertical padding as `PageHeight`.
`BuildSignatoryLayout` lays out the repeated title as artifact rows (`SignatoryRowSet.RepeatTitle`, with the space
`RepeatTitleGap` that the title style leaves below it) and takes their height off the page height that
`ReportOversizedBlocks` measures. The rows are split into pages by the ordinary `SplitIntoPages` (so a group that spans
three pages repeats its heading and column header as artifacts), which is given the repeated title as the page lead:
every page after the first starts with it, then what the page repeats of a table, then the rows, and the first row below
the lead (the repeated heading of a group when it has one, else the first row of the page) takes exactly
`RepeatTitleGap` above it: not the larger of that and the gap that the row had in the list, which is the signer gap
between two signers and is a gap below another signer, not below the title (this changed in 0.1.9, issue #92; before,
the third and later continuation pages left the larger of the two, so the box of a layer with the title above it started
lower than on the second page). The first continuation page has no lead (its title is the first rows of `Rows`), and the
title, above the box or inside it, gives the row under it `SignatoryRowSet.TitleGap` in pass 1 before the split, so that
a group heading that follows the title (whose space above is larger) does not make that page differ either: the gap
from the bottom of the title to the top of the first row under it is the `space-after` of the title style on every
continuation page, and a title that is inside the box has the padding of the box above it and nothing between it and
that row. The lead is not a flow header, so it is on every page after the first, whether or
not the page starts inside a group, and whether the group heading is hidden (`group-headings: false`) or repeated. It
takes its room before any row of the page is placed, so no signer is dropped (the first row of a page is always placed),
and a call without a lead (the pages of the document, the part) is laid out exactly as before. The title of the first of
these pages is the tagged row of the request `Title`; the repeats are artifacts, so the structure has it once. One
`PageBuild` for each page is added straight after the page of the layer, with the role `Body`, and the part and run of
that page, without a restart. They are therefore numbered in that run by pass 1c, count in `{pages}`, in the blank page
arithmetic of later parts, in the PDF page labels (a run that continues keeps one label range), and in the destinations
of the contents and the bookmarks, while the runs of the parts that follow are not changed. Several layers on one page
add their pages one after the other, in the order of the layers. A blank page does not roll over. Pass 2 draws the
signers that fit on the page of the layer from the same plan (see *PageLayerPainter Design*). A layer whose box is
placed against another layer (`bottom: {above: id}`) is placed by the same resolution of edges in both passes, from the
same frame, fields, and fonts, so the plan and the paint give the same box; a layer that another layer is placed
against, and that reads a late field, is settled by the same comparison of what continues.

###### The box of a continued layer

The rows of a continuation page stand in the box of the layer, as the rows of its own page do (this changed in 0.1.8,
issue #90; before, they were placed as body content at the content frame). Pass 1 resolves the box of the layer with
`PageLayerPainter.ContinuationBox` against the page and the content frame of the continuation template, on the side of
the first continuation page, and takes the request `Width` from it: the box width less `padding.Left` and
`padding.Right`, so the columns of a `table` layout re-wrap exactly as on the page of the layer and the fields of a
`stacked` layout stand at the same place. `SplitIntoPages` and `PageHeight` use the content area less `padding.Top` and
`padding.Bottom` as the room of each page. Each continuation `PageBuild` carries a `ContinuationFrame` (the layer, the
`em` of its theme, and how many rows at the top are the title: the title rows of the request on the first page, the
repeated lead on the later ones). When the inner width is zero or less on the continuation template (its geometry may
differ from that of the page of the layer), the paginator reports the error `PM0032` (the signers would not be dropped,
but the author is told) and continues at the width of the content frame with no padding and no border, as before.

Pass 2 calls `PlaceContinuation` for such a page: the box is resolved again for the side of that page (so a verso page
uses the verso frame and its own x), the rows are placed at `box.X + padding.Left`, the `valign` of the template is
applied inside the room less the padding, and the border (`PageLayerPainter.ContinuationBorderOf`: the
`continuation-border` of the layer, `none` for no border, else its `border`) is added to the `under` or `over`
decoration of the page as the layer is, with its opacity, around the rows that the page carries: from the top of the
block to the last row plus `padding.Top` and `padding.Bottom`, at the box X and width. The border is made by
`PageLayerPainter.BorderShape`, as the border of the layer's own page is. The title stands inside the box as the first
rows by default; with `continuation-title-position: above` the title rows are placed first at the left edge of the box
(outside the padding and the border, laid out at the inner width), the box starts below them after the space that the
title leaves (the `GapBefore` of the first row of the box, the same on every page: `SignatoryRowSet.TitleGap` on the
first continuation page and `RepeatTitleGap` after it, both the `space-after` of the title style), and the first row of
the box stands under the top padding.
A layer with no padding, no border, and a box that is the content frame gives the same places as before. The vertical
place of the box is the content area of the continuation template, not the vertical place of the box of the layer.

##### Settling the page numbers of generated parts

The page labels that a table of contents prints depend on how many pages it takes, which shifts the content. A document
with generated parts is therefore laid out again with the labels of the previous pass until the labels that the
generated parts print are the labels the pages really have. When they have not settled after the allowed number of
passes the labels of the last pass are printed and `PM0029` (Warning) is reported; a document without generated parts is
laid out once.

##### Repeated runs for cross-references

A numbered cross-reference may name a target further down (its number is not known when the reference is laid out) and a
reference may ask for the page of its target (the pages are known only when the pages are made). `PaginateRun` ends the
references of the run (`BlockLayouter.FinishReferences`, before the diagnostics of the layouter are taken) and, once the
pages and their labels are final, gives the layouter the page label of each destination of the rows (`SetPageLabels`;
`LabelsOf` reads the navigation marks and the anchors of the rows). When the layouter then says `NeedsAnotherRun`,
`Paginate` lays the whole document out again (`Reset(keepLabels: true)`): the labels of the run before answer the
references that look ahead, and the page labels of the run before are the pages that references write. The numbers of
sections, captions, and notes cannot change between runs, because only the width of lines changes, so the result
converges; the runs are limited to the larger of `MaxTocPasses` and 3, and a result that did not settle is the pages of
the last run with `PM0029` (Warning). A document without such references is laid out once, as before; the diagnostics of
the last run are the ones returned (an unknown label is reported by every run, and the report is the same).

##### Pass 2: identity, fields, positions, furniture

For each physical page: the identity (physical index, side, part, role, run, number, and the label as printed with the
prefix of the run) is made; the range of PDF page labels is extended when the page continues the range before it (same
style and prefix, next number) and started otherwise; the current section is updated from the level-1 headings that
start on the page; the content frame is placed by the side of the page (a mirrored gutter moves it); the rows are placed
one below the other from the top of the content area, moved down by the vertical alignment of the template (`middle` or
`bottom` share the free room, which is what the rows need less the `TopSpace` of the first row and the gaps of the
others); the field context is made (the static fields of the metadata and the part, and the late fields `{page}`,
`{page.number}`, `{pages}`, `{pages.total}`, `{physical-page}`, `{section}`, `{section-number}`, and `{part}`); the
layers of the template are painted by `PageLayerPainter` (those behind the content go first in the item list, those in
front last) and the header and footer by `LayerPainters` after the content. The constants of the theme
(`theme.Constants`) are given to this field context, and to the static field context of a signatories part (the text
shown for an empty group, taken from the theme of the part), so `{theme.name}` works in the header and footer, the text
and image layers, the watermark, the condition of a layer, and the empty-group text; the metadata cannot supply them.
The headings of the page become the entries of the outline when the theme turns bookmarks on, limited by the depth the
theme sets and open down to the open depth. The layout carries the page labels only when the options ask for them.

##### Placing rows

`Paginator.PlaceRows(rows, left, top)` (also used by the painter of signatory layers) places the rows one below the
other; the space above the first row of a page is dropped, except that a row with `TopSpace` is placed that far below
the top (the top space replaces the dropped space and is not added to it, and only the first row of a page uses it). A
row with a navigation mark gets a `PlacedDestination` at its top. For each row the panels, rules, boxes, and pictures
are added first (a `RowImage` that is not in a line of text becomes a `PlacedImage` that carries the same image or
vector drawing, unchanged: the paginator does not look inside a picture) and the text lines after them, so that panels
are drawn behind text. A picture that stands in a line of text (`RowImage.Inline`, an inline image or an equation) is
placed with the text, in the order of the row; in a table row the items are placed cell by cell, and a picture belongs
to the cell that is its element or the nearest ancestor of its element (`IndexOfCell`: the formula of an equation is a
child of the cell, so the cell order does not put it first), and a picture carries the link of its text (`RowImage.Link`
becomes `PlacedImage.Link`). In a repeated table header, which is decoration, an equation is placed with no element and
no link, as the text is. A panel that joins the row above also covers the space between them, unless the row is the
first of its page. A `RowStem` (the vertical hairline of a drawn contents connector) is placed as a `PlacedRule` at its
x from the left edge of the content: when it joins the row above and is not the first row of a page it starts at the
bottom of the row above (`rowTop - gap`) and is `gap` higher than its `Bottom`, so the hairlines of the entries of a
level are continuous; at the first row of a page, where nothing is above (also when the row keeps top space), it starts
at the top of its row and is `Bottom` high. The text of a table row is placed cell by cell so that each cell is one
element of the structure. Each text line becomes a `PlacedText`: its runs are laid out from the line origin and every
space of a justified line is widened by `ExtraSpace`, so that the widths of the runs include the added space and the
runs are contiguous. The run takes the letter spacing of the style of its segment (`PlacedRun.LetterSpacing`); the width
of the segment already includes the spacing of every character, so the positions need no change. For every stretch of
runs that belong to one link a `PlacedLink` with the rectangle of that stretch is added after the text (a repeated table
header, which is decoration, gets none).

##### Footnotes

The footnote area of a page is derived data of the rows on the page. The block layouter lays each note out once, at the
full content width of its part (`FootnoteBody`: the rows of the note, the destination of its first row, and the
destination of its reference); a row holds the notes of its lines on the style of the references in them
(`FootnoteBody.Of(row)`; a repeated table header, which is decoration, has none). The paginator reserves the height of
the notes while it fills a page, and `Paginator.Notes.cs` (a partial of the class) holds the rules; no step feeds back,
because the notes of a page are taken from the rows that the page ends up with.

- **Height.** The strip of notes is the rule (`space-before`, `width`, `space-after`), the stretches of notes one after
  the other, and `gap` between two of them. A stretch is a whole note or some of its rows (the first rows of a split
  note, or the rows that carried over); its first row takes no space above it, the other rows keep theirs.
- **The first row of a page** cannot move, so its notes cannot wait. They are placed with the notes that carried over
  from the page before (which come first, in reading order) as far as they fit in `min(cap, room under the row)`, where
  the cap is `footnotes.max-height` of the height of the content area. A note that does not fit whole is split between
  rows: the page keeps as many rows as fit, at least the orphan setting when the note starts here (one row for rows that
  already carried over) and leaving at least the widow setting for the next page; when no split satisfies both, the
  whole note carries over. The rest of the note, and every note after it in the row, is the carry of the page: it goes
  to the top of the notes of the next page, and the first stretch of a note carries no label (the label is the first
  row). Because something carried over, the strip is closed: a later row of the page that has notes would stand before
  the carry, out of reading order, so no such row is placed on the page.
- **Every other row** is placed when `used + gap + height + notes` fits the content area, where `notes` is the height of
  the strip with the notes of the row added whole, and the strip stays within the cap. A row that does not fit ends the
  page, like any row; the break is then chosen as before (`ChooseBreak`), so a paragraph may leave an earlier line break
  to keep its orphan and widow lines, and the row that did not fit goes to the next page **with its reference**, where
  it is placed first (and its notes, if still too much, are split as above).
- **The notes of a page are recomputed from the rows it keeps.** While rows are added, the plan of the page after each
  row is kept; once the break is chosen, the plan after the last kept row is the plan of the page, so a row that was
  moved out takes its notes with it, and the carry is the one of the first row.
- **Termination.** The first row of a page is always placed, and the cap leaves a share of every page for text, so each
  page places at least one row or, when the entries are used up, at least one row of the notes that carried over (a page
  that holds only such rows has an empty row of the last part as its entry, and always places one row even when the cap
  is smaller than a line). A cap that no note fits in only delays the notes to those pages.
- **Placing.** In pass 2 the rows of the notes (the rule as a row of its own, then the stretches) are placed with
  `PlaceRows` at `area.Bottom - strip height`, after the rows of the body, so links, destinations, structure, and text
  extraction work as for any rows and the `Note` elements stand at the end of the page in the structure. `PlaceRows`
  adds a `PlacedDestination` for each note referenced by a row (the target of the label's link back) and for the first
  row of a note. The vertical alignment of a template moves the body above the strip, not into it.

A document without notes takes the same steps as before: no plan is made for a row without notes, the strip has no
height, and nothing is drawn.

##### Running header and footer

The painter turns the header and footer of the template into rows of up to three cells with their rules (see
*PageLayerPainter Design*). The fields are replaced, white space is folded into single spaces, the text is made showable
(through `FurnitureContext.MakeShowable`, which forwards the reports of the layouter to the diagnostics of the page),
and a text wider than its cell is shortened with an ellipsis. A line that is empty after this is omitted, and a template
without header or footer produces none. The header and footer of a template reach the painter as the template gives
them, including the offset of the rule, the inset of the row, and the alignment of a cell;
`LayerPainters.ReservedHeight` takes the offset and the content gap of the rule into account, so the content of the page
starts below a rule that was moved and keeps the stated space from it. A template that says `header: inherit` or
`footer: inherit` has been resolved by the theme binder, so a cover or contents page that opts in carries the header and
footer of its parent like any other template.

##### Cancellation and progress

`LayoutOptions.Control` (an internal `CompileControl`, `CompileControl.None` by default) carries the token and the
progress sink of the compilation, and the `BlockLayouter` is made with its token. The paginator checks the token
(`Check`) before each run of the repeated layout; reports `Layout` for each part (`Advance`, which checks, reports, and
checks again) at the start of pass 1 for that part, before any block of it is laid out; checks before each page that
the first pass splits off and before each pass that settles the physical pages; and reports `Pagination` for each page
at the start of pass 2, with the part of the page (`Page.Identity`, and for a blank page the part of the page before it)
and the page count of the run in progress. The reports and checks change nothing that is laid out, so a layout with a
control that is never cancelled is the layout without one. When the layout runs again (see *Repeated runs for
cross-references*) the `Layout` and `Pagination` reports are made again; `PageLayout.PartCount` records the number of
parts so that the later stages can report it. A cancelled layout throws `OperationCanceledException` and returns no
layout. See *Cancellation and progress* in *Compiler Design* for the order of the reports.

#### Error Handling

Null arguments raise `ArgumentNullException`. No document and theme can make the unit fail or loop: a first row that is
too tall is placed anyway (alone on its page, extending beyond the content area), when no allowed break exists the break
is forced, and the settling loop stops after a fixed number of passes. Problems found in the content or the templates
(characters that cannot be shown, unknown blocks, unknown templates, templates of unequal width, text that does not fit
a layer, pictures that cannot be found, table-of-contents numbers that do not settle) are returned as diagnostics, not
as exceptions. Repeated diagnostics are removed (`RemoveDuplicates`), and only those that are the same in everything: a
diagnostic is dropped when an earlier one has the same severity, code, message, source, and line. The furniture of every
page reports the same problem on every page (a missing image of a layer, text that does not fit its box, a missing
field), and those diagnostics have no source and no line, so they are one; the same problem of the content at two places
(three pictures that cannot be drawn for the same reason, in one file or in several) differs in its place and is
reported for each place, so that the author finds every one of them and a strict build is judged by all of them.

#### Dependencies

- **BlockLayouter**: rows and diagnostics, the rows of generated and signatory parts, and showable text for the running
  text.
- **FontLibrary**: faces for the header and footer and for measuring them.
- **PageLayout**: the result types.
- **PageNumbering**: the form of a page number in the style of its run.
- **PageLayerPainter**: the layers, header, and footer of each page.
- **PageTemplate** and **Theme** (Theming): the page templates, geometry, margins, slots, and the widow and orphan
  settings.
- **ProjectFile** (Project): the kinds of parts, where they start, the numbering runs, and the blank-page policy.
- **DocumentMetadata** (Project): the metadata that the static fields are filled from.
- **ImageLibrary** and **SignatoryModel**: the pictures of layers and the signers of a signatories part.
- **DocumentModel**: the `Document`. **Compiler**: the `Diagnostic` type and its codes.

#### Callers

The compiler stage, which calls `Paginate` once per compilation and hands the layout to the renderer.
