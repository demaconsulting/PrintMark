### PageLayout

![Layout Structure](LayoutView.svg)

The PageLayout unit describes a laid-out document: the contract between layout and rendering. Its source file is
`Layout/PageLayout.cs`.

#### Purpose

A renderer must be able to draw the pages without knowing Markdown, themes, or line breaking, and layout must not know
about PDF. The unit holds the types that say everything that is needed: where each box lies, what it draws, and what
element of the document it belongs to.

#### Data Model

All types are immutable. The collections that a value holds (the runs of a `PlacedText`, the lines of a
`PlacedTextBlock`, the items of a `Page`, the pages, diagnostics, page labels, and outline of a `PageLayout`) are copied
into read-only snapshots when the value is created or assigned (a small helper in the same file does the copying and
rejects a null collection; the label ranges keep `null` for a layout that writes none), so changing the list that a
producer passed in afterwards does not change the value. Note that a `with` expression on the positional record
parameters sets the property directly and does not copy again; the producers do not use it on these collections.

- **`Area`**: left edge, top edge, width, and height in points, measured from the top-left corner of the page with the
  vertical axis pointing down; `Right` and `Bottom` are derived.
- **`PageLayout`**: the page setup (size and margins, from the theme), the pages in order (at least one), the
  diagnostics, `PageCount`, the ranges of PDF page labels (`Labels`, null when the document asks for none), and the
  bookmarks of the document (`Outline`, empty when there are none), and `PartCount` (the number of parts that the
  layout was made from, 0 for a layout that was made another way; the renderer and the checks report it as the part
  count of a compilation).
- **`Page`**: the one-based number and the items in drawing order. Layer decoration that goes behind the content comes
  first, then the content items in reading order, then the header and footer, then layer decoration in front. A page can
  carry its `Identity` (null when it was made without one) and its own `Geometry` (null for the size of the layout).
- **`PageIdentity`**: who a page is: physical index (one-based), side (recto or verso), the identifier and index of the
  part of its first content, role (first page of a part, body page, or inserted blank page), numbering run, number in
  the run, and the label as printed.
- **`PageLabelRange`**: a range of pages of the PDF page labels: the zero-based index of its first page, the numbering
  style (null for pages that have no number), the prefix, and the first number.
- **`OutlineEntry`**: one bookmark: the text (section number and heading), the depth (1 for a top-level heading), the
  name of the destination of the heading, and whether it is shown open.
- **`PlacedItem`** (abstract, with `Bounds`): `PlacedText` (one line of text), `PlacedRule` (a horizontal rule),
  `PlacedFill` (a panel or bar), `PlacedLink` (the clickable rectangle of a link on one line), `PlacedDestination` (a
  named place that links and bookmarks jump to; it draws nothing), `PlacedCellAnchor` (an empty table cell that belongs
  to the structure), `PlacedImage` (the picture of a figure or an equation: the PDF image of a picture drawn as pixels
  or the `VectorDrawing` of a vector picture, with its figure or formula element or none for a decorative picture, and
  the link that an equation in link text is the text of), `PlacedSignatureField` (an empty signature field with its name
  and table cell), and the decoration of page layers.
- **`PlacedDecoration`** (abstract, with whether it is drawn in front of the content, its opacity, and its rotation in
  degrees about the center of its box): `PlacedShape` (a filled and outlined rounded rectangle), `PlacedPicture` (a
  picture drawn into a rectangle that may be larger than the box that clips it), and `PlacedTextBlock` (the lines of a
  text layer clipped to a box, marked as a watermark or not).
- **`PlacedText`**: the baseline, the runs, the extra space added to each space by justification, the role (content,
  header, footer, or decoration), and the structure element (null for everything but content). `Text` joins the runs and
  `SpaceCount` counts the space characters.
- **`PlacedRun`**: text, face, size, color, left edge, width (including added space), underline, strikethrough,
  background, link element, letter spacing (points added after every character, included in the width; 0 by
  default), and rise (points above the baseline, negative below it, copied from the style of the segment; 0 by default).
- **`StructureNode`**: the role of an element (`StructureKind`: heading, paragraph, list, list item, label, list body,
  block quotation, code block, division (a note box), link, table, table head, table body, table row, table header cell,
  table cell, caption, figure, formula (an equation), table of contents, table of contents item, note (a footnote), and
  reference (the number of a footnote in the text)), its enclosing element, for headings the level as written
  (`HeadingLevel`) and the depth in the outline (`OutlineLevel`, never skipping a level), for links the target address
  (`Uri`) or the name of a destination inside the document (`Dest`), for table cells the number of columns they span
  (`ColumnSpan`, 1 otherwise), for a table the file and line of the Markdown source (`SourceName`, `Line`, 0 when not
  known), and for figures and formulas the alternative text (`Alt`, the TeX text of a formula). Elements are identified
  by reference: all lines of one paragraph point to the same object. A node may carry an identifier (`Id`), which a note
  needs.

##### Contract for the renderer

Items are drawn in list order. For a content item the renderer compares the path of its element (`PathFromRoot`,
outermost first) with the elements that are open and closes and opens elements to match before drawing, so that an
element that spans several lines or pages stays open. Text items with the role header, footer, or decoration, all fills
and rules, and all decoration of layers are decoration, not content, except that the text of a layer that belongs to the
document carries the role content and its own structure element. A justified line is drawn with explicit adjustments for
each space, using `ExtraSpace`; the runs already carry the positions after justification. A run that carries a letter
spacing is drawn with that spacing after every character; its width already includes it.

#### Key Methods

##### StructureNode.PathFromRoot()

Returns the element and all its ancestors, outermost first. Postcondition: the last entry is the element itself; the
first entry has no parent.

The remaining members are properties derived from the data: `Area.Right`, `Area.Bottom`, `StructureNode.Depth` (the
number of ancestors), `PlacedText.Text`, `PlacedText.SpaceCount`, and `PageLayout.PageCount`.

#### Error Handling

N/A - the unit holds data and derived properties; it validates nothing except that a collection that is copied into a
snapshot (see *Data Model*) must not be null, which raises `ArgumentNullException` (the label ranges may be null, and
the outline defaults to empty). Producers (the block layouter and
the paginator) are responsible for consistent values. The label ranges and the outline of a layout are init properties
that the paginator sets when it creates the layout; they are snapshots like the other collections.

#### Dependencies

- **FontLibrary**: `FontFace`, the face of a run.
- **Theme** (Theming): `Rgb` colors and `PageSetup`.
- **ProjectFile** (Project): the numbering style of a label range.
- **PageTemplate** (Theming): the side, role, and size of a page.
- **Compiler**: the `Diagnostic` type with its codes.
- **PdfKit** (Shared Package): the image of a picture. **SvgTranslator**: the `VectorDrawing` type of a vector picture
  (defined in `Layout/VectorDrawing.cs`, described in *SvgTranslator Design*; it holds no PDF type).

#### Callers

`Paginator` and `PageLayerPainter` create the layout and its items; `BlockLayouter`, `TableLayouter`, and `LineBreaker`
create and use the structure elements; the renderer reads the layout.
