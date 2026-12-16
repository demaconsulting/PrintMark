## CanvasNet Package

This document describes the integration and usage design for the `CanvasNet` Shared Package (the
`DemaConsulting.CanvasNet.Viewer` NuGet package). CanvasNet is produced by another repository of the same program, so
this document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design
of the package. The command-line tool of CanvasNet is an OTS tool and has its own design document (see *CanvasNet*
under the OTS tools).

### Advertised Features Consumed

- **Vector pictures** (`PrintMark-Shared-CanvasNet-VectorPictures`): `CanvasNetViewer.Render` draws an SVG picture into
  a surface of pixels at its natural size or at a width that the caller asks for (`ViewerRenderOptions.Width`), with the
  proportions kept.
- **Diagrams** (`PrintMark-Shared-CanvasNet-Diagrams`): the same call draws the text of a Mermaid, a PlantUML, or a
  Vega-Lite diagram, chosen by the extension of the file name that the caller passes (`.mmd`, `.puml`, `.vl.json`).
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
- **PDF pages with CFF font subsets** (`PrintMark-Shared-CanvasNet-PdfCffPages`): the same call draws a page of a PDF
  file whose text uses a bare CID-keyed CFF font program (`CIDFontType0C`), which is how PdfKit embeds the subset of an
  OpenType font with CFF outlines that a theme names. PrintMark does not draw PDF files itself; the feature lets the
  tests of this repository look at pages that use such fonts as pictures.

The package can also draw other formats (Office drawings, OpenSCAD, MathML), edit and compare images, and offers
help cards about its formats. PrintMark does not use these features and does not claim them.

### Integration Pattern

CanvasNet is a runtime dependency referenced by the package reference of the library project and shipped as a
dependency of the NuGet package, with its transitive packages. Only the `ImageLibrary` unit uses it. The unit never
gives CanvasNet a path: it reads the bytes of the file through the file scope of the caller, so the link policy and the
roots of the scope govern the picture too, and passes them as a `MemoryStream` with a file name whose extension names
the kind of source. A drawing is requested at the width in pixels that the print size and the resolution of the figure
style need, and is drawn again only when that width differs by more than a tolerance. The unit copies the rows of the
surface into an array of RGBA pixels, makes a PdfKit image of them, and keeps no CanvasNet object beyond the call. Each
`ViewerException` and each of the few other exceptions that a renderer may raise on hostile input is turned into a
diagnostic (`PM0025`, `PM0026`, or the code for a missing image) and the figure falls back to its text. Because the
result is pixels, a diagram is not a vector graphic in the PDF file today. The features are verified by direct tests in
`test/OtsSoftwareTests/CanvasNetTests.cs`, and additionally by the tests of the `ImageLibrary` unit and of the figures.

### Assumptions

- A call of the renderer is stateless and safe to make from several threads, and draws the same pixels for the same
  input on the same machine.
- The renderer does not read any file or fetch anything from the network on its own: the source and what it embeds are
  those that the caller passes.
- A source that the renderer cannot draw raises a `ViewerException`; PrintMark also handles the few other exception
  types that a renderer may raise on hostile input, so that the run never ends because of the content of a picture.
- The package is a prerelease while its own release notes say so; upgrades are deliberate and re-verified (see *Shared
  Package Integration Design*).
