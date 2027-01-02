### BlockLayouter

![Layout Structure](LayoutView.svg)

The BlockLayouter unit turns the blocks of a document into rows. It is one class declared as a partial class over
several files in `Layout/`: `BlockLayouter.cs` (the entry points, text, headings, lists, quotations, rules, and the
helpers they share), `BlockLayouter.Code.cs` (code blocks and admonitions), `BlockLayouter.Tables.cs` (tables and
captions), `BlockLayouter.Figures.cs` (figures), `BlockLayouter.Signatories.cs` (signatory blocks),
`BlockLayouter.Definitions.cs` (definition lists), `BlockLayouter.Footnotes.cs` (footnotes),
`BlockLayouter.InlineImages.cs` (pictures inside text), `BlockLayouter.Math.cs` (TeX math: inline and display
equations and their numbers), `BlockLayouter.ListMarkers.cs` (the markers of numbered lists),
`BlockLayouter.PageBreaks.cs` (page breaks),
`BlockLayouter.Appendices.cs` (appendix numbering), `BlockLayouter.CrossReferences.cs` (numbered cross-references; the
registry and formatter types are in `CrossReferences.cs`), and
`BlockLayouter.Toc.cs` (the table of contents and the lists of figures and tables), plus `FlowRow.cs` (the row types it
produces).

**Unit boundary.** `LabelRegistry`, `LabelEntry`, `ReferenceTarget`, `ReferencePiece`, and `CrossReferenceFormatter`
(`CrossReferences.cs`) and the partial class file `BlockLayouter.CrossReferences.cs` are parts of this unit, not units
of their own, unlike `MathRenderer`. A unit is a class or a tightly coupled set of types that is specified, tested, and
reviewed as one. These types have no behavior that is specified apart from the cross-reference behavior of the
BlockLayouter (the requirements `PrintMark-BlockLayouter-CrossReferences` and its siblings `-CrossReferencesFormat`,
`-CrossReferencesLinks`, `-CrossReferencesForward`, `-CrossReferencesReported`, `-CrossReferencesInTitles`, and
`-CrossReferencesReset` state what the registry and the formatter do as behavior of the layouter); one `BlockLayouter`
instance creates, fills, and resets the registry, and no other unit uses these types. Their source and their tests
(`Layout/CrossReferenceTests.cs`) are in the review set of this unit. `MathRenderer` is a unit because it is a
collaborator behind a narrow contract (one call that answers a drawing and its measures or the reasons) with
requirements, a design, a verification design, tests, and a review set of its own that can be read without the layouter.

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
  `Artifact` (a repeated header that is drawn but not part of the structure), `TopSpace` (the space before the row that
  the paginator keeps above it when it is the first row of a page; 0 unless the style keeps its space at the top), and
  `Anchors` (the names of destinations that start at the row without being listed in the contents: the first row of a
  footnote).
- **`FootnoteBody`**: a footnote as the layout hands it over: its number, the destination of its first row, the
  destination of its reference, and its rows (laid out once at the full width of the part), with the height of the whole
  note and of a stretch of its rows (the first row takes no space above it). `FootnoteBody.Of(row)` finds the notes
  whose references stand in the text of a row (through `RunStyle.Note`), in reading order, each once; a repeated header
  has none.
- **Row items** (`IRowItem`): `RowText` (a `TextLine` with its horizontal position, top and height of its line box,
  baseline, and structure element; `Decoration` marks text that is not part of the structure, such as line numbers and
  invisible anchors), `RowFill` (a rectangle across the full row height: code panel, quotation bar, table fill;
  `JoinsPrevious` extends it over the space above), `RowRule` (a horizontal rule), `RowBox` (a filled box at a position
  in the row: table lines, admonition border, signature line, the tick of a drawn contents connector), `RowStem` (the
  vertical hairline of a drawn contents connector, from the top of the row, over the space above it when it joins the
  row before, down to its bottom), `RowImage` (a picture with its figure element: the PDF image of a picture drawn as
  pixels, or the `VectorDrawing` of a vector picture; exactly one of the two; the flag `Inline` marks a picture that
  stands in a line of text and is drawn in the order of the row, not before it), `RowCellAnchor` (a table cell that must
  exist in the structure from the first line of its row: an empty cell, or a cell whose text starts lower), and
  `RowSignatureField` (an empty PDF signature field with its name). Positions are relative to the left edge of the
  content area and the top of the row.
- **`TableFlow`** and **`TableRowGroup`**: what the rows of one table share (the artifact copies of the header that a
  continuing page repeats) and the cell elements of one table row in reading order.
- **`NavMark`** (kind, destination name, label, plain text, depth, appendix flag, and whether a table of contents lists
  it; plus the inline content and the block of a title that holds TeX math, which the contents draw) and
  **`HeadingMark`** (level, text, number): the destination and section information that a row carries; the label of a
  heading is its printed number, a letter for an appendix.
- **`HeadingNumber`** and **`NumberedHeading`**: the number of a heading as the layout wrote it (printed text with the
  suffix of its level, plain number without it, appendix flag) and one entry of the list of numbered headings (anchor,
  destination, number, depth, source, line).
- **`LabelRegistry`**, **`LabelEntry`**, **`ReferenceTarget`**, **`ReferencePiece`**, and **`CrossReferenceFormatter`**
  (`CrossReferences.cs`): the labels of the targets that a numbered reference can name (kind, name, printed number,
  destination, title, appendix flag, depth, place), the registry that keeps them in two generations (this run, and the
  run before for the references that look ahead), a reference with what it resolved to, a piece of the written text with
  the destination it links to, and the pure function that writes the references.
- **`SignatoryRequest`**: what a signatory block needs (groups with signers, columns, width, whether anchors and
  signature fields are written, whether the surface names its groups, the values for empty texts, an optional title, and
  the layout, row templates, and empty-row templates (for a group without signers) of the surface, which are those of
  the theme when absent).
- **`Span`** (DocumentModel) and **`SpanStyle`** (Theming): a span inline and the character style of its class; the
  layouter keeps the classes already reported as undefined, so that each is reported once.
- **State of one run**: the rows, the diagnostics, the set of characters already reported, the space still pending below
  the previous block, the open outline (written levels of open headings), the section counters, the number of headings
  without an anchor, the counters of numbered tables, figures, and listings (and of their destinations), the style
  names already reported as unknown, the theme in force, the images, the height of the content area, and the indexes of
  the rows that must start a page (the page breaks of the text).
- **`Frame`**: the horizontal extent (left edge and width) for the blocks being laid out, whether the context is a tight
  list item, the text color of an enclosing quotation, and the list nesting depth.

An instance holds the state of one run and is not thread safe; one is created per document.

#### Key Methods

##### BlockLayouter.Layout(document), Continue(document, width, ...), Reset(keepLabels), UseTheme(theme)

`Layout` resets the state and lays out the top-level blocks in a frame as wide as the content area. `Continue` lays out
the blocks of one part after what was laid out before: it keeps the section numbers, the outline, the counters, and the
diagnostics, but forgets the rows and the space pending from the previous part, and takes the width of the content
frame, whether headings are numbered in this part, the height of the content area (which limits the height of a figure),
and whether the whole part is an appendix part. `UseTheme` switches to the theme of a page template that has its own
styles for the parts that follow, and `Reset` forgets everything that belongs to the run: the rows, the diagnostics, the
set of reported characters, the section counters, the table, figure, and listing numbers, the destination counters, the
pending space, the outline, the number of headings without an anchor, and the style names and span classes already
reported as unknown, so that an instance that is used again numbers and reports like a new one (with `keepLabels` the
labels of the cross-references and the page labels are kept as the earlier generation instead). Postcondition: rows in
reading order; the diagnostics are available from `Diagnostics`. Between two blocks the space is the larger of the space
below the first and above the second (`GapBefore` of the first row of the second block); lines within a block have no
space between them. Nested content (lists and quotations) is laid out in a frame moved in from the left by the indent
and keeping the right edge of the enclosing frame; when the indent would leave less than 36 points of width, the indent
is reduced to what leaves 36 points (to nothing when the enclosing frame is already narrower), so that however deep the
nesting, no marker, text, bar, or panel lies outside the content area. A list marker that would then start left of its
frame is placed at the left edge of the frame.

##### Text blocks (paragraph, heading)

Inline content is flattened into text items: emphasis toggles the italic face and keeps the weight, strong selects the
face of at least bold (`FontWeight.Strong` of the weight around it, so a heavier text stays as heavy), strikethrough
sets the decoration, a code span selects the code family at the absolute size of the theme (`InlineCode.Size`) or else
at the scaled size of the surrounding text, in the color of the theme when it states one, and on the background panel of
the theme (`InlineCode.Background`) when it states one, else on the panel of the text around it (inline code occurs only
in Markdown content: paragraphs, headings, list items, table cells, and captions, not in the page furniture or the
layers, which take no Markdown; the lines of a code block never take the panel), a link creates one structure element
for all its pieces (carrying the address or the destination it points to) and applies the link color and underline, a
soft break is a space, and a hard break is a forced break. The items go to `LineBreaker.Break` with the content width.
One row per line is created; the baseline lies half the leading below the top of the line box plus the ascent of the
base face. Alignment of the block places the line (center and right use the line width). Headings set `KeepWithNext` on
every row unless the style says otherwise. In a tight list item a paragraph has no space around it; the item spacing
applies instead. The first row of a heading carries a `HeadingMark` (for `{section}` in the page furniture), a `NavMark`
with the destination of the heading (the anchor it was given or a generated name), and the page start rule of its style.
A paragraph in a list item (any list depth) takes the line height of the list style when it states one; the line
breaker, the row height, and the baseline all use that line height, and the marker of the item takes the height of the
first row, so it follows.

