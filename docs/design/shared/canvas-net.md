## CanvasNet Package

This document describes the integration and usage design for the `CanvasNet` Shared Package (the
`DemaConsulting.CanvasNet.Viewer` NuGet package). CanvasNet is produced by another repository of the same program, so
this document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design
of the package. The command-line tool of CanvasNet is an OTS tool and has its own design document (see *CanvasNet*
under the OTS tools).

### Advertised Features Consumed

- **Vector pictures** (`PrintMark-Shared-CanvasNet-VectorPictures`): `CanvasNetViewer.Render` draws an SVG picture into
  a surface of pixels at its natural size or at a width that the caller asks for (`ViewerRenderOptions.Width`), with the
  proportions kept. PrintMark uses it for the natural size of every SVG picture and for the pictures that cannot be
  drawn as vector graphics (the pixel fallback).
- **Diagrams** (`PrintMark-Shared-CanvasNet-Diagrams`): the same call draws the text of a Mermaid, a PlantUML, or a
  Vega-Lite diagram, chosen by the extension of the file name that the caller passes (`.mmd`, `.puml`, `.vl.json`).
- **SVG output** (`PrintMark-Shared-CanvasNet-SvgOutput`, `-SvgOutputFileAccess`, and `-SvgOutputErrors`): the viewer
  operation that renders a source to a file (`ImageRenderer.Execute` with a request whose output has the extension
  `.svg`) writes a Mermaid, PlantUML, or Vega-Lite diagram, and an SVG picture, as SVG text in which the shapes are
  paths and the text is text elements, with no raster picture embedded, at the same natural size in pixels that the
  pixel drawing has and with the same text for the same source. Its source options carry a file access policy
  (`FileAccessPolicy.UnderRoots`) that confines what the operation may read, so a data file or an included file of a
  diagram that lies outside the folder is refused with the error code `file-access-denied` (one inside the folder is
  read), and a diagram with a syntax error raises the `ViewerException` with an error code that ends in `-error`,
  the line, and the column. PrintMark draws diagrams as vector graphics from this text (see *Integration Pattern*).
- **File access of a render** (`PrintMark-Shared-CanvasNet-RenderFileAccess`): `CanvasNetViewer.Render` loads the files
  that a picture names (the image of an SVG, the data of a chart, the include of a diagram) only under
  `ViewerRenderOptions.FileAccess`, whose default allows every local file, and resolves them against
  `ViewerRenderOptions.Folder`, which has no default for a stream, so that a render of a stream with no folder loads
  none. PrintMark always passes a policy that denies every file and no folder, so that what a picture names is never
  loaded by CanvasNet (see *Integration Pattern*).
- **Raster pictures** (`PrintMark-Shared-CanvasNet-RasterPictures`, `-RasterColor`, and `-RasterAlpha`): the same call
  decodes the raster formats (PNG including interlaced files, JPEG, GIF, BMP, TIFF) into pixels of the size of the
  picture, with the red, green, and blue of every pixel kept (a JPEG within the loss of that format) and, for a PNG
  picture, its alpha channel; PrintMark uses it for the files that PdfKit does not embed as they are.
- **Pixel limit** (`PrintMark-Shared-CanvasNet-PixelLimit`): `ViewerRenderOptions.MaxDecodedPixels` refuses a picture
  with more pixels than the limit, with an exception and no drawing, and draws a picture that has exactly as many.
- **Error reporting** (`PrintMark-Shared-CanvasNet-ErrorReporting`, `-ErrorLocation`, and `-Diagnostics`): a source that
  cannot be drawn raises a `ViewerException` with a `Code` and a `Message`; a source with a syntax error also carries a
  `Location` (file, line, and column) and, where the package has advice, a `Hint`; the result of a successful call
  also lists notes of the renderer (`Diagnostics`) that did not stop the drawing, such as an embedded picture that could
  not be loaded.

