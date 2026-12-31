### ImageLibrary

The ImageLibrary unit finds, decodes, and draws the pictures of a document. Its source files are
`Layout/ImageLibrary.cs`, `Layout/PictureRenderer.cs`, and `Layout/PictureOptions.cs`.

#### Purpose

Pictures come from several places and in several forms: image files next to the Markdown, shared artwork in the resource
folders of a project, the images of page template layers, and diagrams written as text in the Markdown. The unit hides
all of that behind one question, "give me the picture for this source at about this size", and answers with a vector
drawing or an image that the PDF file can embed, or with the reason why not. Diagrams and SVG pictures are given as
vector drawings (paths and real text) whenever that can be done exactly, and as pixels otherwise. It reads every file,
those of the pictures and those that a picture names itself, through one content resolver of the compilation (a file
scope, files held in memory, or a resolver of the caller), makes no file access of its own, remembers what it has found,
and never lets a bad picture stop the document.

#### Data Model

- **`Picture`** (`Image`, `PixelWidth`, `PixelHeight`, `IsVector`, `Notes`, `Drawing`, `FallbackReason`,
  `Problems`): a picture ready to be placed. Exactly one of `Image` (the PDF image of a raster picture or of a
  vector source drawn as pixels) and `Drawing` (the `VectorDrawing` of paths and text, see *SvgTranslator Design*) is
  set (or neither, for the size alone of a picture that is not yet drawn, see *TryGetPicture*). `PixelWidth` and
  `PixelHeight` are the size in pixels; for a drawing, and for the pixels of a vector source that could not be a
  drawing, they are the natural size of the picture (never the size of the pixels, which is `Image.Width` and
  `Image.Height`), so that the layout is the same whichever way a picture is drawn.
  `IsVector` says that the picture can be drawn again at another resolution (it comes from a source that CanvasNet
  draws at any size: an SVG or a diagram, a page of a PDF file, a slide, a Visio page, a model; a raster file is not),
  `Notes` are notes of the renderer that do not stop its use, `FallbackReason` tells why a vector source is drawn as
  pixels (null for a drawing, for a raster file, and for a source that is pixels by nature), and `Problems` are the
  files that the picture links which the resolver refused or which are missing (`PM0024`), and the options that were not
  used (`PM0044`: the parameters of the fragment and the attributes that the kind of picture does not use, or that were
  given twice); the picture is drawn without them, and whoever places the picture reports each as a warning.
- **`PictureProblem`** (`Code`, `Message`): why a picture cannot be used: the diagnostic code that reports it
  (`PM0024` not found, `PM0025` not decodable, `PM0026` diagram failed) and the reason in words for the author.
- **`ImageLibrary`**: the content resolver as given (or none), the optional layer resolver, and the same resolvers with
  the limits of the compilation
  (`ResourceLimits`: the size of each resource, the number of distinct resources), which is the only way that any file
  is read; the resource folders; the renderer of vector sources (CanvasNet, or a stand-in that a test supplies); and
  five caches: the images of layers by path, the bytes (or problem) of each source of a figure with the location it was
  found at, the vector outcome of each vector source (a drawing, a problem, or the reason for the fallback), and the
  pictures drawn as pixels by source and pixel width, so that a picture or a problem is produced once (a diagram is
  drawn and translated once however often it is used). The resolver is kept for the whole compilation, because the path
  of an image that is only known when pages are laid out has to be read then; the caller must not dispose a scope before
  the document is compiled.
- `ImageLibrary.None` returns a library with no resolver and no folders: it finds no file (every file is refused with
  the reason that there is no resolver, see `NoResources`), and draws diagrams from text as vector drawings, in memory.
  Every call returns a new library, because a library caches what it draws and is not thread safe; one shared instance
  would let compilations that run at the same time race on its dictionaries and would keep every diagram alive for the
  life of the process.
- **The kinds of picture** are those that CanvasNet draws, told by the extension against
  `CanvasNetViewer.Extensions` (no list of kinds of this library: a kind that CanvasNet adds is accepted, and one that
  it does not claim is `PM0025` with the extensions listed in the message). They fall in three groups: a source that
  CanvasNet gives as SVG text (an SVG file, Mermaid, PlantUML, Vega-Lite, a MathML equation), which is a vector drawing
  when `SvgTranslator` can draw it; a source that is pixels by nature (a page of a PDF file, a slide, a page of a Visio
  drawing in a vsdx or vsdm file, an OpenSCAD model), which is drawn as pixels at the placed size and never has a
  fallback reason; and a raster file (PNG, JPEG, GIF, BMP, TIFF, JPEG 2000), the pixels of which are the picture. A PNG
  or JPEG file is recognized by its first bytes, not by its extension. The only list in the unit is the extensions of
  the raster files, which tells a picture that is not drawn again at another width from a source that is.
