### SvgTranslator

The SvgTranslator unit turns the text of an SVG picture into a drawing of paths, real text, gradients, clips, and
embedded images that the PDF file can hold as vector graphics, or says why it cannot. Its source files are
`Layout/SvgTranslator.cs` and its parts `SvgTranslator.Values.cs`, `SvgTranslator.Paths.cs`, `SvgTranslator.Text.cs`,
`SvgTranslator.Markers.cs`, `SvgTranslator.Filters.cs`, `SvgTranslator.Raster.cs` (a filtered element as pixels),
`SvgTranslator.Styles.cs` (style sheets), `SvgTranslator.Paint.cs` (gradients), `SvgTranslator.Clip.cs` (clip paths),
`SvgTranslator.Use.cs` (the `use` element), and `SvgTranslator.Images.cs` (embedded images); the drawing it builds is
described in `Layout/VectorDrawing.cs`, and the placement that an SVG file is drawn in (its size and background) in
`Layout/PictureOptions.cs`. The unit was added with the vector figures; the investigation and the decisions that led to
it are recorded in this document, in *Investigation and Decisions*.

**Unit boundary.** The files named `SvgTranslator.*.cs` are partial class files of one class, so the style sheet reader
and resolver of `SvgTranslator.Styles.cs` is an inseparable part of this unit, not a unit of its own, unlike
`MathRenderer`. A unit is a class or a tightly coupled set of types that is specified, tested, and reviewed as one; the
style sheet code shares the state and the limits of the translator, runs as a pass of one translation, and has no
interface that anything else calls. Its behavior is specified by the requirements `PrintMark-SvgTranslator-StyleSheets`,
`-StyleSheetsUnsupported`, and `-StyleSheetsLimits` of this unit, and its tests (`Layout/SvgTranslatorStyleTests.cs`)
and source are in the review set of this unit.

#### Purpose

A diagram or an SVG picture is a drawing: lines, curves, filled shapes, and labels. Written into the PDF file as pixels
it is blurred when it is enlarged, prints at the resolution of its pixels, makes the file large, and loses its labels as
text. The unit translates an SVG into the display list `VectorDrawing` (paths, text runs, gradients, images, and
clips, with every transform applied), which `VectorPainter` of the Rendering subsystem writes as the paths, text,
shadings, and images of the page. It is the only code that reads SVG, and it knows nothing about CanvasNet or files: it
reads a string and returns a drawing or a reason. It takes two things from outside: the decoding of the PNG and
JPEG images that an SVG embeds, which it asks of `ImageLibrary` (the same code that decodes the pictures of a figure,
see *Embedded images*), and, optionally, a *rasterizer* (a delegate, `SvgElementRasterizer`) that draws one element that
has a filter into pixels (see *Filtered elements*); the translator draws no pixels itself, and the only PDF type in its
output is the `PdfImage` of an embedded image or of such an element.

The rule that governs the unit is *translate or fall back*: what the unit cannot draw exactly it does not draw at all.
It returns no drawing and a reason, and the caller (`ImageLibrary`) draws the whole picture as pixels instead and
reports the reason. A picture is never drawn in part, with a feature replaced by a guess, or wrongly. The one thing that
is pixels inside a vector drawing is the result of a filter, which is a computation on pixels: that element, and only
that element, is drawn by the rasterizer exactly as the SVG defines the filter, and never guessed at with paths.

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
  filling and clipping with both rules, stroking, text objects with an embedded font and a text matrix, marked content
  for tagging, and artifacts. When this part was first written PdfKit could not write shadings, tiling patterns, or soft
  masks, so gradients, patterns, and masks stayed pixels (an upstream request). PdfKit 0.1.0 writes the shadings of the
  gradients of SVG (`PdfShading.Axial` and `PdfShading.Radial`, with extended ends and the opacity of every stop, which
  PdfKit writes with a luminosity soft mask when a stop is not opaque) and images; it still writes no tiling patterns,
  so patterns and masks stay pixels.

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

##### Problem C: the features of exported SVG (style sheets, clip paths, `use`, gradients, images)

Pictures that editors and plotting libraries export use a `style` element, clip paths, `use`, gradients, and (in the SVG
that CanvasNet writes for a composition of other pictures) `image` elements with data addresses. The first version of
the unit refused all of them, and a document with such pictures got 300 dpi bitmaps and the warning `PM0038` (issue 52).
The options:

- **C1**: Keep refusing them. Rejected: the loss is real (no selectable text, larger files, blurred prints), and each of
  these features has an exact vector translation.
- **C2**: Resolve everything in CanvasNet and hand PrintMark a flat SVG. Rejected: CanvasNet resolves a style sheet when
  it flattens an SVG file but not in every path, and it keeps gradients, clip paths, and `use` as they are; the unit has
  to read them either way, and it must also read the SVG of hand-written and tool-exported files that reach it
  unchanged.
