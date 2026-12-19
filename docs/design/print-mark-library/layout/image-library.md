### ImageLibrary

The ImageLibrary unit finds, decodes, and draws the pictures of a document. Its source files are
`Layout/ImageLibrary.cs` and `Layout/CanvasNetSvgExport.cs`.

#### Purpose

Pictures come from several places and in several forms: image files next to the Markdown, shared artwork in the resource
folders of a project, the images of page template layers, and diagrams written as text in the Markdown. The unit hides
all of that behind one question, "give me the picture for this source at about this size", and answers with a vector
drawing or an image that the PDF file can embed, or with the reason why not. Diagrams and SVG pictures are given as
vector drawings (paths and real text) whenever that can be done exactly, and as pixels otherwise. It reads every file
through the file scope, remembers what it has found, and never lets a bad picture stop the document.

#### Data Model

- **`Picture`** (`Image`, `PixelWidth`, `PixelHeight`, `IsVector`, `Notes`, `Drawing`, `FallbackReason`): a picture
  ready to be placed. Exactly one of `Image` (the PDF image of a raster picture or of a vector source drawn as pixels)
  and `Drawing` (the `VectorDrawing` of paths and text, see *SvgTranslator Design*) is set. `PixelWidth` and
  `PixelHeight` are the size in pixels; for a drawing they are the size of the pixel drawing of the same picture, which
  is the natural size, so that the layout is the same whichever way a picture is drawn. `IsVector` says that the picture
  came from a vector source (a source drawn as pixels can be drawn again at another resolution), `Notes` are notes of
  the renderer that do not stop its use, and `FallbackReason` tells why a vector source is drawn as pixels (null for a
  drawing and for sources that are not vector).
- **`PictureProblem`** (`Code`, `Message`): why a picture cannot be used: the diagnostic code that reports it
  (`PM0024` not found, `PM0025` not decodable, `PM0026` diagram failed) and the reason in words for the author.
- **`SvgExportResult`** (`Svg`, `Width`, `Height`, `Notes`, `Problem`, `Reason`): what an export of a diagram to SVG
  gave: the SVG text with the natural size and the notes of the renderer, a problem with the source (a mistake in the
  diagram), or the reason that nothing could be exported although the source may be fine.
- **`ImageLibrary`**: the scope (or none), the resource folders, the exporter, and four caches: the images of layers by
  path, the bytes (or problem) of each source of a figure, the vector outcome of each vector source (a drawing, a
  problem, or the reason for the fallback), and the pictures drawn as pixels by source and pixel width, so that a
  picture or a problem is produced once (a diagram is exported and translated once however often it is used). The scope
  is kept for the whole compilation, because the path of an image that is only known when pages are laid out has to be
  read then; the caller must not dispose the scope before the document is compiled.
- `ImageLibrary.None` returns a library with no scope and no folders: it finds no file and draws diagrams from text as
  pixels (a diagram needs a scope to be a vector drawing). Every call returns a new library, because a library caches
  what it draws and is not thread safe; one shared instance would let compilations that run at the same time race on its
  dictionaries and would keep every diagram alive for the life of the process.
- The kinds of source are told by the extension: vector (SVG, Mermaid, PlantUML, Vega-Lite; MathML is recognized but is
  always drawn as pixels) and raster (PNG, JPEG, GIF, BMP, TIFF). A PNG or JPEG is recognized by its first bytes, not by
  its extension.
- **Limits**: `MaxVectorOperations` (200,000, from `SvgTranslator`) bounds the complexity of a vector drawing; the pixel
  limits (`MaxVectorPixels`, 16 million, and `MaxDecodedPixels`, 40 million) apply only to pictures drawn as pixels.
- The internal constructor takes an exporter (`SvgExporter`, by default `CanvasNetSvgExport.Export`) so that tests can
  inject the route that fails.

The class is not thread safe; one instance serves one compilation.

#### Key Methods

##### ImageLibrary.TryGetPicture(source, sourceName, placedWidthPoints, style, fonts, out picture, out problem)

