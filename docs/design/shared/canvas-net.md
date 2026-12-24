## CanvasNet Package

This document describes the integration and usage design for the `CanvasNet` Shared Package (the
`DemaConsulting.CanvasNet.Viewer` NuGet package). CanvasNet is produced by another repository of the same program, so
this document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design
of the package. The command-line tool of CanvasNet is an OTS tool and has its own design document (see *CanvasNet*
under the OTS tools).

### Advertised Features Consumed

- **Vector pictures** (`PrintMark-Shared-CanvasNet-VectorPictures`): `CanvasNetViewer.Render` draws an SVG picture into
  a surface of pixels at its natural size or at a width that the caller asks for (`ViewerRenderOptions.Width`), with the
  proportions kept. PrintMark uses it for the pictures that cannot be drawn as vector graphics (the pixel fallback).
- **Diagrams** (`PrintMark-Shared-CanvasNet-Diagrams`): the same call draws the text of a Mermaid, a PlantUML, or a
  Vega-Lite diagram, chosen by the extension of the location that the caller passes (`.mmd`, `.puml`, `.vl.json`).
- **Rendering a picture from a stream** (`PrintMark-Shared-CanvasNet-RenderPicture`): the viewer takes a stream and a
  logical location (`ContentLocation`) and answers a vector source as SVG text with its natural size
  (`CanvasNetViewer.RenderSvg`), and any other picture as pixels with its natural size.
- **SVG output** (`PrintMark-Shared-CanvasNet-SvgOutput`, `-SvgOutputFileAccess`, and `-SvgOutputErrors`):
  `CanvasNetViewer.RenderSvg` writes a Mermaid, PlantUML, or Vega-Lite diagram, and an SVG picture, as SVG text in
  memory in which the shapes are paths and the text is text elements, with no raster picture embedded, at the same
  natural size in pixels that the pixel drawing has and with the same text for the same source. The files that the
  source names (the data file of a chart, the include of a diagram) are read through the resolver that the options
  carry, relative to the location of the source, so a file that the resolver refuses is refused with the error code
  `file-access-denied` (one that it allows is read), and a diagram with a syntax error raises the `ViewerException` with
  an error code that ends in `-error`, the line, and the column. PrintMark draws diagrams as vector graphics from this
  text (see *Integration Pattern*).
- **Files through a resolver** (`PrintMark-Shared-CanvasNet-RenderFileAccess` and `-ResourceLinks`):
  `ViewerRenderOptions.Resources` is the resolver through which CanvasNet reads every file that a picture names (the
  image or nested SVG of an SVG, the data file of a chart, the include of a diagram or a model), relative to the
  location of the picture. The option cannot be combined with a folder or a file access policy (CanvasNet refuses the
  combination), and with no resolver and no folder no file is read. A link of an SVG that the resolver refuses or that
  is missing leaves the picture drawn without it and adds a note with a code (`image-access-denied`,
  `svg-image-unresolved`, or `file-access-denied`) and a message that names the file.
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

- **Formats** (`PrintMark-Shared-CanvasNet-Formats`, `-FormatsMathMl`, and `-FormatsExtensions`): a page of a PDF file,
  a slide of a PowerPoint presentation, a page of a Visio drawing (vsdx and vsdm), and an OpenSCAD model are drawn as
  pixels of the natural size of the page or view, a MathML equation is given as SVG text, and
  `CanvasNetViewer.Extensions` names every extension that the package draws; PrintMark accepts exactly those extensions
  and keeps no list of kinds of its own.
- **Fragments** (`PrintMark-Shared-CanvasNet-Fragments`, `-FragmentsRefused`, and `-FragmentsUnused`):
  `ViewerRenderOptions.Fragment` (the text after the `#` of the link) and `Attributes` (the Pandoc form) choose the
  page, slide, or view, the fragment winning over an attribute of the same name; a page that does not exist is the error
  `page-out-of-range`, a value that cannot be used is `image-fragment-invalid`, and a parameter that the kind does not
  use, or that is given twice, is a warning note with a code that starts with `image-fragment-`, while the picture is
  drawn.
