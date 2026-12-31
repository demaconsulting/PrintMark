## CanvasNet Package Verification

This document provides the verification evidence for the CanvasNet Shared Package. Requirements for this Shared Package
are defined in the CanvasNet Shared Package Requirements document (`docs/reqstream/shared/canvas-net.yaml`).

### Verification Approach

CanvasNet is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through
tests of this repository that use the real package, never a mock or test double. The tests are of two kinds:

- **Direct tests of the package** in `test/OtsSoftwareTests/CanvasNetTests.cs`: each test calls
  `CanvasNetViewer.Render`, `CanvasNetViewer.RenderSvg`, or `CanvasNetViewer.RenderPicture` with a source that is
  written inline or built from scratch (`TestPictures.cs`), as a stream with a logical location, and asserts on the size
  and the pixels of the result, on the SVG text, or on the exception; the files that a picture names are provided
  through a resolver (a scope over a scratch folder, or files held in memory).
- **Tests of the features through PrintMark**: the tests of the `ImageLibrary` unit (`ImageLibraryPictureTests`,
  `ImageLibraryVectorTests`, and `ImageLibraryResourceTests`) and of the figures (`FigureLayoutTests` and
  `FigureVectorRenderingTests`) prove the features as PrintMark uses them: a picture drawn as pixels at the width of its
  placed size, a diagram drawn from its text, a diagram rendered as SVG in memory and drawn as vector graphics, a PNG
  file with an alpha channel decoded, and a diagram with an error falling back to its text.

The tests prove that PrintMark gets what it needs from the package; they do not re-verify the internals of the package
(the drawing of every element of every format).

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory sources, need no network, and run on every target
framework. The tests of the files that a picture names write the files to a scratch directory that they create and
delete (or hold them in memory), because the resolver under test reads them.

### Acceptance Criteria

All scenarios below pass on every target framework. A drawing with another size than the one asked for, a pixel with the
wrong color or alpha, a blank diagram or one without the distinctive fill color of its renderer, a picture above the
pixel limit that is drawn or a picture at the limit that is refused, a failure that is not a `ViewerException`, SVG text
that has no text element for a label, that embeds a raster picture, that has another size than the pixel drawing, or
that differs between two runs, a file that the resolver refuses that is read, a file that the resolver allows that is
not read, a render that accepts a folder or a file access policy together with a resolver, or a diagram with a mistake
that is not refused with an error code and a location is a failure.

### Test Scenarios

**Vector Pictures** (`PrintMark-Shared-CanvasNet-VectorPictures`): an SVG picture of 200 by 100 units is drawn at 200 by
100 pixels, and at 800 by 400 pixels when 800 is asked for, and the top left pixel is the fill color of the picture.
Tested by `CanvasNet_Render_Svg_DrawsPixelsAtRequestedWidthKeepingProportions`,
`ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth`, and
`LayoutSubsystem_FigureVector_Fallback_DrawnAtResolutionOfPlacedWidth`.

**Render Picture** (`PrintMark-Shared-CanvasNet-RenderPicture`): an SVG picture and a Mermaid diagram given as a stream
with a logical location come back as SVG text, and a raster picture comes back as pixels, each with the size that a
pixel render gives, whatever the options, and the pictures own the pixels that they return. A library over files held in
memory draws a diagram, a chart with its data file, an SVG with a link, and a raster picture with no file at all. Tested
by `CanvasNet_RenderPicture_VectorAndRasterSources_SvgTextOrPixelsWithTheNaturalSize`,
`CanvasNet_RenderPicture_VectorSources_SvgTextWithPathsAndLabelsAtTheNaturalSize`, and
`ImageLibrary_InMemoryLibrary_DrawsEveryKindWithNoFile`.

**Formats** (`PrintMark-Shared-CanvasNet-Formats`, `-FormatsMathMl`, and `-FormatsExtensions`): a PDF file, a PowerPoint
presentation, and a Visio drawing (as vsdx and as vsdm), each of two pages or slides filled with one color, come back as
pixels of the natural size of a page (192 by 128, 480 by 360, and 384 by 288) with the color of the first page in the
middle; an OpenSCAD model comes back as pixels; a MathML equation comes back as SVG text; and
`CanvasNetViewer.Extensions` names every kind that PrintMark accepts and neither `.tex` nor `.webp`. Tested by
`CanvasNet_RenderPicture_PagedAndModelFormats_DrawPdfPptxVisioAndOpenScadAsPixels`,
`CanvasNet_Extensions_NameEveryKindThatPrintMarkAccepts`, and
`ImageLibrary_TryGetPicture_PixelKind_PixelsWithoutReasonUnderEveryFileAccess`.