- **C3**: Read these features in the translator, exactly, and refuse only what the PDF cannot say. Chosen. A style sheet
  is resolved into the properties of the elements before they are read (the rest of the unit sees properties only); a
  gradient becomes a shading in a coordinate system of its own, which keeps every transform exact; a clip path becomes
  a clip of the drawing; `use` draws the copy of the referenced element with the style of the `use`; an image becomes an
  image of the PDF file. Each feature has a bounded reader, because the SVG is input that cannot be trusted.

The rule is unchanged: whatever the unit cannot draw exactly is refused with a reason (the named constructs are in
*Fallbacks*), and the picture is never drawn in part.

##### Text strategy

Each `text` or `tspan` run becomes one `VectorText`: real text, never outlines. The face is chosen by the font library
(`FontLibrary.ResolveList`) from the `font-family` list: the face of the first family of the list that the font resolver
finds (a bundled family, a custom family of the theme, or a common name such as Arial, Segoe UI, Times New Roman, or
Courier New, or a generic keyword, that stands for a Liberation family; sans-serif names, including the names of the
sans families that CanvasNet writes, give Liberation Sans, serif names give Liberation Serif, and monospace names give
Liberation Mono), else Liberation Sans, as CanvasNet itself falls back; PrintMark keeps no alias table of its own. The
weight is the number of `font-weight` (1 through 1000), and the face is the one of the family nearest to it through the
weight overload of `FontLibrary.ResolveList` (a relative weight, `bolder` or `lighter`, is worked out from the weight of
the parent by the table of CSS, so the unit keeps the weight and not only whether it is bold; a numeric weight from 501
to 599 therefore draws the bold face of a family with a regular and a bold face only, which drew the regular face
before; a fractional weight is rounded by `FontWeight.Quantize` so that it never crosses 400 or 500, since rounding
500.1 to 500 would send the CSS search to the lighter faces first, and 399.6 to 400 would do the reverse), and italic
from the style `italic` or `oblique`. A weight or slant that the family has no face of is answered with the nearest face
(CSS Fonts Level 4) and is **never reported**: `ResolveList` does not record the request, so no `PM0052` comes from the
text of a picture, whatever the weight, slant, or family list (that finding is only for the styles of the theme, which
the author can change). The faces are the ones of the `FontLibrary` of the compile, which are embedded as subsets, so
PDF/UA and PDF/A are satisfied and the text is extractable through the ToUnicode map of PdfKit. A character that the
face lacks (a check mark, an arrow, or a mathematical symbol in a label) is drawn with the face of the fallback chain
that has it: `VectorText` holds the text and the primary face, the measuring (`FontFace.MeasureUnkerned`) and the
`VectorPainter` both use the stretches of `FontFace.Runs`, so a symbol in a diagram is text like the rest. A run is
positioned by its start point and its text anchor, using the width that the face measures without kerning (the same
metrics as CanvasNet measures with, since both resolve the font family through the Fonts packages), and is never kerned;
its spacing is the one the SVG gives (see *Letter and word spacing*). The `dominant-baseline` of a run is honored with
the ascent and descent of the face, which CanvasNet's own pixel drawing leaves out (so the text of a vector picture can
sit a little lower than in the pixels of the same picture, at the place the author intended). If any run has a character
that no face of the chain can show, the whole picture falls back to pixels and the reason names the first character
(`U+XXXX`); this is what happens to a MathML equation and to Chinese, Japanese, or Korean labels, so no alternative text
for a run is ever needed.

##### Letter and word spacing

`letter-spacing` and `word-spacing` are inherited properties of the style (`Style.LetterSpacing` and `WordSpacing`, in
user units, 0 for `normal` and `initial`, the value of the parent for `unset`). A value is a number, `px`, `pt`, or an
`em` of the font size of the element itself (CSS computes it once, where it is written, and a child inherits the length,
so a child with another size keeps it); a percentage or another unit is refused with the name of the property. The font
size of the element is applied before the spacing, so an `em` is of the right size. A run is measured as its advance
plus the letter spacing for every code point (every glyph, the last one included, which is what browsers do, so that a
`middle` or `end` anchor works with the width that is drawn) plus the word spacing for every space and no-break space.
Browsers do not put the space inside a cluster, and a drawing that spaces glyph by glyph would, so a spaced run with a
combining mark, an enclosing mark, a joiner, or a variation selector is refused with a reason (the same text without
spacing is drawn). The run carries the spacing (`VectorText.CharSpacing` and `WordSpacing`), and `VectorPainter` writes
the character spacing operator `Tc` around the text and a position adjustment after each space.

