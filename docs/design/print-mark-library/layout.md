## Layout

![Layout Structure](LayoutView.svg)

The Layout subsystem turns the parts of a document and a theme into pages of positioned content: it measures text with
the fonts of the font packages and the custom fonts of the theme (with the face that has the glyph for each character),
breaks it into lines, arranges every kind of block, splits the result over pages by the
page templates of the theme, numbers the pages, adds the running header and footer and the decoration layers, and gives
the places that bookmarks and links jump to. Its source folder is `Layout/`; it holds no font file (the fonts come from
the Fonts Shared Package).

### Overview

The subsystem has thirteen units. In the order in which data flows through them:

- **FontLibrary**: finds the faces of the font packages and the custom fonts of the theme, gives the face for a family,
  weight, and slant (`FontFace`; the weight is any on the CSS scale, and the face of a family is the one nearest to it,
  including the files that the theme states for each weight of a custom family), measures text (with kerning when the
  theme asks for it) as the sum of the stretches that each use the face that has the glyphs (`FontFace.Runs`, with the
  fallback chain of the font packages for check marks, arrows, mathematical symbols, and emoji, then the fallback fonts
  that the theme names with `typography.fallback-fonts`), tells which characters a face can show, replaces the
  characters that no face can show, and records each request for a weight or slant that a family has no face of (once
  for each family, requested weight, and requested slant) for the report that the compiler asks for after rendering.
- **LineBreaker**: breaks styled inline text into lines that fit a width, with optional justification, measures the
  natural widths of text, wraps preformatted and highlighted text (code), and cuts text of small capitals into the
  pieces that are drawn (`SmallCaps.Split`).
- **BlockLayouter**: turns the blocks of a document into rows (`FlowRow`): one row per line, with positions inside the
  content area, panels, bars, rules, spacing, the rules for where a page may break, the structure element each line
  belongs to, and the navigation marks of headings and captions. It covers text, lists, quotations, code (with line
  numbers and highlighting), notes, figures, equations (inline and display, with their numbers), tables of contents, and
  signatory blocks. Its supporting types are
  described in *BlockLayouter Design*.
- **TableLayouter**: sizes the columns and rows of a table and its borders, spans, and repeated header (see
  *TableLayouter Design*).
- **ImageLibrary**: loads the pictures that figures and layers draw, and gives a diagram or an SVG picture as a vector
  drawing when it can be drawn exactly and as pixels otherwise (see *ImageLibrary Design*).
- **MathRenderer**: draws TeX math with CanvasNet as a `VectorDrawing` of paths and text of the bundled math font with
  the width, the height above the baseline, and the depth below it, or says why it cannot (see *MathRenderer Design*).
- **SvgTranslator**: translates the SVG of a picture into a `VectorDrawing` of paths and real text, or says why it
  cannot (see *SvgTranslator Design*, which also records the investigation behind the vector figures).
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
pure function of its arguments (the parts, the theme, the fonts, the metadata, the options, and the image library that
the options carry, which reads the pictures of figures and layers through the file scope), the same inputs with the
same files behind them always give the same pages. A document that has a table of contents can therefore be laid out
again with the page numbers of the previous pass until they settle, and new block kinds add row and item kinds without
changing the renderer's view of a page.

### Interfaces

Exposed (internal to the assembly): `Paginator.Paginate(...)` returning a `PageLayout` (from a single document or from
the parts of a project with their page runs); the `PageLayout` data types; `FontLibrary` and `FontFace` (the renderer
draws with `FontFace.Font`, the same font object that layout measured with, and the same kerning setting).
`LineBreaker`, `BlockLayouter`, `TableLayouter`, `PageLayerPainter`, `BoxMath`, `PageNumbering`, `MathRenderer`, and
`SvgTranslator` are
used inside the subsystem and by their tests only.

Consumed: the document model (`Document` and its blocks and inlines), the theme (`Theme` and its parts, including the
page templates, the bundled family names, and the custom font specifications), the project file (the parts of a
document, their start rules, and their numbering runs), the document metadata (the values of fields), `Diagnostic` and
its codes (Compiler), the Fonts Shared Package (the faces, the family resolution, and the glyph fallback), PdfKit
(Shared Package) for loading and measuring fonts and for the images of pictures, and the content resolver of the
compilation (a file scope, files held in memory, or a resolver of the caller; Shared Package) through which custom
fonts, pictures, and the files that pictures name are read (the library has no file access of its own: CanvasNet gives
the SVG text of a diagram in memory).