The package can also draw other formats (PDF, Office drawings, OpenSCAD, MathML), edit and compare images, and offers
help cards about its formats. PrintMark does not use these features and does not claim them. (A MathML equation is
recognized as a vector source but is always drawn as pixels, because its glyphs are of a font that PrintMark does not
bundle.) One regression check
(`CanvasNet_Render_PdfPageWithCffFontSubset_DrawsTheTextOnTheBackground`) draws a PDF page that uses a CFF font subset,
the form in which PrintMark embeds the OpenType fonts of a theme, because external PDF consumers such as DocDown render
that output; it verifies no requirement.

### Integration Pattern

CanvasNet is a runtime dependency referenced by the package reference of the library project and shipped as a dependency
of the NuGet package, with its transitive packages. Only the `ImageLibrary` unit uses it (the `SvgTranslator` unit
converts SVG arcs with arithmetic of its own, and the tests of the unit compare the result with the arc converter of the
package, which draws the same arcs as pixels). The unit never gives CanvasNet a path of the
caller: it reads the bytes of the file through the file scope of the caller, so the link policy and the roots of the
scope govern the picture too, and passes them as a `MemoryStream` with a file name whose extension names the kind of
source. The default policy of `CanvasNetViewer.Render` allows every local file (the earlier versions of the package
confined files by default), and CanvasNet resolves the files that a picture names against a folder that, for a stream,
the caller must give; the unit gives none and always passes a policy that denies every file
(`ImageLibrary.PictureFileAccess`, through `ImageLibrary.PictureOptions`), so that no file that a picture names is
loaded by CanvasNet whatever the scope is, also when the file is inside the roots, and the guarantee does not rest on
the absence of a default folder. The export of a diagram is the one other call of CanvasNet, and it has a policy of its
own that is confined to the scratch folder and, for a Vega-Lite chart only, to what the file scope of the compile
permits to be read (below). Two routes lead from a source to the PDF file:

- **Vector route** (the default for an SVG file and for a diagram, under every file scope). An SVG file is translated by
  `SvgTranslator` from its own text. A diagram is exported to SVG text by `CanvasNetSvgExport`, because the SVG writers
  of the package are internal and the only public operation that writes SVG reads a file and writes a file. The method
  creates a private scratch folder (a `ScratchDirectory` of FileScope, with a random name), writes the diagram source
  into it, runs the operation with a file access policy that confines CanvasNet to that folder (and, for a Vega-Lite
  chart, also to the files that the file scope of the compile allows, through a delegate policy, so that the data file
  of a chart beside the chart is loaded where the scope permits it), reads the SVG back through the scratch scope, and
  deletes the folder. The scratch folder is part of the tool, not content of the document, so the library always has
  access to it, whatever the file scope of the compile (none, one that confines file access, or a trusted one): the
  export neither consults nor widens the scope of the compile, so a diagram is a vector drawing in a confined build as
  well; a scratch folder that cannot be made, a document of several pages, or any failure that is not a mistake in the
  diagram sends the picture to the pixel route. A mistake in the diagram (the error codes that end in `-error`) is
  reported like the pixel route reports it, with the random folder name replaced by the logical file name so that the
  message does not vary. The natural size comes from CanvasNet (the pixel drawing for an SVG, the size in the export for
  a diagram), so the layout is the one that the pixels would have. The SVG text is then translated into a vector
  drawing.
- **Pixel route** (the fallback, and MathML). A drawing is requested at the width in pixels that the print size and the
  resolution of the figure style need, and is drawn again only when that width differs by more than a tolerance. The
  unit copies the rows of the surface into an array of RGBA pixels, makes a PdfKit image of them, and keeps no CanvasNet
  object beyond the call.