*Tc and not Tw.* The word spacing operator of PDF (`Tw`) applies only to the single-byte code 32; every font of the
library is embedded with two-byte codes, so `Tw` does nothing (the PdfKit documentation of `SetWordSpacing` says so).
`Tc` applies to every glyph and is what the text of the document already uses for the letter spacing of a style. The
word spacing is therefore written as an adjustment in the text-showing array after the space (in thousandths of the font
size, negative for extra width, which is how justification already widens a space), so the word gap stays in the text
for extraction.

##### Font sizes

The font size is read once for an element, before the other properties, from the size of the parent: a number, `px`,
`pt` (4/3 unit), an `em` or a percentage of the size of the parent, a keyword (`xx-small` through `xxx-large`, 9, 10,
13, 16, 18, 24, 32, and 48 units, which are the sizes of browsers at the medium size of 16 units, and `medium`),
`larger` and `smaller` (a step of 1.2 from the size of the parent), `initial` (the medium size), `unset` and `inherit`
(the size of the parent). The keywords are matched without regard to case; a unit that is not worked out (`rem`, `ex`,
`mm`), zero, a negative size, and a size beyond 10,000 units are refused. `initial` and `unset` also work for
`font-weight`, `font-style`, `font-family`, and `text-anchor` (the initial values are those of the root style).

##### Fallbacks

The translator returns a reason and no drawing for: patterns, masks, a filter that cannot be drawn for its element (a
filter that is not defined, a CSS filter function such as `blur()`, a filter inside a `use` or a marker, a filtered
element that uses another element, a filter on the root, a region at less than one pixel for four units, more than 16
filtered elements or more pixels than the budget, an element that the rasterizer cannot draw, and, when the caller gives
no rasterizer, every filter other than the label background), a gradient used as a stroke, as the fill of text, or
inside a marker, a spread method other than `pad`, a radial gradient whose focal circle is not inside its circle, an
image that is not a data address of a PNG or a JPEG (a file or a web address), a clip path with more than one shape or
with text or `use` in it, the units of the bounding box on a clip path of a group, text, `use`, or image, a `use` of
another file or of an element that is being drawn, a `symbol` or nested `svg` that has a transform or another alignment,
nested `svg` outside `use`, a style sheet that has a combinator, a pseudo-class or pseudo-element, an attribute
selector, a namespace, an at-rule, another type or medium, or text that is not a rule, a reference to a style sheet file
(the processing instruction), `foreignObject`, `textPath`, letter or word spacing in a percentage or a unit that is not
worked out and spaced text with a combining character, text length adjustment, the writing mode, text decoration, group
opacity over several children, opacity that cannot equal the SVG result, a `preserveAspectRatio` that is not understood,
the line joins `miter-clip` and `arcs` of SVG 2 (the drawing has the miter, round, and bevel joins, and these two differ
from the miter), a declaration of a `style` attribute with an exclamation mark other than a trailing `!important`, a
font weight outside 1 through 1000, a font size that is not usable, a marker used in a way that cannot be drawn exactly,
a character that no font face can show, a dash list of more than 128 entries, numbers that are out of range (see *Error
Handling*), and the limits. The reason is worded to complete "is drawn as pixels, not as vectors: ..." and is reported
by the warning `PM0038`.

##### The cascade that is read

The translator applies what a browser does with the attributes it supports, and nothing in between. The weakest source
of a property is the presentation attribute; the rules of the style sheet that select the element beat it (the more
specific rule wins, an id over a class over a type, and of equal specificity the later one); the declarations of the
`style` attribute of the element beat the rules; and a declaration marked `!important` beats every declaration that is
not, an important declaration of the `style` attribute beating an important rule. Within one source the last declaration
wins. The reading is one function (`ReadProperties`) that applies the normal declarations of the rules and the attribute
and then the important ones, so every place that reads an element (shapes, text, definitions, copies) sees the same
properties. `currentColor` as a fill or a stroke is inherited as the keyword and resolved with the `color` property of
the element that is painted (the rule of CSS Color 4, which CanvasNet and browsers follow), so a child that sets its own
`color` is painted with that. All 148 color names of CSS are known (the table was checked against the colors that
CanvasNet draws for every name). A root that is not displayed (`display="none"`) draws nothing at all, as the SVG
definition says unless a rule of the style sheet displays it (the sheet is read first), and a hidden root with
`visibility` follows the inheritance of that property (a child can be visible). A property whose value is one of a few
keywords (`fill-rule`, `font-style`, `text-anchor`, `visibility`, `xml:space`) is inherited, and a value that is not one
of its keywords is invalid and ignored, as CSS says, so the element keeps the value that it inherits
(`<g fill-rule="evenodd"><path fill-rule="invalid"/></g>` is filled with the even-odd rule); keywords are matched
without regard to case. Properties whose invalid value would change the drawing in a way that cannot be kept (a line cap
or join, a color, a length, a font size or weight) are not ignored: they refuse the picture.

