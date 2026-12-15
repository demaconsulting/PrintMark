## Layout

![Layout Structure](LayoutView.svg)

The Layout subsystem turns the parts of a document and a theme into pages of positioned content: it measures text with
the bundled and custom fonts, breaks it into lines, arranges every kind of block, splits the result over pages by the
page templates of the theme, numbers the pages, adds the running header and footer and the decoration layers, and gives
the places that bookmarks and links jump to. Its source folder is `Layout/`; the bundled font files live below it in
`Layout/Fonts/thirdparty/`.

### Overview

The subsystem has eleven units. In the order in which data flows through them:

- **FontLibrary**: loads the bundled fonts and the custom fonts of the theme, gives the face for a family, weight, and
  slant (`FontFace`), measures text (with kerning when the theme asks for it), tells which characters a face can show,
  and replaces the characters it cannot show.
- **LineBreaker**: breaks styled inline text into lines that fit a width, with optional justification, measures the
  natural widths of text, and wraps preformatted and highlighted text (code).
- **BlockLayouter**: turns the blocks of a document into rows (`FlowRow`): one row per line, with positions inside the
  content area, panels, bars, rules, spacing, the rules for where a page may break, the structure element each line
  belongs to, and the navigation marks of headings and captions. It covers text, lists, quotations, code (with line
  numbers and highlighting), notes, figures, tables of contents, and signatory blocks. Its supporting types are
  described in *BlockLayouter Design*.
- **TableLayouter**: sizes the columns and rows of a table and its borders, spans, and repeated header (see
  *TableLayouter Design*).
- **ImageLibrary**: loads the pictures that figures and layers draw (see *ImageLibrary Design*).
- **SignatoryModel**: resolves the signers and groups of the signatory blocks (see *SignatoryModel Design*).
- **Paginator**: the entry point of the subsystem. It asks the block layouter for the rows of each part, chooses the
  page template of each part, splits the rows over pages, starts parts on the pages their rules ask for, numbers the
  pages, places the rows, adds the header, footer, and layers, and gives the destinations and the outline.
- **PageNumbering**: writes a page number in the style of its numbering run.
- **PageLayerPainter**: paints the layers, header, and footer of a page template.
- **BoxMath**: the arithmetic of layer boxes and of the fit of pictures.
- **PageLayout**: the data types that describe the result: `PageLayout`, `Page`, the placed items, `Area`, and the
  structure elements (`StructureNode`).

The central design choice is that layout produces a *complete description of the pages* (positions in points from the
top-left corner, fonts, colors, structure, page numbers, labels, and bookmarks) and nothing else. The renderer needs no
knowledge of Markdown, themes, or line breaking; layout needs no knowledge of PDF. Because `Paginator.Paginate` is a
pure function of the parts, the theme, the fonts, the metadata, and the options, the pages of a document that has a
table of contents can be laid out again with the page numbers of the previous pass until they settle, and new block
kinds add row and item kinds without changing the renderer's view of a page.

### Interfaces

Exposed (internal to the assembly): `Paginator.Paginate(...)` returning a `PageLayout` (from a single document or from
the parts of a project with their page runs); the `PageLayout` data types; `FontLibrary` and `FontFace` (the renderer
draws with `FontFace.Font`, the same font object that layout measured with, and the same kerning setting).
`LineBreaker`, `BlockLayouter`, `TableLayouter`, `PageLayerPainter`, `BoxMath`, and `PageNumbering` are used inside the
subsystem and by their tests only.

Consumed: the document model (`Document` and its blocks and inlines), the theme (`Theme` and its parts, including the
page templates, the bundled family names, and the custom font specifications), the project file (the parts of a
document, their start rules, and their numbering runs), the document metadata (the values of fields), `Diagnostic` and
its codes (Compiler), the bundled Liberation Fonts (runtime OTS), PdfKit (Shared Package) for loading and measuring
fonts and for the images of pictures, and the file scope (Shared Package) through which custom fonts and pictures are
read.

All coordinates are in points (1/72 inch) from the top-left corner of the page with the vertical axis pointing down.

### Design

The two diagrams below show which unit uses which: first the text units (fonts, line breaking, and the block layouter
with its helpers), then the page units (pagination, numbering, layers, and the layout types). Most units also use the
theme, the document model, and the compiler's diagnostics, which are left out of the diagrams.

![Layout Text Dependencies](LayoutTextDependenciesView.svg)

![Layout Page Dependencies](LayoutPageDependenciesView.svg)

`Paginator.Paginate` works in two passes. In pass 1 it creates a `BlockLayouter`, chooses the page template of each
part, asks for the rows of the part at the content width of that template, and splits the rows over pages: a page takes
rows until the next one does not fit, and the break is then moved back to the latest position that the rules allow (a
row that asks to stay with the next one, such as a heading line, is never separated from it, and a paragraph is only
split where the widow and orphan settings leave enough lines on each side). If no allowed position exists the page
breaks where the content stops fitting, so that layout always ends and no row is dropped. A row that is taller than the
whole content area is placed alone at the top of a page and extends beyond the bottom of the content area; it is the
only content that may leave the area. A part that must start on a given side of an open book gets a blank page in front
of it when the flow would not reach that side. In pass 2 it gives every page its identity and number, places the rows of
each page, adds the link rectangles and destinations, and has `PageLayerPainter` paint the layers, header, and footer
with the fields of the page filled in. A document with a generated table of contents or list is laid out again with the
page numbers that the last pass printed until they are the real ones.

Nested content (lists and quotations) is moved in from the left by an indent that is reduced when the nesting has used
up the width, so that content stays between the margins however deeply it is nested. Code blocks keep every character,
space, and blank line as written (tabs are expanded to stops of four columns), and a line longer than the panel is
wrapped at the content edge instead of being clipped; the panel stays continuous over the wrapped lines and over page
breaks.

`BlockLayouter` flattens inline content into text items (applying emphasis, strong, strikethrough, code, and link
styles), asks `LineBreaker` for lines, and measures through `FontFace`. Characters that a face cannot show are replaced
through `FontLibrary.Substitute` before measuring, and each distinct character is reported once, so that measured and
drawn text agree and the PDF file never contains an empty glyph. With kerning on, `FontFace.Measure` measures words with
the pairs of the font and never across a space, so that the width of a line is the sum of its words and spaces and the
renderer can draw what was measured.

The units depend on each other in one direction only, except for one pair: `Paginator` uses `BlockLayouter`,
`FontLibrary`, `PageLayout`, `PageNumbering`, and `PageLayerPainter`; `PageLayerPainter` uses `BoxMath`, `LineBreaker`,
`FontLibrary`, `BlockLayouter`, and `PageLayout`, and the row placement of `Paginator` (a static function that places
the signatory rows of a layer); `BlockLayouter` uses `LineBreaker`, `TableLayouter`, `ImageLibrary`, `SignatoryModel`,
`FontLibrary`, and `PageLayout`; `LineBreaker` uses `FontLibrary` and `PageLayout`; `PageLayout` uses `FontLibrary`;
`FontLibrary` uses nothing in the subsystem. The subsystem has no state beyond the loaded fonts, needs no
initialization, and needs no disposal.