- **The fragment and the attributes.** `PictureRef` carries the text after the first `#` of the address (`Fragment`, as
  written, not percent-decoded) and the parameters written after the image in braces (`Options`, in the order and case
  written). They are part of the key of the source and are given to CanvasNet unchanged (`ViewerRenderOptions.Fragment`
  and `Attributes`), which owns the grammar and the precedence: the fragment wins over an attribute of the same name.
  The file is looked for by the path alone. Two pages of one file are two pictures.
- **The picture options** (`PictureOptions`, in `Layout/PictureOptions.cs`). The attributes `theme`, `scale`, `size`,
  `background`, `param-NAME`, `define-NAME`, `display`, `page`, `slide`, `view`, `azimuth`, `elevation`, and
  `projection` that the parser kept in `Options` are given to CanvasNet in `ViewerRenderOptions.Attributes`, and
  CanvasNet applies them: it applies the theme of a Mermaid diagram, the parameters of a chart, the display of an
  equation, and the scale, the size, and the background to the SVG text of a chart, a diagram, and an equation (so the
  natural size that it gives is already the scaled one), and to the pixels of a page, a slide, a model, and a raster
  file. It applies the scale and the size to the SVG text of an SVG file too, but not the background, so the unit
  completes that part itself: it reads the `background` again (`PictureOptions.Read`; CanvasNet has already refused a
  value that cannot be used, so a value that cannot be read is left out and marks the options invalid) and gives
  `SvgTranslator` a `SvgPlacement` (the size CanvasNet gave, and the background color) so that the drawing is painted
  over the background; a background color that the translator does not understand gives no drawing, and the picture is
  drawn as pixels (which CanvasNet paints) with the reason. A PNG or JPEG file with only a `scale` is still passed to
  the PDF file unchanged and placed at the scaled natural size; with a `size`, a `background`, or a value that cannot be
  read it goes to CanvasNet (the pixels are drawn again) so that CanvasNet applies it or refuses it. A raster file that
  is passed through is not given to CanvasNet, so CanvasNet cannot say which parameters it does not use: the unit
  reports every attribute except `scale`, and every parameter of the fragment, as `PM0044`.
- **A picture drawn again at a width.** CanvasNet refuses a width together with a `scale` or a `size`. The natural size
  has already taken them into account, so a picture that is drawn again at the width it is placed at is given the width
  instead of them (`PictureOptions.ForRedraw`): a `size` becomes the width and the height in the proportions of the box
  (so the box keeps its margins), within 8192 pixels, and a `scale` is dropped (the proportions are those of the natural
  drawing). The `background` stays.
- **The resolution of a page** (`dpi`, `PrintMark-ImageLibrary-PictureDpi`). A PDF page, a slide, and a Visio page take
  `dpi` (36 to 1200; `PictureRef.TakesDpi` and `PictureRef.TryReadDpi`, which the parser uses as well). It is
  PrintMark's own: `Source.Request` takes it out of the attributes before CanvasNet is given them (CanvasNet reads it
  too, but refuses a width with it), `PictureOptions.Read` reads it (`Dpi`), and `TryGetPicture` replaces the `Dpi` of
  the figure style with it for that picture, so the render key, the width of the pixels (`TargetSize`), and the note
  about a lowered resolution use it. It never changes the natural size or the size the picture is placed at. The parser
  keeps it only for those kinds and only in range, so the library does not see another.
- **The cache key of a source** includes the options, written once in a normal form (`PictureOptions.KeyOf`: the fixed
  names in lower case, a repeated name counted once with its last value, the options sorted by name, and the case of
  the name of a model variable or chart parameter kept), so two sets of options of one file are two pictures and one set
  written in another order is one.
- **Limits**: `MaxVectorOperations` (200,000, from `SvgTranslator`) bounds the complexity of a vector drawing; the pixel
  limits (`MaxVectorPixels`, 16 million, and `MaxDecodedPixels`, 40 million) apply only to pictures drawn as pixels; the
  limits of the resolver (16 MiB for each resource by default, no limit on the number) apply to every file that is read.
- The internal constructor takes the limits and the renderer of vector sources (`PictureRenderer.VectorRenderer`) so
  that tests can give a vector source an SVG, or a failure, on demand; a read failure is simulated with a resolver
  double.
- **`PictureRenderer`**, **`NoResources`**, and **`AnchoredResources`** (internal, in `Layout/PictureRenderer.cs`): the
  one place that knows how CanvasNet is called, a resolver that refuses everything with a reason, and a resolver that
  makes the references of an inline diagram start from a rooted folder.

