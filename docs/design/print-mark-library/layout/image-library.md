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
  vector drawings (the export uses the private scratch folder of the tool, which no scope is needed for; a chart's data
  file cannot be read without a scope). Every call returns a new library, because a library caches
  what it draws and is not thread safe; one shared instance would let compilations that run at the same time race on its
  dictionaries and would keep every diagram alive for the life of the process.
- The kinds of source are told by the extension: vector (SVG, Mermaid, PlantUML, Vega-Lite; MathML is recognized but is
  always drawn as pixels) and raster (PNG, JPEG, GIF, BMP, TIFF). A PNG or JPEG is recognized by its first bytes, not by
  its extension.
- **Limits**: `MaxVectorOperations` (200,000, from `SvgTranslator`) bounds the complexity of a vector drawing; the pixel
  limits (`MaxVectorPixels`, 16 million, and `MaxDecodedPixels`, 40 million) apply only to pictures drawn as pixels.
- The internal constructor takes an exporter (`SvgExporter`, by default `CanvasNetSvgExport.Export`) so that tests can
  inject the route that fails.
- **`PictureFileAccess`** and **`PictureOptions(width)`**: the options of every render of CanvasNet that the unit makes
  (the natural-size probe of an SVG and the drawing of pixels), see *File access of the pictures*.

The class is not thread safe; one instance serves one compilation (see `ForCompilation`).

#### File access of the pictures

A picture is text that the author of the document controls, and may name any file of the machine: the image of an SVG
(`image` with `href` or `xlink:href`, a nested SVG, `use`), the data file of a Vega-Lite chart, the file that a PlantUML
diagram includes. The unit reads every file through the file scope of the caller, so the roots and the link policy that
the caller chose govern all of them; a file that a picture names would be read by CanvasNet outside the scope. The unit
therefore gives CanvasNet the bytes of a picture and never a file of the caller, and no folder to look in, and states
the policy under which CanvasNet may load the files that a picture names (the data file of a chart is the one file that
it may name, through the file scope, see below):

- **Pixels and the natural size** (`Render`): every render runs with `PictureOptions`, whose `FileAccess` is
  `PictureFileAccess`, a policy that denies every file (a policy made from a function, named `no-linked-files`), and
  whose `Folder` is not set. CanvasNet resolves the references of a picture that it reads from a stream only against a
  folder, so with no folder it loads nothing (the image is left out with a note, and a chart or a diagram that needs a
  file fails). The policy makes that a promise of the library instead of a behavior of one version of the package: the
  default policy of CanvasNet allows every local file, so a version that began to look somewhere by default (the folder
  of the process, for example) would read a file that the scope may not allow. The policy is the same whatever the scope
  is (none, one that confines file access, or a trusted one): what a picture names is not loaded at all, also when the
  file is inside the roots, because a derivation from the roots (`UnderRoots`) would allow the files of the roots and
  the scope is not the source of the folder that CanvasNet would resolve against. A feature that wants the linked files
  of a picture must read them through the scope and hand them to CanvasNet. That is what the library does for the one
  file a picture may name, the data file of a Vega-Lite chart: it reads the file itself (below), and the render of a
  chart that has data files gets the folder that holds the approved copies and a policy under that folder alone
  (`PictureOptions(width, folder)`), so CanvasNet still reads nothing outside a folder that the library made.
- **Export of a diagram** (`CanvasNetSvgExport`): the operation reads the source from the private scratch folder and
  runs with a policy under that folder alone (`FileAccessPolicy.UnderRoots(scratch)`, given both to the probe of the
  source and to the operation), whatever the diagram is, so any other file (an include by an absolute path, a `file:`
  reference, a path through `..`) is refused with the error code `file-access-denied`. The data file of a Vega-Lite
  chart reaches the export as bytes that the library has read already (`ChartDataPaths`): each local address of a `data`
  object (not the inline values) is a relative path (against the folder where the chart was found, or the Markdown file
  for a fence), a rooted path, or a `file:` address, and is read with `Scope.TryFileExists` and `Scope.TryReadAllBytes`,
  which open the file and decide on the file that is really opened (the roots, the link mode, links, junctions, hard
  links, and a link swapped in between the check and the open), exactly as for an image. The approved bytes travel with
  the chart as `ChartFile`s (`data0.csv`, `data1.json`, ...) that the export writes into the scratch folder next to the
  source, and the chart is rewritten to name them; a refused, missing, or unreadable file is a `PM0026` problem at load
  time whose message names the confinement and the file, and with no scope no data file is read. The same copies are
  used on the pixel route, so a chart that falls back to pixels loads its data files as well. A decision on the
  requested path alone (a delegate policy given to CanvasNet) was rejected: CanvasNet opens the file before it asks the
  policy, and a decision on the written path cannot tell a link or a swapped file from the file that was meant. Remote
  addresses and `data:` addresses are left as written, and a source that is not JSON is left for the renderer to report.
  An SVG source is not exported at all; it is translated from its own text, and the translator reads no file and draws
  no `image` or `use` element (it falls back to pixels, with the reason).

