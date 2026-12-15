## CanvasNet Verification

This document provides the verification evidence for the CanvasNet OTS tool. Requirements for this OTS tool are defined
in the CanvasNet OTS Software Requirements document.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders diagram sources and vector pictures of the documentation to raster images and
compares two images against a tolerance. The tool is used at authoring time and is not part of the document build.

### Verification Approach

CanvasNet is verified by its self-validation. The CI build-docs job runs
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first document is compiled,
which exercises the built-in test suite (including the Mermaid, SVG, PNG, and comparison scenarios below) and records
the results for ReqStream. The tool is also run by `docs/images/render-hero.ps1 -Check` to prove that the committed
README banner is current. The CanvasNet runtime library that PrintMark uses is verified separately, by the tests
described in *CanvasNet Package Verification*.

### Test Scenarios

#### CanvasNetTool_RenderMermaid

**Scenario**: CanvasNet renders a Mermaid diagram.

**Expected**: Produces the rendered image.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

#### CanvasNetTool_RenderSvg

**Scenario**: CanvasNet renders an SVG picture.

**Expected**: Produces the rendered image.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

#### CanvasNetTool_RenderPng

**Scenario**: CanvasNet renders a picture to a PNG image.

**Expected**: Produces a PNG file.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

#### CanvasNetTool_Compare

**Scenario**: CanvasNet compares two images against thresholds.

**Expected**: Reports whether the images are equal within the tolerance.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-Render`.

### Requirements Coverage

- **`PrintMark-OTS-CanvasNet-Render`**: CanvasNetTool_RenderMermaid, CanvasNetTool_RenderSvg, CanvasNetTool_RenderPng,
  CanvasNetTool_Compare
