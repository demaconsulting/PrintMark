### SvgTranslator

The SvgTranslator unit turns the text of an SVG picture into a drawing of paths and real text that the PDF file can hold
as vector graphics, or says why it cannot. Its source files are `Layout/SvgTranslator.cs` and its parts
`SvgTranslator.Values.cs`, `SvgTranslator.Paths.cs`, `SvgTranslator.Text.cs`, `SvgTranslator.Markers.cs`, and
`SvgTranslator.Filters.cs`; the drawing it builds is described in `Layout/VectorDrawing.cs`, and the placement that an
SVG file is drawn in (its size and background) in `Layout/PictureOptions.cs`. The unit was added with the vector
figures; the investigation and the decisions that led to it are recorded in this document, in *Investigation and
Decisions*.

#### Purpose

A diagram or an SVG picture is a drawing: lines, curves, filled shapes, and labels. Written into the PDF file as pixels
it is blurred when it is enlarged, prints at the resolution of its pixels, makes the file large, and loses its labels as
text. The unit translates an SVG into the display list `VectorDrawing` (paths, text runs, and clips, with every
transform applied), which `VectorPainter` of the Rendering subsystem writes as the paths and text of the page. It is the
only code that reads SVG, and it knows nothing about PDF, CanvasNet, or files: it reads a string and returns a drawing
or a reason.

The rule that governs the unit is *translate or fall back*: what the unit cannot draw exactly it does not draw at all.
It returns no drawing and a reason, and the caller (`ImageLibrary`) draws the whole picture as pixels instead and
reports the reason. A picture is never drawn in part, with a feature replaced by a guess, or wrongly.

#### Investigation and Decisions

This part records what was found before the unit was designed, the options that were considered, and why this one was
chosen. The facts about CanvasNet and PdfKit are those of the versions that the repository pins when the change was
made; the integration documents of the two packages (see *CanvasNet Integration Design* and *PdfKit Integration Design*)
say what PrintMark relies on.

##### How pictures were drawn before

Every picture that was not a PNG or a JPEG that PdfKit embeds as it is went through CanvasNet into pixels: the library
asked `CanvasNetViewer.Render` for a surface at the width that fits the placed size and the dots per inch of the figure
style, copied the rows to RGBA, and embedded them with `PdfImage.FromPixels`. This included every SVG file and every
Mermaid, PlantUML, and Vega-Lite diagram: PrintMark never drew an SVG as vector graphics. Layout used the pixel size of
the picture (0.75 points per pixel) as the natural size, drew the picture again at the placed width when that differed
from the natural drawing, and the renderer wrote one image object inside the figure element.

##### What CanvasNet and PdfKit offer

- **No vector bridge.** CanvasNet has no operation that gives a diagram as a vector scene or display list, and no writer
  of PDF content: its PDF package only reads and rasterizes PDF files. PdfKit writes content operators and has no
  knowledge of SVG. Something in PrintMark therefore has to turn SVG text into PdfKit operations.
- **SVG output is public and in memory.** CanvasNet writes SVG for the three diagram kinds, for MathML, and for an SVG
  source, and its viewer gives the SVG text, with the natural size and the notes, from a stream and a logical location
  (`CanvasNetViewer.RenderSvg`), reading every file that the source names through a resolver that the caller supplies.
  This replaced the file-based operation that this investigation started from (a source read from a path and the SVG
  written to a path, with no overload that takes a stream); `PictureRenderer` is the one place that calls it.
- **The SVG that CanvasNet writes is a small, regular subset.** A census of diagrams of all Mermaid, PlantUML, and
  Vega-Lite kinds shows the elements `svg`, `g`, `path`, `rect`, `line`, `circle`, `text`, and `title`; colors, strokes,
  dashes, caps, font attributes, text anchors, and `translate` and `matrix` transforms; and the fonts of the Liberation
  families. There are no gradients, patterns, clip paths, filters, masks, images, or style sheets. That makes an exact
  translation small. Hand-written SVG is wider (the design views of the SysML2 tool use markers and one filter), so the
  unit also reads the common shapes, all path commands, text with `tspan`, markers, and the one filter of those views.