##### Non-uniform scales

`preserveAspectRatio="none"` on the root, a transform that scales the axes by different factors, and a skew make the
transform a matrix that is not a similarity (`Matrix.IsSimilarity`). A fill needs nothing special: its path is moved
through the matrix, as always. A stroke is as wide as the matrix makes it in each direction, so one scale factor for the
width (the old code refused it, and a picture with such a stroke was pixels). The decision is to draw the stroke under
the matrix itself: PDF line width and dashes are in user space, so a `cm` with the matrix in front of the stroke
distorts them exactly as SVG renderers do. Such a shape is two operations, a fill-only `VectorPath` in the drawing (so
gradients stay simple) and a stroke-only `VectorPath` that keeps its coordinates, width, and dashes in the coordinates
of the element and carries the matrix in `VectorPath.Transform`; the painter writes `q`, the matrix, the stroke, and
`Q`. The two operations are counted against the budget. A transform that keeps the shape gives the one operation that it
always gave, byte for byte; a matrix with no inverse (`scale(0 1)`) draws nothing for a stroked element, as SVG says.
Markers follow the same rule through the matrix of the marker, a stroke that is already under a transform of its own
inside a marker goes under the product of both matrices, and a marker under a matrix with no inverse is not drawn.

The nine alignments of `preserveAspectRatio` with `meet` or `slice` are read by the same code as the one for `image`
elements, on the root as well. `slice` covers the picture with the larger scale and is cut at the picture: the painter
clips to the box of the drawing, which is the picture, and when the drawing is larger than the picture (a placement) the
translator adds a clip of the picture so the cut is at its edge. A `preserveAspectRatio` that is not understood (a
keyword that does not exist, `defer`) is refused. The size that `ImageLibrary` gives as the natural size of the picture
is what the root matrix maps into. CanvasNet reports the size of the `viewBox`, so a picture whose root has an absolute
`width` and `height` of other proportions (`width="300" height="100" viewBox="0 0 100 100" preserveAspectRatio="none"`)
would never be uneven; `ImageLibrary` therefore gives the declared `width` and `height` as the natural size (see
*Natural size* in its design), and the picture is stretched as a browser draws it. A `size` or `scale` option
(`{size=300x100}`) still decides the size when it is given.

##### Filtered elements

A filter is a computation on pixels, so paths cannot reproduce it, and the whole picture as pixels (the old fallback)
loses the text and the sharpness of everything that has no filter. The decision is to draw only the element that has a
filter as pixels, inside the vector drawing. Options that were considered: (1) draw the element as vectors and the
filter as an approximation (rejected: not exact, which breaks the rule of the unit); (2) draw the whole picture as
pixels, as before (kept for the filters that cannot be drawn for an element); (3) hand the element to a pixel renderer
and place the image (chosen). Because the translator reads a string and knows nothing about CanvasNet, the pixel
renderer is *injected*: `TryTranslate` has an optional parameter `SvgElementRasterizer` (a delegate from an
`SvgElementRaster`, the stand-alone SVG with the size in pixels and the name of the element, to a `PdfImage` or a
problem), and `ImageLibrary` supplies one built on `PictureRenderer.Rasterize` with a transparent background and a
resolver that refuses every file. Without a rasterizer the old behavior and the old reasons are kept.

`TryTranslate` also takes the `CancellationToken` of the compilation (optional, default none), which the translator
keeps and gives to the decoding of an embedded PNG or JPEG file (`ImageLibrary.DecodeEmbedded`, where CanvasNet decodes
the pixels of a file that the PDF library cannot embed as it is). The cancellation is not an `SvgUnsupportedException`
and not a reason: it passes through `TryTranslate` as an `OperationCanceledException`
(`PrintMark-SvgTranslator-Cancellation-EmbeddedImages`).

`SvgTranslator.Raster.cs` does the work. `TakeFilter` decides, in this order: no filter or `none` (nothing); a filter
that is not a reference to a filter of the SVG, or one that is not defined (a reason); a filter on text that is the flat
background (vectors, as always, unless the text is turned or has an opacity, which a box cannot show exactly); any other
filter of a shape, `g`, `text`, or `image` while the translator reads the picture itself (pixels); inside a `use` or a
marker (a reason). The element is copied out of the reader (the copy counts against the same budget as definitions); the
copy is *inlined*: every element of the copy gets all its properties, as the cascade of the translator resolved them
(the attributes, the rules of the style sheet, and the `style` attribute), as attributes of its own, so the stand-alone
SVG needs no style sheet, and the `transform`, `opacity`, and `clip-path` of the element itself are left off (the
translator applies them). The bounding box that the filter region needs when its units are the box of the element is the
path of a shape, and for a group, text, or an image the box of what the element draws, found by drawing it once without
any filter and without markers (`BoundsOfContent`: the exact extremes of the paths, the character cells of text from the
ascent to the descent of the face, and the unit square of an image through its matrix). The region is the box with the
fractions of the filter (default -10 percent and 120 percent), or the lengths of the picture for `userSpaceOnUse`; a
region without size, or a box without width or height, draws nothing.

