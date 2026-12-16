### ImageLibrary

The ImageLibrary unit finds, decodes, and draws the pictures of a document. Its source file is `Layout/ImageLibrary.cs`.

#### Purpose

Pictures come from several places and in several forms: image files next to the Markdown, shared artwork in the resource
folders of a project, the images of page template layers, and diagrams written as text in the Markdown. The unit hides
all of that behind one question, "give me the picture for this source at about this size", and answers with an image
that the PDF file can embed or with the reason why not. It reads every file through the file scope, remembers what it
has found, and never lets a bad picture stop the document.

#### Data Model

- **`Picture`** (`Image`, `PixelWidth`, `PixelHeight`, `IsVector`, `Notes`): a picture ready to be placed: the PDF
  image, its size in pixels, whether it came from a vector source (and can be drawn again at another resolution), and
  notes of the renderer that do not stop its use.
- **`PictureProblem`** (`Code`, `Message`): why a picture cannot be used: the diagnostic code that reports it
  (`PM0024` not found, `PM0025` not decodable, `PM0026` diagram failed) and the reason in words for the author.
- **`ImageLibrary`**: the scope (or none), the resource folders, and three caches: the images of layers by path, the
  bytes (or problem) of each source of a figure, and the pictures by source and pixel width, so that a picture or a
  problem is produced once. The scope is kept for the whole compilation, because the path of an image that is only known
  when pages are laid out has to be read then; the caller must not dispose the scope before the document is compiled.
- `ImageLibrary.None` returns a library with no scope and no folders: it finds no file but draws diagrams from text.
  Every call returns a new library, because a library caches what it draws and is not thread safe; one shared instance
  would let compilations that run at the same time race on its dictionaries and would keep every diagram image alive
  for the life of the process.
- The kinds of source are told by the extension: vector (SVG, Mermaid, PlantUML, Vega-Lite) and raster (PNG, JPEG, GIF,
  BMP, TIFF). A PNG or JPEG is recognized by its first bytes, not by its extension.

The class is not thread safe; one instance serves one compilation.

#### Key Methods

##### ImageLibrary.TryGetPicture(source, sourceName, placedWidthPoints, style, out picture, out problem)

Returns the picture of a figure. It gets the bytes of the source (the text of an inline diagram, or a file): an
extension that is not supported is a problem at once; a file is looked for next to the Markdown file named by
`sourceName`, then in the resource folders in order, then as written, and read with the scope, so that the roots and the
link policy of the scope apply. Every candidate is tried: a refusal by the scope, and a file that exists but cannot be
read, are remembered and the next place is tried; they are reported only when no candidate could be read (a file that
exists but cannot be read is reported as "cannot be read" with the reason, in preference to a refused question or a
plain "not found"). It then
decodes the picture at its natural size: a PNG or JPEG that the PDF library can embed goes in unchanged (a PNG the
library finds damaged is reported as damaged without decoding); a PNG with an alpha channel, interlacing, palette
transparency, or an unknown critical chunk, a JPEG the library cannot embed, every other raster format, and the vector
sources are decoded or drawn by CanvasNet into pixels. When a placed width is given and the picture is vector, the width
in pixels that fits that width at the dots per inch of the figure style is chosen (limited by the maximum width of the
style, by 8192 pixels, and by 16 million pixels in all: the limit on the pixels is never raised for a minimum width, so
a very tall or very wide picture, for instance 10 by 2 million pixels, is drawn narrower than the usual minimum of 16
pixels rather than larger than the limit; `TargetWidth`), and the picture is drawn again when that differs from the
natural drawing by more than ten percent (a failed second drawing keeps the first). Raster pictures are never drawn
again. Postcondition: `true` with the picture, or `false` with the problem; nothing is thrown for a bad picture.

##### ImageLibrary.TryGet(source, out image, out problem)

Returns the image of a template layer by path: the path as written, then the resource folders, read through the scope
(every candidate is tried, as for figures) and recognized by the first bytes (PNG or JPEG), cached by path. The bytes
are decoded by the same routine as the pictures of figures at their natural size (`DecodeUncached`): a PNG or JPEG that
the PDF library can embed goes in unchanged, and a PNG with an alpha channel or palette transparency, or a JPEG the
library cannot embed, is decoded to pixels by CanvasNet and keeps its transparency, so that an image layer shows every
file that a figure can show (an interlaced PNG is decoded by CanvasNet, and a damaged one is reported with the same
reason in either path). A problem is returned with its reason.

#### Error Handling

A picture that cannot be used is never an exception: the file is missing or outside the scope (not found), is damaged,
of an unsupported kind, or too large (not decodable), or a diagram has an error (diagram failed). The
exceptions of the PDF library and of CanvasNet for hostile or damaged input are caught by type and turned into a problem
with the message of the library; a CanvasNet failure carries its own location and hint into the message. Only the codes,
not the exceptions, leave the unit. The caller (the block layouter) reports the problem once per use and chooses the
fallback.

#### Dependencies

- **ProjectFile** (the path helpers `ProjectPaths` that resolve a path against a folder) and **Theme** (the figure style
  for the resolution).
- **DocumentModel** (`PictureRef`, the source of a picture) and **Compiler** (`DiagnosticCodes`).
- **FileScope** (Shared Package): all file reads, through `Scope`.
- **PdfKit** (Shared Package): `PdfImage` from PNG, JPEG, and pixels, and its refusal codes.
- **CanvasNet** (Shared Package): decoding of raster files and drawing of SVG and diagram sources to pixels.

#### Callers

`BlockLayouter` (the pictures of figures), `PageLayerPainter` (the images of template layers), `ProjectLoader` (which
reads the images that a theme writes literally when the project is loaded), and `Compiler` (which creates the library
for a compilation from the file scope and hands it to the layout).
