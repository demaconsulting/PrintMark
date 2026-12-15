## CanvasNet

### Purpose

DemaConsulting.CanvasNet.Tool draws the diagrams and pictures of the documentation at authoring time. It was chosen
because it renders diagram sources (Mermaid, SVG, and other formats) to raster images with one command and can compare
two images against a tolerance, so a committed picture can be checked against its source. The documents themselves are
compiled by PrintMark, which draws the diagram fences and pictures of the Markdown through the CanvasNet runtime
library (see *CanvasNet Package Integration Design*); the tool is not part of the document build.

### Features Used

- Rendering of Mermaid sources and SVG pictures to PNG images (`canvasnet` with an input and an output file)
- Image comparison (`canvasnet compare`) with root-mean-square and difference-ratio thresholds, which checks that the
  committed README banner is current (`docs/images/render-hero.ps1 -Check`)
- Self-validation of the built-in test suite (`--validate --results`)

### Integration Pattern

CanvasNet is invoked as a `dotnet tool` from the tool manifest (`dotnet canvasnet`), by the authors of the documentation
and by `docs/images/render-hero.ps1`. The build-docs job runs the self-validation before the first document is compiled
and stores `artifacts/canvasnet-self-validation.trx` as OTS evidence for ReqStream. Each run is a stateless command-line
invocation: it reads the source files, writes the images, and exits, with no initialization or disposal.