- **PdfKit can write what the translation needs**: save and restore of the graphics state, transforms, line width, caps,
  joins, miter limit and dashes, fill and stroke colors, graphics states with opacity, paths of lines and curves,
  filling with both rules, stroking, clipping, text objects with an embedded font and a text matrix, marked content for
  tagging, and artifacts. It cannot write shadings, tiling patterns, or soft masks, so gradients, patterns, and masks
  stay pixels (this is one of the upstream requests).

##### Problem A: how SVG text becomes PDF content

- **A1**: PrintMark translates the SVG into an internal display list that the renderer replays as PDF operators. Chosen:
  Fits the architecture (layout knows no PDF, the renderer owns PDF and tagging), is deterministic, needs no new
  dependency, and is testable from SVG strings without CanvasNet.
- **A2**: Make CanvasNet render a PDF page and import it as a form. Rejected: CanvasNet cannot write PDF; a second PDF
  writer would be needed.
- **A3**: Attach the SVG to the PDF file. Rejected: An attachment is not page content, so it is not seen, tagged, or
  part of PDF/UA and PDF/A content.
- **A4**: Draw the text as outlines instead of text. Rejected: Outlines are not selectable or searchable, can only come
  from fonts that PrintMark does not embed (the outlines would have to come from fonts of the machine, which would make
  the output depend on the machine), and every run would need an alternative text. Real text in the embedded subsets of
  the fonts of the font packages is better for accessibility, size, and reproducibility.

##### Problem B: how to get the SVG text of a diagram