The stand-alone SVG is a picture whose `viewBox` is the region (so everything outside it is cut off, which is what the
filter region means), `preserveAspectRatio="none"`, the definitions of the SVG (filters, gradients, clip paths, and
markers, inlined in the same way, with what they inherit where they stand), a group with the inherited properties of the
elements around the element (the font size, weight, and spacing as the numbers they were worked out to), and the element
with its `filter`. The image is drawn at four times the resolution of the drawing (384 dpi at the natural size), lowered
so that one element has at most 4 million pixels and a side of at most 8192, and all the elements of a picture at most
16 million; a picture has at most 16 filtered elements; a region that the limits would draw at less than one pixel for
four units makes the whole picture pixels with the reason. The image is placed by the matrix of the element times the
box of the region, so rotation, skew, and any scale need nothing more; the clip path of the element is a vector clip
around the image and its opacity is the opacity of the image, both after the filter as SVG says. The element is not
drawn as paths as well as the image, because a filter may change or remove what it is given. A filtered element that
contains a `use` is refused (the targets are not in the copy).

The text of such an element is drawn by CanvasNet with the family, weight, and slant of that SVG, so the weight of the
parent is written as the number it was worked out to (a `bolder` or `lighter` on the element is then worked out by
CanvasNet against that number, with the same table of CSS as the translator uses). For a family of the Fonts packages
the face is the same one that the translator draws for the text without the filter (verified by
`SvgTranslator_TryTranslate_Filter_TextFace_CanvasNetDrawsTheFaceOfTheVectorText`). CanvasNet knows only the bundled
families and, by its own default, the fonts installed on the machine: a family that only the theme defines under `fonts`
is not seen by it, and a name that is installed (Georgia, Verdana, or Consolas on one machine) is drawn with the
installed font, where the vector text uses the bundled family that stands for the name. That text is drawn like the text
of every other picture that CanvasNet draws as pixels. The image library keeps one information note for each element
that was drawn as pixels (`PM0026`, information, never `PM0038`, with the size of the image), and drops the notes when
the picture turns out to be pixels as a whole. The rasterizer gets no file access and no scope: its SVG holds only data
addresses.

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
  picture that embeds none; transparency uses graphics states with the constant opacity that PDF/A-2 and later allow.
  A gradient whose stops are not all opaque needs a soft mask, which PDF/A-1 forbids and PDF/A-2 and later (so the
  PDF/A-3 that the library writes) allow; PdfKit writes the mask for the shading from the stop opacities, and the PDF/A
  check of PdfKit finds nothing in it (the library never writes PDF/A-1, so no gradient is refused for its opacity). The
  colors of shadings and images are device RGB under the output intent, like every other color. The PDF/A check runs on
  every compile and finds nothing for vector figures.

#### Data Model

- **`VectorDrawing`** (`Width`, `Height`, `Ops`): the drawing, in the units of the natural size of the picture in pixels
  (y grows downward), white where nothing is drawn. It holds no PDF, CanvasNet, or file type.
- **Operations** (`IVectorOp`): `VectorPath` (segments `MoveTo`, `LineTo`, `CurveTo`, and `Close` with their coordinates
  after every transform, an optional fill with the fill rule and opacity or an optional `VectorGradient` instead of the
  color, and an optional stroke with width, cap, join, miter limit, dash pattern, phase, and opacity; and an optional
  `VectorTransform` (the six numbers of a matrix) for a stroke-only path under an uneven scale or a skew, whose
  coordinates, width, and dashes are then in the coordinates of the element and are drawn under that matrix),
  `VectorText` (the text, the `FontFace`, the size, the six elements of the matrix that places the run, the color, the
  opacity, and the character and word spacing in user units), `VectorImage` (a `PdfImage`, the six elements of the
  transform of its unit square into the drawing, and the opacity), and, for a filtered element, a `VectorImage` placed
  over its filter region, and `VectorClipStart` with `VectorClipEnd` (a clip path with its fill rule that limits what is
  drawn until its end, nested like brackets; used for the box of a marker, the clip path of an element, the viewport of
  a `symbol`, and the cut of a sliced image). A `VectorGradient` is a kind (axial or radial), the two points (or
  circles) in the coordinate system of the gradient, the six elements of the transform from that system into the
  drawing, and the stops (offset, color, and the opacity of the stop already multiplied with the opacity of the fill and
  the shape).