The class is not thread safe; one instance serves one compilation (see `ForCompilation`).

#### File access of the pictures

A picture is text that the author of the document controls, and may name any file of the machine: the image of an SVG
(`image` with `href` or `xlink:href`, a nested SVG, `use`), the data file of a Vega-Lite chart, the file that a PlantUML
diagram includes. The unit reads every file through one resolver, the content resolver of the compilation, so the
resolver is the whole policy: the roots and the link policy of a file scope, or whatever else a resolver of the caller
refuses, govern the pictures and every file that a picture names alike; confinement is exactly the resolver's, never
weaker and never wider. The unit has no file access of its own: there is no scratch folder, no temporary file, and no
file read except through the resolver.

- **What CanvasNet is given.** Every render is made with `PictureRenderer.Options(resolver, width)`, which sets only the
  resolver (`Resources`), the pixel width, and the limit on decoded pixels, and never a folder or a file access policy
  (CanvasNet refuses to combine them with a resolver, and a policy or folder of the library could only widen what the
  caller allowed). The picture goes to CanvasNet as a stream with the logical location that it has: the location it was
  found at (`Resource.Location`, as written, never the target of a link), so the files that it names (the image of an
  SVG, the `data.url` of a chart, a PlantUML `!include`, a SCAD include) are resolved relative to the folder of the
  picture and read through the same limited resolver. A picture that is not a file (a diagram written in the Markdown)
  has the location `<folder of the Markdown file>/picture.<extension>`; when the Markdown file has a rooted name, which
  no logical location can express, `AnchoredResources` makes the references of the diagram start from that folder, so
  the data file of an inline chart is next to the Markdown file in every case.
- **Under each resolver.** With no resolver every file is refused, and a diagram that names no file is still drawn. With
  a file scope that confines file access (the link modes within and block) a file outside the roots, a link that is not
  followed, and a hard link that is refused are refused by the scope, which decides on the file that is really opened (a
  link swapped in between a check and an open cannot redirect it). With a trusted scope (follow, no roots) everything
  that the person can read is read, also what an SVG or an include names: that is what a trusted scope means, the same
  as `![](/absolute/file.png)`. With files in memory the logical paths decide. With an overlay of memory over a scope,
  memory serves the files it holds and the scope judges the rest.
- **The layer resolver.** The images of the layers of the theme (the `src` of a layer, the `image` of a background) may
  be read through a second resolver that the compiler or the project loader gives (`layers`), the assets of host themes
  laid over the content resolver (see *ThemeLayers Design*), so that a theme chosen by the invoker finds its images next
  to it although the content scope is confined elsewhere. Only `TryGet` (the images of layers) uses it, with the same
  limits as the content resolver; the pictures of figures and every file that a picture names go through the content
  resolver alone, whatever the layer resolver holds, and a library without a content resolver can still read its layer
  images through it. The separation is what keeps the folder of a theme out of reach of the document: a Markdown file
  can name its way to the same text as a reference of the theme, but never to a file that only the theme's resolver
  serves.
- **The order of an overlay.** Only a layer of files held in memory above a scope lets a reference by an absolute path,
  or through the parent folder, which memory cannot hold, fall through to the scope below, which then reads it or
  refuses it with its own roots. A scope above memory is final: its refusal is not undone and memory is never asked. The
  library never builds an overlay itself; the host passes the overlay it wants.
- **A refusal.** A file that an SVG links and that the resolver refuses is not an error of the picture: CanvasNet draws
  the picture without it and lists a note (`image-access-denied`, `svg-image-unresolved`, or `file-access-denied`),
  which `PictureRenderer.Split` turns into a `PictureProblem` in `Picture.Problems` (`PM0024`, reported as a warning
  by the block layouter; strict makes it an error). A file that a diagram needs (the data of a chart, the include of a
  PlantUML diagram) and that is refused makes CanvasNet fail with `file-access-denied`, which is a `PM0026` problem of
  the diagram whose message names the confinement and what to do about it.
- **Why the resolver is the whole policy.** Two earlier designs were rejected. A policy on the path that is written
  (`FileAccessPolicy`) cannot tell a link or a swapped file from the file that was meant, and a private scratch folder
  with copies of the approved files made the vector route depend on a folder that was not content of the document and
  rewrote the data addresses of charts. Reading through the resolver, which opens the file and decides on what was
  opened, is the same decision for a picture of the Markdown and for a file that a picture names, and it works with no
  file at all.

#### Key Methods

##### ImageLibrary.TryGetPicture(source, sourceName, placedWidthPoints, style, fonts, out picture, out problem)