- **B1**: Use the public file-based operation of CanvasNet in a private scratch folder (FileScope's `ScratchDirectory`),
  confined to that folder, behind one internal seam. Rejected now (it was the interim route, and it was used until the
  in-memory operation existed): it cost about half a second per distinct diagram, needed a folder that was not content
  of the document, copies of the approved data files, and a rewrite of the data addresses of a chart, and made a chart's
  files depend on a policy of the tool instead of the resolver of the caller.
- **B2**: Call the internal methods of CanvasNet by reflection. Rejected: Fast and file free, but it breaks the rule
  that shared packages are used by their advertised features and not their internals, breaks with the next prerelease,
  fails under trimming, and is a review and security risk.
- **B3**: Wait and draw SVG files only. Rejected: Misses the goal for diagrams, which are the common case.
- **B4**: Use the scratch folder in every compile, whatever the scope. Rejected with B1: it gave a confined build vector
  diagrams, but only because the folder was the tool's own and always open.
- **B5**: Use the in-memory operation of the viewer (`RenderSvg`) with a resolver, behind one internal seam
  (`PictureRenderer`). Chosen: it uses an advertised, public feature, makes no file, folder, or temporary file, gives
  deterministic text, and lets the resolver of the caller be the whole file policy (the data of a chart, an include, and
  the images of an SVG are read relative to the picture through it).

The consequence of B5 is that the tool has no file access of its own: a diagram is a vector drawing under every file
access of the compile (no resolver, a scope that confines file access, a trusted scope, or files held in memory), and so
is an SVG file, whose bytes are read through the resolver and translated in memory. If the renderer fails for a reason
that is not a mistake in the diagram, the diagram is a problem of its own (`PM0026`); a diagram that the translator
cannot draw exactly falls back to pixels with the warning `PM0038` (an error in a strict project).

##### Text strategy

Each `text` or `tspan` run becomes one `VectorText`: real text, never outlines. The face is chosen by the font library
(`FontLibrary.ResolveList`) from the `font-family` list: the face of the first family of the list that the font resolver
finds (a bundled family, a custom family of the theme, or a common name such as Arial, Segoe UI, Times New Roman, or
Courier New, or a generic keyword, that stands for a Liberation family; sans-serif names, including the names of the
sans families that CanvasNet writes, give Liberation Sans, serif names give Liberation Serif, and monospace names give
Liberation Mono), else Liberation Sans, as CanvasNet itself falls back; PrintMark keeps no alias table of its own. The
weight is bold from a weight of 600 or more (a relative weight, `bolder` or `lighter`, is worked out from the weight of
the parent by the table of CSS, so the unit keeps the weight and not only whether it is bold), and italic from the style
`italic` or `oblique`. The faces are the ones of the `FontLibrary` of the compile, which are embedded as subsets, so
PDF/UA and PDF/A are satisfied and the text is extractable through the ToUnicode map of PdfKit. A character that the
face lacks (a check mark, an arrow, or a mathematical symbol in a label) is drawn with the face of the fallback chain
that has it: `VectorText` holds the text and the primary face, the measuring (`FontFace.MeasureUnkerned`) and the
`VectorPainter` both use the stretches of `FontFace.Runs`, so a symbol in a diagram is text like the rest. A run is
positioned by its start point and its text anchor, using the width that the face measures without kerning (the same
metrics as CanvasNet measures with, since both resolve the font family through the Fonts packages), and is never kerned
or spaced. The `dominant-baseline` of a run is honored with the ascent and descent of the face, which CanvasNet's own
pixel drawing leaves out (so the text of a vector picture can sit a little lower than in the pixels of the same picture,
at the place the author intended). If any run has a character that no face of the chain can show, the whole picture
falls back to pixels and the reason names the first character (`U+XXXX`); this is what happens to a MathML equation and
to Chinese, Japanese, or Korean labels, so no alternative text for a run is ever needed.

##### Fallbacks

The translator returns a reason and no drawing for: gradients, patterns, masks, clip paths, any filter other than the
label background, images, `use`, nested `svg`, style sheets (the `style` element or a reference to a style sheet; the
`style` attribute is read), `foreignObject`, `textPath`, letter and word spacing, text length adjustment, the writing
mode, text decoration, group opacity over several children, opacity that cannot equal the SVG result, an alignment of
the `viewBox` other than the default, the line joins `miter-clip` and `arcs` of SVG 2 (the drawing has the miter, round,
and bevel joins, and these two differ from the miter), a declaration of a `style` attribute with an exclamation mark
other than a trailing `!important`, a font weight outside 1 through 1000, a marker used in a way that cannot be drawn
exactly, a character that no font face can show, a dash list of more than 128 entries, numbers that are out of range
(see *Error Handling*), and the limits. The reason is worded to complete "is drawn as pixels, not as vectors: ..." and
is reported by the warning `PM0038`.

##### The cascade that is read

The translator applies what a browser does with the attributes it supports, and nothing in between. A declaration of the
`style` attribute wins over the presentation attribute of the same name; within the `style` attribute the last
declaration wins unless an earlier one is marked `!important` (an important declaration wins over every other one of the
attribute, and the last of the important ones wins among them). `currentColor` as a fill or a stroke is inherited as the
keyword and resolved with the `color` property of the element that is painted (the rule of CSS Color 4, which CanvasNet
and browsers follow), so a child that sets its own `color` is painted with that. All 148 color names of CSS are known
(the table was checked against the colors that CanvasNet draws for every name). A root that is not displayed
(`display="none"`) draws nothing at all, as the SVG definition says; it is still read for a style sheet, which could
display it, and a hidden root with `visibility` follows the inheritance of that property (a child can be visible). A
property whose value is one of a few keywords (`fill-rule`, `font-style`, `text-anchor`, `visibility`, `xml:space`) is
inherited, and a value that is not one of its keywords is invalid and ignored, as CSS says, so the element keeps the
value that it inherits (`<g fill-rule="evenodd"><path fill-rule="invalid"/></g>` is filled with the even-odd rule);
keywords are matched without regard to case. Properties whose invalid value would change the drawing in a way that
cannot be kept (a line cap or join, a color, a length, a font size or weight) are not ignored: they refuse the picture.

##### Operation budget

Every move, line, curve, and close of a path, every segment of a polyline and polygon (taken from the budget as the
points are read, before the path is built, so a list of millions of points is refused after the budget's worth), every
extra curve of an arc, every shape element and every text run, and every operation that a marker places is one
operation. A rectangle, circle, or ellipse is one operation although its path has up to ten segments: its size is
constant. The budget is the only thing that bounds the work that one attribute can cause, so no attribute is read into a
list longer than the budget or than its own limit (a dash list has at most 128 entries).

##### No option to force pixels

There is no theme key or option that turns the vector drawing off. Every case where a vector drawing would be wrong or
impossible is detected and falls back by itself, so no quality case needs an override. An author who wants pixels has
them: a PNG or a JPEG is embedded as it is. `dpi` and `max-pixel-width` stay meaningful for the pictures that fall back.
A policy of the environment (no scope, a contained scope) belongs to the host, which already expresses it by the scope
it passes, and a second switch would only duplicate it and let the same input give different output. If a defect of real
viewers or printers with vector figures is reported, the natural place for an option is the figure style.

##### Determinism, PDF/UA, and PDF/A

- **Determinism.** The translation reads no clock, no random value, and no machine font; operations keep the order of
  the picture; coordinates are computed with `double` in a fixed order; the numbers are written by PdfKit with invariant
  formatting; and no folder name enters the output (there is no scratch folder, and an error message names the logical
  location of the picture, such as `picture.mmd`). The same SVG gives equal drawings, and the same document gives the
  same bytes.
- **PDF/UA.** The drawing is written inside the marked content of the figure element, with the alternative text and the
  bounding box, or as a layout artifact for a decorative picture; the structure logic of the renderer is unchanged, and
  all text is in embedded fonts. The accessibility check of PdfKit runs on every compile and is empty for vector
  figures.
- **PDF/A-3.** All fonts are embedded, no external reference is written, and no image object is written for a vector
  picture; transparency uses graphics states with the constant opacity that PDF/A-2 and later allow. The PDF/A check
  runs on every compile and finds nothing for vector figures.

#### Data Model

- **`VectorDrawing`** (`Width`, `Height`, `Ops`): the drawing, in the units of the natural size of the picture in pixels
  (y grows downward), white where nothing is drawn. It holds no PDF, CanvasNet, or file type.
- **Operations** (`IVectorOp`): `VectorPath` (segments `MoveTo`, `LineTo`, `CurveTo`, and `Close` with their coordinates
  after every transform, an optional fill with the fill rule and opacity, and an optional stroke with width, cap, join,
  miter limit, dash pattern, phase, and opacity), `VectorText` (the text, the `FontFace`, the size, the six elements of
  the matrix that places the run, the color, and the opacity), and `VectorClipStart` with `VectorClipEnd` (a clip path
  that limits what is drawn until its end, nested like brackets; used for the box of a marker).
- **`SvgTranslator`** is a sealed class whose instance lives for one call. Its state is the fonts, the operations so
  far, the markers and filters that the SVG defines (found before anything is drawn, because a reference may come before
  its definition), the templates that were read from them (a marker is read once and placed as often as it is used), the
  marker depth, and the budget of operations that is left. `Style` is an immutable record of the inherited properties
  (fill, stroke, line settings, font with its numeric weight, anchor, baseline, white-space mode, visibility, the
  `color` property with the `currentColor` state of fill and stroke, and the three marker properties).
- **Constants**: the operation limit (`DefaultMaxOperations`, 200,000, which the image library uses and the help card
  names as `maxVectorOperations`), the longest SVG text (32 million characters), the deepest nesting (64), the most
  attributes of an element (128), the most markers and filters (256), the most entries of a dash list (128), and the
  largest number of the drawing (10 million units: coordinates, lengths, and the factors of matrices alike).
- **Supported subset.** Elements: `svg`, `g`, `defs`, `title`, `desc`, `rect` (with `rx` and `ry`), `circle`, `ellipse`,
  `line`, `polyline`, `polygon`, `path` (all commands in absolute and relative form, arcs converted to curves), `text`,
  `tspan`, `marker`, and the one filter. Properties: `transform` (translate, scale, rotate also about a point, skew, and
  matrix), `viewBox` with the default alignment, fill and stroke colors (3, 4, 6, and 8 digit hex, `rgb()` and `rgba()`,
  the 148 color names of CSS, `currentColor` with the `color` property, `none`), `fill-opacity`, `stroke-opacity`,
  `opacity` where it equals the SVG result, `fill-rule`, stroke width, caps, the joins miter, round, and bevel, miter
  limit, dashes and offset, the font properties, `text-anchor`, `dominant-baseline`, `xml:space`, `display` and
  `visibility`, the `style` attribute (with `!important`), and the marker properties. Elements of other namespaces are
  skipped.
- **Label background.** A text element with a filter of exactly one flat flood combined over the source (a box of a
  color, with its own opacity, behind the text) is drawn as a filled box before the text. The box is the character cell
  of the text (the advance of its runs by the ascent and descent of the face), which is what the SVG definition and
  browsers use; CanvasNet's pixel drawing uses the ink of the letters instead, so the box can be taller than in the
  pixels.
- **Markers.** `marker-start`, `marker-mid`, and `marker-end` of a line, path, polyline, or polygon, with `orient`
  (auto, auto-start-reverse, or an angle), `markerUnits`, `markerWidth` and `markerHeight`, a `viewBox` with the default
  alignment, `refX` and `refY`, and `overflow`; the marker is placed by one matrix and cut off at its box with a clip
  unless it overflows. The three markers are those of the whole shape, as the SVG definition and CanvasNet's pixel
  drawing have them: the start marker is at the first vertex of the path (the start of its first subpath), the end
  marker at its last vertex (the end of its last subpath), and the middle marker at every other vertex, which includes
  the end of a subpath and the start of the next one. A subpath has no markers of its own.

#### Key Methods

##### SvgTranslator.TryTranslate(svg, naturalWidth, naturalHeight, fonts, maxOperations, out drawing, out reason, placement)

Precondition: the arguments are not null (`ArgumentNullException`); the natural size comes from the pixel drawing of the
same picture. Steps: (1) refuse a missing size and a text longer than the limit; (2) when the text mentions a marker or
a filter, collect their definitions first; (3) read the XML with a streaming `XmlReader` with DTD processing prohibited,
no resolver, and a character limit, refusing a style sheet reference before the root; (4) check that the root is an SVG
element, and compute the root matrix from its size and `viewBox` into the natural size (the default alignment: centered,
the whole picture visible); (5) walk the elements, computing the inherited style, the transform, and the operations, and
counting every shape, path segment, polyline and polygon segment, arc (by the curves it becomes), and text run against
the budget; (6) return the drawing. Postcondition: `true` with a drawing whose size is the natural size (with no
operation for a root that is not displayed), or `false` with a reason and no drawing.
The method never throws for the content of the SVG.

The optional `placement` (an `SvgPlacement`: a width and height in pixels, and a CSS background color or none) is how an
SVG file takes the `background` of its author, which CanvasNet applies to the SVG text of a diagram, a chart, and an
equation but leaves alone for an SVG file (it applies the `scale` and the `size` to the SVG file itself, so the
caller passes the size it gave). When the size differs from the natural size, a
transform that fits the natural picture into it (the smaller of the two ratios, centered, so the whole picture is
visible and its proportions are kept, as CanvasNet does for the other kinds) is applied after the root matrix, so every
coordinate, the size of the text, and the width of the lines follow it, and the drawing has the size of the placement.
When there is a background, a rectangle over the whole placement is the first operation, in the color and the opacity of
the color (`transparent` draws nothing), counted against the budget; the color is read as a paint is, so a color that
the translator does not understand (`hsl(...)`) is refused with a reason and the caller draws the picture as pixels,
which CanvasNet paints, rather than dropping the background. Without a placement nothing changes.

##### Paths, shapes, and transforms (`SvgTranslator.Paths.cs`, `SvgTranslator.Values.cs`)

Shapes become closed paths (a rectangle with rounded corners and a circle or ellipse with four curves, using the
standard constant for a quarter circle), and a shape with no extent draws nothing. Path data are read with every
command; quadratic curves become the equal cubic curves, smooth curves reflect the previous control point, and an arc is
converted to curves in double precision by the end point to center conversion of the SVG definition, with at most a
quarter turn for each curve (a radius of zero is a straight line, an arc that ends where it starts draws nothing, radii
that are too small are enlarged, and negative radii are made positive). The numbers are never narrowed to single
precision on the way, so an arc far from the origin keeps its end point; the test of the unit compares the curves with
those of the arc converter of CanvasNet's geometry namespace, which the pixel drawing uses, so the vector arc is the
pixel arc. Malformed data is a reason, not a guess. Transforms are 2 by 3 matrices multiplied in a fixed order; a stroke
width is scaled with the transform, and a stroke under a transform that does not scale evenly is refused. A list of
numbers (the points of a polyline, a dash list, a `viewBox`, the arguments of a transform function) is read one number
at a time from the text itself (no copy of the list and no copy of a number), against a limit that its syntax states
(four for a `viewBox`, at most six for a transform function, by function: `matrix` 6, `rotate` 3, `translate` and
`scale` 2, `skewX` and `skewY` 1; 128 for a dash list), so that a limit is met before a long list is held in memory. The
helper has no default for the limit and refuses a limit above 128, so a caller cannot ask for an unbounded list; a
function that is not known is refused before its arguments are read.

##### Text (`SvgTranslator.Text.cs`)

A text element is read as runs (the element and its `tspan` children) with the position, `dx` and `dy`, anchor, and
baseline that apply; white space is collapsed unless it is preserved; each run is measured with its face; the start of
a run follows the anchor by the measured width; and the baseline shifts by the ascent and descent of the face for the
`dominant-baseline` values (`middle`, `central`, `hanging`, and the edge values). The matrix of a run is the product of
the transforms of its element and the position, and a rotated group rotates the run. The boxes of the runs are kept for
the label background.

##### Markers and the label background (`SvgTranslator.Markers.cs`, `SvgTranslator.Filters.cs`)

A pre-pass finds every marker and filter (copies of the elements with the properties of their ancestors, limited in
depth and in number), so a reference can come first. The direction at a vertex is the direction of the segment before it
and of the one after it, halfway between them for a corner; a closed shape uses its closing segment on both sides of its
first vertex; a move is a vertex and the curves of an arc are one. A marker that uses a marker, a missing or foreign
reference, an unknown `orient`, `markerUnits`, or `overflow`, a transform or a paint server on a marker, and opacity on
a shape that has markers are reasons. A filter other than the flat background, a subregion, other units, a filter on
anything but `text`, and text that is rotated or skewed under a filter are reasons.

#### Error Handling

Nothing is thrown for content. An internal signal (`SvgUnsupportedException`) is raised at the point where a feature is
found that cannot be drawn exactly and is caught at the entry point; it becomes the reason. An `XmlException` (not
well-formed XML, a document type declaration, which also covers any entity expansion attempt) becomes the reason that
the SVG cannot be read as XML, with the first line of its message; a `FormatException`, `OverflowException`,
`ArgumentException`, or `InvalidOperationException` from a value that no check anticipated becomes the reason that a
value cannot be read. Numbers that are huge or not finite are a reason (the largest number is 10 million units), and the
check is made on every number that is put into the drawing after all transforms are applied, not on the numbers as they
are read: the coordinates, the line width, the dashes and their offset, the miter limit, and the four factors of the
matrix of a text run (also for the content of a marker). A value such as a dash that is finite as written but infinite
or astronomical after a scale therefore never reaches the drawing, and the renderer never sees a number that it must
not write into a PDF file. The
work is limited by the operation budget, the nesting depth, the attribute count, the marker and filter count, and the
text length, and each of the passes over markers and vertices is a single pass, so the time grows with the size of the
picture and not faster. A caller that gets a reason draws the picture as pixels; only the caller reports it.

#### Dependencies

- **FontLibrary** (`FontFace`: the faces, their measuring without kerning, `CanShow`, ascent and descent, and the
  embedded font that the renderer shows the text with) and **Theme** (the `Rgb` color type).
- **CanvasNet** (Shared Package): none. The unit does not call CanvasNet (the arcs are converted by its own arithmetic;
  the tests compare them with the geometry helper of CanvasNet); the SVG text comes from the caller.
- No other unit and no PDF type: the Rendering subsystem depends on the drawing, not on the translator.

#### Callers

`ImageLibrary` calls `TryTranslate` for the SVG text that `PictureRenderer` obtained from CanvasNet in memory, for an
SVG file (its bytes read through the content resolver, with the images and nested SVG files that it links read through
the same resolver) and for a diagram alike, and keeps the resulting `VectorDrawing` in the `Picture`. The block
layouter, the paginator, and the page layout carry the drawing to the renderer, and `VectorPainter` draws it.
