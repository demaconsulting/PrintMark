### BlockLayouter

![Layout Structure](LayoutView.svg)

The BlockLayouter unit turns the blocks of a document into rows. It is one class declared as a partial class over
several files in `Layout/`: `BlockLayouter.cs` (the entry points, text, headings, lists, quotations, rules, and the
helpers they share), `BlockLayouter.Code.cs` (code blocks and admonitions), `BlockLayouter.Tables.cs` (tables and
captions), `BlockLayouter.Figures.cs` (figures), `BlockLayouter.Signatories.cs` (signatory blocks), and
`BlockLayouter.Toc.cs` (the table of contents and the lists of figures and tables), plus `FlowRow.cs` (the row types it
produces).

#### Purpose

Everything that depends on *what a block is* lives here: how a list is indented and marked, how a quotation is set
apart, how code is wrapped, shaded, and highlighted, how a table gets its columns and lines, how a picture is sized and
captioned, how an approval block is drawn, how headings are numbered, how much space lies between blocks, and which
structure element every line belongs to. The unit knows nothing about pages: it hands the paginator a flat list of rows
in reading order, each already positioned horizontally, so that it can be tested without pages and the paginator can be
tested without blocks.

#### Data Model

- **`FlowRow`**: one line of vertical flow. `GapBefore` is the space above it (already combined from the spacing of both
  neighbors), `Height` its height, `Items` what it draws, `KeepWithNext` whether a page may not break after it, and
  `GroupLine` and `GroupLineCount` the position of the row within its group of lines (one paragraph, one code block, the
  rows of one table row) for widow and orphan control. A row that is a block of its own has a group of one. Optional
  properties say what else the row is: `Mark` (a heading, for the `{section}` field of the page furniture), `Nav` (a
  destination that links, bookmarks, and lists go to), `StartsPage` and `StartSide` (a heading that starts a page on a
  side), `Table` and `IsTableHeader` and `RowGroup` (the row belongs to a table, to its header, and to which cells),
  and `Artifact` (a repeated header that is drawn but not part of the structure).
- **Row items** (`IRowItem`): `RowText` (a `TextLine` with its horizontal position, top and height of its line box,
  baseline, and structure element; `Decoration` marks text that is not part of the structure, such as line numbers and
  invisible anchors), `RowFill` (a rectangle across the full row height: code panel, quotation bar, table fill;
  `JoinsPrevious` extends it over the space above), `RowRule` (a horizontal rule), `RowBox` (a filled box at a position
  in the row: table lines, admonition border, signature line), `RowImage` (a picture with its figure element),
  `RowCellAnchor` (an empty table cell that must exist in the structure), and `RowSignatureField` (an empty PDF
  signature field with its name). Positions are relative to the left edge of the content area and the top of the row.
- **`TableFlow`** and **`TableRowGroup`**: what the rows of one table share (the artifact copies of the header that a
  continuing page repeats) and the cell elements of one table row in reading order.
- **`NavMark`** (kind, destination name, label, plain text, depth) and **`HeadingMark`** (level, text, number): the
  destination and section information that a row carries.
- **`SignatoryRequest`**: what a signatory block needs (groups with signers, columns, width, whether anchors and
  signature fields are written, whether the surface names its groups, the values for empty texts, and an optional
  title).
- **State of one run**: the rows, the diagnostics, the set of characters already reported, the space still pending below
  the previous block, the open outline (written levels of open headings), the section counters, the number of headings
  without an anchor, the counters of numbered tables, figures, and listings (and of their destinations), the style
  names already reported as unknown, the theme in force, the images, and the height of the content area.
- **`Frame`**: the horizontal extent (left edge and width) for the blocks being laid out, whether the context is a tight
  list item, the text color of an enclosing quotation, and the list nesting depth.

An instance holds the state of one run and is not thread safe; one is created per document.

#### Key Methods

##### BlockLayouter.Layout(document), Continue(document, width, ...), Reset(), UseTheme(theme)

