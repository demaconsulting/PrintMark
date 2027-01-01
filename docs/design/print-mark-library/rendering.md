## Rendering

![Rendering Structure](RenderingView.svg)

The Rendering subsystem turns the pages of positioned content that layout produced into a tagged PDF file. Its source
folder is `Rendering/`.

### Overview

The subsystem has three units:

- **PdfRenderer**: the entry point. It creates the PDF document with its metadata (and the PDF/A-3 identification when
  asked), draws every page of the layout with PdfKit (text, justified and kerned text, panels, rules, underlines, link
  areas, pictures, layer decoration, signature fields; a spaced run with the character spacing set around it, and the
  panel behind a run with a background in content, header, footer, and layer text), writes
  the bookmarks, named destinations, and page labels, embeds the attachments, and saves the bytes. It also owns the
  choice of what is content and what is decoration.
- **VectorPainter**: writes the vector drawing of a figure (a diagram or an SVG picture) into its box as the paths and
  the real text of the page, scaled to the box, clipped to it, and backed with white as the pixels it replaces are. It
  decides no tagging: `PdfRenderer` calls it inside the figure element or an artifact.
- **StructureTagger**: builds the structure tree of the tagged file. For each box that the renderer is about to draw it
  makes the matching structure elements the open ones, so that the content is recorded inside the right elements, in
  the right order.

Everything that is specific to PDF is here and nowhere else. The renderer reads the `PageLayout` (positions, fonts,
colors, structure elements, and the images and vector drawings of pictures) and knows nothing about Markdown, themes, or
line breaking; layout knows nothing about PDF (a vector drawing is a list of paths and text runs with no PDF type, which
`VectorPainter` writes). Every drawn thing is either tagged (text, pictures of figures, and signature fields, in the
element layout gave it) or an artifact (panels, bars, rules, underlines, strike-through lines, table fills and borders,
layer decoration, and the running header and footer), which is what lets the file pass the accessibility checker without
untagged content.

### Interfaces

Exposed (internal to the assembly): `PdfRenderer.Render(layout, settings)` returning `RenderedPdf` (the bytes and the
diagnostics), `RenderSettings` (title, author, subject, keywords, language, creation and modification date, document
identifier, stream compression, the PDF/A
level, and the files to attach with their date), and `StructureTagger` for the renderer and the tests.

Consumed: `PageLayout` and its items and structure nodes (Layout), the `VectorDrawing` of a placed picture (Layout), the
`Rgb` color (Theming), `FontFace` (Layout, for
the embedded font that layout measured with and its kerning setting), the page number styles and the attachment type
(Project), `Diagnostic` and its codes, and PdfKit (Shared Package) for documents, pages, content, the structure tree,
annotations, outlines, named destinations, page labels, embedded files, PDF/A, signature fields, and metadata.

### Design

The diagram below shows which unit uses which, and what the units use of the layout and of PdfKit.

![Rendering Dependencies](RenderingDependenciesView.svg)

`PdfRenderer.Render` creates a PDF document, writes the metadata (see the *PdfRenderer Design*), and creates the
`StructureTagger`, which opens the document element. For each page of the layout it adds a PDF page of the size of the
page (its own size when it has one, otherwise the size of the layout) and draws the items in list order, which for
content is also reading order. Fills and rules become artifact rectangles. A line of content is drawn in stretches: the
runs that belong to one link form one stretch and the other runs form stretches of the line's own element. Before a
stretch is drawn the renderer asks the tagger to enter its element, then draws the stretch inside that element's marked
content. The tagger compares the path of the element (from the outermost element to the element itself) with the
elements that are open, ends the open elements that are not on the path, and begins the missing ones from the outside
in, so an element that spans lines or pages is entered again and again but created once. After the last page the
renderer writes the named destinations, the outline, and the page labels, and the tagger ends every element so that the
document can be saved.

The result of the order of operations is the reading order of the file: the children of a structure element are the
elements and the marked-content sequences in the order they were created, which is why elements are created lazily, when
their first content is about to be drawn, and never in advance.

Two properties of drawn text are part of the subsystem contract. A run with letter spacing places every glyph the
spacing further from the start of the run for each glyph before it (closer together when the spacing is negative), so
that the run ends where layout measured it; the spacing belongs to that run alone, so every other run, also next to it,
is drawn where its text measures, and the words that a reader extracts are those as written. The panel of a run that
states a background is drawn as a layout artifact the left edge and width of the run and the top and height of its line,
before the text of that run, in content, header, footer, and layer text alike; a run without a background has none. How
the units write the spacing and the panels is described in the *PdfRenderer Design*.

The three units depend on each other in one direction: `PdfRenderer` uses `StructureTagger` and `VectorPainter`, and the
other two use nothing in the subsystem. A figure that is a vector drawing is drawn like a picture of pixels as far as
the subsystem is concerned: `PdfRenderer` enters the figure element (or opens a layout artifact for decoration), and
`VectorPainter` writes the paths and text of the drawing inside it, with no image object, so the structure, the
alternative text, the bounding box, and the reading order are those of any figure, its text is in embedded fonts, and
the accessibility and PDF/A checks of the compiler find nothing in it. The subsystem has no state beyond one rendering,
needs no initialization, and needs no disposal; the PDF document is disposed by the renderer when the bytes have been
produced.

The subsystem is deterministic: it reads nothing but the layout and the settings (no clock, no random identifiers), and
the only date in the file is the one that the settings give. On one runtime the same layout and settings give the same
bytes; the compressed streams are produced by the runtime, so the files of two runtimes have the same decoded content
but not necessarily the same bytes (see *PdfRenderer Design*).
