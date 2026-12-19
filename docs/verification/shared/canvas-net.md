## CanvasNet Package Verification

This document provides the verification evidence for the CanvasNet Shared Package. Requirements for this Shared Package
are defined in the CanvasNet Shared Package Requirements document (`docs/reqstream/shared/canvas-net.yaml`).

### Verification Approach

CanvasNet is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through
tests of this repository that use the real package, never a mock or test double. The tests are of two kinds:

- **Direct tests of the package** in `test/OtsSoftwareTests/CanvasNetTests.cs`: each test calls `CanvasNetViewer.Render`
  with a source that is written inline or built from scratch (`TestPictures.cs`) and asserts on the size and the pixels
  of the result or on the exception; the SVG output tests call the public viewer operation that writes SVG to a file
  (`ImageRenderer.Execute`) in a scratch folder and assert on the SVG text.
- **Tests of the features through PrintMark**: the tests of the `ImageLibrary` unit (`ImageLibraryPictureTests` and
  `ImageLibraryVectorTests`) and of the figures (`FigureLayoutTests` and `FigureVectorRenderingTests`) prove the
  features as PrintMark uses them: a picture drawn as pixels at the width of its placed size, a diagram drawn from its
  text, a diagram exported as SVG and drawn as vector graphics, a PNG file with an alpha channel decoded, and a diagram
  with an error falling back to its text.

The tests prove that PrintMark gets what it needs from the package; they do not re-verify the internals of the package
(the drawing of every element of every format).

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory sources, need no network, and run on every target
framework. The SVG output tests write the source of a picture to a scratch directory that they create and delete,
because the operation under test reads and writes files.

### Acceptance Criteria

All scenarios below pass on every target framework. A drawing with another size than the one asked for, a pixel with the
wrong color or alpha, a blank diagram or one without the distinctive fill color of its renderer, a picture above the
pixel limit that is drawn or a picture at the limit that is refused, a failure that is not a `ViewerException`, SVG text
that has no text element for a label, that embeds a raster picture, that has another size than the pixel drawing, or
that differs between two runs, a file outside the allowed folder that is read (a file that a picture names under a
policy that denies it, or outside the folders of a confining policy), a file inside the allowed folder that is not read,
or a diagram with a mistake that is not refused with an error code and a location is a failure.

### Test Scenarios

**Vector Pictures** (`PrintMark-Shared-CanvasNet-VectorPictures`): an SVG picture of 200 by 100 units is drawn at 200 by
100 pixels, and at 800 by 400 pixels when 800 is asked for, and the top left pixel is the fill color of the picture.
Tested by `CanvasNet_Render_Svg_DrawsPixelsAtRequestedWidthKeepingProportions`,
`ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth`, and
`LayoutSubsystem_FigureVector_Fallback_DrawnAtResolutionOfPlacedWidth`.

**SVG Output** (`PrintMark-Shared-CanvasNet-SvgOutput`, `-SvgOutputFileAccess`, and `-SvgOutputErrors`): a Mermaid flow,
a PlantUML sequence, a Vega-Lite chart, and an SVG picture, each written to a scratch folder and rendered to an `.svg`
file by the viewer operation, give SVG text that starts with the `svg` element, has paths (or rectangles) and the label
of the picture as a text element, embeds no raster picture, has the size in pixels of the pixel drawing of the same
source, and is the same text when written again. A Vega-Lite chart whose data file, and a PlantUML diagram whose
included file, is inside the scratch folder are drawn with the content of the file (unique text in the file shows in the
SVG); the same sources that name a real, readable file of another folder (by absolute path, `file:` reference, or `..`)
never read it: the operation, confined to the scratch folder by a file access policy, refuses them with the error code
`file-access-denied` (a PlantUML include written as a `file:` reference is not taken as a path by PlantUML and is left
out), and the unique text of that file is in neither the message nor the output. A text that is not a diagram is refused
with a `ViewerException` whose code ends in `-error` and whose location is line 1, column 1. Tested by
`CanvasNet_ImageRenderer_SvgOutput_WritesVectorTextForDiagramsAndSvg`,
`CanvasNet_ImageRenderer_SvgOutput_FileAccessPolicy_ReadsInsideAndDeniesOutsideFiles`,
`CanvasNet_ImageRenderer_SvgOutput_SyntaxError_CarriesLocation`,
`CanvasNetSvgExport_Export_TrustedScope_SvgWithTextAndPathsAndTheNaturalSize`,
`CanvasNetSvgExport_Export_MistakeInTheDiagram_ProblemWithLocationNoScratchFolder`,
`ImageLibrary_TryGetPicture_DiagramCorpus_TrustedScope_DrawingWithTheNaturalSizeOfThePixels`,
`ImageLibrary_TryGetPicture_Diagram_ExportSourceError_ProblemWithoutPixelAttempt`, and
`PdfRenderer_Render_FigureVector_MermaidFlowchart_PathsAndTextNoImage` (the last three show that PrintMark can draw what
the package writes).

**Render File Access** (`PrintMark-Shared-CanvasNet-RenderFileAccess`): an SVG picture that names a real PNG file, a
Vega-Lite chart whose data is a real file, and a PlantUML diagram that includes a real file are rendered from a stream
with the folder of the files and the default policy (which allows every file), and each reads its file (the picture is
drawn with the image, the chart and the diagram render); the same render with a policy that denies every file leaves the
image out with the note `image-access-denied` and refuses the chart and the diagram with the error code
`file-access-denied`; and the render of the SVG picture from a stream with a denying policy and no folder gives the same
pixels as with the folder. Tested by `CanvasNet_Render_DenyAllFileAccessPolicy_LoadsNoFileThatThePictureNames`,
`ImageLibrary_PictureFileAccess_DeniesAFileThatCanvasNetIsAskedToLoad` (the same with the policy of PrintMark), and
`ImageLibrary_PictureOptions_DenyEveryFileAndGiveNoFolder` (every render of PrintMark carries that policy).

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

### Regression Checks

The following test guards a defect of an earlier version of the package and verifies no requirement: PrintMark does not
draw PDF files itself. `CanvasNet_Render_PdfPageWithCffFontSubset_DrawsTheTextOnTheBackground` draws a US Letter page
that PdfKit wrote with the word `AVATAR` in the CFF test font (embedded as a `CIDFontType0C` subset, the form in which
PrintMark embeds the OpenType fonts of a theme) and checks that the page has the proportions of the page, a white pixel
at its top left corner, and at least 500 dark pixels but fewer than a quarter of all pixels, so that the page is neither
blank nor dark. External PDF consumers that draw pages with the package, such as DocDown, depend on this output, and an
earlier version drew such a page blank.
