## CanvasNet Verification

This document provides the verification evidence for the CanvasNet OTS tool. Requirements for this
OTS tool are defined in the CanvasNet OTS Software Requirements document.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders the diagram blocks and the pictures that are not common raster images of the
Markdown documents through its Pandoc filter (`docs/filters/canvasnet.lua`) in the Pandoc steps of the build-docs job,
for the documents that contain such content.

### Verification Approach

CanvasNet is verified by its self-validation, and by its use in the documentation build of this project. The CI
build-docs job runs `dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first
document is compiled, which exercises the built-in test suite (including the Pandoc filter, Mermaid, and SVG scenarios
below) and records the results for ReqStream.

The project-level evidence is the build of the documents that hold figures. The design document and the user guide
include the SVG architecture diagram (`docs/images/architecture.svg`), and the Pandoc step of each of those documents
runs the CanvasNet filter on it. A filter that fails stops the Pandoc step with an error, so the build of those
documents does not succeed; FileAssert then checks that each generated document exists and has the expected title
and, for the PDF files, metadata and page count. FileAssert does not assert on the figures themselves, so the figures
are covered by the failure of the step and by review of the generated PDF files, not by a content assertion.

### Test Scenarios

#### CanvasNetTool_PandocFilter

**Scenario**: CanvasNet runs as a Pandoc filter on a document with a diagram block.

**Expected**: Renders the diagram into the document.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderMermaid

**Scenario**: CanvasNet renders a Mermaid diagram.

**Expected**: Produces the rendered image.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderSvg

**Scenario**: CanvasNet renders an SVG picture.

**Expected**: Produces the rendered image.

**Requirement coverage**: `PrintMark-OTS-CanvasNet-PandocFilter`.

### Requirements Coverage

- **`PrintMark-OTS-CanvasNet-PandocFilter`**: CanvasNetTool_PandocFilter, CanvasNetTool_RenderMermaid,
  CanvasNetTool_RenderSvg