- **Picture options** (`PrintMark-Shared-CanvasNet-PictureOptions`, `-PictureOptionsRefused`, and
  `-PictureOptionsUnused`): the attributes `theme`, `scale`, `size`, `background`, and `param-NAME` (also the parameters
  of the fragment) change the SVG text of a chart, a diagram, and an equation, and of an SVG file, with the natural size
  that `scale` and `size` give; the SVG text of an SVG file keeps its background, which PrintMark completes in the
  `ImageLibrary` and `SvgTranslator` units; `size` together with `scale` is the error `usage-error`; and a parameter
  that the kind does not use is the warning note `image-fragment-unknown-parameter` (a chart parameter that the chart
  does not declare, `vl-param-unknown`), which PrintMark reports as `PM0044`.
- **TeX math** (`PrintMark-Shared-CanvasNet-TexMath`): the requirement states the observable capability (TeX math,
  inline or display, drawn as vector graphics with its measures, reproducibly, with unsupported, malformed, and
  over-limit TeX reported); the calls named here are the integration design that PrintMark uses to obtain it, and are
  not part of the requirement. `MathMlDocument.ParseTex(tex, display, options)` of the `DemaConsulting.CanvasNet.MathMl`
  package (reached through the viewer package) reads TeX math, inline or display, and `RenderSvg(options)` writes it as
  SVG text of paths and text of its math font at the font size, scale, and color that the options give, as a
  `MathMlSvgPicture` with the `Width`, the `Height`, the `Baseline` (the whole-pixel row of the baseline, from the top),
  the `Ascent`, and the `Descent`, with the same SVG for the same input. A command or environment that is not supported
  is given to the `UnsupportedFeatureHandler` (and a warning to the `WarningHandler`) with its place and is drawn as a
  marker, a malformed text throws `MathMlSyntaxException` with a code and a location, an equation beyond a limit of
  `MathMlLimits` throws `MathMlRenderException` or `InvalidDataException`, and a character that no bundled font has is a
  warning. PrintMark reports what the handlers give as `PM0045`.

The package can also edit and compare images, and offers help cards about its formats. PrintMark does not use these
features and does not claim them. One regression check
(`CanvasNet_Render_PdfPageWithCffFontSubset_DrawsTheTextOnTheBackground`) draws a PDF page that uses a CFF font subset,
the form in which PrintMark embeds the OpenType fonts of a theme, because external PDF consumers such as DocDown render
that output; it verifies no requirement.

### Integration Pattern

CanvasNet is a runtime dependency referenced by the package reference of the library project and shipped as a dependency
of the NuGet package, with its transitive packages. Only the `ImageLibrary` unit uses the viewer, through one adapter,
`PictureRenderer` (the `SvgTranslator` unit converts SVG arcs with arithmetic of its own, and the tests of the unit
compare the result with the arc converter of the package, which draws the same arcs as pixels); the `MathRenderer` unit
uses the TeX math package that the viewer brings (`DemaConsulting.CanvasNet.MathMl`), as described under *TeX math* and
in its own design.

The unit never gives CanvasNet a path, a folder, or a file access policy. It reads the bytes of a picture through the
content resolver of the compilation (a file scope, files held in memory, or a resolver of the caller), so the link
policy and the roots of the scope govern the picture too, and passes them as a stream with the logical location where
the picture was found (for a diagram written in the Markdown, a location in the folder of the Markdown file whose
extension names the kind of source). With the same limited resolver in `ViewerRenderOptions.Resources` (the only
file-related option that PrintMark sets) CanvasNet reads every file that the picture names itself relative to that
location, so the resolver is the whole file policy: the roots, the links, and the limits of a scope, the logical paths
of files in memory, and whatever a resolver of the caller refuses apply to the pictures and to the files that the
pictures name alike, and nothing rests on a default of the package (a folder or a policy that PrintMark could set would
only be a way to widen the resolver, and CanvasNet refuses the combination). A library without a resolver gives a
resolver that refuses every file with a reason, so a picture that needs a file is told why it cannot have it. Two routes
lead from a source to the PDF file:

- **Vector route** (the default for an SVG file and for a diagram, under every file access). The source is rendered to
  SVG text in memory (`PictureRenderer.Vector`, `CanvasNetViewer.RenderSvg`): no file, folder, or temporary file is
  made, so a diagram is a vector drawing in a confined build and in a compilation from files in memory as well. An SVG
  file comes back flattened (the images and nested SVG files that it links are read through the resolver and embedded as
  data). A mistake in the diagram (the error codes that end in `-error`) is reported with its location and message, the
  same on both routes, and the message names no folder, so it does not vary. A link of an SVG that the resolver refused
  is a note that `PictureRenderer.Split` turns into a warning (`PM0024`) of the picture. The natural size comes from
  CanvasNet, so the layout is the one that the pixels would have. The SVG text is then translated into a vector drawing;
  if the translator cannot draw it exactly, the picture goes to the pixel route with the reason.
- **Pixel route** (the fallback, and MathML). A drawing is requested at the width in pixels that the print size and the
  resolution of the figure style need (`CanvasNetViewer.Render` with the same options), and is drawn again only when
  that width differs by more than a tolerance. The unit copies the rows of the surface into an array of RGBA pixels,
  makes a PdfKit image of them, and keeps no CanvasNet object beyond the call.

Each `ViewerException` and each of the few other exceptions that a renderer may raise on hostile input is turned into a
diagnostic (`PM0025`, `PM0026`, or the code for a missing image) and the figure falls back to its text; a
`file-access-denied` of a diagram or an SVG is a `PM0026` problem whose message names the confinement. A picture that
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
- **Public API of the package.** The package first offered the SVG of a diagram only through a file-based viewer
  operation (input from a path, output to a path), which PrintMark used from a private scratch folder, with a file
  access policy that confined CanvasNet to that folder, copies of the approved data files of a chart, and a rewrite of
  the data addresses. The package now offers the SVG text in memory from a stream and a location, with a resolver for
  the files that the source names, and PrintMark uses that.
- **Options for getting the SVG text of a diagram.** (B1) the file-based operation in a private scratch folder, behind
  one seam: used as the interim route, now removed, because it needed a folder that was not content of the document,
  made the confinement of a chart's data file a matter of the tool's own policy, and cost file input and output and
  about half a second per distinct diagram; (B2) reflection into the internal methods: rejected, because it uses the
  internals of a shared package, breaks with the next prerelease, fails under trimming, and is a security smell; (B3)
  wait and draw SVG files only: rejected, because diagrams are the common case; (B4) the scratch folder whatever the
  scope: removed with B1; (B5) the in-memory operation with a resolver, behind one adapter: chosen.
- **Options for turning SVG into PDF content.** (A1) a translator in PrintMark that makes an internal display list that
  the renderer replays: chosen; (A2) import a PDF page that CanvasNet renders: rejected, because CanvasNet cannot write
  PDF; (A3) attach the SVG: rejected, because it is not page content; (A4) text as outlines: rejected, because outlines
  are not text and would need fonts that PrintMark does not bundle.
- **Consequences for the dependency.** An upgrade of the package must keep the in-memory SVG operation, the size equal
  to the pixel drawing, the reading of every file that a picture names through the resolver that it is given (relative
  to the location of the picture), and the refusal of a combination of a resolver with a folder or a policy, which the
  direct tests check. The versions of the package that this repository uses while it waits for a release are recorded in
  the project file and the package source file with a note that the owner replaces them.

### Assumptions

- A call of the renderer is stateless and safe to make from several threads, and draws the same pixels for the same
  input on the same machine; the SVG text that the viewer writes is the same for the same source.
- The renderer does not read any file or fetch anything from the network on its own: the source and what it embeds are
  those that the caller passes, and it reads a file that a picture names only through the resolver that it was given
  (PrintMark gives it a resolver and neither a folder nor a policy, so what the resolver refuses stays unread).
- The size that the SVG operation reports for a picture equals the size of the pixel drawing of the same picture, so
  that the layout does not depend on the route.
- The SVG that the package writes for a diagram uses the paths, shapes, and text elements that `SvgTranslator` reads,
  with the fonts that the package measures with (the Liberation families); anything else makes the picture fall back to
  pixels instead of being drawn wrongly.
- A source that the renderer cannot draw raises a `ViewerException`; PrintMark also handles the few other exception
  types that a renderer may raise on hostile input, so that the run never ends because of the content of a picture.
- The package follows its own release notes for breaking changes; upgrades are deliberate and re-verified (see *Shared
  Package Integration Design*).