Returns the picture of a figure. It gets the bytes of the source (the text of an inline diagram, or a file): an
extension that CanvasNet does not draw is a problem at once (`PM0025`, listing the extensions that are drawn); a file is
looked for in this order, each place as a candidate that is opened from the root of the resolver
(`ProjectPaths.TryResolve` makes the candidates): next to the Markdown file named by `sourceName`, then in each resource
folder in order, then as written. A candidate that is not there (`PathDecision` that `IsMissing()`: not found, hidden)
leads on to the next place; a candidate that exists but cannot be read (an I/O failure) is remembered and the next place
is tried; **a refusal of an entry that was looked at** (a link that is not followed, too large, too many, a reference
that is never local such as a remote address) and a refusal of the roots for **the first place** (the path of the author
leaves the roots) **stop the search** and are the problem, reported as `PM0024` with the words of the resolver ("was not
found or may not be read through the file scope" and the message of the decision, which already ends with the fix that
it suggests, so the hint is not added again; the decisions that PrintMark makes itself, of `NoResources` and
`ThemeAssets`, are worded the same way). A later place that lies outside the roots (the path as written against the base
folder, when the Markdown file is in a root below it) is refused by the resolver from the path alone, before any file is
looked for, so it was not looked at: it counts as a miss, and a picture that is nowhere is "not found (looked next to
the Markdown file, in the resource path, and as written)" with the same words as without a confining scope (#104).
Stopping is deliberate: the caller who refused a file must be able to rely on it, and a second place must not be tried
after a refusal. With no resolver the problem says so. A file that was found is copied to memory (within the size limit
of the resolver) and keeps the location it was found at.

Every source that is not a raster file then goes the vector route first (see *Drawing a vector source*): when it gives a
drawing, the picture is that drawing, the same for the natural size and for any placed width, whatever its natural size
(a drawing is never refused for being large); when CanvasNet reports a mistake in the source, or a page, slide, or view
that does not exist, or a fragment value that cannot be used, that is the problem; when CanvasNet says that the source
is pixels by nature (`unsupported-format` of `RenderSvg`), there is no reason and the picture is decoded as pixels;
otherwise the reason is kept and the picture is drawn as pixels at the size it is placed at (*Pixels of a vector source*
below), and never at its natural size. The pixel route of a source that is pixels by nature decodes the picture at its
natural size: a PNG or JPEG that the PDF library can embed goes in unchanged (a
PNG the library finds damaged is reported as damaged without decoding); a PNG with an alpha channel, interlacing,
palette transparency, or an unknown critical chunk, a JPEG the library cannot embed, every other raster format, and the
vector sources that are not drawings are decoded or drawn by CanvasNet into pixels (`PictureRenderer.Rasterize`, which
converts the surface to a PDF image and splits the notes). When a placed width is given and the picture can be drawn
again (`IsVector`: a vector source drawn as pixels, a page, a slide, a model), the width in pixels that fits that width
at the dots per inch of the figure style is chosen (limited by the maximum width of the style, by 8192 pixels, and by 16
million pixels in all: the limit on the pixels is never raised for a minimum width, so a very tall or very wide picture,
for instance 10 by 2 million pixels, is drawn narrower than the usual minimum of 64 pixels rather than larger than the
limit; `TargetSize`), and the picture is drawn again when that differs from the natural drawing by more than ten
percent (a failed second drawing keeps the first). Raster files and vector drawings are never drawn again. The reason
for a fallback is attached to the picture (`FallbackReason`) for the caller to report. Postcondition: `true` with the
picture, or `false` with the problem; nothing is thrown for a bad picture.

##### Pixels of a vector source (`TryGetPixelFallback`)

A vector source that the translator cannot draw is the case of the very wide design view: its natural size may be tens
of thousands of user units, far beyond the 8192 pixels that CanvasNet draws on a side, and the natural size says nothing
about the size it has on the page. The unit therefore never draws such a picture at its natural size. Asked without a
width, it answers with the size alone: a picture with the natural size, the `FallbackReason`, and neither an image nor a
drawing, which is all the layout needs to work out the placed size. Asked with the placed width, it draws the pixels
once, at `placed / 72 x dpi` pixels across, limited (`WidthLimit`) by the smallest of the following: the 8192 pixels of
a side, the width at which the picture (with its proportions) is 8192 pixels high (so a very tall picture is drawn
narrow), the width at which it has 16 million pixels in all, and `max-pixel-width` of the figure style (named last, so
that a style that allows what the others do not is not blamed). The picture that comes back has the **natural** size in
`PixelWidth` and `PixelHeight` and the pixels in `Image`. When a limit lowers the resolution below the one that the dpi
of the style asks for, the picture has a note (`ResolutionNote`) that gives the pixels across, the dpi that comes of it,
the pixels the dpi asks for, and the limit; the block layouter reports it as an information diagnostic `PM0026`, which
does not fail a strict build, together with the warning `PM0038` that the picture is pixels.

