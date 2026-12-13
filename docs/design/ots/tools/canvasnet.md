## CanvasNet

### Purpose

DemaConsulting.CanvasNet.Tool draws diagrams and pictures for the documentation. It was chosen
because its Pandoc filter renders diagram sources (such as Mermaid or SVG pictures) directly during
the Pandoc conversion, so the compiled documents need no separately rendered images.

### Features Used

- Pandoc filter (`canvasnet pandoc-filter`) that renders diagram blocks (code blocks with a diagram class, such as
  Mermaid) and pictures that are not common raster images (such as SVG) into the HTML
- Self-validation of the built-in test suite (`--validate --results`)

### Integration Pattern

CanvasNet is invoked as a `dotnet tool`. Every document definition lists `docs/filters/canvasnet.lua`
as a Pandoc filter. The filter starts `canvasnet pandoc-filter` for a document only when the document needs it, that is,
when it holds a code block with a class or a local picture that is not a PNG, JPEG, GIF, or WebP image; a document
without such content passes through the filter unchanged and does not start the tool. The documents of this repository
that hold a figure (the design and the user guide, which show an SVG architecture diagram) therefore start the tool
once per document, and the other documents do not. The build-docs job runs the self-validation before the first
document is compiled and stores `artifacts/canvasnet-self-validation.trx` as OTS evidence.