Alternatives that were considered for the pixel route: (a) the policy of the roots of the scope (`UnderRoots`) with a
folder: rejected, because it would make linked files loadable that the library has never loaded, and the result would
depend on the scope; (b) leaving the default policy because there is no folder: rejected, because the guarantee would
rest on a default that is outside the repository (the earlier versions of the package confined files by default, the
current one does not).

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
  problem with the source, or the reason that nothing was exported (a failing scratch
  folder, a document of more than one page). The SVG is then translated.
- When the translator gives a reason (a gradient, a pattern, a character that no font face has, too many operations,
  and so on) there is no drawing and the reason is the fallback reason. MathML is not exported at all, has no reason,
  and is always drawn as pixels, because its glyphs are of a font that PrintMark does not bundle.

##### CanvasNetSvgExport.Export(source, extension, files)

The one place that knows how to get SVG text out of CanvasNet. The public operation of CanvasNet that writes SVG reads a
path and writes a path, so the method creates a private scratch folder (`ScratchDirectory`, a FileScope facility, with a
random name), writes the source to it under the logical name `picture` and the extension of the kind (and the approved
data files of a chart next to it), confines CanvasNet to that folder with a file access policy under the folder, runs
the operation to an output file in the folder, reads
the SVG back through the scope of the scratch folder, and deletes the folder in all cases (`finally`). The scratch
folder is part of the tool, not content of the document, so the method works under every scope of the compile (none,
contained, or trusted) and takes no scope at all. It returns:

- **Unavailable** with a reason when the export has more than one page, or when the route fails for a reason that is
  not a mistake in the diagram (an input or output, access, path, or argument exception, or a viewer failure that is not
  a source error, such as a scratch folder that cannot be made); the picture is then drawn as pixels, which decide
  whether the diagram is fine.
- **SourceError** with a problem (`PM0026`) when CanvasNet refuses the source with an error code that ends in `-error`
  (a syntax error of the diagram), worded by the same rule as the pixel route, with the scratch folder and its random
  name replaced by the logical name, so the message is the same on both routes and on every run.
- **Exported** with the SVG, the size rounded to whole pixels, and the notes.

The method never throws for the content or the file system and is safe for concurrent use (each call has its own
folder). Everything CanvasNet could touch is confined to the scratch folder, so a diagram or SVG that names another file
leaves it unread.

##### ImageLibrary.ForCompilation()

Makes the library for one compilation of a loaded project. A loaded project is immutable and may be compiled by several
threads at once, but a library caches what it draws in plain dictionaries and is not thread safe. The project keeps one
library, which is written only while the project is loaded (the loader asks it for the images of the layers whose path
is written literally, so that a problem shows when the project is loaded), and every compilation lays out with its own
copy of it. The copy has the same scope, folders, reader, and exporter, the entries of the cache of layer images (the
images and the reasons, which are immutable), and empty caches for the figures, the sources, the drawings, and the
pixels. Options that were considered: (a) a lock around every method, or concurrent dictionaries with lazy entries:
rejected, because compilations would wait for each other on the slowest picture (a diagram export takes about half a
second) or would share a mutable cache that has to be kept consistent across a failing picture, and a figure file that
changed between two compilations would be served from the older one; (b) one library per compilation made from the scope
and the resource path again: the same as the chosen one but without the layer images of the load, so those would be read
for every compilation; chosen: the copy of the cache of layers, which keeps the reads of the load and costs only the
copy of a dictionary. The consequence is that the figures of a project are read, decoded, and exported again for every
compilation, as they are for plain sources, which is the cost of a safe project; the output is identical. The method
must not be called on a library that is written to at the same time; the loader finishes with the library before the
project exists.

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
the warning `PM0038` (an error in a strict project). A source that CanvasNet refuses is an error on both routes (a
diagram with a mistake is a problem with a location, an SVG that CanvasNet rejects is not decodable), because the pixel
route would fail the same way, and no pixel attempt follows a source error of the export.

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
reads the images that a theme writes literally when the project is loaded, into the library of the project), and
`Compiler` (which creates the library for a compilation of plain sources from the file scope, and takes a copy of the
library of the project for a compilation of a project, and hands it to the layout).
