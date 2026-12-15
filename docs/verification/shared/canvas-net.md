## CanvasNet Package Verification

This document provides the verification evidence for the CanvasNet Shared Package. Requirements for this Shared Package
are defined in the CanvasNet Shared Package Requirements document (`docs/reqstream/shared/canvas-net.yaml`).

### Verification Approach

CanvasNet is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through
tests of this repository that use the real package, never a mock or test double. The tests are of two kinds:

- **Direct tests of the package** in `test/OtsSoftwareTests/CanvasNetTests.cs`: each test calls `CanvasNetViewer.Render`
  with a source that is written inline or built from scratch (`TestPictures.cs`) and asserts on the size and the pixels
  of the result or on the exception.
- **Tests of the features through PrintMark**: the tests of the `ImageLibrary` unit (`ImageLibraryPictureTests`) and of
  the figures (`FigureLayoutTests`) prove the features as PrintMark uses them: a picture drawn at the width of its
  placed size, a diagram drawn from its text, a PNG file with an alpha channel decoded, and a diagram with an error
  falling back to its text.

The tests prove that PrintMark gets what it needs from the package; they do not re-verify the internals of the package
(the drawing of every element of every format).

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory sources, need no network, and run on every target
framework.

### Acceptance Criteria

All scenarios below pass on every target framework. A drawing with another size than the one asked for, a pixel with
the wrong color or alpha, a diagram that is not drawn, a picture above the pixel limit that is drawn, or a failure that
is not a `ViewerException` is a failure.

### Test Scenarios

**Vector Pictures** (`PrintMark-Shared-CanvasNet-VectorPictures`): an SVG picture of 200 by 100 units is drawn at 200 by
100 pixels, and at 800 by 400 pixels when 800 is asked for, and the top left pixel is the fill color of the picture.
Tested by `CanvasNet_Render_Svg_DrawsPixelsAtRequestedWidthKeepingProportions`,
`ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth`, and
`LayoutSubsystem_FigureVector_DrawnAtResolutionOfPlacedWidth`.

**Diagrams** (`PrintMark-Shared-CanvasNet-Diagrams`): a Mermaid flow, a PlantUML sequence, and a Vega-Lite chart are
each drawn into pixels of a useful size. Tested by `CanvasNet_Render_DiagramSources_DrawMermaidPlantUmlAndVegaLite`,
`ImageLibrary_TryGetPicture_Diagram_DrawnWithoutScope`, and `LayoutSubsystem_FigureDiagram_MermaidDrawnWithCaption`.

**Raster Pictures** (`PrintMark-Shared-CanvasNet-RasterPictures`): a PNG file with half transparent pixels keeps its
size, color, and alpha; an opaque PNG file and a BMP file are decoded with their size and color. Tested by
`CanvasNet_Render_RasterPictures_DecodesPngWithAlphaAndBmpToPixels` and
`ImageLibrary_TryGetPicture_PngWithAlpha_KeepsAlpha`.

**Pixel Limit** (`PrintMark-Shared-CanvasNet-PixelLimit`): a PNG file of 4096 pixels is refused when at most 100 pixels
may be decoded. Tested by `CanvasNet_Render_PixelLimit_RefusesLargerPictureWithViewerException`.

**Error Reporting** (`PrintMark-Shared-CanvasNet-ErrorReporting`): a damaged SVG picture, a text that is not a Mermaid
diagram, and bytes that are not a PNG file each raise a `ViewerException` with a code and a message, and a diagram with
an error is reported by the `ImageLibrary` unit and shown as its text. Tested by
`CanvasNet_Render_InvalidSources_AreReportedAsViewerExceptionWithCode`,
`ImageLibrary_TryGetPicture_InvalidMermaid_DiagramRenderFailed`, and
`LayoutSubsystem_FigureFallback_InvalidDiagram_SourceShownAsCode`.