- **`SvgTranslator`** is a sealed class whose instance lives for one call. Its state is the fonts, the operations so
  far, the style sheet, the markers, filters, gradients, and clip paths that the SVG defines and the elements that `use`
  refers to (found before anything is drawn, because a reference may come before its definition), the templates that
  were read from them (a marker, gradient, or clip path is read once and used as often as it is referred to), the
  elements that are being used (a stack, which finds a reference that leads back to itself), the images that were
  decoded (by address), the marker depth, the budget of operations that is left, the rasterizer (or none) with the count
  and the pixels of the elements that were drawn as pixels, the properties of the elements around the one being read
  (for the properties that a filtered element inherits), and the definitions as stand-alone elements. `Style` is an
  immutable record of the inherited properties (fill, stroke, line settings, font with its numeric weight, anchor,
  baseline, white-space mode, visibility, the `color` property with the `currentColor` state of fill and stroke, the
  three marker properties, and the letter and word spacing).
- **Constants**: the operation limit (`DefaultMaxOperations`, 200,000, which the image library uses and the help card
  names as `maxVectorOperations`), the longest SVG text (32 million characters), the deepest nesting (64), the most
  attributes of an element (128), the most definitions (markers, filters, gradients, clip paths, and reused elements
  together, 256), the most entries of a dash list (128), and the largest number of the drawing (10 million units:
  coordinates, lengths, and the factors of matrices alike). The style sheet is limited to 262,144 characters (all
  `style` elements together), 2,000 rules (one for each selector of a list), 20,000 declarations, selectors of at most
  256 characters, and 64 `style` elements; a gradient to 256 stops and a chain of 16 gradients by `href`; the copies of
  elements for definitions and reuse to 200,000 elements, and the elements that all the uses expand to, together, to
  1,000,000 (which is what ends a chain of uses that each use the next ten times, whose drawing would be exponential);
  the images to 256 for a picture, 16 MiB for one, and 64 MiB together.
- **Supported subset.** Elements: `svg`, `g`, `defs`, `title`, `desc`, `rect` (with `rx` and `ry`), `circle`, `ellipse`,
  `line`, `polyline`, `polygon`, `path` (all commands in absolute and relative form, arcs converted to curves), `text`,
  `tspan`, `marker`, filters (the flat label background as vectors, every other filter of a shape, group, text, or image
  as one image of that element), `style`, `linearGradient`, `radialGradient`, `stop`, `clipPath`, `use` (and the
  `symbol` and `svg` that it uses), and `image`. Properties: `transform` (translate, scale, rotate also about a point,
  skew, and matrix), `viewBox` with `preserveAspectRatio` (all alignments with `meet` and `slice`, and `none`), fill and
  stroke colors (3, 4, 6, and 8 digit hex, `rgb()` and `rgba()`, the 148 color names of CSS, `currentColor` with the
  `color` property, `none`), `fill-opacity`, `stroke-opacity`, `opacity` where it equals the SVG result, `fill-rule`,
  stroke width, caps, the joins miter, round, and bevel, miter limit, dashes and offset, the font properties (with the
  size keywords), `letter-spacing`, `word-spacing`, `text-anchor`, `dominant-baseline`, `xml:space`, `display` and
  `visibility`, the `style` attribute (with `!important`) and the rules of the style sheet, the marker properties,
  `fill` with a gradient, and `clip-path`. Elements of other namespaces are skipped.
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

##### SvgTranslator.TryTranslate(svg, naturalWidth, naturalHeight, fonts, maxOperations, out drawing, out reason, placement, rasterizer)

Precondition: the arguments are not null (`ArgumentNullException`); the natural size comes from the pixel drawing of the
same picture. Steps: (1) refuse a missing size and a text longer than the limit; (2) when the text may have a `style`
element or a `use`, read the document once for the style sheets and the ids that `use` refers to; (3) when the text
mentions a marker, a filter, a gradient, a clip path, or a use, collect their definitions and the elements that are
used; (4) read the XML with a streaming `XmlReader` with DTD processing prohibited, no resolver, and a character limit,
refusing a reference to a style sheet file before the root; (5) check that the root is an SVG element, and compute the
root matrix from its size and `viewBox` into the natural size (by its `preserveAspectRatio`: the default is centered
with the whole picture visible); (6) walk the elements, computing the inherited style, the transform, and the
operations, and counting every shape, path segment, polyline and polygon segment, arc (by the curves it becomes), and
text run against the budget; (7) return the drawing. Postcondition: `true` with a drawing whose size is the natural size
(with no operation for a root that is not displayed), or `false` with a reason and no drawing. The method never throws
for the content of the SVG.

