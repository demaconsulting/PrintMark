## Layout

![Layout Structure](LayoutView.svg)

The Layout subsystem turns a document and a theme into pages of positioned content: it measures text with the bundled
fonts, breaks it into lines, arranges every kind of block, splits the result over pages, and adds the running header and
footer. Its source folder is `Layout/`; the bundled font files live below it in `Layout/Fonts/thirdparty/`.

### Overview

The subsystem has five units, in the order in which data flows through them:

- **FontLibrary**: loads the bundled fonts, gives the face for a family, weight, and slant (`FontFace`), measures text,
  tells which characters a face can show, and replaces the characters it cannot show.
- **LineBreaker**: breaks styled inline text into lines that fit a width, with optional justification, and wraps
  preformatted text (code).
- **BlockLayouter**: turns the blocks of a document into rows (`FlowRow`): one row per line, with positions inside the
  content area, panels, bars, rules, spacing, the rules for where a page may break, and the structure element each line
  belongs to. Its supporting types are described in *BlockLayouter Design*.
- **Paginator**: the entry point of the subsystem. It asks the block layouter for the rows, splits them over pages,
  places them, and adds the running header and footer.
- **PageLayout**: the data types that describe the result: `PageLayout`, `Page`, the placed items, `Box`, and the
  structure elements (`StructureNode`).

The central design choice is that layout produces a *complete description of the pages* (positions in points from the
top-left corner, fonts, colors, structure) and nothing else. The renderer needs no knowledge of Markdown, themes, or
line breaking; layout needs no knowledge of PDF. Because `Paginator.Paginate` is a pure function of the document, the
theme, the fonts, and the title, a caller that needs page numbers (a table of contents) can run it twice, and
new block kinds add row and item kinds without changing the renderer's view of a page.

### Interfaces

Exposed (internal to the assembly): `Paginator.Paginate(document, theme, fonts, title)` returning a `PageLayout`; the
`PageLayout` data types; `FontLibrary` and `FontFace` (the renderer draws with `FontFace.Font`, the same font object
that layout measured with). `LineBreaker` and `BlockLayouter` are used inside the subsystem and by their tests only.

Consumed: the document model (`Document` and its blocks and inlines), the theme (`Theme` and its parts, including the
bundled family names), `Diagnostic` and its codes (Compiler), the bundled Liberation Fonts (runtime OTS), and PdfKit
(Shared Package) for loading and measuring the fonts.

All coordinates are in points (1/72 inch) from the top-left corner of the page with the vertical axis pointing down.

### Design

The diagram below shows which unit uses which; most units also use the theme and the document model, which are left out
of the diagram.

![Layout Dependencies](LayoutDependenciesView.svg)

`Paginator.Paginate` works in three steps. First it creates a `BlockLayouter` and asks it for the rows of the document.
Second it splits the rows over pages: a page takes rows until the next one does not fit, and the break is then moved
back to the latest position that the rules allow (a row that asks to stay with the next one, such as a heading line, is
never separated from it, and a paragraph is only split where at least two lines stay on each side). If no allowed
position exists the page breaks where the content stops fitting, so that layout always ends and no row is dropped. A
row that is taller than the whole content area is placed alone at the top of a page and extends beyond the bottom of the
content area; it is the only content that may leave the area. Third
it places the rows of each page one below the other and turns them into placed items, adds the link rectangles, and adds
the header and footer with their fields filled in.

Nested content (lists and quotations) is moved in from the left by an indent that is reduced when the nesting has used
up the width, so that content stays between the margins however deeply it is nested. Code blocks keep every character,
space, and blank line as written (tabs are expanded to stops of four columns), and a line longer than the panel is
wrapped between characters at the content edge instead of being clipped; the panel stays continuous over the wrapped
lines and over page breaks.

`BlockLayouter` flattens inline content into text items (applying emphasis, strong, strikethrough, code, and link
styles), asks `LineBreaker` for lines, and measures through `FontFace`. Characters that a face cannot show are replaced
through `FontLibrary.Substitute` before measuring, and each distinct character is reported once, so that measured and
drawn text agree and the PDF file never contains an empty glyph.

The units depend on each other in one direction only: `Paginator` uses `BlockLayouter`, `FontLibrary`, and `PageLayout`;
`BlockLayouter` uses `LineBreaker`, `FontLibrary`, and `PageLayout` (for the structure elements); `LineBreaker` uses
`FontLibrary` (for faces and the white space rule) and `PageLayout` (the structure element of a link in a run style);
`PageLayout` uses `FontLibrary` (the face of a run); `FontLibrary` uses nothing in the subsystem. The subsystem has no
state beyond the loaded fonts, needs no initialization, and needs no disposal.