The pictures of figures are vector drawings (`VectorDrawing`: paths, gradients, embedded images, and real text in the
faces of the font library) whenever they can be drawn exactly, at the same size and in the same place as the pixels that
they replace would be, so that the pages of a document do not depend on how a picture is drawn; the renderer writes the
drawing. A picture that cannot be a drawing is drawn as pixels and reported by the warning `PM0038`. A picture is placed
at the size it has on the page, whatever its natural size: a design view that is tens of thousands of units wide is a
drawing like any other, and when it has to be pixels they are drawn at the placed width and the resolution of the figure
style (limited by the style and by the size of a surface), never at the natural size. The problems of the document are
reported once for each place, so that figures that fail in the same way are one diagnostic for each figure.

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
row that asks to stay with the next one, such as a heading line or a row of a stacked signer block, is never separated
from it, so that the whole chain of rows moves to the next page, and a paragraph is only split where the widow and
orphan settings leave enough lines on each side). If no allowed position exists the page breaks where the content stops
fitting, so that layout always ends and no row is dropped: this is the overflow policy for every chain of rows that stay
together and are taller than a page, such as a signer block (or the headings with the first block) taller than the whole
content area, which is split at the point where the content stops fitting, without a report. A row that is taller than
the whole content area is placed alone at the top of a page and extends beyond the bottom of the content area; it is the
only content that may leave the area. A part that must start on a given side of an open book gets a blank page in front
of it when the flow would not reach that side; the blank page has the furniture that the blank template of the theme
defines (none when the theme names no blank template) and no content. In pass 2 it gives every page its identity and
number, places the rows of each page, adds the link rectangles and destinations, and has `PageLayerPainter` paint the
layers, header, and footer with the fields of the page filled in (the rule of a header or footer at its offset, the row
and rule inside its inset, and the cells aligned as the template says). A document with a generated table of contents or
list is laid out again with the page numbers that the last pass printed until they are the real ones. The generated
table of contents lists the headings of every part that is in the contents (a part with `toc: false` is left out of the
list only), and may print without page labels, with a connector (a glyph, or a stem and a tick drawn as hairlines that
join the row above, so that the entries of a level hang from one continuous line), with a leader whose characters are a
stated distance apart (a spacing of 0 sets them solid, and they end at the same place on every entry), with a number
column that a stated gap makes as wide as the gap but never narrower than the widest number and one space, and with an
offset of its own for each level. A table can be a percentage of the content width, have the vertical border mode with a
frame color of its own, pad each side separately, start its stripes at the first body row, and align the text of its
cells at the top, middle, or bottom of the row; none of this changes a table whose style does not say it. Text can carry
a letter spacing, which every width of the layer includes (see *BlockLayouter Design* and *LineBreaker Design*); a style
can draw the lower case letters of its text as small capitals, which one function of the line breaker
(`SmallCaps.Split`) cuts into pieces of two sizes that every site that makes segments (the line breaker, the stacked
signer rows with lines, and the cells of the header and footer) measures and draws as they are, so that a line, a
column, or a cell fits what is drawn; a style can keep the space before its block at the top of a page
(`FlowRow.TopSpace`, which the paginator counts when it fills a page and when it aligns the content of a page, and uses
in place of the space that it drops there); and the stacked signer rows can be set apart by a row gap. The box of a
signatories layer without a height takes the height of the signers it keeps and stays in the content frame (ending at
its bottom when it is fixed there, whatever it keeps, and bounded by `min-height` and `max-height`), and a layer whose
`top` or `bottom` is placed against another layer follows the edge that layer really has, in the plan of the pages and
in the painting alike. Text layers go through the line breaker with the variant of their style. The lines of a code
block are never spaced, while a code span in running text follows the spacing of the line that holds it; headings may
hang their titles in a column after their numbers; code spans (which can have a size, a color, and a background panel;
inline code occurs only in Markdown content, not in the page furniture or the layers, which take no Markdown), lists
(whose paragraphs and empty item rows have a line height of their own), and the space between a header or footer rule
and the body have settings of their own; the header and footer of a page template with styles of its own are set with
those styles; text can carry character styles written as spans (a line of runs in several styles in a paragraph, a
header or footer cell, a text layer, or a signatory text, see *BlockLayouter Design* and *PageLayerPainter Design*); the
signers of a part or a layer can be laid out as stacked blocks of rows with signature and date lines instead of a table
(a layer whose box has a height keeps only whole signer blocks, see *PageLayerPainter Design*), and the empty text of a
group has an area and an alignment (see *BlockLayouter Design*); and a theme that states none of them, or states them at
their defaults, lays out every page as before.