The size is a box (`TargetSize`): the width above, and the height that keeps the proportions, from 1 to 8192 pixels, and
both are given to CanvasNet (`PictureRenderer.Options(request, width, height)`), which draws a vector source at the box
it is given. A width alone is not enough for an extreme shape: CanvasNet keeps the proportions of the width it is asked
for, so a picture one unit across and 10000 high at one pixel across would be 10000 pixels high, a side that a surface
does not hold, and CanvasNet refuses it (`PM0025`) and the figure is lost. The pixel width is never less than one pixel
(a picture so tall that even one pixel across is higher than 8192 is one pixel across and 8192 high, and the picture is
fitted into that box), and a picture so wide that its height rounds to nothing is one pixel high. The proportions that a
width alone gives were also the ones that the natural size, known only to within the rounding of a reduced SVG, could
contradict by a factor of two for a one unit thin picture (see *Natural size beyond a surface*); giving both sides makes
the box independent of the error of CanvasNet's own natural size. The pictures are remembered by the key, the width, and
the height.

The cache key of a source is the folder of the Markdown file, the path, the fragment, and the normalized options (a file
is looked for next to the Markdown file) or the folder, the extension, the normalized options, and a hash of the text
(an inline diagram, whose data file is relative to the Markdown folder), so the same diagram in two folders is drawn
twice, the same diagram twice in one folder once, and two pages of one file, or two themes, are two pictures. What is
drawn also depends on the
dots per inch of the figure style (the width of the pixels and the scale of the pictures that a composition embeds), so
the drawings are remembered per resolution.

##### Drawing a vector source (`Draw`)

The natural size and the check that CanvasNet accepts the source come from CanvasNet, so that the layout is the one that
pixels would have and the errors are the ones that the pixel route reports (see *Natural size beyond a surface* for a
picture that CanvasNet will not give at its natural size). Every source that is not a raster file (an
SVG file, a Mermaid, PlantUML, or Vega-Lite diagram, a MathML equation, a file or inline) is given to the renderer in
memory (`PictureRenderer.Vector`, which is `CanvasNetViewer.RenderSvg`) as a stream with its location, the fragment, the
attributes, and the options above; for a source that is pixels by nature `RenderSvg` answers `unsupported-format`, the
documented way to ask a kind that CanvasNet draws, and the unit goes on to the pixels without a reason; the renderer
gives the SVG text, its natural size rounded to whole pixels, and the notes of CanvasNet. An SVG file comes back
flattened (the images and nested SVG files that it links are read through the resolver, relative to the SVG, and
embedded as data), so the picture is the same wherever the files came from. The SVG is then translated by
`SvgTranslator`, which reads no file.

- The notes of the renderer stay with a drawing (they come from the picture that is drawn); the refusals of linked
  files and the warnings about the options (the notes `image-fragment-unknown-parameter`,
  `image-fragment-duplicate-parameter`, and `vl-param-unknown`, which are `PM0044`) are split off into `Problems`. For
  a picture that falls back to pixels the notes of the pixel drawing are used instead.
- An element with a filter (a drop shadow on a shape, a blur) is drawn for that element alone: `Draw` gives the
  translator a rasterizer (`ElementRasterizer`) that renders the stand-alone SVG of the element with
  `PictureRenderer.Rasterize` at the size asked for, with the attribute `background=transparent` (so the image has an
  alpha channel and the picture shows around the shadow) and a resolver that refuses every file (`NoResources`: the SVG
  of the element holds data addresses only, so an element reads nothing that the picture could not, and no file scope is
  involved). Each element that is drawn that way adds one note ("the filter on the element ... is drawn as pixels (w
  x h) for that element only; the rest of the picture is drawn as vectors", reported as information `PM0026`, never
  `PM0038`); the notes belong to the picture only when the translation succeeds, so a picture that is pixels as a whole
  has none of them. A refusal of CanvasNet becomes a reason of the translator and the whole picture is pixels, as
  before.
- When the translator gives a reason (a pattern, a mask, a filter that cannot be drawn for its element, an image that is
  not embedded in the SVG, a character that no font face has, too many operations, and so on) there is no drawing and
  the reason is the fallback reason; the pixels decide whether the picture is fine (a mistake is the same on both
  routes).