Returns the picture of a figure. It gets the bytes of the source (the text of an inline diagram, or a file): an
extension that is not supported is a problem at once; a file is looked for next to the Markdown file named by
`sourceName`, then in the resource folders in order, then as written, and read with the scope, so that the roots and the
link policy of the scope apply. Every candidate is tried: a refusal by the scope, and a file that exists but cannot be
read, are remembered and the next place is tried; they are reported only when no candidate could be read (a file that
exists but cannot be read is reported as "cannot be read" with the reason, in preference to a refused question or a
plain "not found").

An SVG or a diagram then goes the vector route first (see *Drawing a vector source*): when it gives a drawing, the
picture is that drawing, the same for the natural size and for any placed width; when CanvasNet reports a mistake in the
source, that is the problem; otherwise the reason is kept and the picture is decoded as pixels. The pixel route decodes
the picture at its natural size: a PNG or JPEG that the PDF library can embed goes in unchanged (a PNG the library finds
damaged is reported as damaged without decoding); a PNG with an alpha channel, interlacing, palette transparency, or an
unknown critical chunk, a JPEG the library cannot embed, every other raster format, and the vector sources that are not
drawings are decoded or drawn by CanvasNet into pixels. When a placed width is given and the picture is a vector source
drawn as pixels, the width in pixels that fits that width at the dots per inch of the figure style is chosen (limited by
the maximum width of the style, by 8192 pixels, and by 16 million pixels in all: the limit on the pixels is never raised
for a minimum width, so a very tall or very wide picture, for instance 10 by 2 million pixels, is drawn narrower than
the usual minimum of 16 pixels rather than larger than the limit; `TargetWidth`), and the picture is drawn again when
that differs from the natural drawing by more than ten percent (a failed second drawing keeps the first). Raster
pictures and vector drawings are never drawn again. The reason for a fallback is attached to the picture
(`FallbackReason`) for the caller to report. Postcondition: `true` with the picture, or `false` with the problem;
nothing is thrown for a bad picture.

##### Drawing a vector source (`Draw`)

The natural size and the check that CanvasNet accepts the source come from CanvasNet, so that the layout is the one that
pixels would have and the errors are the ones that the pixel route reports:

- **An SVG file** is decoded to pixels at its natural size first (this is cached and is also what a fallback needs); a
  failure there is the problem of the picture (as before). The bytes must be valid UTF-8; the SVG text is then given to
  `SvgTranslator` with the size of that pixel drawing. The scope does not matter: the bytes were read through it. The
  notes of the pixel drawing ("text is drawn without: dominant-baseline" and the like) describe what the pixels leave
  out, so they are dropped when the picture is a drawing, whose text honors them, and kept when it falls back.
- **A diagram** is exported to SVG through the exporter (see *CanvasNetSvgExport*), which gives the SVG text, its
  natural size, and the notes of the renderer (these stay: they come from the renderer of the picture that is drawn), a
  problem with the source, or the reason that nothing was exported (no scope, a contained scope, a failing scratch
  folder, a document of more than one page). The SVG is then translated.
- When the translator gives a reason (a gradient, a pattern, a character outside the bundled fonts, too many operations,
  and so on) there is no drawing and the reason is the fallback reason. MathML is not exported at all, has no reason,
  and is always drawn as pixels, because its glyphs are of a font that PrintMark does not bundle.

##### CanvasNetSvgExport.Export(scope, source, extension)

The one place that knows how to get SVG text out of CanvasNet. The public operation of CanvasNet that writes SVG reads a
path and writes a path, so the method creates a private scratch folder (`ScratchDirectory`, a FileScope facility, with a
random name), writes the source to it under the logical name `picture` and the extension of the kind, confines CanvasNet
to that folder with a file access policy under the folder, runs the operation to an output file in the folder, reads
the SVG back through the scope of the scratch folder, and deletes the folder in all cases (`finally`). It returns:

- **Unavailable** with a reason when the scope is null ("the library has no file scope ...") or does not allow it (the
  scope confines file access, `Scope.IsContained`); the *trusted-scope guard* that keeps the promises that a compile
  with no scope touches no file and that a contained scope confines the library (the decision and its alternatives are
  in *SvgTranslator Design*). Also when the export has more than one page, or when the route fails for a reason that is
  not a mistake in the diagram (an input or output, access, path, or argument exception, or a viewer failure that is not
  a source error); the picture is then drawn as pixels, which decide whether the diagram is fine.
- **SourceError** with a problem (`PM0026`) when CanvasNet refuses the source with an error code that ends in `-error`
  (a syntax error of the diagram), worded by the same rule as the pixel route, with the scratch folder and its random
  name replaced by the logical name, so the message is the same on both routes and on every run.
- **Exported** with the SVG, the size rounded to whole pixels, and the notes.

The method never throws for the content or the file system and is safe for concurrent use (each call has its own
folder). Everything CanvasNet could touch is confined to the scratch folder, so a diagram or SVG that names another file
leaves it unread.

##### ImageLibrary.TryGet(source, out image, out problem)

Returns the image of a template layer by path: the path as written, then the resource folders, read through the scope
(every candidate is tried, as for figures) and recognized by the first bytes (PNG or JPEG), cached by path. The bytes
are decoded by the same routine as the pictures of figures at their natural size (`DecodeUncached`): a PNG or JPEG that
the PDF library can embed goes in unchanged, and a PNG with an alpha channel or palette transparency, or a JPEG the
library cannot embed, is decoded to pixels by CanvasNet and keeps its transparency, so that an image layer shows every
file that a figure can show (an interlaced PNG is decoded by CanvasNet, and a damaged one is reported with the same
reason in either path). The images of layers are raster images only and are not drawings. A problem is returned with its
reason.

#### Error Handling

A picture that cannot be used is never an exception: the file is missing or outside the scope (not found), is damaged,
of an unsupported kind, or too large (not decodable), or a diagram has an error (diagram failed). The
exceptions of the PDF library and of CanvasNet for hostile or damaged input are caught by type and turned into a problem
with the message of the library; a CanvasNet failure carries its own location and hint into the message. Only the codes,
not the exceptions, leave the unit. The caller (the block layouter) reports the problem once per use and chooses the
fallback.

A picture that cannot be a vector drawing is not an error. The reason (the translator's reason, or that the export was
not available) travels in `FallbackReason` with a picture that is drawn as pixels, and the block layouter reports it as
the information `PM0038`. A source that CanvasNet refuses is an error on both routes (a diagram with a mistake is a
problem with a location, an SVG that CanvasNet rejects is not decodable), because the pixel route would fail the same
way, and no pixel attempt follows a source error of the export.

#### Dependencies

- **ProjectFile** (the path helpers `ProjectPaths` that resolve a path against a folder) and **Theme** (the figure style
  for the resolution of pictures drawn as pixels).
- **SvgTranslator** (this subsystem): the translation of an SVG into a drawing. **FontLibrary**: the faces that the
  drawing's text uses, which the caller passes in.
- **DocumentModel** (`PictureRef`, the source of a picture) and **Compiler** (`DiagnosticCodes`).
- **FileScope** (Shared Package): all file reads, through `Scope`; the private scratch folder of the export
  (`ScratchDirectory`) and the file access policy that confines CanvasNet to it.
- **PdfKit** (Shared Package): `PdfImage` from PNG, JPEG, and pixels, and its refusal codes.
- **CanvasNet** (Shared Package): decoding of raster files, drawing of SVG and diagram sources to pixels (the natural
  size, the check of the source, and the fallback), and the writing of SVG text for a diagram through its file-based
  operation.

#### Callers

`BlockLayouter` (the pictures of figures), `PageLayerPainter` (the images of template layers), `ProjectLoader` (which
reads the images that a theme writes literally when the project is loaded), and `Compiler` (which creates the library
for a compilation from the file scope and hands it to the layout).