Nested content (lists, quotations, and admonitions) is moved in from the left by an indent that is reduced when the
nesting has used up the width, so that content stays between the margins however deeply it is nested and never extends
past the right edge of the box it is in. Code blocks keep every character, space, and blank line as written (tabs are
expanded to stops of four columns). One wrapping policy holds for code at every level: a line longer than the panel is
wrapped at its spaces and continues under a hanging indent where it has spaces to break at, and is cut between
characters only where a word does not fit; it is never clipped, and the panel stays continuous over the wrapped lines
and over page breaks.

`BlockLayouter` flattens inline content into text items (applying emphasis, strong, strikethrough, code, and link
styles, and the `text-transform` of the style, which changes the letters before they are measured), asks `LineBreaker`
for lines, and measures through `FontFace`. Characters that neither a face nor the fallback chain can show are replaced
through `FontFace.MakeShowable` before measuring (also in the running header and footer and the text of layers, whose
reports `FurnitureContext.MakeShowable` forwards to the diagnostics of the page), and each distinct character is
reported once as a warning (`PM0035`), so that measured and drawn text agree and the PDF file never contains an empty
glyph; a symbol that another face of the chain has (a check mark, an arrow, an emoji) stays in the text, and measuring
and drawing use the stretch of each face. With
kerning on, `FontFace.Measure` measures words with
the pairs of the font and never across a space, so that the width of a line is the sum of its words and spaces and the
renderer can draw what was measured.

The units depend on each other in one direction only, except for one pair: `Paginator` uses `BlockLayouter`,
`FontLibrary`, `PageLayout`, `PageNumbering`, and `PageLayerPainter`; `PageLayerPainter` uses `BoxMath`, `LineBreaker`,
`FontLibrary`, `BlockLayouter`, and `PageLayout`, and the row placement of `Paginator` (a static function that places
the signatory rows of a layer); `BlockLayouter` uses `LineBreaker`, `TableLayouter`, `ImageLibrary`, `MathRenderer`,
`SignatoryModel`, `FontLibrary`, and `PageLayout`; `ImageLibrary` uses `SvgTranslator` and `FontLibrary`; `MathRenderer`
uses `SvgTranslator` and `FontLibrary`; `SvgTranslator` uses `FontLibrary` (and the `VectorDrawing` types it defines);
`LineBreaker` uses `FontLibrary` and `PageLayout`; `PageLayout` uses `FontLibrary` and holds the `VectorDrawing` of a
placed picture; `FontLibrary` uses nothing in the subsystem.

The subsystem keeps state of three kinds only. The loaded fonts (`FontLibrary.Default` holds the faces of the font
packages for the life of the process; fonts are immutable, so sharing them is safe, and a library made for a compilation
adds the custom fonts of its theme, which were read through the file scope when the project was loaded; the library of a
compilation also holds the requests of the theme styles for a face that its families lack, which the compiler reads once
after the rendering; the text of pictures is never held there). The
`ImageLibrary` of one compilation, which keeps the file scope that pictures are read through and the pictures it
decoded; it is not shared between compilations. And the state of one `BlockLayouter` run (numbers, reported characters
and styles, the outline), which `Reset` clears completely. Because pictures are read through the file scope when the
pages are laid out, a layout depends on the files that figures and layers name as well as on its arguments, and on
nothing else. The subsystem needs no initialization and no disposal.