The weight of text follows rules that no style has to repeat. A face is asked for with the weight of its style. Strong
text, a table header with `header-bold`, a caption label with `label-bold`, a footnote number with `bold`, a definition
term, and a level 1 contents entry are asked for at `FontWeight.Strong` of the weight of the text around them (at least
700, never lighter). A code span takes the weight class of the surrounding weight (`FontWeight.Class`: 700 from 600 up,
else 400), so that a family with two weights is never asked for one that it lacks. The markers of a list take the weight
of the body, and the table and the caption have a weight of their own (400 unless they state one).

##### Heading numbers and outline depth

A heading that has a `TitleStyle` (the title of a revisions or signatories part) is drawn with the style that the theme
gives that name (`Theme.GetTitleStyle`: `revisions-title`, `signatories-title`, each falling back to the first heading
level) in place of the style of its level; nothing else about it differs. Its structure element, outline depth, number,
`HeadingMark`, and `NavMark` are made from its level as for every heading, so the tag, the bookmark, and the entry of
the contents of the title are those of a level-1 heading.

For every heading the outline depth is computed: open sections that are not a parent of the heading are closed (written
level at least as large), and the depth is the number of open sections after opening this one. The first heading is at
depth 1 whatever its level, equal levels are siblings, and a deeper level is one level below the nearest earlier heading
with a smaller level, so the depth never skips a level. The depth is stored in the structure element (`OutlineLevel`) so
that the renderer can use it as the heading level. When the theme numbers headings (and the part takes numbers) the
number (the counters of depth 1 to the current depth, formatted as the theme says and as deep as it says; deeper
counters restart) and a space are prefixed to the heading text. When the theme gives the numbers a gap
(`HeadingNumbering.Gap`), the number is not part of the text: `LayoutHeading` makes a `NumberColumn` (the number, the
run style of the heading, and the gap of the outline depth, never less than the width of the number and one space) and
`AppendText` breaks the title in the frame width less the column (clamped so that the minimum width stays for the title)
and starts its lines at the column, so a long title hangs. The number is placed as its own `RowText`, in front of the
title, on the first row of the heading, on the same heading structure element, so that it is read before the title (the
renderer ends a line of running text with a blank glyph, which keeps "1.1 Title" extractable). A heading without a title
has only the number. The outline, the destinations, and the `{section}` field are made from the same number and text as
without a gap.

##### Suffix of a number

`HeadingNumbering.Suffix` (`heading-numbers.suffix`, a text for each level) is added in the one place that makes
numbers, `NextBodyNumber` and `NextAppendixNumber` of `BlockLayouter.Appendices.cs`: the `Text` of the `HeadingNumber`
is the bare number followed by `SuffixFor(depth)` (for an appendix: the prefix, the letter or number, then the suffix),
and the `Plain` is the bare number. The suffix of a level therefore follows the number of that level only and is never
put before the number of a deeper level ("1." then "1.1", "1.1.1"); a level beyond the list, and a level below the
`depth` of the numbers (which has no number), has none. Because `Text` is what the heading prints, what the number
column measures (`heading-numbers.gap`), and what the `NavMark` carries as `Label`, the heading, the contents entry (its
number column and its text), and the outline of the bookmarks (`label + " " + text`) show the suffix without a change of
their own. Bookmarks match the heading as printed ("1. Intro") by design: the outline is the list that a reader compares
with the heading and with the contents entry, and one label for the three keeps them identical. A cross-reference label
reads `Plain` (see the registration of heading labels under the cross-references), so running text says "Section 1", not
"Section 1.", the decision of the issue; the label of an appendix reference ("Appendix A") is bare as well.

The page furniture fields `{section}` and `{section-number}` take the number from the `HeadingMark` of the heading,
which carries `Text`: a running header such as `{section-number} {section}` reads like the heading as printed ("1.
Intro", "Appendix A. Limits"). This follows the rule that the furniture mirrors the heading (it already shows the prefix
"Appendix A" of an appendix); the bare number is only for the label of a reference. A theme that does not want the point
in a header leaves `suffix` out of the levels that the header shows.

##### Appendix numbering

`BlockLayouter.Appendices.cs` holds the appendix side of heading numbers. `NextHeadingNumber` makes a `HeadingNumber`
(`Text`, `Plain`, `IsAppendix`) for every numbered heading: the body counters give the ordinary numbers, and in appendix
mode a second set of counters gives the lettered ones. Appendix mode is on for the whole of a part that `Continue` was
given `appendix: true` for (the `appendix` key of the part), and from a level-1 heading with the class `appendix`
(`Heading.StartsAppendices`) to the end of its part, like `\appendix`; `Continue` ends it with the part, so the part
after an appendix part is numbered as the body again, from the body counters that the appendix did not touch. The first
appendix counter counts the appendices and goes on from part to part (the letters are A, B, C, then AA after Z, see
`AppendixNumbering.Letter`); a deeper heading restarts the counters below it, and a part that begins below the top of
its outline takes the first letter. `HeadingNumbering.FormatNumber(counters, depth, first)` formats the number with the
letter in place of the first counter, so the sub-levels follow `format` and `depth` of the heading numbers ("A.1",
"A.1.1"), and a level-1 heading prints `AppendixNumbering.Prefix` and the letter ("Appendix A"). `Text` is what the
heading prints and what its `NavMark` carries as `Label` (with `NavMark.IsAppendix`), so the contents, the bookmarks
(`label + " " + text`), and the `{section}` field show the same label without a change of their own; `Plain` is the
number without the prefix ("A", "A.1"), which a reference such as "Appendix A" or "section A.1" puts its own words
before. Every numbered heading is also recorded in `NumberedHeadings` (anchor, destination, `HeadingNumber`, depth,
source and line) in document order; the list is cleared by `Reset`, and a registry of cross-reference labels reads the
number of a heading from it. When an appendix marker meets headings that take no number (heading numbers off, or
`numbered: false`) the layout reports `PM0042` once for the part and prints no number. The table of contents gives the
level-1 entries of appendices a number column of their own, sized by their labels, so the long label ("Appendix A") does
not widen the column of the numbers of the body. The numbers of tables, figures, and listings are not touched: their
counters run through the appendices like through any other part.

##### Unnumbered and unlisted headings

A heading that the document marks as unnumbered (`Heading.Numbered` false) takes no number: `NextHeadingNumber` is not
called for it, so the section counters do not advance and the numbers of the headings around it are those they would
have without it, but the outline depth is computed as for every heading, so the heading keeps its place in the outline,
the bookmarks, and the structure. Its `NavMark` has an empty label. A heading that is marked as unlisted
(`Heading.Listed` false) gives its `NavMark` `Listed` false, which the paginator uses to leave it out of the entries of
a table of contents; it stays an ordinary destination.

##### List markers

`LayoutList` makes the marker of each item with `FormatListMarker` (in `BlockLayouter.ListMarkers.cs`): the number
`StartNumber + index` written in the numbering of the list (digits; letters, `a` to `z` and then `aa`, `ab`, and so on;
or lower or upper case roman numerals) and surrounded as the delimiter of the list says (`1.`, `1)`, or `(1)`). A number
that the numbering cannot express (below 1, or above 3999 for roman numerals) is written with digits, so every item has
a marker. A bullet is taken from the theme as before. The widest marker decides the indent (`MarkerGap` after it), the
markers are right-aligned on the baseline of the first line of the item, and each marker is a `RowText` on the label
element of its item, so the structure of a list (list, item, label, body) is the same for every numbering.

##### Page breaks

A `PageBreak` block takes no room and has no element of its own. `LayoutPageBreak` records the index in the rows of the
part at which the next row will be added; consecutive breaks record the same index once. At the end of `Continue`,
`ApplyPageBreaks` replaces the row at each recorded index by a copy with `StartsPage` set, which the paginator already
honors, and drops a break that has no row after it. A break therefore never makes a blank page: when the previous row
ends a page exactly, the marked row starts the next one anyway. Because the flag is on the row and the row is only
copied (`with`), a break inside a list item or a quotation works like any other. A break in front of the first block of
a part marks the first row of the part, which the paginator treats like a heading that starts a page: it breaks only
when there is something before it in the document.

##### Letter spacing

The letter spacing of a style travels in `TextStyle.LetterSpacing`, which `CreateRunStyle` copies into
`RunStyle.LetterSpacing`. Fenced and indented code blocks are never letter-spaced: the run style of a code block is
built from the code style, which has no spacing. An inline code span inherits the letter spacing of the text around it
(the code never changes it), as links do. Every place that measures text that is drawn with a run style measures it
through `RunStyle.Measure` (or `TextMeasure.Width` for a text style without a run), which adds the spacing of every
character to the width of the face: the words, spaces, and pieces of the line breaker, the marker of a list item (spaced
like the body), the number, the connector, the leader, and the page label of the contents, the cells of a table through
the line breaker, and the header, footer, and layer text. The anchor text of a signatory line and the text of code are
measured by the face alone, because they are not drawn spaced. The placed run carries the same spacing, so a drawn run
is as wide as it was measured.

##### Spans (character styles)

A `Span` inline (a class name and its content) is flattened by `Flatten` like emphasis: the run style of the content is
the run style around it with the character style of the class applied (`BlockLayouter.ApplySpan(fonts, style, span)`,
the one function that every place that draws a span uses). A value that the character style states replaces the one of
the text around it and every other value is kept: the family, weight, and italic resolve a face (so `bold: false` makes
the face regular inside strong text, and a `weight` replaces the weight around the span), the size is absolute or a
multiple of the size around the text, the color and the background (a panel, drawn like the panel of an inline code
span) replace the colors, the transform replaces the transform, and the letter spacing is absolute or a multiple of the
size of the span, held to -5 to 50 points. Because the style of the content is applied when the text is flattened, the
innermost style wins: a link inside a span has the color of links, a span inside a link has the color of the span, and a
span inside strong or emphasis can force the face. The transform is applied by `AddText` as for any text, so the width
that is measured is the width that is drawn, and the words, the plain text of the heading, the identifier of its anchor,
and the outline never see the markers. A class that `Theme.Spans` does not define is reported once for each class as
`PM0036` (a warning, at the source and line of the block) and the content keeps the style around it. The line height of
a line stays the one of its block, whatever the size of a span.