**Fragments** (`PrintMark-Shared-CanvasNet-Fragments`, `-FragmentsRefused`, and `-FragmentsUnused`): the page 2 of a PDF
file is chosen by the fragment `page=2` and by the attribute `page=2` (the color of the second page, `Page` 2 of 2, no
note), the fragment `page=1` wins over the attribute `page=2`, the fragment `page=2&bogus=1` draws page 2 with one
warning note `image-fragment-unknown-parameter` that names the parameter, `page=9` is refused with the error code
`page-out-of-range`, and `page=abc` with `image-fragment-invalid`. Tested by
`CanvasNet_RenderPicture_Fragments_ChoosePagesAndReportWhatIsNotUsed`,
`ImageLibrary_TryGetPicture_Visio_FragmentAndAttributes_ChooseThePage`,
`ImageLibrary_TryGetPicture_PageOrSlideOutOfRange_IsPM0025`, and
`ImageLibrary_TryGetPicture_UnknownParameter_WarningAndStillDrawn`.

**Picture options** (`PrintMark-Shared-CanvasNet-PictureOptions`, `-PictureOptionsRefused`, and
`-PictureOptionsUnused`): the parameter `param-cutoff=4` (as an attribute and as the fragment `param.cutoff=4`) gives a
chart with one bar where the chart without it has two, `theme=dark` (as an attribute and as the fragment) changes the
SVG text of a Mermaid diagram, `scale=0.5` halves its size, `size=200x100` makes it 200 by 100 pixels, and
`background=red` adds a red rectangle; the same `scale` gives the SVG text of an SVG file twice its size, and
`background` leaves it without a rectangle (the unit completes that); a `size` together with a `scale` is the error
`usage-error`, a theme that does not exist is `image-fragment-invalid`, and `page=2` on a diagram is a warning note
`image-fragment-unknown-parameter`. Tested by
`CanvasNet_RenderPicture_PictureOptions_ChangeTheDrawingOfDiagramsAndCharts`,
`ImageLibrary_TryGetPicture_ChartParameter_ChangesTheDrawingUnderEveryFileAccess`, and
`ImageLibrary_TryGetPicture_UnusableValues_ArePM0025`.

**TeX Math** (`PrintMark-Shared-CanvasNet-TexMath`): the TeX `\frac{a}{b} + x_1` is parsed as inline and as display math
and written as SVG text that has text elements and rectangles, a width, and a `Baseline` inside the picture whose
`Descent` is the height less the baseline, with a display picture taller than the inline one and the same SVG when it is
parsed and written again; `x \foo y` is written with exactly one report that names `\foo`, the text `\frac{a` throws
`MathMlSyntaxException` with the TeX syntax error code and a known location, and a text of 100 characters beyond a limit
of 10 is refused with `InvalidDataException`. Tested by
`CanvasNet_ParseTex_RenderSvg_DrawsMathWithBaselineAndReportsProblems`; the unit `MathRenderer` and the system tests of
the library prove the same package as PrintMark uses it.

**SVG Output** (`PrintMark-Shared-CanvasNet-SvgOutput`, `-SvgOutputFileAccess`, and `-SvgOutputErrors`): a Mermaid flow,
a PlantUML sequence, a Vega-Lite chart, and an SVG picture, each rendered to SVG text in memory from a stream and a
location, give SVG text that starts with the `svg` element, has paths (or rectangles) and the label of the picture as a
text element, embeds no raster picture, has the size in pixels of the pixel drawing of the same source, and is the same
text when rendered again. A Vega-Lite chart whose data file, and a PlantUML diagram whose included file, is inside the
folder of a scope that confines file access are drawn with the content of the file (unique text in the file shows in the
SVG); the same sources that name a real, readable file of another folder (by absolute path, `file:` reference, or `..`)
never read it: the resolver refuses them and CanvasNet reports the error code `file-access-denied` (a PlantUML include
written as a `file:` reference is not taken as a path by PlantUML and is left out), and the unique text of that file is
in neither the message nor the output. A text that is not a diagram is refused with a `ViewerException` whose code ends
in `-error` and whose location is line 1, column 1. Tested by
`CanvasNet_RenderPicture_VectorSources_SvgTextWithPathsAndLabelsAtTheNaturalSize`,
`CanvasNet_RenderPicture_FileAccessThroughTheResolver_ReadsInsideAndDeniesOutsideFiles`,
`CanvasNet_RenderPicture_SyntaxError_CarriesLocation`,
`PictureRenderer_Vector_Diagram_SvgWithTextAndPathsAndTheNaturalSize`,
`PictureRenderer_ProblemOf_MistakeInTheDiagram_ProblemWithLocation`,
`ImageLibrary_TryGetPicture_DiagramCorpus_TrustedScope_DrawingWithTheNaturalSizeOfThePixels`,
`ImageLibrary_TryGetPicture_Diagram_RendererSourceError_ProblemWithoutPixelAttempt`, and
`PdfRenderer_Render_FigureVector_MermaidFlowchart_PathsAndTextNoImage` (the last four show that PrintMark can draw what
the package writes and reports what it refuses).

