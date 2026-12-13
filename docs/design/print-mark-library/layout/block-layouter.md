### BlockLayouter

![Layout Structure](LayoutView.svg)

The BlockLayouter unit turns the blocks of a document into rows. Its source files are `Layout/BlockLayouter.cs` and
`Layout/FlowRow.cs` (the row types it produces).

#### Purpose

Everything that depends on *what a block is* lives here: how a list is indented and marked, how a quotation is set
apart, how code is wrapped and shaded, how headings are numbered, how much space lies between blocks, and which
structure element every line belongs to. The unit knows nothing about pages: it hands the paginator a flat list of rows
in reading order, each already positioned horizontally, so that it can be tested without pages and the paginator can be
tested without blocks.

#### Data Model

- **`FlowRow`**: one line of vertical flow. `GapBefore` is the space above it (already combined from the spacing of both
  neighbors), `Height` its height, `Items` what it draws, `KeepWithNext` whether a page may not break after it, and
  `GroupLine` and `GroupLineCount` the position of the row within its group of lines (one paragraph, one code block) for
  widow and orphan control. A row that is a block of its own has a group of one.
- **Row items**: `RowText` (a `TextLine` with its horizontal position, top and height of its line box, baseline, and
  structure element), `RowFill` (a rectangle across the full row height: code panel or quotation bar; `JoinsPrevious`
  extends it over the space above), and `RowRule` (a horizontal rule). Positions are relative to the left edge of the
  content area and the top of the row.
- **State of one run**: the rows, the diagnostics, the set of characters already reported, the space still pending below
  the previous block, the open outline (written levels of open headings), and the section counters.
- **`Frame`**: the horizontal extent (left edge and width) for the blocks being laid out, whether the context is a tight
  list item, the text color of an enclosing quotation, and the list nesting depth.

An instance holds the state of one run and is not thread safe; one is created per document.

#### Key Methods

##### BlockLayouter.Layout(document)

Resets the state and lays out the top-level blocks in a frame as wide as the content area. Postcondition: rows in
reading order; the diagnostics are available from `Diagnostics`. Between two blocks the space is the larger of the space
below the first and above the second (`GapBefore` of the first row of the second block); lines within a block have no
space between them. Nested content (lists and quotations) is laid out in a frame moved in from the left by the indent
and keeping the right edge of the enclosing frame; when the indent would leave less than 36 points of width, the indent
is reduced to what leaves 36 points (to nothing when the enclosing frame is already narrower), so that however deep the
nesting, no marker, text, bar, or panel lies outside the content area. A list marker that would then start left of its
frame is placed at the left edge of the frame.

##### Text blocks (paragraph, heading)

Inline content is flattened into text items: emphasis toggles the italic face, strong selects the bold face,
strikethrough sets the decoration, a code span selects the code family at the scaled size, a link creates one structure
element for all its pieces and applies the link color and underline, a soft break is a space, and a hard break is a
forced break. The items go to `LineBreaker.Break` with the content width. One row per line is created; the baseline lies
half the leading below the top of the line box plus the ascent of the base face. Alignment of the block places the line
(center and right use the line width). Headings set `KeepWithNext` on every row. In a tight list item a paragraph has no
space around it; the item spacing applies instead.

##### Heading numbers and outline depth

For every heading the outline depth is computed: open sections that are not a parent of the heading are closed (written
level at least as large), and the depth is the number of open sections after opening this one. The first heading is at
depth 1 whatever its level, equal levels are siblings, and a deeper level is one level below the nearest earlier heading
with a smaller level, so the depth never skips a level. The depth is stored in the structure element (`OutlineLevel`) so
that the renderer can use it as the heading level. When the theme numbers headings the number (counters of depth 1 to
the current depth joined by dots; deeper counters restart) and a space are prefixed to the heading text.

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
characters that cannot be shown are replaced. Apart from that every character, space, and blank line is kept as
written and nothing is reflowed or trimmed. Each line is wrapped with `LineBreaker.WrapPreformatted` at the frame width
minus the padding on both sides, so that a line longer than that is wrapped between characters at the edge of the panel
instead of being clipped (the wrap width never falls below one point, so wrapping always ends). One row is created per
wrapped line (blank lines included) with a shaded panel
across the frame width; the first row includes the padding above and the last the padding below. The group of rows is
the whole block, which the paginator keeps continuous over page breaks.

##### Horizontal rules

A row of the rule thickness, with a rule across the frame width, and the spacing of the theme around it.

##### BlockLayouter.MakeShowable(face, text, source, line)

Substitutes unshowable characters through `FontLibrary.Substitute` and reports each distinct character once as a warning
(`PM0008`) with the source and line of the first place. The paginator uses it for the header and footer, so that a
character is reported once for the whole document.

#### Error Handling

Null arguments raise `ArgumentNullException`. A block of a kind the unit does not know is skipped with a warning
(`PM0007`) carrying its source and line, and the remaining blocks are laid out. Characters that cannot be shown are
replaced and reported. All other inputs are valid; there are no other errors.

#### Dependencies

- **LineBreaker**: breaking text and code lines.
- **FontLibrary**: faces, measuring, substitution.
- **PageLayout**: the structure elements (`StructureNode`, `StructureKind`) that rows refer to.
- **Theme** (Theming): all styles and the page geometry.
- **DocumentModel**: the blocks and inlines. **Compiler**: the `Diagnostic` type with its codes.

#### Callers

`Paginator`, which creates one layouter per document.
