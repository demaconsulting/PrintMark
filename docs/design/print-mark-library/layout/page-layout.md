### PageLayout

![Layout Structure](LayoutView.svg)

The PageLayout unit describes a laid-out document: the contract between layout and rendering. Its source file is
`Layout/PageLayout.cs`.

#### Purpose

A renderer must be able to draw the pages without knowing Markdown, themes, or line breaking, and layout must not know
about PDF. The unit holds the types that say everything that is needed: where each box lies, what it draws, and what
element of the document it belongs to.

#### Data Model

All types are immutable. The collections that a value holds (the runs of a `PlacedText`, the items of a `Page`, the
pages and diagnostics of a `PageLayout`) are copied into read-only snapshots when the value is created (a small helper
in the same file does the copying and rejects a null collection), so changing the list that a producer passed in
afterwards does not change the value. Note that a `with` expression sets the property directly and does not copy again;
the producers do not use it on these collections.

- **`Box`**: left edge, top edge, width, and height in points, measured from the top-left corner of the page with the
  vertical axis pointing down; `Right` and `Bottom` are derived.
- **`PageLayout`**: the page setup (size and margins, from the theme), the pages in order (at least one), the
  diagnostics, and `PageCount`.
- **`Page`**: the one-based number and the items in drawing order. Content items come in reading order, followed by the
  header and footer.
- **`PlacedItem`** (abstract, with `Bounds`): `PlacedText` (one line of text), `PlacedRule` (a horizontal rule),
  `PlacedFill` (a panel or bar), and `PlacedLink` (the clickable rectangle of a link on one line).
- **`PlacedText`**: the baseline, the runs, the extra space added to each space by justification, the role (content,
  header, or footer), and the structure element (null for header and footer). `Text` joins the runs and `SpaceCount`
  counts the space characters.
- **`PlacedRun`**: text, face, size, color, left edge, width (including added space), underline, strikethrough,
  background, and link element.
- **`StructureNode`**: the role of an element (`StructureKind`: heading, paragraph, list, list item, label, list body,
  block quotation, code block, link), its enclosing element, for headings the level as written (`HeadingLevel`) and the
  depth in the outline (`OutlineLevel`, never skipping a level), and for links the target address. Elements are
  identified by reference: all lines of one paragraph point to the same object.

##### Contract for the renderer

Items are drawn in list order. For a content item the renderer compares the path of its element (`PathFromRoot`,
outermost first) with the elements that are open and closes and opens elements to match before drawing, so that an
element that spans several lines or pages stays open. Text items with the role header or footer, and all fills and
rules, are decoration, not content. A justified line is drawn with explicit adjustments for each space, using
`ExtraSpace`; the runs already carry the positions after justification.

#### Key Methods

##### StructureNode.PathFromRoot()

Returns the element and all its ancestors, outermost first. Postcondition: the last entry is the element itself; the
first entry has no parent.

The remaining members are properties derived from the data: `Box.Right`, `Box.Bottom`, `StructureNode.Depth` (the number
of ancestors), `PlacedText.Text`, `PlacedText.SpaceCount`, and `PageLayout.PageCount`.

#### Error Handling

N/A - the unit holds data and derived properties; it validates nothing except that a collection that is copied into a
snapshot (see *Data Model*) must not be null, which raises `ArgumentNullException`. Producers (the block layouter and
the paginator) are responsible for consistent values.

#### Dependencies

- **FontLibrary**: `FontFace`, the face of a run.
- **Theme** (Theming): `Rgb` colors and `PageSetup`.
- **Compiler**: the `Diagnostic` type with its codes.

#### Callers

`Paginator` creates the layout; `BlockLayouter` and `LineBreaker` create and use the structure elements; the renderer
reads the layout.