`Layout` resets the state and lays out the top-level blocks in a frame as wide as the content area. `Continue` lays out
the blocks of one part after what was laid out before: it keeps the section numbers, the outline, the counters, and the
diagnostics, but forgets the rows and the space pending from the previous part, and takes the width of the content
frame, whether headings are numbered in this part, and the height of the content area (which limits the height of a
figure). `UseTheme` switches to the theme of a page template that has its own styles for the parts that follow, and
`Reset` forgets everything that belongs to the run: the rows, the diagnostics, the set of reported characters, the
section counters, the table, figure, and listing numbers, the destination counters, the pending space, the outline, the
number of headings without an anchor, and the style names already reported as unknown, so that an instance that is used
again numbers and reports like a new one. Postcondition: rows in reading order; the diagnostics are available from
`Diagnostics`. Between two blocks the space is the larger of the space below the first and above the second (`GapBefore`
of the first row of the second block); lines within a block have no space between them. Nested content (lists and
quotations) is laid out in a frame moved in from the left by the indent and keeping the right edge of the enclosing
frame; when the indent would leave less than 36 points of width, the indent is reduced to what leaves 36 points (to
nothing when the enclosing frame is already narrower), so that however deep the nesting, no marker, text, bar, or panel
lies outside the content area. A list marker that would then start left of its frame is placed at the left edge of the
frame.

##### Text blocks (paragraph, heading)

Inline content is flattened into text items: emphasis toggles the italic face, strong selects the bold face,
strikethrough sets the decoration, a code span selects the code family at the scaled size, a link creates one structure
element for all its pieces (carrying the address or the destination it points to) and applies the link color and
underline, a soft break is a space, and a hard break is a forced break. The items go to `LineBreaker.Break` with the
content width. One row per line is created; the baseline lies half the leading below the top of the line box plus the
ascent of the base face. Alignment of the block places the line (center and right use the line width). Headings set
`KeepWithNext` on every row unless the style says otherwise. In a tight list item a paragraph has no space around it;
the item spacing applies instead. The first row of a heading carries a `HeadingMark` (for `{section}` in the page
furniture), a `NavMark` with the destination of the heading (the anchor it was given or a generated name), and the page
start rule of its style.

##### Heading numbers and outline depth

For every heading the outline depth is computed: open sections that are not a parent of the heading are closed (written
level at least as large), and the depth is the number of open sections after opening this one. The first heading is at
depth 1 whatever its level, equal levels are siblings, and a deeper level is one level below the nearest earlier heading
with a smaller level, so the depth never skips a level. The depth is stored in the structure element (`OutlineLevel`) so
that the renderer can use it as the heading level. When the theme numbers headings (and the part takes numbers) the
number (the counters of depth 1 to the current depth, formatted as the theme says and as deep as it says; deeper
counters restart) and a space are prefixed to the heading text.

##### Lists

Markers are prepared first (bullets by nesting depth, cycling through the bullets of the theme; numbers counting from
the start number, followed by a dot). The indent is the larger of the list indent and the widest marker plus 4 points.
Each item is laid out in a frame moved in by the indent (see `Layout` for the limit at extreme nesting); its marker is
right-aligned in the indent (ending 4 points before the content) on the baseline of the first line of the item and added
as the first item of the item's first row, so it is read before the content. An item without content gets a row of its
own for its marker. Items are separated by the tight or loose item spacing. The structure is a list element, with an
item element per item holding a label element (the marker) and a body element (the content).

##### Quotations

The content is laid out in a frame moved in by the quotation indent (reduced at extreme nesting, see `Layout`) with the
quotation text color, which the frame carries to every block inside it: paragraphs, headings, list markers and text,
and code take that color instead of their own. A bar of the theme
width and color is added at the left edge of every row of the quotation, joined to the bar of the row above, so that it
is one continuous line (nested quotations add their bars at their own indent).

##### Code blocks

Lines are split at line feeds; tabs are expanded to stops of four columns and other white space becomes spaces;
characters that cannot be shown are replaced. Apart from that every character, space, and blank line is kept as written
and nothing is reflowed or trimmed. The language of the fence goes to `CodeHighlighter.Tokenize`; a language it does not
know gives no tokens and the code is drawn in the plain code color, otherwise each token is drawn in the token color of
the theme (a quotation color overrides them). The options of the fence apply: the font size, line numbers (drawn in the
gutter on the first row of each source line as decoration, so that they are not part of the structure, counting from the
first line number given), highlighted lines (the highlight color instead of the panel color), and a caption (see
*Captions*). A line is wrapped with `LineBreaker.WrapStyled` at the frame width minus the padding (and the gutter). This
is the one wrapping policy of code (the same at every level of the requirements): a line breaks at spaces with a hanging
indent of the leading white space plus two characters (at most half the width) for the continuation lines, keeping words
whole where they fit, and between characters only where a word is longer than the line, so that a line is never clipped
(the wrap width never falls below one point, so wrapping always ends). With `wrap=false` the size is reduced until the
longest line fits (`ShrinkToFit`, never below 6 points); when even that is not enough the lines wrap after all and a
warning (`PM0031`) is reported. One row is created per wrapped line (blank lines included) with a shaded panel across
the frame width; the first row includes the padding above and the last the padding below. The group of rows is the whole
block, which the paginator keeps continuous over page breaks.