Each `ViewerException` and each of the few other exceptions that a renderer may raise on hostile input is turned into a
diagnostic (`PM0025`, `PM0026`, or the code for a missing image) and the figure falls back to its text. A picture that
only cannot be a vector drawing is not an error: it is drawn as pixels and reported as the warning `PM0038` (an error in
a strict project, because a vector drawing was lost). The
features are verified by direct tests in `test/OtsSoftwareTests/CanvasNetTests.cs`, and additionally by the tests of the
`ImageLibrary` unit and of the figures.

#### Reality of the package and the options that were considered

This part records the investigation behind the vector route; the complete discussion, with the translation of SVG into
PDF content, is in *SvgTranslator Design*.

- **Before.** PrintMark drew every SVG picture and every diagram into pixels with `CanvasNetViewer.Render`, so a diagram
  in the PDF file was a bitmap at the resolution of the figure style.
- **No vector bridge.** CanvasNet does not write PDF: its PDF package only reads and rasterizes PDF files, and it has no
  public vector scene or display list. PdfKit has no knowledge of SVG. PrintMark therefore translates SVG text into
  PdfKit content itself.
- **Public API of the package.** The SVG writers for Mermaid, PlantUML, Vega-Lite, and MathML exist, but the methods
  that return the SVG text and the typed SVG model are internal. The one public way to get SVG is the file-based viewer
  operation (input from a path, output to a path). `CanvasNetViewer.Render` returns pixels only. An upstream request for
  a public in-memory SVG operation (CanvasNet issue 184) is open.
- **Options for getting the SVG text of a diagram.** (B1) the public file-based operation in a private scratch folder,
  confined to it, behind one seam: chosen as the interim route, because it uses only advertised features and is replaced
  in one place when the package offers the text in memory; (B2) reflection into the internal methods: rejected, because
  it uses the internals of a shared package, breaks with the next prerelease, fails under trimming, and is a security
  smell; (B3) wait and draw SVG files only: rejected, because diagrams are the common case; (B4) use the scratch folder
  whatever the scope: rejected, because it would break the promise that a compile with no file scope touches no file and
  the confinement of a contained scope.
- **Options for turning SVG into PDF content.** (A1) a translator in PrintMark that makes an internal display list that
  the renderer replays: chosen; (A2) import a PDF page that CanvasNet renders: rejected, because CanvasNet cannot write
  PDF; (A3) attach the SVG: rejected, because it is not page content; (A4) text as outlines: rejected, because outlines
  are not text and would need fonts that PrintMark does not bundle.
- **Consequences for the dependency.** Diagram export costs file input and output and about half a second per distinct
  diagram (the result is cached for the compile); an upgrade of the package must keep the file-based operation, the
  `.svg` output, the size equal to the pixel drawing, and the confinement by the file access policy, which the direct
  tests check; when the package offers SVG in memory the scratch folder, the guard, and the cost go away together.

### Assumptions

- A call of the renderer is stateless and safe to make from several threads, and draws the same pixels for the same
  input on the same machine; the SVG text that the viewer operation writes is the same for the same source.
- The renderer does not read any file or fetch anything from the network on its own: the source and what it embeds are
  those that the caller passes, and it loads a file that a picture names only when its file access policy allows it and
  it was given a folder to resolve against (PrintMark gives it neither a folder nor a policy that allows a file for a
  picture; the SVG operation reads only inside the folders that its file access policy allows).
- The size that the SVG operation reports for a picture equals the size of the pixel drawing of the same picture, so
  that the layout does not depend on the route.
- The SVG that the package writes for a diagram uses the paths, shapes, and text elements that `SvgTranslator` reads,
  with the fonts that the package measures with (the Liberation families); anything else makes the picture fall back to
  pixels instead of being drawn wrongly.
- A source that the renderer cannot draw raises a `ViewerException`; PrintMark also handles the few other exception
  types that a renderer may raise on hostile input, so that the run never ends because of the content of a picture.
- The package follows its own release notes for breaking changes; upgrades are deliberate and re-verified (see *Shared
  Package Integration Design*).