- A mistake in the source (`ViewerException` whose code ends in `-error`) is a `PM0026` problem and no pixel attempt
  follows, because it would fail the same way; any other failure of the renderer on hostile or damaged input (an input
  or output, argument, format exception, and the like) is a `PM0026` problem of that picture with the message of the
  failure, never an exception.
- Only a natural size beyond 8000000 units on a side (`MaxNaturalSize`, a little below the largest size that can be
  learned) is refused for its size, as `PM0025`, with a message that names the file and does not advise a smaller width
  or scale, because the width that a picture is placed at has no effect on a size that a drawing declares.
- A MathML equation is a vector source like the diagrams: CanvasNet gives its SVG text and the translator draws it with
  the math font that PrintMark bundles.
- An SVG composition (an SVG whose `image` elements link PDF pages, slides, Visio pages, models, or rasters) comes back
  flattened: linked vector sources are spliced in (as groups with a clip path of their placement), every other kind is
  embedded as a PNG at the scale of the figure style (`RasterScale`, the dots per inch over 96) in an `image` with a
  data address. The translator draws the clip paths, gradients, and style sheets of such a composition and the embedded
  images (a PNG or JPEG data address), so a composition is one vector drawing that holds the linked pages and pictures
  as images, and no fallback is reported for it; the images are decoded by `DecodeEmbedded`, which is `DecodeUncached`
  for bytes with no resolver and no options. The files that it links are read through the resolver, relative to the SVG
  and without the fragment of the link, so a file outside the roots of a confining scope is refused (`PM0024`) and never
  opened, whatever its kind: CanvasNet leaves the element out of the flattened SVG (or leaves its reference, which the
  translator refuses without reading it), and the picture is drawn without the file.
- An SVG file that uses a `style` element, clip paths, `use`, gradients, and embedded images is translated as it is,
  with no file read by the translator, so the picture is a drawing under every way of giving the library its files.

##### Natural size beyond a surface (`RenderVector`)

CanvasNet gives the SVG of a source at the size of the pixels that it would draw, and a surface has at most 8192 pixels
on a side, so `RenderSvg` refuses a drawing that is larger at its natural size (`size-limit`), even though the SVG holds
no pixels and the drawing has no such limit. The unit asks again for that source at one half, one quarter, and so on of
its size (the divisors 2, 4, 8, 16, 32, 64, 128, 256, 512, and 1000, the last being the smallest scale that CanvasNet
takes), stopping at the first that CanvasNet gives. The SVG of that size keeps the `viewBox`, so the drawing is the
same, and the natural size of the picture is the size of that SVG times the divisor, known to within half the divisor,
which is one part in 8192 of the longer side. That error is large for the shorter side of an extreme picture (a drawing
one unit across and 10000 high is two units across after halving, because one half unit is rounded to one pixel), so the
shorter side is taken from the proportions of the `viewBox` (`RefinedNaturalSize`) when they agree with the size that
CanvasNet gave to within the rounding (a side of one pixel agrees with anything below it, because a surface has at least
one pixel); a `viewBox` of another scale than the width and height, which says nothing about the size, is never used.
The `scale` and `size` options
of the picture are left out of these asks, because CanvasNet refuses a size together with a scale, and are applied to
the natural size here. If no divisor is enough, or the natural size is beyond `MaxNaturalSize`, the picture is refused
(`PM0025`). The seam of the renderer (`PictureRenderer.VectorRenderer`) is called for each ask, so a test can give it
any size.

##### Natural size that the width and height declare (`DeclaredNaturalSize`)

CanvasNet reports the size of the `viewBox` as the natural size of an SVG that has one, even when the root element
declares a `width` and `height` of other proportions, which is the size that a browser draws it at. Taking the size from
CanvasNet would map the `viewBox` uniformly into a box of its own proportions, so `preserveAspectRatio="none"` would
never stretch the picture (the file `width="300" height="100" viewBox="0 0 100 100" preserveAspectRatio="none"` would
be a 75 by 75 point square instead of 225 by 75 points with distorted strokes). `RenderVector` therefore reads the root
element of the SVG that CanvasNet gave (the attributes are kept as written) and, when all of these hold, the natural
size is the declared one, rounded to whole pixels, instead of the size of CanvasNet:

- the picture has a valid `viewBox`;
- the root has an absolute `width` and an absolute `height`, each a positive number, unitless or with `px`, `pt`, `pc`,
  `mm`, `cm`, or `in` (96 pixels to the inch, as CSS does); a percentage, `em`, `ex`, `auto`, or a missing side
  keeps the size of CanvasNet, and so does a picture with no `viewBox`, for which CanvasNet already gives the
  declared size;
