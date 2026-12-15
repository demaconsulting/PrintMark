## CanvasNet Verification

This document provides the verification evidence for the CanvasNet OTS tool. Requirements for this OTS tool are defined
in the CanvasNet OTS Software Requirements document.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders Mermaid diagram sources and SVG pictures of the documentation to PNG images and
compares two images of the same size, reporting the differences as metrics. The tool is used at authoring time and is
not part of the document build.

### Verification Approach

CanvasNet is verified by its self-validation. The CI build-docs job runs
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first document is compiled,
which exercises the built-in test suite (including the Mermaid, SVG, PNG, and comparison scenarios below) and records
the results for ReqStream. The tool is also run by `docs/images/render-hero.ps1 -Check` to prove that the committed
README banner is current. The CanvasNet runtime library that PrintMark uses is verified separately, by the tests
described in *CanvasNet Package Verification*.

The self-validation scenarios do not record the failure exit codes of the tool or its `--threshold` limits; those
behaviors are vendor-documented (`canvasnet help errors`, `canvasnet help compare`) and the repository relies on them
only through `render-hero.ps1 -Check`.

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
