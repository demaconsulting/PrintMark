## CanvasNet

### Purpose

DemaConsulting.CanvasNet.Tool draws the diagrams and pictures of the documentation at authoring time, and it makes the
figures of the user guide during the document build. It was chosen because it renders diagram sources (Mermaid, SVG, and
other formats) and the pages of PDF files to raster images with one command, crops and frames them, and can compare two
images against a tolerance, so a committed picture can be checked against its source. The documents themselves are
compiled by PrintMark, which draws the diagram fences and pictures of the Markdown through the CanvasNet runtime
library (see *CanvasNet Package Integration Design*); the tool is not needed to compile a document, except for the
rasterized figures of the user guide, which the document build makes first (see *Integration Pattern*).

### Features Used

- Rendering of Mermaid sources (`.mmd`) and SVG pictures (`.svg`) to PNG images (`canvasnet` with an input and an
  output file)
- Rendering of one page of a PDF file to a PNG image (`canvasnet render <file>.pdf --page N --dpi D`), with `--crop`
  (a rectangle in percent of the page) and `--pad` with `--pad-color` (a frame), which the figure build of the user
  guide uses to turn the pages that PrintMark compiles into pictures. An SVG picture that embeds those PNG images
  (`<image href="part.png">`) is a composite figure and is drawn the same way
- Image comparison (`canvasnet compare`) of two images of the same size, which reports the mean absolute error, the
  root mean square error, the peak signal-to-noise ratio, the structural similarity, and the difference ratio,
  and exits with code 1 when a `--threshold` limit is exceeded. The check of the committed README banner
  (`docs/images/render-hero.ps1 -Check`) uses the limits `rmse=1` and `diff-ratio=0.001`
- Self-validation of the built-in test suite (`--validate --results`)

### Integration Pattern

CanvasNet is invoked as a `dotnet tool` from the tool manifest (`dotnet canvasnet`), by the authors of the
documentation, by `docs/images/render-hero.ps1`, and by `docs/user_guide/figures/build-figures.ps1`. The build-docs job
runs the self-validation before the first document is compiled and stores `artifacts/canvasnet-self-validation.trx` as
OTS evidence for ReqStream. Each run is a stateless command-line invocation: it reads the source files, writes the
images, and exits, with no initialization or disposal.

#### The Figures of the User Guide

The user guide shows what a theme produces: the theme tutorial, the settings galleries in the theme chapters, and the
page anatomy are pictures of pages. Each picture comes from a small example project in `docs/user_guide/figures/`: the
manifest `figures.psd1` lists the figures, `tutorial/` and `gallery/` hold the example projects with their themes and
Markdown text, and `compose/` holds the SVG composites that arrange the pages. The
script `build-figures.ps1` compiles each project with `printmark --strict`, renders one page of the PDF file to a PNG
image with `dotnet canvasnet render` (`--crop`, `--pad`, `--strict`), draws the composite figures (an SVG picture that
embeds several of those images, with labels) with the same tool, and writes the images to the folder
`docs/user_guide/generated/figures/`, which is a build output like every `generated/` folder. The user guide project
finds them through its `resource-path`, and PrintMark embeds each one as a figure with a caption and alternative text.
The page anatomy and layer anatomy diagrams of the Page Templates chapter are not generated: they are the maintained
SVG schematics `docs/images/page-anatomy.svg` and `docs/images/layers-anatomy.svg`, which PrintMark draws itself.

The figures are generated in the build-docs job, right before the user guide is compiled, and are never committed. The
reasons are:

- **The figures always show the build that they document.** The job installs the `printmark` tool from the package of
  the same commit, so a figure shows what that build really draws. A committed image would show the renderer of an
  older commit as soon as a layout or a theme default changes, which is the main way that a visual guide of a changing
  tool goes wrong.
- **There is nothing to go stale and no binary churn.** About two dozen images of 30 to 240 kilobytes would be committed
  again whenever the renderer or a theme changes, and a check that they are current would need a tolerance (as the check
  of the README banner has), because a drawing is not bit-for-bit the same on every operating system.
- **The result is reproducible where it matters.** On one machine two runs of the figure build give identical PNG files
  (the build-docs job runs on one image of one operating system), so the user guide of a CI run does not change from
  run to run. A local build on another operating system may differ in a few anti-aliased pixels from the CI build;
  that difference is documented, not hidden.
- **It is cheap and exercised on every push.** The build makes about 40 small compilations and 50 renderings, which take
  about two minutes on a developer machine, in a job that already builds nine documents. A broken example project fails
  the pull request, not the release.

If the rasterization of a figure ever proves unreliable on the runner, the fallback is to commit the images with a
tolerance check (`canvasnet compare --threshold rmse=1 --threshold diff-ratio=0.001`, as `render-hero.ps1 -Check`
does) and to generate them with the same script and recipes, written to a committed folder.

The script cannot let a missing or broken figure into the guide unnoticed:

- It runs the pinned CanvasNet of the tool manifest (it works in the repository and refuses another version), compiles
  every example project with `--strict`, and renders every page with `--strict`.
- It stops with exit code 1 on the first failure, and when an expected PNG image is missing or empty.
- It checks that every theme file that the chapters show as a snippet is shown exactly as the file reads, and that
  every theme file copied from a built-in help card equals the card, so the text and the figures cannot drift apart.
- It validates the numbers of the manifest: a page that does not exist is refused by CanvasNet, and a crop that is not
  four percentages or that reaches outside the page (which CanvasNet would clip without a word) fails the script.
- It starts from an empty output: before building, it deletes the PNG files and the work folder of earlier runs in
  the output folder, so a renamed or dropped figure cannot stay behind and be embedded by the guide. It refuses an
  output folder that is, holds, or lies inside a source folder (the repository, the guide, the figure sources, the
  images), so the cleanup cannot reach a source. After building, it fails when a chapter embeds a PNG picture that
  neither the figures of the manifest nor the source folders provide.
- The build compiles the user guide with `--strict`, which covers project, theme, link, and picture diagnostics: a
  figure that is missing (`PM0024`) or cannot be read (`PM0025`) is an error. The second guard for the pictures in the
  guide is the FileAssert test `PrintMark_UserGuidePdf`, which requires a minimum page count, the captions of at least
  twenty figures, and that the text of the PDF file has no placeholder for a missing image.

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
- **Failure in the figure build**: `build-figures.ps1` treats any non-zero exit of `canvasnet` (and of `printmark`) as
  a failure, prints the output of the failed command, and exits with code 1, so the build-docs job fails before the
  user guide is compiled.

With `--json` a failure is also written to standard output as a JSON document that carries the error code, message,
and hint. The CI use of the tool is the self-validation and the figure build: a failed validation or a failed figure
exits non-zero, the build-docs job fails, and no document is compiled from a faulty renderer.