The optional `placement` (an `SvgPlacement`: a width and height in pixels, and a CSS background color or none) is how an
SVG file takes the `background` of its author, which CanvasNet applies to the SVG text of a diagram, a chart, and an
equation but leaves alone for an SVG file (it applies the `scale` and the `size` to the SVG file itself, so the caller
passes the size it gave). When the size differs from the natural size, a transform that fits the natural picture into it
(the smaller of the two ratios, centered, so the whole picture is visible and its proportions are kept, as CanvasNet
does for the other kinds) is applied after the root matrix, so every coordinate, the size of the text, and the width of
the lines follow it, and the drawing has the size of the placement. When there is a background, a rectangle over the
whole placement is the first operation, in the color and the opacity of the color (`transparent` draws nothing), counted
against the budget; the color is read as a paint is, so a color that the translator does not understand (`hsl(...)`) is
refused with a reason and the caller draws the picture as pixels, which CanvasNet paints, rather than dropping the
background. Without a placement nothing changes. The optional `rasterizer` is how a filtered element is drawn as pixels
(see *Filtered elements*); without it every filter other than the label background is a reason, as before.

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
width is scaled with the transform when it keeps the shape (a similarity: rotation, an even scale, a mirror), and any
other transform (an uneven scale, a skew) is handled as described in *Non-uniform scales* below. A list of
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
the label background. The width of a run includes its letter and word spacing (see *Letter and word spacing*), and the
spacing is copied to `VectorText`.

##### Markers and the label background (`SvgTranslator.Markers.cs`, `SvgTranslator.Filters.cs`), and filtered elements (`SvgTranslator.Raster.cs`)

A pre-pass finds every marker and filter (copies of the elements with the properties of their ancestors, limited in
depth and in number), so a reference can come first. The direction at a vertex is the direction of the segment before it
and of the one after it, halfway between them for a corner; a closed shape uses its closing segment on both sides of its
first vertex; a move is a vertex and the curves of an arc are one. A marker that uses a marker, a missing or foreign
reference, an unknown `orient`, `markerUnits`, or `overflow`, a transform or a paint server on a marker, and opacity on
a shape that has markers are reasons. A stroked marker under an uneven scale or a skew is drawn with its strokes under
the matrix of the marker. The label background is one flood and one composite of the source over it, with the region as
fractions of the box; a subregion, other primitives, or other units make the filter one that the rasterizer draws (or,
without one, a reason). `TakeFilter` is where a filter is read and where it is decided whether the element is vectors,
pixels, or a reason; `SvgTranslator.Raster.cs` holds `RasterizeElement` (the copy, the bounding box, the region, the
limits, and the image), `StandAloneSvg`, and the inlining of the properties (see *Filtered elements*).

##### Style sheets (`SvgTranslator.Styles.cs`)

Before anything is drawn a pass over the document reads every `style` element (the `type` must be absent or `text/css`
and the `media` absent or `all`; the text of the element and its CDATA sections are the sheet). The reader strips the
comments, takes one rule at a time (selectors up to the opening brace, then a block up to the closing brace that is not
inside a string or a parenthesis, so `url(data:...;base64,...)` keeps its semicolon), and refuses a block inside a block
and an at-rule. A selector is one compound of an optional type or `*` followed by classes and one id with no space; the
specificity is `id * 1,000,000 + classes * 1,000 + type`. The rules are indexed by their id, their first class, or their
type, so the rules that can select an element are found by three dictionary lookups and a short loop for the `*`
rules, and an element of a picture with the most rules does not test them all; the candidates are sorted by specificity
and then order. The declarations are lower-cased by name, an important marker is read from the end of the value, and
anything with another exclamation mark, no colon, or no value is refused. All limits are in *Data Model*; a sheet that
exceeds one is a reason, so a hostile sheet costs at most a pass over 262,144 characters.

##### Gradients (`SvgTranslator.Paint.cs`)

A `fill` of `url(#id)` is kept in the style as the id (a stroke of `url(...)` is refused at once). When a shape is
emitted the gradient is read the first time (with the stops and attributes it takes over from the gradients it refers to
by `href`, the numbers of a line or circle only from a gradient of the same kind), and turned into a `VectorGradient`
for the shape: the transform from the system of the gradient into the drawing is the transform of the shape, then (for
the units of the bounding box) the box of the shape (the exact box of its path, curves included, found from the places
where each curve turns), then the `gradientTransform`. A shape with no width or height has no gradient in the units of
the bounding box and paints nothing. Percentages are fractions of the box, or (in user space) parts of the viewport of
the root. The opacity of the stop, of the color of the stop, of the fill, and of the shape are multiplied into the
stops, so the one mechanism of PdfKit (the soft mask of a shading with transparent stops) carries them all, and no
graphics state is set for the fill. A gradient with no stop paints nothing, with one stop paints that color, and with a
line of no length or a circle of no radius paints the last stop, as the SVG definition says.