##### Admonitions

An admonition is laid out as one box: a spacer row of padding above that stays with the title, the title in bold in the
title color (the title the author gave, else the title of the style, else the capitalized name of an unknown kind,
which uses the style of a note), the blocks inside in a frame moved in by the bar and the padding (through the same
`Indent` rule as lists and quotations, so the inner frame keeps the right edge of the box, the padding on its right is
kept only as far as the minimum width allows, and however deeply boxes are nested nothing lies outside the content
area), and a spacer row
below. Border, fill, and bar are added as row fills along every row, joined so that the box is one shape down the page,
with a line of the border on the first and the last row. All rows belong to one division element of the structure.

##### Captions

`BuildCaption` makes the text of a caption of a table, figure, or listing: when the style numbers captions the counter
of the kind is advanced and the label (with `{n}` replaced by the number) is put in front of the text, in bold when the
caption style says so. `CaptionNav` makes the destination of a caption (`pm:table-n` or `pm:figure-n`, counting every
caption of the kind) so that lists of tables and figures and links can go to it; the row that starts the caption (or,
for a figure with its caption below, the picture itself) carries it. A caption below its table or figure is kept
together with it: `KeepRowsTogether` makes every row of the caption but the last keep with the next row, and the row
before the caption already keeps with its first line, so that a page break never separates the caption from its table
or figure or splits the caption.

##### Tables

`LayoutTable` lays out a table in these steps. First it plans every row: a structure element for the row and for each
cell (Table, THead, TBody, TR, TH, TD), the flat inline content of the cells, and empty cells for the columns that a
short row does not reach, so that the structure is regular. Second it measures every cell with
`LineBreaker.NaturalWidths` (plus the padding) and asks `TableLayouter` for the narrowest and widest width of every
column and for the widths that fit the frame (the relative widths of the source when they cover every column; a
full-width style fills the frame); when the columns are squeezed below their narrowest width a warning (`PM0027`) is
reported. Third it places the caption above or below as the style says. Then it builds the rows of every table row: each
cell is wrapped to its width, the table row gets one row per line of its tallest cell, and every line carries the fills
(header fill, stripe on every second body row), the lines of the border mode (along the rows, frame, grid; no vertical
line across a spanning cell; header rule and outer border of their own widths), and the text of every cell on that line
aligned in its column inside the padding. An empty cell gets a `RowCellAnchor` on the first line so that it exists in
the structure. A table row is kept whole (all lines but the last keep with the next, so a page break falls between table
rows), the header stays with the first body row, a last row stays with a caption below, and the last line of a body row
carries the body index and the body row count as its group position. When the style repeats the header, an artifact copy
of the header rows (no gap, no structure) is stored in the `TableFlow` that all rows of the table share, for the
paginator to draw at the top of a page that continues the table.

##### Figures

`LayoutFigure` asks `ImageLibrary.TryGetPicture` for the picture twice: first without a width to learn its natural size,
then with the width in points that it will be placed at, so that a vector picture is drawn sharply. The size is
`FigureSize`: the size the author asked for (a width and/or height, as a length or percentage of the frame or content
height), or the natural size at 0.75 points per pixel, scaled to keep the proportions, never wider than the frame and
never taller than the maximum height of the figure style. Notes of the renderer become informational diagnostics. A
picture with alternative text (or a caption, which then serves as the text) gets a figure element; a picture with
neither is decoration without an element. The picture is one row that stays with a caption below it; a caption above is
laid out first and stays with the picture. The picture is aligned as the style says. A picture that cannot be used is
replaced by `FallBack`: a warning with the code of the problem (`PM0024`, `PM0025`, or `PM0026`), source, and line is
reported and the source of a diagram is laid out as a code block, or a line `[Image: name]` as a paragraph; such a
figure takes no number.

##### Signatory blocks