**Render File Access** (`PrintMark-Shared-CanvasNet-RenderFileAccess`): an SVG picture that names a real PNG file, a
Vega-Lite chart whose data is a real file, and a PlantUML diagram that includes a real file are rendered from a stream
through a resolver that refuses them: the image is left out with the note `image-access-denied` and the chart and the
diagram are refused with the error code `file-access-denied`; the same render through a resolver that allows them loads
the same real files (so the denial is the resolver); and a render with no resolver loads none at all. No folder and no
file access policy is given, because CanvasNet refuses to combine them with a resolver, and every render of PrintMark
carries the resolver and nothing else to read with. Tested by
`CanvasNet_RenderPicture_NoFolderNoPolicy_LoadsOnlyWhatTheResolverAllows`,
`ImageLibrary_PictureResolver_DecidesWhichFileAPictureMayLoad` (the same through the library), and
`PictureRenderer_Options_GiveTheResolverAndNoFolderOrFileAccessPolicy` (every render of PrintMark is made with those
options).

**Resource Links** (`PrintMark-Shared-CanvasNet-ResourceLinks`): an SVG picture that links to files has them read
through the resolver relative to the location of the picture, in memory: a linked picture is embedded in the SVG text, a
linked file that the resolver refuses (a path that leaves the folder of a confined scope) stays as written and is
reported with the note `image-access-denied`, and a picture that links nothing is returned as it is. Through the library
the SVG in memory has its image and its nested SVG read relative to the folder of the SVG, and a refused link is a link
problem while the picture is still drawn. Tested by
`CanvasNet_RenderPicture_SvgLinks_ReadThroughTheResolverRelativeToThePicture`,
`ImageLibrary_DiagramFiles_SvgInMemory_LinksAreReadRelativeToTheSvg`, and
`ImageLibrary_DiagramFiles_SvgLinkRefused_IsALinkProblemAndThePictureIsDrawn`.

**Diagrams** (`PrintMark-Shared-CanvasNet-Diagrams`): a Mermaid flow, a PlantUML sequence, and a Vega-Lite chart are
each drawn into pixels of a useful size with more than 50 distinct colors (so the drawing is not blank), with the
distinctive fill of its renderer in more than 1000 pixels (the node fill of Mermaid, the participant fill of PlantUML,
and the bar fill of Vega-Lite), and each with a size of its own. Tested by
`CanvasNet_Render_DiagramSources_DrawMermaidPlantUmlAndVegaLite`,
`ImageLibrary_TryGetPicture_Diagram_DrawnWithoutScope`, and `LayoutSubsystem_FigureDiagram_MermaidDrawnWithCaption`.

**Raster Formats** (`PrintMark-Shared-CanvasNet-RasterPictures`): a PNG, a JPEG, a GIF, a BMP, and a TIFF picture, each
of another size, are decoded to a drawing of the width and height of the picture. The GIF, BMP, and TIFF files are built
from scratch by the test and the JPEG file is a small fixture that CanvasNet wrote. A valid PNG file with Adam7
interlacing, which the PDF library does not embed, is decoded to a drawing of its size as well. Tested by
`CanvasNet_Render_RasterFormats_DecodeToPixelsOfThePictureSize` and
`CanvasNet_Render_InterlacedPng_DecodesEveryPixelToItsPosition`.