##### Clip paths (`SvgTranslator.Clip.cs`)

`clip-path` is taken out of the properties of a group, shape, text, `use`, or image before the unsupported properties
are checked (on any other element it stays refused). The clip path is read once: its units, its `transform`, and its one
shape (a `rect`, `circle`, `ellipse`, `path`, `polygon`, or `polyline`, built by the same code as the shape elements),
with the `clip-rule` of the shape or the clip path. The clip is emitted as `VectorClipStart` around everything the
element draws, with the shape carried by the transform of the element, the `transform` of the clip path, (for the units
of the bounding box) the box of the shape, and the transform of the shape, in that order. A clip that ends up around
nothing is taken out again, a clip path without a shape clips everything away (the element is not drawn), and clips of
nested groups nest. Several shapes are refused because the union of paths of opposite winding is not one path that a
clip rule reproduces.

##### The use element (`SvgTranslator.Use.cs`)

A `use` is expanded where it stands: the referenced element (a copy that was taken when the definitions were
collected, because only elements that a `use` refers to are copied) is read as a child of the `use`, with the style of
the `use`, the transform of the `use`, and a translation by `x` and `y`. A reference that is on the stack of elements
being used is a cycle and is refused; the nesting depth is the depth of the drawing, so a chain of uses is bounded by
the same limit as any nesting; the number of elements that all the expansions read is charged against one budget, so
uses cannot ask for an exponential amount of work even when nothing in them is drawn. A `symbol` or nested `svg` that
is used becomes a viewport: its `viewBox` fitted into the size that the `use` (or the `svg`) states, or the whole
viewport of the picture when it states none (known only outside another symbol), and a clip to the viewport unless
`overflow` says it is visible.

##### Embedded images (`SvgTranslator.Images.cs`)

An `image` is drawn only from a base64 data address of a PNG or a JPEG whose first bytes are those of the kind it says.
The text is decoded after a bound is computed from its length (no buffer is allocated for an image of more than 16 MiB),
and `ImageLibrary.DecodeEmbedded` makes the `PdfImage` with the code that decodes the pictures of a figure: a file that
PdfKit embeds as it is stays as it is, one that it refuses by a documented code (an alpha channel, interlacing) is
decoded to pixels by CanvasNet at its own size, and a damaged file is a reason. An address that is used again is decoded
once. The box of the element, its `preserveAspectRatio` (all nine alignments with `meet` or `slice`, and `none`), and
the transform of the element give the transform of the unit square of the image; `slice` adds a clip to the box. No file
is read: the translator never reads anything but the text it is given, and the files that a composition links were
read by CanvasNet through the resolver of the compile before the SVG reached it.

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
or astronomical after a scale therefore never reaches the drawing, and the renderer never sees a number that it must not
write into a PDF file. The work is limited by the operation budget, the nesting depth, the attribute count, the
definition count, the style sheet limits, the use budget, the image limits, and the text length, and each of the passes
over markers and vertices is a single pass, so the time grows with the size of the picture and not faster. A caller that
gets a reason draws the picture as pixels; only the caller reports it.

#### Dependencies

- **FontLibrary** (`FontFace`: the faces, their measuring without kerning, `CanShow`, ascent and descent, and the
  embedded font that the renderer shows the text with) and **Theme** (the `Rgb` color type).
- **CanvasNet** (Shared Package): none. The unit does not call CanvasNet (the arcs are converted by its own arithmetic;
  the tests compare them with the geometry helper of CanvasNet); the SVG text comes from the caller.
- **ImageLibrary** (`DecodeEmbedded`) for the decoding of an embedded PNG or JPEG, its constants for the pixel limits of
  a filtered element, and **PdfKit** only for the `PdfImage` type that it returns (a drawing holds the image, it writes
  nothing). The rasterizer is a delegate that the caller supplies (`ImageLibrary` builds it on CanvasNet); the unit does
  not call CanvasNet.
- No other unit: the Rendering subsystem depends on the drawing, not on the translator.

#### Callers

`ImageLibrary` calls `TryTranslate` for the SVG text that `PictureRenderer` obtained from CanvasNet in memory, for an
SVG file (its bytes read through the content resolver, with the images and nested SVG files that it links read through
the same resolver) and for a diagram alike, and keeps the resulting `VectorDrawing` in the `Picture`. The block
layouter, the paginator, and the page layout carry the drawing to the renderer, and `VectorPainter` draws it.