`BuildSignatoryRows(request, gapBefore)` builds the rows of the groups of signers without changing the state of the
layouter, so that a cover layer can use it too; `AppendSignatories(request)` appends them to the rows laid out before
(the heading of a part) and returns all rows. An optional title is laid out first. Groups without signers are left out
unless the group is shown when empty or the surface names its groups; they are then a heading and the empty text with
its fields expanded. For each group the heading is laid out, then, when the theme has column headers, a header row, then
one row per signer. The columns are measured over all groups drawn (`ColumnPositions`: header and text widths through
`TableLayouter`, with the weights of the columns as relative widths, always filling the width), so that the groups of
one surface line up; a squeeze reports `PM0027`. A signer row is as high as the least row height or its tallest cell; a
line column draws a signature or date line (a `RowBox`) and an empty cell anchor; the text columns show the values of
the signer. When anchors are on an invisible `RowText` marked as decoration is placed on every signature and date line
with the pattern expanded by `SignatoryModel.Expand`, and when signature fields are on a `RowSignatureField` named from
the pattern is placed above the signature line. The heading and the header row of a group are repeated as artifact
copies in the `TableFlow` of the group, unless the theme turns repeating off, so that a group that rolls over to the
next page is labeled. The style of a heading or empty text is found by name (`h1` to `h6`, `body`, or a custom style); a
name the theme does not define gives the body style and is reported once (`PM0032`).

##### Generated parts (contents and lists)

`LayoutGenerated(kind, title, depth, items, labels, width)` lays out a table of contents or a list of figures or tables:
a title heading (not a destination), then one entry per destination of the kind (headings up to the depth for a table of
contents, captions for the lists). Every entry is one `TOCI` structure element holding one link to the destination whose
text is the whole line (number, title, leader, page label), so that the line is one clickable area. The number column
of each level is as wide as the widest number of the level, titles line up in the column after it, the page label is
right aligned at the content edge, the leader dots of all entries end at the same place, a long title wraps with the
label on its last line, and every line of an entry but the last keeps with the next. A page label that is missing prints
as `0`; a part with nothing to list shows its title only and reports a note (`PM0030`).

##### Horizontal rules

A row of the rule thickness, with a rule across the frame width, and the spacing of the theme around it.

##### BlockLayouter.MakeShowable(face, text, source, line)

Substitutes unshowable characters through `FontLibrary.Substitute` (a look-alike symbol where the bundled fonts have
one, else a question mark) and reports each distinct character once, at the source and line of the first place, as a
warning: `PM0008` for a question mark and `PM0035` for a look-alike (the author wrote another character, so both are
reported). Characters that only control where a line may break (the zero-width space) are dropped without a report;
they are not unsupported characters. The paginator uses it, through `FurnitureContext.MakeShowable`, for the header and
footer and the text of layers, so that a character is reported once for the whole document.

#### Error Handling

Null arguments raise `ArgumentNullException`. A block of a kind the unit does not know is skipped with a warning
(`PM0007`) carrying its source and line, and the remaining blocks are laid out. Characters that cannot be shown are
replaced and reported. A picture, diagram, or style that cannot be used is reported and replaced as described under
*Figures* and *Signatory blocks*; a code block that is too wide and a table that is too narrow are reported and still
laid out. The unit never throws for the content of a document: a problem is a diagnostic and a fallback.

#### Dependencies

- **LineBreaker**: breaking text and code lines, and measuring the natural widths of table cells.
- **FontLibrary**: faces, measuring, substitution.
- **PageLayout**: the structure elements (`StructureNode`, `StructureKind`) that rows refer to.
- **TableLayouter**: the widths of the columns of tables and signer tables.
- **ImageLibrary**: the pictures of figures.
- **SignatoryModel**: the groups and signers of the signatory blocks and the expansion of anchor and field name
  patterns.
- **CodeHighlighter**: the tokens of a code block.
- **Theme** (Theming): all styles and the page geometry; **FieldTemplate** expands the empty text of a signatory group.
- **DocumentModel**: the blocks and inlines. **Compiler**: the `Diagnostic` type with its codes.
- **ProjectFile**: the kind of a generated part (`PartKind`) that `LayoutGenerated` is asked for.

#### Callers

`Paginator`, which creates one layouter per document and uses it for every part (content, generated parts, signatory
parts, and the page furniture), and `PageLayerPainter`, which uses it to lay out the signatory blocks of a cover layer.