The text of the signatories (the title, a group heading, and the empty text of a group) goes through `TextRows`, which
splits the template with `FieldTemplate.SplitSpans` before any field is expanded (only the empty text has fields) and
turns each piece into items in the style of its class; a text without a span is one item as before.

##### Small capitals

The variant of a style travels in `TextStyle.SmallCaps` and `TextStyle.SmallCapsSize`, which `CreateRunStyle` copies
into `RunStyle.SmallCaps` and `RunStyle.SmallCapsSize`; `ApplySpan` takes them from the character style when it states
them (a span with `font-variant: normal` resets the flag, one with `font-variant: small-caps` turns it on, and the size
of the capitals follows the span or else the text around it). The text is made of small capitals in one place only:
`SmallCaps.Split` (see *LineBreaker Design*). Every site that turns text of a style into segments goes through it, so
that the piece that is measured is the piece that is drawn: the line breaker for paragraphs, headings, list items, table
cells (also their natural widths), captions, the titles and entries of the contents, and the text of the signatories;
`BuildLineRow`, whose `CutRow` splits the text of a stacked signer row that has a signature or date line into segments
(the pieces measure at their own sizes, and the lines are placed after them); and, outside this unit, the cells of the
header and footer. The transform of the style is applied first (`AddText`), so the lower case letters that remain are
the ones that become small capitals. What `BlockLayouter` builds by hand (the numbers of the headings, the markers of
the lists, the number, spacer, leader, and page label of an entry of the contents, the connector glyph) is never split:
it is measured and drawn whole at the size of its style. The lines of a code block are never split (the code style does
not state the variant), while a code span is text of the paragraph around it and follows its variant, like the
transform. Underline, strikethrough, link, and background apply to each piece of one size, and the letter spacing to
every character; the kerning pairs across the boundary of two pieces are not applied.

##### Space kept at the top of a page

`BlockLayouter.AppendText` is the one place that sets `FlowRow.TopSpace`: when the style of the block has
`KeepSpaceAtTop`, the first row of the block (a paragraph, a heading, the title of a contents) gets the space before of
its own style as `TopSpace`, while `GapBefore` is still the larger of that space and the space left below the block
above. Continuation lines have no top space, nor do the entries of the contents, captions, tables, and the other blocks
(they use styles that do not take the key or are not text blocks). The paginator uses the value only where a row is the
first of a page (see *Paginator Design*); the title of a contents has the key of the level 1 heading through
`Theme.TocTitleStyle`. Without the key `TopSpace` is 0, which is the old behavior.

##### Lists

Markers are prepared first (bullets by nesting depth, cycling through the bullets of the theme; numbers counting from
the start number, followed by a dot). The indent is the larger of the list indent and the widest marker plus 4 points.
Each item is laid out in a frame moved in by the indent (see `Layout` for the limit at extreme nesting); its marker is
right-aligned in the indent (ending 4 points before the content) on the baseline of the first line of the item and added
''s first row, so it is read before the content. An item without content gets a row of its
own for its marker. Items are separated by the tight or loose item spacing. The structure is a list element, with an
item element per item holding a label element (the marker) and a body element (the content).

A task item (`ListItem.Task`) uses the box of the list style (`task-unchecked` or `task-checked`) as its marker in place
of the bullet or number; the boxes take part in the widest-marker measure like any marker, are made showable through
the fallback chain of the face (the body face has no ballot box, so a face of the chain draws it, as it does for a
check mark), and take the `task-color` of the list style when it is set. A list may mix tasks and ordinary items.

##### Definition lists