- the proportions of the declared size differ from those of the `viewBox` (to within one part in a thousand): the same
  proportions are the size that CanvasNet gives, so that every picture that is not stretched is laid out as it was;
- the picture has no `size` or `scale` option: CanvasNet applies them to the width and height of the SVG it gives, so
  they decide the size, as they did;
- CanvasNet gives the picture at its natural size: a picture that is larger than a surface holds is asked again at a
  fraction of its size (*Natural size beyond a surface*), and the width and height of that SVG are the reduced ones, so
  such a picture keeps the size from that route.

The picture, the drawing the translator makes, and the placement of a `background` all have that size, and so does the
picture that is drawn as pixels when the translator cannot draw it (`TryGetPixelFallback` places the proportions of the
natural size, and CanvasNet draws the pixels of the SVG into that box with the same `preserveAspectRatio`), so the
figure is the same size on both routes.

##### PictureRenderer

The one place that knows how CanvasNet is called: `Options(request, width, height)` (the `PictureRequest` of the
resolver, the fragment, the attributes, and the raster scale, the width and the optional height of a box, the limit on
decoded pixels, and never a folder or a policy), `Vector` (the SVG text of a vector source in memory, and the seam for
tests), `Rasterize` (the pixels of any picture), `Split` (the notes of CanvasNet into notes, refused links, and the
warnings about the options, which are `PM0044`), and the mapping of a failure into a problem: `CodeOf` first maps
`image-fragment-invalid`, `usage-error` (a `size` together with a `scale`, a value that cannot be read), and
`page-out-of-range` to `PM0025` for any kind (worded for a picture, not for a diagram; this comes before the next rule
because `usage-error` also ends in `-error`), then a code ending in `-error` to `PM0026`, `input-not-found` to `PM0024`,
`operation-failed` of a vector source to `PM0026`, `file-access-denied` to `PM0026` for a diagram or SVG (a picture of
the Markdown that names a refused file) and to `PM0024` for another picture, and every other code to `PM0025`;
`Describe` words the problem with the location and hint of CanvasNet, and for `file-access-denied` in the words of this
library ("file access is confined ... Put the file inside an allowed root (--allow-root), use a link mode that follows
it, or write the data of the diagram inline"), because the hint of CanvasNet speaks of a policy that the author of a
document does not have. The messages carry no folder name, so the output is the same on every run and on every machine.

`NoResources` is the resolver of a library without a resolver: it refuses every reference with the reason that there is
no file scope or resolver, so a picture that names a file is told why it cannot be read. `AnchoredResources` is
described above.

##### ImageLibrary.ForCompilation()

Makes the library for one compilation of a loaded project. A loaded project is immutable and may be compiled by several
threads at once, but a library caches what it draws in plain dictionaries and is not thread safe. The project keeps one
library, which is written only while the project is loaded (the loader asks it for the images of the layers whose path
is written literally, so that a problem shows when the project is loaded), and every compilation lays out with its own
copy of it. The copy has the same resolver, limits, folders, and renderer (and its own limited resolver, so a limit on
the number of resources counts for the compilation), the entries of the cache of layer images (the images and the
reasons, which are immutable), and empty caches for the figures, the sources, the drawings, and the pixels. Options that
were considered: (a) a lock around every method, or concurrent dictionaries with lazy entries: rejected, because
compilations would wait for each other on the slowest picture (a diagram takes about half a second) or would share a
mutable cache that has to be kept consistent across a failing picture, and a figure file that changed between two
compilations would be served from the older one; (b) one library per compilation made from the resolver and the resource
path again: the same as the chosen one but without the layer images of the load, so those would be read for every
compilation; chosen: the copy of the cache of layers, which keeps the reads of the load and costs only the copy of a
dictionary. The consequence is that the figures of a project are read, decoded, and drawn again for every compilation,
as they are for plain sources, which is the cost of a safe project; the output is identical. The method must not be
called on a library that is written to at the same time; the loader finishes with the library before the project exists.

##### ImageLibrary.TryGet(source, out image, out problem)

Returns the image of a template layer by path: the path as written, then the resource folders, read through the resolver
(a miss goes on, any other refusal stops, as for figures) and recognized by the first bytes (PNG or JPEG), cached by
path. The bytes are decoded by the same routine as the pictures of figures at their natural size (`DecodeUncached`): a
PNG or JPEG that the PDF library can embed goes in unchanged, and a PNG with an alpha channel or palette transparency,
or a JPEG the library cannot embed, is decoded to pixels by CanvasNet and keeps its transparency, so that an image layer
shows every file that a figure can show (an interlaced PNG is decoded by CanvasNet, and a damaged one is reported with
the same reason in either path). The images of layers are raster images only and are not drawings. A problem is returned
with its reason.

##### Cancellation

The library of a compilation carries the token of the compilation (the internal `Cancellation` property).
`ForCompilation(token)` copies the caches of the library of the project and sets the token of the copy, and the
loader sets it on the library that it makes. `TryGet` (a raster or layer image) and `TryGetPicture` check it on entry,
which is the boundary between two images or two diagrams, so that once a compilation is cancelled no further file is
read and no further diagram is drawn. The token is also given to every render: the `PictureRequest` carries it, and
`PictureRenderer.Options` sets `ViewerRenderOptions.CancellationToken` from it (and the rasterizer of the elements of an
SVG gets it), so that CanvasNet stops inside a long Mermaid, PlantUML, or Vega-Lite render and lets the
`OperationCanceledException` through unchanged. The failure filters of the library (`IsRendererFailure` and the
`ViewerException` handlers) do not include a cancellation, so it is never turned into a problem of the picture
(`PM0026`). A picture is written to the caches only after it has been drawn, so an aborted attempt leaves no entry
behind and the same picture is drawn again when it is asked for with a live token.

The token reaches the pixels of an image that a drawing embeds too. `TryTranslate` of `SvgTranslator` takes the token
(the library gives it its own `Cancellation`), and the translator hands it to `ImageLibrary.DecodeEmbedded(bytes,
extension, cancellationToken)`, which decodes a PNG with an alpha channel or interlacing, or a JPEG that the PDF library
cannot embed, through the same `DecodeUncached` that a figure uses, with the token in the `PictureRequest` that
CanvasNet receives. The token of `DecodeEmbedded` is a required parameter, so that no caller can leave it out. A
cancellation there is an `OperationCanceledException`, never the reason that the SVG cannot be drawn as vectors
(`PrintMark-ImageLibrary-Cancellation-EmbeddedImages`).

#### Error Handling

A picture that cannot be used is never an exception: the file is missing or refused by the resolver (not found, with the
reason of the resolver, also when it is over a limit), is damaged, of an unsupported kind (not decodable), or a diagram
has an error or a file that it needs is refused (diagram failed). The exceptions of the PDF library and of CanvasNet for
hostile or damaged input are caught by type and turned into a problem with the message of the library; a CanvasNet
failure carries its own location and hint into the message. Only the codes, not the exceptions, leave the unit. The
caller (the block layouter) reports the problem once per use and chooses the fallback. The problem is reported at the
file and line of the figure; the paginator removes a diagnostic only when it is the same in severity, code, message,
source, and line, so three figures that fail in the same way are three diagnostics.

A picture that cannot be a vector drawing is not an error. The reason (the translator's reason) travels in
`FallbackReason` with a picture that is drawn as pixels, and the block layouter reports it as the warning `PM0038` (an
error in a strict project). A source that CanvasNet refuses is an error on both routes (a diagram with a mistake is a
problem with a location, an SVG that CanvasNet rejects is not decodable), because the pixel route would fail the same
way. A link of an SVG that the resolver refuses is a warning (`PM0024`) in `Problems`, and the picture is still
drawn.

#### Dependencies

- **ProjectFile** (the path helpers `ProjectPaths` that resolve a path against a folder) and **Theme** (the figure style
  for the resolution of pictures drawn as pixels).
- **SvgTranslator** (this subsystem): the translation of an SVG into a drawing; it calls back `DecodeEmbedded` for the
  images that an SVG embeds. **FontLibrary**: the faces that the drawing's text uses, which the caller passes in.
- **DocumentModel** (`PictureRef`, the source of a picture) and **Compiler** (`DiagnosticCodes`).
- **FileScope** (Shared Package): the resolver interface (`IResourceResolver`, `Resource`, `ContentLocation`,
  `PathDecision`), the limits (`ResourceLimits`, `WithLimits`), the scope, and the files held in memory; all reads go
  through them, and the unit needs no other file API.
- **PdfKit** (Shared Package): `PdfImage` from PNG, JPEG, and pixels, and its refusal codes.
- **CanvasNet** (Shared Package): decoding of raster files, drawing of SVG and diagram sources to pixels (the natural
  size, the check of the source, and the fallback), the SVG text of a vector source in memory, and the reading of the
  files that a picture names through the resolver.

#### Callers

`BlockLayouter` (the pictures of figures, and the report of `Problems`), `PageLayerPainter` (the images of template
layers), `ProjectLoader` (which reads the images that a theme writes literally when the project is loaded, into the
library of the project), and `Compiler` (which creates the library for a compilation of plain sources from the content
resolver and the limits of the options, and takes a copy of the library of the project for a compilation of a project,
and hands it to the layout).