**Raster Color** (`PrintMark-Shared-CanvasNet-RasterColor`): every pixel of the PNG (with and without alpha), GIF, BMP,
and TIFF pictures of the solid color (200, 40, 60) is exactly that color and fully opaque, and every pixel of the JPEG
picture is within three levels of it. Every pixel of an interlaced PNG file of 11 by 9 pixels, which has a color of its
own at each position and is built from scratch by the test, is decoded with its color and full opacity at its own
position. Tested by `CanvasNet_Render_RasterFormats_KeepTheColorOfEveryPixel` and
`CanvasNet_Render_InterlacedPng_DecodesEveryPixelToItsPosition`.

**Raster Alpha** (`PrintMark-Shared-CanvasNet-RasterAlpha`): a PNG file whose pixels have the color (200, 40, 60) and
the alpha 128 is decoded with exactly that color and alpha in every pixel, an opaque PNG file and a BMP file with the
alpha 255. Tested by `CanvasNet_Render_RasterPictures_DecodesPngWithAlphaAndBmpToPixels` and
`ImageLibrary_TryGetPicture_PngWithAlpha_KeepsAlpha`.

**Pixel Limit** (`PrintMark-Shared-CanvasNet-PixelLimit`): a PNG file of 4096 pixels is refused when at most 100 pixels
may be decoded, and a PNG file of 32 pixels is drawn in full when the limit is 32 and refused, with no drawing returned,
when the limit is 31. Tested by `CanvasNet_Render_PixelLimit_RefusesLargerPictureWithViewerException` and
`CanvasNet_Render_PixelLimit_AtTheLimitDrawsAndOneBelowRefuses`.

**Error Reporting** (`PrintMark-Shared-CanvasNet-ErrorReporting`): a damaged SVG picture, a text that is not a Mermaid
diagram, and bytes that are not a PNG file each raise a `ViewerException` with a code and a message, and a diagram with
an error is reported by the `ImageLibrary` unit and shown as its text. Tested by
`CanvasNet_Render_InvalidSources_AreReportedAsViewerExceptionWithCode`,
`ImageLibrary_TryGetPicture_InvalidMermaid_DiagramRenderFailed`, and
`LayoutSubsystem_FigureFallback_InvalidDiagram_SourceShownAsCode`.

**Error Location** (`PrintMark-Shared-CanvasNet-ErrorLocation`): a damaged SVG picture (code `corrupt-input`, line 1,
column 46), a text that is not a Mermaid diagram (code `mermaid-error`, line 1, column 1), and a cut-off Vega-Lite chart
(code `vega-lite-error`, line 1, column 11) carry the file name and that position, and the Mermaid error carries a hint
that names the type keyword. Tested by `CanvasNet_Render_SourceErrors_CarryLocationAndHint`.

**Diagnostics** (`PrintMark-Shared-CanvasNet-Diagnostics`): an SVG picture that embeds a file that cannot be loaded is
drawn at its size, and the result lists one note with the code `svg-image-unresolved` that names the file. Tested by
`CanvasNet_Render_UnresolvedPicture_ListsDiagnosticAndDrawsTheRest`.

**Cancellation** (`PrintMark-Shared-CanvasNet-Cancellation-Svg` and `-Pixels`): a Mermaid diagram that is rendered with
a live token is drawn (SVG text), and rendered with a token that is cancelled it ends with an
`OperationCanceledException` and not with a `ViewerException`, for both the SVG text and the pixels. Tested by
`CanvasNet_Render_CancelledToken_ThrowsOperationCanceledException`. How PrintMark uses the token is verified by the
tests of its own units (the ImageLibrary and the MathRenderer), not by this package evidence.

### Regression Checks

The following test guards a defect of an earlier version of the package and verifies no requirement: PrintMark does not
draw PDF files itself. `CanvasNet_Render_PdfPageWithCffFontSubset_DrawsTheTextOnTheBackground` draws a US Letter page
that PdfKit wrote with the word `AVATAR` in the CFF test font (embedded as a `CIDFontType0C` subset, the form in which
PrintMark embeds the OpenType fonts of a theme) and checks that the page has the proportions of the page, a white pixel
at its top left corner, and at least 500 dark pixels but fewer than a quarter of all pixels, so that the page is neither
blank nor dark. External PDF consumers that draw pages with the package, such as DocDown, depend on this output, and an
earlier version drew such a page blank.
