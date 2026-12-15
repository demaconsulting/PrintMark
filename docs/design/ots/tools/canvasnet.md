## CanvasNet

### Purpose

DemaConsulting.CanvasNet.Tool draws the diagrams and pictures of the documentation at authoring time. It was chosen
because it renders diagram sources (Mermaid, SVG, and other formats) to raster images with one command and can compare
two images against a tolerance, so a committed picture can be checked against its source. The documents themselves are
compiled by PrintMark, which draws the diagram fences and pictures of the Markdown through the CanvasNet runtime
library (see *CanvasNet Package Integration Design*); the tool is not part of the document build.

### Features Used

- Rendering of Mermaid sources (`.mmd`) and SVG pictures (`.svg`) to PNG images (`canvasnet` with an input and an
  output file)
- Image comparison (`canvasnet compare`) of two images of the same size, which reports the mean absolute error, the
  root mean square error, the peak signal-to-noise ratio, the structural similarity, and the difference ratio,
  and exits with code 1 when a `--threshold` limit is exceeded. The check of the committed README banner
  (`docs/images/render-hero.ps1 -Check`) uses the limits `rmse=1` and `diff-ratio=0.001`
- Self-validation of the built-in test suite (`--validate --results`)

### Integration Pattern

CanvasNet is invoked as a `dotnet tool` from the tool manifest (`dotnet canvasnet`), by the authors of the documentation
and by `docs/images/render-hero.ps1`. The build-docs job runs the self-validation before the first document is compiled
and stores `artifacts/canvasnet-self-validation.trx` as OTS evidence for ReqStream. Each run is a stateless command-line
invocation: it reads the source files, writes the images, and exits, with no initialization or disposal.

#### Failure Handling

Every expected failure prints `Error: <code>: <message>` (with a `Hint:` line when there is advice) and exits with
code 1. The failure classes and the action of the caller are:

- **Invalid input** (a missing file, an unknown format, a source syntax error, or an option out of range): exit code 1
  with the stable error code. The author fixes the source or the options, and the render script stops with its own
  error.
- **Render or compare failure** (an unsupported feature under `--strict`, or images of different size): exit code 1
  with the stable error code. The caller treats exit code 1 as a failure and does not use or commit the image.
- **Output cannot be written**: exit code 1. The caller reports the error and does not use the missing or partial
  output.
- **Compare beyond a `--threshold` limit**: the result and any comparison picture are written, then the command exits
  with code 1. `render-hero.ps1 -Check` reports that the committed banner differs from a fresh drawing and fails.
- **Unexpected error** (a defect of the tool): prints `Unexpected error: <message>` and exits with the non-zero code of
  the runtime. Any non-zero exit fails the calling step, and the defect is reported to the vendor.

With `--json` a failure is also written to standard output as a JSON document that carries the error code, message,
and hint. The CI use of the tool is the self-validation only: a failed validation exits non-zero, the build-docs job
fails, and no document is compiled from a faulty renderer.
