## CanvasNet Verification

This document provides the verification evidence for the CanvasNet OTS tool. Requirements for this OTS tool are defined
in the CanvasNet OTS Software Requirements document.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders Mermaid diagram sources and SVG pictures of the documentation to PNG images and
compares two images of the same size, reporting the differences as metrics. The tool is used at authoring time, and the
document build also uses it to turn the pages of the example projects of the user guide into figures (a page of a PDF
file to a cropped and framed PNG image, and SVG composites of those images).

### Verification Approach

CanvasNet is verified by its self-validation. The CI build-docs job runs
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first document is compiled,
which exercises the built-in test suite (including the Mermaid, SVG, PNG, and comparison scenarios below) and records
the results for ReqStream. The tool is also run by `docs/images/render-hero.ps1 -Check` to prove that the committed
README banner is current. The CanvasNet runtime library that PrintMark uses is verified separately, by the tests
described in *CanvasNet Package Verification*.

The figure build of the user guide (`docs/user_guide/figures/build-figures.ps1`) runs in the build-docs job right before
the user guide is compiled. It is a functional check of the rendering of a PDF page, the crop and the frame, and the
SVG composites on every document build: it renders every page with `--strict`, fails on any non-zero exit code, fails
when a crop of the manifest is not within the page, and fails when an expected PNG image is missing or empty. The
compilation of the user guide with `--strict` does not prove that the figures were embedded, because a missing or
unreadable picture (`PM0024`, `PM0025`) stays a warning in strict mode; the FileAssert test `PrintMark_UserGuidePdf` is
the check that the figures reached the guide (page minimum, figure captions, and no placeholder for a missing image).
The self-validation
scenarios `CanvasNetTool_PdfMinimal` (a minimal PDF page) and `CanvasNetTool_CropResize` (a crop and a resize of an
image) exercise the same operations on the tool itself. They are supporting evidence and trace to no requirement of this
repository, because the requirements of the tool name the Mermaid, SVG, and comparison behavior.

The self-validation scenarios do not record the failure exit codes of the tool or its `--threshold` limits; those
behaviors are vendor-documented (`canvasnet help errors`, `canvasnet help compare`) and the repository relies on them
only through `render-hero.ps1 -Check` and through the figure build, which stops on any non-zero exit code.

### Test Scenarios

#### CanvasNetTool_RenderMermaid

**Scenario**: CanvasNet renders a Mermaid diagram source to a PNG image.

**Expected**: Exits 0 and produces a non-empty PNG image of the diagram.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

#### CanvasNetTool_RenderSvg

**Scenario**: CanvasNet renders an SVG picture to a PNG image.

**Expected**: Exits 0 and produces a non-empty PNG image of the picture.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

#### CanvasNetTool_RenderPng

**Scenario**: CanvasNet renders a picture to a PNG image.

**Expected**: Produces a PNG file.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

#### CanvasNetTool_Compare

**Scenario**: CanvasNet self-validation compares two images of the same size and reports the metrics (the mean absolute
error, the root mean square error, the peak signal-to-noise ratio, the structural similarity, and the difference ratio).
The acceptance examples are the ones that the banner check relies on, with the limits `rmse=1` and `diff-ratio=0.001`:
identical images report a root mean square error of 0.00 and a difference ratio of 0.0000, are within both limits, and
the command exits 0; a solid red and a solid blue picture report a root mean square error of 208.21 and a difference
ratio of 1.0000, are beyond both limits, and the command exits 1 with the error `threshold-failed`.

**Expected**: Reports the metrics for the compared images; the self-validation passes when the metrics are reported.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Compare`.

### Requirements Coverage

- **`PrintMark-OTS-CanvasNet-Render`**: CanvasNetTool_RenderMermaid, CanvasNetTool_RenderSvg, CanvasNetTool_RenderPng
- **`PrintMark-OTS-CanvasNet-Compare`**: CanvasNetTool_Compare