`LayoutDefinitionList` (in `BlockLayouter.Definitions.cs`) lays out a `DefinitionList` with the `definitions` style of
the theme (`Theme.Markdown.Definitions`). An outermost list is set apart by the style's space before and after (a nested
list is spaced by the content that holds it), and the entries are separated by `item-spacing`. For each entry the terms
are laid out one line each, in the text style of the terms (the style's `term`, or the body text in bold) with
keep-with-next so that a term never ends a page, at the left edge of the list, followed by `term-gap`; then each
definition is laid out in a frame moved in by `indent`, one nesting level deeper, and a further definition of the same
term follows after `term-gap`. A definition of one block is laid out like the text of a tight list item (the term gap
alone separates it from the term and from the next definition), and a definition of several blocks keeps the spacing of
its blocks. The structure follows the list structure of tagged PDF: one list element, one item element for each
definition, the terms in the label element of the first item of an entry (one label for all terms of the entry) and each
definition in the body element of an item, so no item holds two bodies and an item of a further definition has a body
only.

##### Superscript and subscript

`Flatten` turns `Superscript` and `Subscript` into runs of the style around them with the size multiplied by
`typography.script-scale` and a `Rise` (points, positive up) of `superscript-rise` times the size of the text around, or
minus `subscript-drop` times it; a script inside a script adds the rises, and the rise takes part in the equality of
`RunStyle`, so a raised run never merges with a plain one. The rise does not change the width of the text or the height
of its line.

##### Footnotes

`Flatten` meets a `FootnoteRef` and calls `AddFootnoteReference` (in `BlockLayouter.Footnotes.cs`). The reference takes
the next number (one run for the document, or again from 1 in every part when `footnotes.numbering` is `part`;
`Continue` restarts the count at a part) and a pair of destinations, `pm:fn-N` for the note and `pm:fnref-N` for the
reference, with N counted over the whole run so that they stay unique when the numbers restart. It is a text item with
the number, whose style has the size (`reference.scale` times the text around it), the rise (`reference.rise` times that
size), the color (`reference.color`, else the link color), the face (bold when asked), no underline, the link element,
and the note (`RunStyle.Note`, compared by reference). The link is a `Link` element (destination `pm:fn-N`) inside a
`Reference` element in the element of the block that holds the text (a paragraph, a heading, a table cell); with
`reference.link` false the number is plain raised text.

`LayoutNote` lays the note out at the moment of the reference so that numbers and structure follow reading order, but
takes its rows out of the flow of the part (the rows added since the start are cut off and the pending space is put
back). The theme in force is replaced for the duration by a copy whose body is the style of the notes
(`Theme.GetFootnoteText()`, spacing 0 above and `footnotes.gap` below, left aligned), so paragraphs, lists, quotations,
and code in a note follow the size of the notes; the content is laid out in a frame of the width of the part from
`footnotes.text.indent`, indented by the width of the label and `label.gap`, so the label hangs. The structure is `Note`
(an element directly in the document) with a `Lbl` that holds a `Link` back to the reference (destination `pm:fnref-N`),
followed by the elements of the blocks. The label is a text row item before the first line, on its baseline, in the
label style (`label.format` with `{n}`, `label.scale`, `label.rise`), and the first row gets the destination of the
note, no space above it, and no mark. A note without blocks has one empty row for its label. A note inside a note, which
the parser never produces, is left out.

`AppendText` and `BuildRowSlices` need no change: the notes of a row are found by `FootnoteBody.Of` from the references
in its lines, so every kind of block that turns lines into rows (paragraphs, headings, list items, quotations,
admonitions, captions, and table cells, where the slice of a row takes the notes of its lines) carries its notes.

##### Numbered cross-references

`Flatten` meets a `CrossReference` and calls `AddCrossReference` (in `BlockLayouter.CrossReferences.cs`). The labels are
registered where the numbers are made, so a reference always shows the number that the target prints: `BuildCaption`'s
callers register a table, a figure, and a labeled listing right after `CaptionNav` made the destination (`pm:table-n`,
`pm:figure-n`; a listing, which is in no list, gets the anchor `pm:listing-n` on the first row of its caption through
the `anchor` argument of `AppendText`), with the counter of the caption as the number (empty when the style does not
number captions or the target has no caption), and `LayoutHeading` registers a heading whose anchor is `sec:name` with
the plain number of its `HeadingNumber` (`A` for an appendix, so that a reference writes "Appendix A" and "Section
A.1"), its destination, its depth, and its title. A target with a label of another prefix than its own (`{#tbl:x}` on a
figure) is not registered. `RegisterLabel` is the seam through which each new kind of target is registered; the numbered
equations of TeX math use it (see *TeX math*): it takes the kind, the name, the number that a reference writes, the
destination (a
`FlowRow.Anchors` entry or a navigation mark of the row that carries the equation), the title, and the place; a second
registration of the same kind and name is refused and reported (`PM0040`, a warning that strict mode makes an error), so
the references go to the first.

`WriteReference` resolves each `ReferenceItem` against the registry (this run first, then the run before) and gives the
`CrossReferenceFormatter` the targets and the `CrossReferenceStyle` of the theme (`Theme.Markdown.CrossReferences`).
The formatter groups neighboring references of one kind that are written the same way (a reference that asks for the
page is a group of its own), writes the singular or plural prefix of the theme (the appendix prefix for a level-1
appendix heading, the section prefix below it; a capitalized `@Fig` capitalizes each word; a suppressed prefix writes
the number alone; a prefix of its own replaces the words), joins the numbers with the delimiter, collapses three or more
consecutive whole numbers of one kind to a range when the theme asks for ranges, and fills the page template. One
reference is one link over prefix and number; in a group the prefix is plain text and each number links to its own
target. An unknown label is written with `??` in place of the number; a target without a number is written as its
title. `AddCrossReference` turns the pieces into text items; each piece with a destination is a `Reference` structure
element with a `Link` inside (like a footnote number) in the link color and underline of the theme unless
`cross-references.color` or `underline` say otherwise; inside a link of the text, or with `link: false`, the pieces are
text. `PlainOf` writes the plain text of inline content with the references as they print, which the navigation marks
(contents, lists, bookmarks) and the alternative text of figures use.

A reference whose label is not registered yet is written as a placeholder and remembered. `FinishReferences` (called by
the paginator after the parts are laid out) reports each unregistered name once (`PM0039`) and sets `NeedsAnotherRun`
when a remembered reference names a label that is registered now, which is a reference that looked ahead. A page
reference sets `UsesPageReferences`; it writes the page label of its destination from the labels of the run before (`?`
until it has them), and `SetPageLabels` (called with the page labels of the finished layout) sets `NeedsAnotherRun` when
they are not the ones the run used. A reference to a target without a number is reported once (`PM0041`).
`Reset(keepLabels: true)` starts the next run with the labels of the last as the earlier generation, so that a forward
reference resolves; the numbers cannot change between runs, because a reference changes only the width of a line.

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
`LineBreaker.NaturalWidthsLadder` (plus the padding) and asks `TableLayouter` for the widths of every column at the five
rungs of the break ladder (`MeasureColumnTiers`) and for the widths that fit the frame (`Fit`: the relative widths of
the source when they cover every column and the table can keep its whole words in them, otherwise the content; a
full-width style fills the frame). The cell text has the `table.break-tokens` flag. When the fit is at the character
rung (some word has to be broken between characters) a warning (`PM0027`) is reported with the message that words are
broken between characters. When even one character per line does not fit in every column (rung 6) the layout scales the
text of the table by the scale of the fit (the size of the text and of the header text, letter spacing, rise, inline
pictures, and the cell padding: `ScaleTableStyle` and `ScaleItems` on the already flattened items, so the structure is
not planned twice), measures and fits again, at most four passes (the scale is applied with a margin of 0.1 percent so
that rounding never leaves the floors wider than the table), and reports `PM0027` once with the distinct message that
the table cannot fit one character per line in every column, that text is scaled, and that a landscape part or fewer
columns help. A table whose floors fit is never scaled. The code spans of a cell take the `inline-code.break-tokens`
flag, other text of a paragraph, heading, or caption the `typography.break-tokens` flag (`CreateRunStyle`). Third it
places the caption above or below as the style says. A style that gives a percentage width makes the frame passed to the
column allocation that share of the frame width (the table stays at the left edge and its columns fill that width);
every other style passes the whole frame. Then it builds the rows of every table row: each cell is wrapped to its width
less the padding on its left and right, the table row gets one row per line of its tallest cell, and every line carries
the fills (header fill, stripe on every second body row, starting with the second row or, for `stripe-start: odd`, with
the first), the lines of the border mode (along the rows, frame, grid, or vertical; no vertical line across a spanning
cell; header rule and outer border of their own widths; the top, bottom, and side lines of the frame in the frame color
of the style, which is the color of the lines unless the style gives one), and the text of every cell on that line
aligned in its column inside the padding. The vertical mode draws the lines of the frame and a line between every two
columns on every row and the lines along the top, under the header, and along the bottom, but none between body rows.
The padding of a cell is read by side (`PadTop`, `PadRight`, `PadBottom`, `PadLeft` of the style, which are the vertical
and horizontal padding unless the style has four sides of its own): the first line of a row adds the top padding and the
last line the bottom padding to its height. A line that holds an equation is as high as the equation needs (see *TeX
math*), so the height of a line of a table row is the line height plus the largest growth of the equations of the cells
in it, and the text of the cells of that line shares one baseline. A cell with fewer lines than its row is moved down
for the middle and bottom alignment by half or all of the missing lines, counted in half lines (an integer, so that no
rounding error builds up): the line that starts in a line of the row is found from the shift, and a half line is a
distance inside that line (`RowText.Top`), because nothing clips the text of a row; a row that holds equations is
shifted by whole lines (the shift is rounded down to a whole line), so that every line of a cell stays in its own line
of the row. The alignment of a cell (`CellAlignment`) is the `header-align` of the table style for a header cell when
the style has one; otherwise it is the alignment that the source gives the column of the cell (`ColumnAlign` of the
table: a Markdown marker, which includes an explicit left, or the alignment of a column of a generated table), then the
`align` of the table style, then left. A column with no marker is `ColumnAlign.Default`, and a cell beyond the declared
columns has the default alignment too. A header cell without `header-align` therefore follows the data cells of its
column, and a table of a theme that has neither key is placed as it always was. Wrapped text is aligned line by line.
The text never leaves the table row, which is kept whole. An empty cell gets a `RowCellAnchor` on the first line so that
it exists in the structure, and so does every cell whose first line of text is not in the first line of the row (a short
cell of a middle or bottom aligned row): every cell of a row is then begun in column order on the first page of the row,
whatever the alignment. Without the anchor the element of a short cell began only where its text starts, after the
element of a long cell that began on the first page (the cells of the row in the wrong order in the structure), and a
row that a page break cuts could get a second element for a cell that continues (see `StructureTagger`, issue 77). The
anchors draw nothing, so the page layout is unchanged. The structure node of the table carries `SourceName` and `Line`
of the Markdown table (`TableBlock.SourceName` and `Line`), so that a finding about the table in the finished file can
name the place in the source. A table row is kept whole (all lines but the last keep with the next, so a page break
falls between table rows), the header stays with the first body row, a last row stays with a caption below, and the last
line of a body row carries the body index and the body row count as its group position. When the style repeats the
header, an artifact copy of the header rows (no gap, no structure) is stored in the `TableFlow` that all rows of the
table share, for the paginator to draw at the top of a page that continues the table. Every option of the table style
that is not written has the value of the old behavior (the same arithmetic, so that the output of an unchanged theme is
byte for byte the same), which the tests state by comparing the rows of a style that states every default with those of
a style that states none.

##### Figures

`LayoutFigure` asks `ImageLibrary.TryGetPicture` for the picture twice: first without a width to learn its natural size,
then with the width in points that it will be placed at, so that a picture that is drawn as pixels is drawn sharply (a
vector drawing is the same for both asks and is sharp at any size). The first ask of a picture that cannot be a drawing
is answered with the natural size alone and nothing is drawn, so that a picture of any natural size is placed, and the
pixels are drawn once, for the second. The size is `FigureSize`: the size the author asked for (a width and/or height,
as a length or percentage of the frame or content height), or the natural size at 0.75 points per pixel, scaled to keep
the proportions, never wider than the frame and never taller than the maximum height of the figure style. The natural
size of a vector drawing, and of the pixels of a vector source that could not be a drawing, is the natural size that
CanvasNet gives the picture, so the row has the same size, and the pages the same breaks, whichever way a picture is
drawn. Notes of the renderer become informational diagnostics (the note of a picture whose pixels are drawn at a lower
resolution than the style asks for, because of a limit, is one of them, an information that does not fail a strict
build). When the library says that a picture could not be a vector drawing (`Picture.FallbackReason`), one warning with
the code `PM0038` is reported once for the figure: the message "The image 'name' is drawn as pixels, not as vectors:
..." (or "The diagram (.mmd) is ..." for a diagram) with the reason, and the source and line of the figure. It is a
warning, not information, because a vector drawing was lost although the picture is complete; the compiler makes it an
error in a strict project (`ApplyStrictToLayout`). When the picture is drawn without a file that it links (an image of
an SVG that the content resolver refused or that is missing: `Picture.Problems`), one warning with the code `PM0024` per
file is reported, with the reason that CanvasNet gave ("A file that the picture links cannot be used: ..."), and so is a
parameter or an attribute that the kind of picture does not use (`PM0044`); the figure is still placed, and a strict
project makes each an error as well. The messages name the picture with its fragment ("The image 'report.pdf#page=2'"),
and an image in a line of text reports the same. A picture with alternative text (or a caption, which then serves as the
text) gets a figure element; a picture with neither is decoration without an element. The picture is one row (holding
the image or the drawing) that stays with a caption below it; a caption above is laid out first and stays with the
picture. The picture is aligned as the style says. A picture that cannot be used is replaced by `FallBack`: a warning
with the code of the problem (`PM0024`, `PM0025`, or `PM0026`), source, and line is reported and the source of a diagram
is laid out as a code block, or a line `[Image: name]` as a paragraph; such a figure takes no number. The natural size
that the library gives a picture already includes the `scale` or `size` of its options, so `FigureSize` needs nothing
more: a figure is placed at the scaled size unless the author asked for a width or a height.

##### Inline images

A picture inside the text of a paragraph (an `InlineImage`) is placed on the line (`BlockLayouter.InlineImages.cs`).
`LayoutParagraph` sets the context of the paragraph (its frame and the height of a line of text) while it flattens the
content, and `Flatten` hands each `InlineImage` to `FlattenImage`; an image anywhere else (a heading, a caption, a table
cell, which the parser does not produce) is written as its alternative text. `FlattenImage` loads and sizes the picture
as `LayoutFigure` does (`ImageLibrary.TryGetPicture` twice, `FigureSize`, the same `PM0024`, `PM0025`, `PM0026`, and
`PM0038` reports with the source and line of the paragraph), with the height of a line of text when the author gave
neither width nor height nor a `scale` or a `size` (`PictureOptions.ChangesSize`: a picture with one of them keeps the
size that the library gives it, limited to the frame like any picture), and adds an `InlineImageItem` of the width of
the picture to the items; a picture that cannot be used is reported and its alternative text, or `[Image: name]`, is
written in its place. A described picture gets a figure element that is a child of the element of the paragraph; a
picture without alternative text has none (an artifact). `LineBreaker` breaks the items as it breaks text (the picture
is a word), and `AppendText` cuts each line that holds a picture segment with `ImageLineItems` into the row items of
that line, in the order of the sentence: the pieces of text (`RowText` at the x position that the alignment offset, the
widths of the segments before it, and the extra space of a justified line give) and the pictures (`RowImage` with the
flag `Inline`). The bottom of a picture is on the baseline; a picture taller than the room above the baseline makes the
row grow by the difference (`FlowRow.Height` is the line height plus the growth) and the pieces of text are moved down
by the same amount (`RowText.Top`), so that a row is never drawn over the one above it. A picture that hangs under the
baseline (an equation, see *TeX math*; `InlinePicture.Descent`, 0 for an image) makes the row grow downward as well, by
what its depth is more than the room that the line has below its baseline (`growDown`, which `ImageLineItems` returns
beside `grow`); the text does not move for it, and the row of a line without a picture, and the row of a line whose
pictures are images, are what they were. The paginator places an inline
picture in the order of the row (`PlaceRows`), between the text before and after it, so that the structure tree reads
text, figure, text; the renderer and the structure tagger are not changed (a figure element that is a child of the open
paragraph element is begun and ended around the picture).

##### TeX math

TeX math is drawn by `BlockLayouter.Math.cs` with the `MathRenderer` unit, which the layouter makes when it meets the
first equation (`Equations`, with the font library of the layouter). The renderer gives a drawing and the width, the
ascent, and the descent in points, or no drawing and the reasons (see *MathRenderer Design*).

*Inline math.* `Flatten` hands each `InlineMath` to `FlattenMath`, wherever inline content is laid out as text: a
paragraph (also in a list item, a quotation, an admonition, a footnote, a definition, and emphasis), a heading, a table
cell, a caption, a definition term, link text, and the entries of the table of contents and the lists (see *Places of
math*). The equation is rendered in inline style at the font size and in the color of the text around it
(`RunStyle.Size` and `RunStyle.Color`, so that the math of a heading is as big as the heading; a display equation that
stayed an inline, in a heading, a cell, or inside emphasis, is set in inline style too, because such a place has no row
to center it in), and added as an `InlineImageItem` of its natural width whose `InlinePicture` has the ascent as its
height, the descent as its `Descent`, the drawing, and a `Formula` structure element with the TeX text as its
alternative text; the element is a child of the element of the text (the paragraph, the heading, the cell, the caption,
the label of the term) or, in link text, of the link element (`RunStyle.Link`). A picture that is wider than the room it
is broken in is scaled to it where the lines are broken (`FitPictures`, called by `AppendText`, by the cells of a table,
and by the entries of the contents), because only there is the width known. The line breaker treats it as a word (see
*Inline images*), the baseline of the equation is the baseline of the line, and the row of its line grows up by what the
equation rises above the text and down by what it hangs below the room under the baseline (`PictureGrowth`, the
`growDown` of `ImageLineItems`), so a fraction or a sum with limits is never drawn over the row above or below it, in a
paragraph of several lines as well. A line without math is laid out as before. The context of a paragraph is saved and
restored around the layout of the paragraph, because a footnote reference lays the paragraphs of its note out in the
middle of the paragraph that holds the reference, and the images and equations after it must still see their paragraph.

*Places of math.* Each place lays its inline content out with `Flatten` and `AppendText` (or the line breaker of its
cells), so an equation follows the style of its place: a heading (`LayoutHeading`: the number column of a numbered
heading follows the text that a tall equation moved down, so the number and the text keep one baseline), a caption of a
table or a figure (`BuildCaption`), a definition term (`LayoutDefinitionItem`, the formula is a child of the label
element), the paragraphs of a definition, a list item, a quotation, an admonition, and a footnote. In a table
(`BuildRowSlices`) the lines of a cell are cut into row items like those of a paragraph, and the height of a slice,
which is one line of the tallest cell, is the line height plus what the equations of the lines in that slice need above
and below the text (`PictureGrowth`); the text of every cell in the slice stands on one baseline (`minGrow` of
`ImageLineItems`, the plain `RowText` of a cell without equations is moved down by the same amount), a cell that is
aligned to the middle or the bottom is shifted by whole lines in a row that holds equations (it is shifted by half lines
in every other row, as before), and a row without equations is built exactly as before. The column widths count the
width of an equation as the width of a word (`LineBreaker.NaturalWidthsLadder`, whose natural width counts half of
it), and a picture that is wider than its cell is scaled to the cell, so a cell with math is not squeezed to nothing and
`PM0027` is not reported for an equation that fits at half its size. The entries of the table of contents and the lists
lay their titles out as text (see *Table of contents*), so the title of a heading or a caption that holds math is drawn
there too: `NavMark.Content` carries the inline content of such a title and `NavMark.Origin` its block, and
`FlattenTitle` adds the text of the title as plain text and each equation as a formula inside the link of the entry; the
problems of the equations were reported where the heading or caption is laid out, so `FlattenTitle` reports nothing
again.

*Link text.* The formula of an equation in link text is a child of the link element, `ImageLineItems` gives its
`RowImage` the link (`RowImage.Link`, set only when the element of the picture is a child of the link of its segment),
and the paginator hands it on (`PlacedImage.Link`), so the renderer adds a clickable area of the link over the equation
(see *PdfRenderer Design*). The text before and after the equation has the same link element, so it stays one link.

*Plain texts.* Where a title is a plain string the TeX source as typed, with the dollar signs, is the text and nothing
is reported (`InlineMath.PlainText`, `PlainOf`): the mark that the page furniture reads (`HeadingMark.Text`), the text
of the destination (`NavMark.Text`, which the outline shows), the title of a cross-reference label of a heading or
caption (`LabelEntry.Title`; the title of an equation label is its TeX without dollar signs), and the alternative text
of a figure with a caption. A table of contents that is plain text would take the same string; the table of contents of
PrintMark is laid out as lines of text, so it draws the math (see above).

*Display math.* `LayoutMathBlock` lays out a `MathBlock` as one row that the paginator never splits (a group of one
line). The paragraph structure element of the row holds the `Formula` element and the number. The equation is rendered
as display math in the body style (the list line height inside a list), scaled to the room that the frame leaves beside
the number (the width of the number and a gap of 12 points), and centered in the frame, moved to the left only as far as
the number needs. The row is as high as a line of text at least, above and below the baseline of the equation, with the
spacing before and after of the body text (none in a tight list).

*Equation numbers.* Only an equation with a label is numbered. The counter counts the labeled display equations of the
document in order, and the number is printed as `(n)` in the body text style against the right edge of the frame, on the
baseline of the equation. The label (`eq:name`) is registered with `RegisterLabel` as a target of the kind
`LabelKind.Equation` with the number `n`, the destination `pm:equation-n` that is the `Anchors` entry of the row, and
the TeX text as its title, and a second equation with the same label is refused and reported as `PM0040`, so `@eq:name`
and `[@eq:a; @eq:b]` resolve like any other reference, with the prefixes `Equation` and `Equations` of the theme
(`ReferencePrefix("Equation", "Equations")`), a reference before the equation on the second run (the numbers cannot
change between runs). `Reset` sets the counters back to 0. There are no theme keys of its own: the equation uses the
body style, the cross-reference style, and the color of the text.

*Math with a problem.* An equation that cannot be drawn is written as its TeX source as typed, with the dollar signs
(a display equation centered on its row, with its number after it when it has a label, and the label registered all the
same), and reported as `PM0045`, a warning, with the reasons of the renderer, the source quoted (at most 60 characters),
and the line, in every place where math is laid out. A place that cannot hold a picture is not a problem and reports
nothing (see *Plain texts*). Nothing the author typed is lost.

##### Signatory blocks

`BuildSignatoryLayout(request, gapBefore)` builds the rows of the groups of signers without changing the state of the
layouter, so that a cover layer can use it too, and records for each group drawn where its heading starts and where each
of its signers starts (`SignatoryRowSet`, with one `SignatoryGroupSpan` for each group); `BuildSignatoryRows` is its
rows only, and `AppendSignatories(request)` appends them to the rows laid out before (the heading of a part) and returns
all rows. `RestAfter(request, layout, shownRows)` turns a cut after the first rows into the request for the signers that
remain: a signer is shown when its first row is shown (its rows stay together), the groups that still have signers keep
only those, with their document numbers, a group that was started is marked in `ContinuedGroups`, a group without
signers remains when its heading was not shown, the groups of the whole are kept in `MeasureGroups` (so that the widths
of the columns of a continuation are those of the first page), and nothing is returned when every signer is shown. An
optional title is laid out first. Groups without signers are left out unless the group is shown when empty or the
surface names its groups; they are then a heading and the empty text with its fields expanded. For each group the
heading is laid out, then, when the theme has column headers, a header row, then one row per signer. The columns are
measured over `MeasureGroups`, else all groups drawn (`ColumnPositions`: header and text widths through `TableLayouter`,
with the weights of the columns as relative widths, always filling the width), so that the groups of one surface line
up; a squeeze reports `PM0027`. A signer row is as high as the least row height or its tallest cell; a line column draws
a signature or date line (a `RowBox`) and an empty cell anchor; the text columns show the values of the signer. When
anchors are on an invisible `RowText` marked as decoration is placed on every signature and date line with the pattern
expanded by `SignatoryModel.Expand`, and when signature fields are on a `RowSignatureField` named from the pattern is
placed above the signature line. The heading (and, for a table, the header row) of a group are repeated as artifact
copies in the `TableFlow` of the group, unless the theme turns repeating off, so that a group that rolls over to the
next page is labeled. The text of the repeated heading is the heading followed by the continued marker of the theme
(`SignatoryStyle.ContinuedMarker`, default `(continued)`, after a space; an empty marker adds nothing); the heading that
a request marks as continued has it too, and a heading that already has it is not marked again. The style of a heading
or empty text is found by name (`h1` to `h6`, `body`, or a custom style); a name the theme does not define gives the
body style and is reported once (`PM0032`). The signer tables share the table style with the tables of the text: they
read the sides of its padding (`PadTop` to `PadLeft`, which are the symmetric padding unless the style has four sides)
and the color of its frame, so that the rows of an unchanged theme are the same, while `valign`, `stripe-start`, and a
percentage `width` apply to the tables of the text only (a signer table always fills its width and has no stripes). The
signer table takes `header-align` and `align` too (`SignatoryAlignment`: a header cell takes `header-align` when the
style has it; every other cell, and a header cell without it, takes the `align` of its column when the theme gives one,
then the `align` of the style, then left), as the revision history does through `ColumnAlign` of its table.

A group whose heading is hidden (`SignatoryStyle.ShowsHeading` is false: `signatories.group-headings: false`, or the
`show-heading` of the group) has no heading block at all: `BuildSignatoryLayout` adds no heading row, makes no repeated
heading (so the `TableFlow` repeats nothing in the stacked layout and only the column header in a table, also for a
group in `ContinuedGroups`), and never applies the continued marker, so no text of any kind stands in the place of the
heading. `SignatoryGroupSpan.FirstRow` is then the first row of the first signer (or the column header). The first row
of the group takes the space that the heading would have left: the space after the heading style when the heading is
shown, else the space the caller (or the title) leaves for the first group, the signer gap or the space left by the
group before it, whichever is greater, for a later group of the stacked layout (so two groups are as far apart as two
signers), and the space after the table for a later table (`HiddenHeadingLead`). The same space is used for the empty
text of a group without signers, which is printed without its heading (a group can choose `show-heading: true` to keep
it). The `{group}` field reads `Signer.GroupHeading`, the heading text of the definition, and so is the same whether the
heading is drawn or not. The cut that `RestAfter` makes and the layer cut (`PlanSignatories`) work on the rows and the
signer rows as before, so a cut anywhere continues every signer once. When `SignatoryRequest.PageHeight` is set (the
part, and the continuation pages of a layer), each chain of rows that must stay together (a heading, a column header,
and the first signer of a table; the heading and the rows of the first stacked signer; the rows of any other stacked
signer) that is taller than the page is reported once as `PM0022` (Warning) with the name of its signer (or the group),
and still laid out: a block that no page can hold is split where it stops fitting and never dropped.

When `SignatoryRequest.RepeatTitle` is set (the continuation pages of a layer, whose title every page that continues the
layer shows), `BuildSignatoryLayout` also lays out that text in the style and at the width of the title and returns it
as `SignatoryRowSet.RepeatTitle`: artifact rows that are not part of `Rows` (decoration with no structure element, like
the repeated heading, so the tagged title stays the one that `Title` makes), each keeping with the next row, with the
space the title style leaves below it as `RepeatTitleGap`. It is not a `TableFlow` header, because that is repeated only
on a page that starts inside a group, while the title belongs on every page whatever its first row is (a new group, a
signer of a group whose heading is hidden). The height of the rows and the gap are taken off the page height that the
oversized-block report measures, since every page after the first holds them. The layer's first page and the part do not
set it. `SignatoryRowSet.TitleRowCount` is the number of rows at the start of `Rows` that are the `Title` (none without
a title), so that the paginator can set the title apart from the blocks when a layer puts the title above its box.
`SignatoryRowSet.TitleGap` is the space after of the title style (the space below the title; 0 without a title), which
the paginator gives to the row under the title on the first continuation page, whether the title stands above the box
or inside it, so that the gap there is the same as on every later page.

###### Stacked signatory blocks

When the theme (or the layer, through `SignatoryRequest.Layout`) chooses the stacked layout, `BuildSignatoryLayout`
makes no table: the columns are not measured, the heading of a group is an ordinary row, and each signer is laid out by
`BuildStackedSigner` as the rows of the row templates (`SignatoryStyle.Rows`, or `SignatoryRequest.Rows` of a layer) in
the block style named by `RowStyle`. The heading rows and the rows of every signer of a group share one `TableFlow`
whose repeated header is the heading (with the continued marker, as decoration), so that a page that continues the group
starts with it, unless the theme turns `repeat-headings` off. One `Division` structure element is made for each signer
and one `Paragraph` child for each row of text. The rows of a signer keep with the next row (the last does not), the
space above the first row is the space after the group heading (first signer) or the signer gap, and the space after the
last block is that of the row style.

The chain of rows that keep with the next one (the heading of the group with the first block, and the rows of each
signer) is what keeps a signer block whole: the paginator moves the whole block, and the heading of the group with the
first block, to the next page when it does not fit the rest of a page. This is the only mechanism; a block (or the
headings with the first block) that is taller than the whole content area cannot be kept whole, and the paginator then
breaks where the content stops fitting and never drops a row; the layouter has reported it as above (see *Paginator
Design*). A layer, whose box has a fixed height, hands the signers that do not fit on to the pages after it (see
*PageLayerPainter Design*).

`ReadRowAtoms` expands a template: `FieldTemplate.SplitSpans` cuts it into character styles first, and each piece is
then scanned for braces. `{{` and `}}` are literal braces, a field is expanded alone with a `SignerFieldContext` (the
built-in fields `group` (the group heading), `index`, and `n` from `SignatoryModel.FieldValue`, replaced by a key of
the signer of the same name, over the metadata of the document, and the late fields of the surface; `MissingField`
notes are left out here, see below), and the name of a line token (`SignatoryLineToken.TryParse`) becomes a line
atom. A row without a line token is
dropped when it has fields and none of them has a value (an empty value, a field that neither the signer nor the
document has, or both; literal text in the same row does not keep it), and when its text is white space only; it stays
when it is literal text only, has a field with a value, or is `{{x}}`. A row with a line token is never dropped. A row
without a line token is broken by `LineBreaker` like a paragraph (alignment of the row style). A row with line tokens is
`BuildLineRow`: `CutRow` makes the pieces (texts without the white space at their ends, which becomes gaps, and lines of
the length of their token, of `line.length` when it has none, `n` underscore widths for `ch`, whole underscore
characters in the underscore style), the lines are shortened in proportion when the row is wider than the block, a row
still too wide is reported (`PM0032`), and the pieces are placed from the left edge (or as the row style aligns them). A
letter spacing can make an underscore narrower than 0.5 point (or as wide as nothing): then a length in points gives one
underscore, a length in characters keeps its count, and no line has a negative width. A rule is a `RowBox` of the
thickness of the line below the baseline by `line.drop`; underscores are a `RowText` marked as decoration (an artifact)
in the color of the line. The first signature line and the first date line of a signer carry the anchor (a decoration
`RowText`, as in the table) and the signature line the signature field (a `RowSignatureField` under the division of the
signer, whose height the row makes room for); texts belong to the paragraph of their row.

A text field can carry a width (`{group:60pt}`, `{name:30ch|none}`, `{company:2in}`) and `{gap:60pt}` reserves empty
space. `ReadRowAtoms` opts in to widths in `FieldTemplate` (`widths: true`), so that `Expand` and `ResolveGroups` use
the name without the width; it expands the field as before (the value, the default, the line breaks, the rule for an
empty value, and the count that decides whether the row is left out), and, when the text after the colon is a width
(`SignatoryRowWidth.TryParse`: `pt`, `mm`, `cm`, `in`, no unit, or whole characters with `ch`, which `ToPoints` turns
into points with the width of "0" in the style of the piece), makes a cell atom (`RowAtom.Width`) of that width, also
for an empty value so that the columns stay in place. `SignatoryRowToken.IsGap` recognizes a gap (the name `gap` with a
colon; a bare `{gap}` is a field) and `IsNotAField` joins it with the line tokens, so that neither counts as a field of
a conditional group or is checked by `ReportUnknownRowFields`, which lists names without widths, so `{group:60pt}` is
the field `group`. A malformed width is not an atom: the field is written without a width and a gap is left out, so
nothing is dropped, and `ReportBadRowWidths` (the same once-for-each-template pass as the unknown fields) reports each
distinct malformed width of each template once with `PM0016`, a warning, and an error when the surface is strict.

A cell can carry an alignment word after its width (`{group:80pt:right}`): `ReadRowAtoms` reads it with
`SignatoryRowAlign.TryParse` (left, center, or right; no word is left) into `RowAtom.Align`, and `CutRow` copies it to
the `RowPart`. `BuildLineRow` places each line of the cell at `x + AlignmentOffset(part.Align, part.Width, line width)`,
so wrapped text is aligned line by line inside the width, while the piece still advances by its width: the lines, the
anchors, and the signature fields that follow start at the same x in every row, and the offset of the whole row by the
alignment of the row style is unchanged. A word that is not one of the three is not an alignment: the field is aligned
left, and `ReportBadRowAlign` (the same pass as `ReportBadRowWidths`, for a field whose width is valid) reports each
distinct field, width, and word of each template once with `PM0016`, a warning, and an error when the surface is strict.
An alignment without a width (`{group:right}`) is read as the malformed width `right`, and a gap has no alignment
(`{gap:20pt:right}` is a malformed gap width), so both are reported by `ReportBadRowWidths`.

A row that has a cell or a gap is laid out in columns by `BuildLineRow` (a row that has a line and neither keeps the
natural widths of the texts, the proportional shortening of the lines, and `PM0032` of before, and a row with neither is
a paragraph). `CutRow` cuts the atoms into the pieces from left to right: a gap and a cell take exactly their width; the
text of a cell is broken by `LineBreaker.Break` into the width (at spaces and separators first, then between characters,
so a text that is longer than its width wraps and is never cut, and a letter that is wider than the width stands alone
and overflows), so shorter text stands at the left edge of its width; other texts keep their natural width. When the row
is wider than the block, `WrapLastText` breaks the last text (when only empty space follows it) in the room that is left
to the right edge, hanging at the place where it starts. A text that holds a line feed (a break of a value, which
`FieldTemplate` makes) is broken the same way whether the row is wide or not: `BuildLineRow` calls `BreakAtLineFeed`,
which hands the last text to `WrapLastText` (so `LineBreaker.Break` ends a line at each line feed, drops the white space
around it, and starts the next line at the x where the text starts, after the gap, the cells, or the lines before it).
`CutRow` marks such a text (`RowPart.HasLineFeed`) and makes its one-line segments from `FlattenLineFeeds`, which turns
every run of white space that holds a line feed into one space: a line feed that is not honored (a text before a line or
a field with a width, or a text that has no room, less than a point) is a space and never nothing, so a block scalar
never joins two words. The cases that the tests pin down (`BlockLayouterSignatoryLineBreakTests`): a value that has a
line feed and is also too long wraps each part in the room, every line at the same x; several line feeds, and an empty
line between two of them, give one line each (the empty line keeps its height); a line ending of Windows or a lone
carriage return is turned into a line feed by `FieldTemplate.WithLineBreaks` before the layout and so breaks the same
way; and only the last text breaks, a line feed of an earlier text of the row being one space. The cell of a field with
a width is unchanged. The row is as tall as its tallest cell, the lines, anchors, and signature fields are laid out on
the first line of text (the height of the text of one line is that of a row without wrapping, so the lines of all
signers have the same x and the same offset from the top of their row), and each wrapped line is a `RowText` of the
paragraph of the row, in the order of the cells, so the reading order is left to right. The row is one `FlowRow` that
keeps with the rows of its signer. The table layout, the group headings, the empty texts, the anchors, and the names of
signature fields do not read widths.

The `RowGap` of the signatory style (`signatories.row-gap`, 0 by default) is the space between the row templates of one
signer: `BuildStackedSigner` sets `GapBefore = RowGap` on the first row of every template after the first template that
produced rows (a template that is left out has no rows and so adds none; a template that wraps has the gap above its
first line only and keeps its line height inside). The first row of the signer keeps the space that the caller states
(the space after the group heading or the signer gap), and a gap of 0 leaves every row as it was. The table layout
ignores the key.

`ReportUnknownRowFields` runs once for each call of `BuildSignatoryLayout` that draws a stacked layout with at least one
visible group (also when no signer is listed), before any row is built. For each row template it reads the field names
with `FieldTemplate.FieldNames` (the line tokens are not fields), so a field inside a conditional group that is left out
for every signer is checked too, and reports with `MissingField` (PM0015, through `ReportPlace`: at the file and line of
the nearest key of the field that exists in the metadata, as `FieldContext.PlaceOfField` gives it, so `{author.0.email}`
with only `email` absent names the place of `author.0`, else (a key set in no file) at the place of the metadata source
of the document itself, never the shared `metadata` key of a project; a missing theme constant (`theme.x`) is at the
theme file and line of the template when `request.Fields.TemplateOrigins` knows it; with source `signatories` only when
no place is known) every name once that has no default (the empty default `{x|}` counts) and that is none of: `group`,
`index`, `n`, a late field, a field of the part (`part.` plus a name that `request.Fields.Part` has) or a constant of
the theme (`theme.` plus a name that `request.Fields.Constants` has), as the expansion resolves them (a misspelled
suffix is reported, because it would show nothing), a key of any signer of any group of the theme or `name`, `role`,
`company` (`SignatoryModel.KnownKeys`, from the metadata of the whole theme, not only of the groups drawn, so a layer
that shows one group does not warn about a key that only another group has), or a path (or wildcard) that the metadata
has. A malformed name is left to the expansion, which reports it as `BadField`. The severity is that of every missing
field, Info, and Warning when `request.Fields.Strict`, never Error: the layouter chooses it itself, because the central
escalation of strict mode (`PrintMarkCompiler.ApplyStrictToLayout`) names fixed codes and `MissingField` is not among
them (a missing field is never an error, in any stage). The table layout has no row templates and reports nothing.
Duplicate reports from the several passes are removed by the caller, as for every other diagnostic.

###### Empty text of a group

`EmptyTextRows` places the empty text in an area: the width of the block, or (table layout) from the text of the first
to the text of the last of the two columns that `empty-text.columns` names (the column edges less the cell padding),
narrowed by the left and right inset, aligned by `empty-text.align` or else by the empty style (`TextRows` takes a left
edge and an alignment for this). Columns that are not drawn in this order are reported once (`PM0032`) and the whole
width is used. A theme without the key gives the area and the alignment it always had. The stacked layout has no
columns, so it ignores `columns` (a setting of the table layout only), and `align` and `inset` do not apply to a group
that is laid out by `empty-rows`.

###### Empty rows of a group (stacked layout)

When the theme (`SignatoryStyle.EmptyRows`) or the request (`SignatoryRequest.EmptyRows`, the layer's list, which wins)
has row templates and the layout is stacked, a group with no signers is not given to `EmptyTextRows`:
`BuildSignatoryLayout` lays it out by `BuildStackedSigner`, the machinery of a signer, with three differences. The
signer is a placeholder (`PlaceholderSigner`: the group and its heading, no fields). The values are an
`EmptyGroupFieldContext`: the metadata of the document, `group` (the heading text, as for a signer) and `empty`, in
front of the late fields of the surface; the signer built-ins `index` and `n` are not defined there, and a key of the
metadata with one of these names is hidden from the context (`WithoutKeys`), so a metadata key can neither answer them
nor satisfy the check (they are reserved to the rows of a signer, and a default is used). And `{empty}` is the empty
text of the group made by `ExpandEmptyText`: its conditional groups are resolved, its fields expanded with the fields of
the surface, and its character styles taken off (`FieldTemplate.SplitSpans` pieces joined as plain text), so the text is
a value that `ReadRowAtoms` never reads again as a template, and the text of a group can never write a line token, a
gap, or a span into a row. Everything else is the machinery of the signer: `ReadRowAtoms` (widths, alignment, gaps,
conditional groups, spans), `BuildLineRow` for a row with cells (the last text wraps under its own start), the row style
(not the empty style, so the columns line up with the signer rows), the `RowGap` between the templates, the rows kept
together with the heading (`KeepWithNext` on every row but the last of the group), the `Division` per group, the flow of
the group on every row (with nothing to repeat), the space above the rows (`lead`: the space after the heading, or what
`HiddenHeadingLead` gives for a hidden heading, as for a signer) and the space after the group (that of the row style).

Nothing a signer is asked for is written for such a group. `ReadRowAtoms` is called with `dropLines` and leaves every
signature-line and date-line token out (so no rule or underscores are drawn, and a row of such tokens only is left out),
and anchors and signature fields come only from `AddLine`, which a line atom alone reaches, so none can be written. The
templates are checked before the groups are laid out (`ReportEmptyRowFields`, once for each name or token for each call,
as `ReportUnknownRowFields` is): a name that only a signer has (`name`, `role`, any key that the metadata does not have;
`group`, `empty`, late fields, `part.x` and `theme.x` that exist, and metadata paths are defined, and a default makes a
field deliberate) is `PM0015`, and the reserved names `index` and `n` (`SignerOnlyFieldNames`, the built-ins but
`group`) are `PM0015` also when the metadata has a key of the name, because the metadata is not asked for them; a
signature or date line is `PM0032` (the line is left out); the `PM0015` report is Info, and a Warning when the surface
is strict, as `ReportUnknownRowFields` chooses (never an Error) and is placed through `ReportPlace` like it, while the
`PM0032` report stays a Warning, and an Error
when the surface is strict. Widths and alignment words go through `ReportBadRowWidths` (`PM0016`) unchanged.
The field `{empty}` in the rows of a signer is reserved to `empty-rows`: `ReportUnknownRowFields` reports it (`PM0015`)
whatever the metadata or a signer has under the name, and adds that `{empty}` is a field of `empty-rows` only; so that
the report is true, `SignerFieldContext` hides the key `empty` of the metadata and of the signer (`WithoutKeys`) and the
field shows nothing, or its default.

`RestAfter` treats the rows of such a group like those of a group with a heading and no signers: they continue as a
whole when the first row of the group is not shown. A rest that has no row at all (every group in it has no signers and
no row, because the empty text is blank or the templates show nothing) is no rest, so `RestAfter` returns `null` and
no continuation page holds only the title; this holds with and without `empty-rows` (before 0.1.9 a theme without the
key got such a page when the empty text was blank and its heading hidden). A group without a row that stands in the
rest of groups that have rows stays in the rest, so the space after it, which the next group takes, is the same on the
continuation pages as it was in the layout. The table layout never reads the key, and a theme without it keeps
`EmptyTextRows` and its rows as they were; the one difference to 0.1.8 for such a theme is the page that held only the
title.

##### Generated parts (contents and lists)

`LayoutGenerated(kind, title, depth, items, labels, width)` lays out a table of contents or a list of figures or tables:
a title heading (not a destination, drawn with `Theme.TocTitleStyle` for a table of contents, and for a list with
`Theme.GetTitleStyle` of `list-of-figures-title` or `list-of-tables-title`, which fall back to `list-title` and then to
the contents title, so that a theme that names none of them draws its lists as it always has), then one entry per
destination of the kind (headings up to the depth for a table of
contents, captions for the lists). Every entry is one `TOCI` structure element holding one link to the destination whose
text is the whole line (number, title, leader, page label), so that the line is one clickable area. The number column of
each level is as wide as the widest number of the level plus 0.6 em (or, when the contents style states a `NumberGap`,
as wide as the gap of the level, never less than the widest number and one space, see *Number column floor*), titles
line up in the column after it, the page label is right aligned at the content edge, the leader dots of all entries end
at the same place, a long title wraps with the label on its last line, and every line of an entry but the last keeps
with the next. All widths include the letter spacing of the entry style. A page label that is missing prints as `0`; a
part with nothing to list shows its title only and reports a note (`PM0030`). Theme settings change an entry and none
changes the others. With `page-numbers: false` there is no label column: the label and the leader are not measured or
added, the title may use the width that the column would have taken, and the entry is still one link. The `connector`
adds, on the first line of an entry of one of its levels (table of contents only), a segment of the glyph and one space
in the color of the connector (else the color of the entry) before the number; the title and the lines of a title that
wraps then start after the glyph and the number column. The `Indent` of the style of a level (the `toc-N` style) is the
offset of the entry from the left edge in place of the step of the theme times the level less one. The letters of the
title of an entry change by the `text-transform` of the entry style (a list entry keeps its label, such as `Figure 1:`,
as it is), and so do the letters of the title of the part, before the text is made showable and measured; the numbers
and the page labels never change. A title that holds TeX math (`NavMark.Content` is set) is laid out from its inline
content instead of its plain text (`FlattenTitle`): the text of the title is the plain text of its parts, in the style
of the entry, and each equation is drawn at the size of the entry as a formula inside the link of the entry; the entry
is still one `TOCI` with one link, a line with an equation is cut into row items by `ImageLineItems`, its row is as high
as the equation needs (the connector hairlines follow the row), and the outline of the document keeps the plain text. A
title without math is laid out from its plain text as before.

*Number column floor.* Every level measures the widest raw number of the level (`numberWidth`, the number and 0.6 em)
and, next to it, what a stated gap needs at least (`numberNeed`, the widest number and the width of one space of the
entry font, with the letter spacing). Without a `NumberGap` the column of a level is the first (the default is
unchanged); with one it is `max(gap of the level, numberNeed)`, so that a gap that already passes is kept as it is
and a gap that is smaller than the numbers need is raised to the widest number and one space (the title always stands
one space after its number), not to the number and 0.6 em. The gap is applied to every level that has an entry (the
levels are collected from all entries, not only from those with a number): a level whose entries have no numbers has
`numberNeed` of 0 and so takes the stated gap as its column (the title of such an entry and the wrapped lines of its
title start there), and without a `NumberGap` such a level has no column, as before.

*Drawn connector.* A connector of the style `Line` reserves a width (`TocConnector.Length`, one em of the entry style
when the theme states none) in place of the width of a glyph and its space: the first line of the entry starts with a
spacer segment of that width (`AddSpace`, no glyph segment), then the number and the spacer of the column, so the
number, the title, and the wrapped lines (which start at `indent + length + column`) are that much to the right. On that
first line the row gets two items before its `RowText`, so that they are drawn under the text: a `RowStem` at
`x = indent` of the width of the connector from the top of the row (and over the space above it when the previous row
joins, see *Paginator Design*) to the bottom of the tick, and a `RowBox` for the tick, `length` wide, starting at the
stem and `tickTop = baseline - 0.26 em - width / 2` from the top of the row (the baseline of the first line of the
entry, the tick being about the height of the middle of the lower case letters). The stem ends at `tickTop + width`, so
that stem and tick form a corner. When another entry of its level follows (with only deeper entries between the two),
the stem instead runs on to the bottom of the row, and an open stem is drawn as a full-height `RowStem` in every row of
the entries between the two, wrapped lines included; the next entry of the level, whose own stem joins the row above,
ends it. The stems of the siblings of a level therefore form one continuous hairline (a tree), which ends at the tick of
the last sibling and is not drawn through the rows of a shallower entry. Only the first line of an entry has its own
tick; the color is that of the connector, else the color of the entry text. A connector of the style `Glyph` is as it
was, and draws no hairline.

*Leader pitch.* A `LeaderSpacing` of the contents style (the spacing of the `leader` map) replaces the leader unit (the
character and a space) by a run of the leader character alone: the pitch (the distance from the start of one character
to the start of the next) is `max(spacing, advance of the character with the letter spacing)`, so that characters never
overlap and a spacing of 0 is the tightest solid leader; the number of characters is
`floor((end of leader - page gap - end of the entry so far) / pitch)`, where the end of the leader is the widest label
less the page gap, which is the same for every entry, so every leader ends at the same x, and the characters are one
segment whose letter spacing is the letter spacing of the entry plus `pitch - advance`, as wide as `count * pitch`. A
space as the leader draws none, and without a `LeaderSpacing` the leader is as it was. In both forms the leader glyph is
made showable with the face of the entry (`Showable`, like the connector glyph and every other text) before it is
measured or drawn, once for each entry (the diagnostic is reported once for each glyph by the memory of `MakeShowable`):
a glyph that no face can show is replaced as any other text is (by a question mark) and reported as
a warning, so the pitch and the end of the leader are those of the glyph that is drawn.

##### Text transform

The transform of a style travels in `TextStyle.Transform`, which `CreateRunStyle` copies into `RunStyle.Transform`.
`AddText` is the one place that turns the text of the inline content of paragraphs, headings, list items, table cells,
captions, and their code spans into items, and it applies `TextTransforms.Apply` before `MakeShowable`, so the width
that the line breaker measures is the width that is drawn and the same text is tagged. The rule is the same everywhere:
an inline code span is text of the paragraph around it and follows the style of that text (the run style of the span
keeps the transform of the surrounding run), while a code block is never transformed (its layout uses the code style,
which has no transform, and `NormalizeCodeText` does not call `AddText`). The places that build their text without
`AddText` apply the transform themselves in the same order: the title and entries of a table of contents or list, the
group heading and the empty text of the signatories (`TextRows`), the column headers of the signer table
(`ColumnPositions` measures and `BuildHeaderRow` wraps the transformed text, with the table style), and the title of an
admonition. Heading numbers, list markers, the line numbers and lines of a code block, the page labels, and the data of
the signers (the cells of the signer table below its header) are not changed; the cells of the revision history are
table cells and follow the table style. The layout of the code block uses its own style, which has no transform.

##### Horizontal rules

A row of the rule thickness, with a rule across the frame width, and the spacing of the theme around it.

##### BlockLayouter.MakeShowable(face, text, source, line)

Makes the text showable through `FontFace.MakeShowable` (a character that neither the face nor any face of the fallback
chain has becomes a question mark; a symbol that another face has, such as a check mark, an arrow, or an emoji, stays as
written and is drawn with that face) and reports each distinct replaced character once, at the source and line of the
first place, as a warning, `PM0035`. The message names the fonts that were searched: the bundled fonts, with "or the
fallback fonts of the theme" when the library has theme fallback fonts (`FontLibrary.HasThemeFallbackFonts`), "or the
fallback fonts of the compilation" when it has host fonts (`HasHostFallbackFonts`), "or the fallback fonts of the theme
and of the compilation" when it has both, and, with
installed fonts on, "or of the installed fonts that may be embedded". For a character of a script that fonts commonly
cover (`SystemFonts.ScriptOf`: CJK, Hangul, Thai, Devanagari, Arabic, and the like) and with installed fonts off
(`FontLibrary.UsesSystemFonts` is false), the message gives the suggestions in the order of their reliability: first to
name a font that has the character in `typography.fallback-fonts` of the theme ("add a font that has it to" when the
theme or the host already has fallback fonts), with " or to 'CompileOptions.FallbackFonts'" added only when the host
has fonts, noting that the font is read from the theme (or given by the host, when the host has fonts) so the output is
the same on every machine, and then `--system-fonts` (`CompileOptions.UseSystemFonts`), warning that the output then
depends on the fonts
installed on the machine that builds the document; a character of no such script gets the plain message. Without host
fonts every message is exactly what it was before host fonts existed. With installed
fonts on, the character is one that no bundled, theme, or installed font has, and the message says so without the
suggestions. The code, the severity, and the replacement do not change. Characters that only control where a line may
break (the zero-width space) and the soft hyphen are not reported; they are not unsupported characters. The text that
goes to the line breaker (`AddText`, the inline text of paragraphs, headings, table cells, and inline code) is made
showable by `MakeShowableKeepingHints`, which makes the stretches between the two hint characters showable and keeps the
hint characters themselves, so that a font without a glyph for one (Liberation Mono has none for the zero-width space)
does not drop the author's hint; code blocks and the text of the header, footer, and layers are made showable as before.
The paginator uses it, through `FurnitureContext.MakeShowable`, for the header and footer and the text of layers, so
that a character is reported once for the whole document.

##### Cancellation

The constructor takes an optional `CancellationToken` (the token of the compilation; `Paginator` passes it from
`LayoutOptions.Control`). `LayoutBlocks` checks it at the top of each iteration, which is a block boundary: a part of
thousands of blocks, or of many diagrams, stops at the next block once the compilation is cancelled, and the
`OperationCanceledException` leaves the layouter without a partial result. The token is also given to the
`MathRenderer` of the layouter (see *MathRenderer Design*) and, through the `ImageLibrary` of the compilation, to the
drawing of pictures (see *ImageLibrary Design*).

#### Error Handling

Null arguments raise `ArgumentNullException`. A block of a kind the unit does not know is skipped with a warning
(`PM0007`) carrying its source and line, and the remaining blocks are laid out. Characters that cannot be shown are
replaced and reported. A picture, diagram, or style that cannot be used is reported and replaced as described under
*Figures* and *Signatory blocks*; a code block that is too wide and a table that is too narrow are reported and still
laid out; an equation that cannot be drawn is written as its TeX source and reported (`PM0045`). The unit never throws
for the content of a document: a problem is a diagnostic and a fallback.

#### Dependencies

- **LineBreaker**: breaking text and code lines, and measuring the natural widths of table cells.
- **FontLibrary**: faces, measuring, making text showable.
- **PageLayout**: the structure elements (`StructureNode`, `StructureKind`) that rows refer to.
- **TableLayouter**: the widths of the columns of tables and signer tables.
- **ImageLibrary**: the pictures of figures (as a vector drawing or as pixels, with the reason when pixels are used
  instead of a drawing, which it reports as `PM0038`).
- **MathRenderer**: the vector drawing and the measures of an equation, or the reasons why it cannot be drawn.
- **SignatoryModel**: the groups and signers of the signatory blocks and the expansion of anchor and field name
  patterns.
- **CodeHighlighter**: the tokens of a code block.
- **Theme** (Theming): all styles, the character styles, and the page geometry; **FieldTemplate** expands the empty text
  of a signatory group and splits it into spans.
- **DocumentModel**: the blocks and inlines. **Compiler**: the `Diagnostic` type with its codes.
- **ProjectFile**: the kind of a generated part (`PartKind`) that `LayoutGenerated` is asked for.

#### Callers

`Paginator`, which creates one layouter per document and uses it for every part (content, generated parts, signatory
parts, and the page furniture), and `PageLayerPainter`, which uses it to lay out the signatory blocks of a cover layer.
