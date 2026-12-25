### VectorPainter

The VectorPainter unit draws a vector drawing into a box of a page as the paths, the text, the gradients, and the
embedded images of the PDF file. Its source file is `Rendering/VectorPainter.cs`. It is the second half of the vector
figures: `SvgTranslator` of the Layout subsystem makes the drawing (see *SvgTranslator Design*, which also records the
investigation and the decisions about vector figures), and this unit writes it. The unit was added with the vector
figures.

#### Purpose

A drawing that layout placed in a box has to become PDF content: filled and stroked paths, gradients, images, and real
text in the embedded fonts, scaled to the box and upright. The unit knows how to write the operations of a drawing and
nothing else. It does not decide tagging (`PdfRenderer` wraps the call in the marked content of the figure element, or
in an artifact for a decorative picture), reads no layout, and touches no file, which keeps the rule that all knowledge
of what is content and what is decoration stays in the renderer.

#### Data Model

The unit has no data of its own: it is a static class whose methods hold no state between calls. The input is a
`VectorDrawing` (Layout; paths, text runs, images, and clips in the units of the natural size of the picture, y growing
downward), the box in page coordinates, and the page height. Inside one call a private structure `PenState` remembers
the values that are currently set in the page content (fill color, stroke color, line width, cap, join, miter limit, and
dash pattern and phase), each unknown until written, so that a setting that has not changed is not written again;
copying the structure remembers the state, which is how a saved graphics state is mirrored (a clip or an opacity
restores the remembered values with it).

#### Key Methods

##### VectorPainter.Draw(content, drawing, x, yTop, width, height, pageHeight)

Preconditions: the content builder and the drawing are not null (`ArgumentNullException`); the builder is at page level
(not inside a path or a text object); the box is in points from the top-left of the page. Steps:

1. Save the graphics state.
2. Clip to the box, then fill an opaque white rectangle of the box. This is what the pixels that the drawing replaces
   have: the picture is white where it draws nothing, so it looks the same on any page color, and nothing runs outside
   its box. A drawing that is marked transparent (`VectorDrawing.Transparent`, which an equation is: it stands in text
   on the color of its place) is clipped but not backed, so a table header or a box shows through it.
3. Apply one transformation that scales the drawing to the box and flips the vertical axis (`width / drawing.Width`,
   `-height / drawing.Height`, origin at the top-left of the box), so every coordinate of the drawing is written as it
   is.
4. Replay the operations in the order of the drawing: a path (below), a text run (below), an image (below), the start of
   a clip (save the state, remember the pen settings, write the clip path and make it the clip, with the fill rule that
   the clip states: `W` or `W*`), and the end of a clip (restore the state and the remembered pen settings).
5. Close any clip that the drawing left open, so that the content stays balanced, and restore the graphics state.

Postcondition: the page content holds the same operators for the same drawing and box, every saved state is restored,
and an image object is written only for an image that the drawing holds.

##### Drawing a path (`DrawPath`)

A path that has no line and no curve (a lone move) draws nothing, because PDF has no operator that paints it. A path
with a fill or stroke opacity below 1 is bracketed by a saved state with a graphics state that sets the constant opacity
of the fill and/or the stroke; PdfKit shares equal graphics states between operations, so equal opacities are one
resource. The fill color is set when it differs from the remembered one. The stroke color, width, cap, join, miter
limit, and dash pattern are written only when they differ from the remembered values, and a solid line after a dashed
one resets the dash. The segments are written in order (`m`, `l`, `c`, `h`), and the path is painted with the operator
that fits: fill and stroke together, fill alone, or stroke alone, with the fill rule of the path (non-zero winding or
even-odd).

A path that carries a `VectorTransform` (`DrawTransformedPath`: the stroke of a shape under an uneven scale or a skew,
whose coordinates, line width, and dashes are in the coordinates of the element) is drawn inside its own saved state:
the graphics state with the opacity when that is below one, the transform (`cm`), the settings of the stroke, the
segments, and the stroke operator. A line width and a dash are in user space in PDF, so the transform distorts them
exactly as an SVG renderer distorts a stroke. The remembered pen settings are restored to what they were before the
state, as after a translucent path, so the paths that follow write only what differs from the settings that hold again.
The painter does not decide when this is needed (the translator does), and a path without a transform is written as it
always was.

##### Drawing a gradient fill (`DrawGradientFill`)

A path that has a gradient is filled by painting the shading over the path as a clip, inside one saved graphics state:
the segments of the path, the clip with the fill rule of the path (`W` or `W*`, then `n`), the transform of the gradient
(`cm`, which is the transform from the system that the shading is written in into the drawing, so every stretch and skew
of the SVG is exact, also for a radial gradient that becomes an ellipse), and the shading (`sh`) that PdfKit makes from
the stops (`PdfShading.Axial` or `PdfShading.Radial`, extended beyond both ends, which is the spread method `pad`). A
stop with an opacity below one makes PdfKit write a luminosity soft mask for the shading; the opacity of the fill is
already in the stops, so no constant opacity is set. The state is restored at the end, so nothing the fill sets outlives
it and the remembered pen settings stay valid. If the path also has a stroke, the stroke is drawn afterwards like that
of any path, with its own settings, and the fill color of such a path is none.

##### Drawing an image (`DrawImage`)

An image is drawn inside a saved graphics state: the graphics state with its opacity when that is below one, the
transform of the image (the transform of its unit square, y growing downward, into the drawing), a turn that puts the
top edge of the image at the top of that square (`1 0 0 -1 0 1`), and the image (`Do` through
`PdfContentBuilder.DrawImage`). PdfKit writes the image object (and its soft mask for an alpha channel) once per
document however often it is drawn.

##### Drawing text (`DrawText`)

A run is drawn inside a text object with the embedded font of its face (`FontFace.Font`, the font that layout measured
with) at its size, with the text matrix that places it. A run whose text has a character that another face draws (a
check mark or an arrow in a diagram label) is drawn as the stretches of `FontFace.Runs`, each with the embedded font of
its own face, one after the other in the same text object, so the stretches follow each other as the translator measured
them (`FontFace.MeasureUnkerned`). The matrix of the run maps glyphs (y up) through the drawing (y down) into the
flipped box, so its third and fourth elements change sign; this keeps the text upright and selectable. The text is shown
without kerning, as the translator measured it. A run with character spacing sets the character spacing operator (`Tc`,
in the units of the text, which the text matrix scales with the run) after the text matrix and puts it back to zero at
the end of the same text object, so the spacing never outlives the run, and a run without spacing writes no operator
(its output is unchanged). A run with word spacing shows each stretch as an array of the text up to and including each
space (or no-break space) and an adjustment after it, in thousandths of the font size and negative for extra width: the
word spacing operator (`Tw`) applies only to the single-byte code 32, so it does nothing in the two-byte codes of an
embedded font (PdfKit documents this), and the adjustment keeps the space in the text for extraction. The spacing of
both kinds is inside the saved state of a translucent run. A translucent run is bracketed by a saved state with a
graphics state that sets the fill opacity. The text is real text in the embedded subsets of the document, so it can be
extracted and searched, and all fonts are embedded as PDF/UA and PDF/A need.

#### Error Handling

Null arguments raise `ArgumentNullException`. A drawing that is not valid is not possible by construction (the
translator makes sizes more than 0 and consistent segments and coordinates), but an unbalanced pair of clips is handled:
an end clip without a start is ignored and clips that are still open at the end are closed, so the page content stays
balanced and the operators after the picture are not corrupted. PdfKit exceptions are not caught, in line with the
renderer: they would be a defect to see, not content to hide.

#### Dependencies

- **PageLayout and VectorDrawing** (Layout): the drawing, its operations, and the `FontFace` of a text run.
- **Theme** (Theming): the `Rgb` color type.
- **PdfKit** (Shared Package): the content builder (saving and restoring the state, transforms, clips with both rules,
  paths, fill and stroke, line settings, dashes, graphics states with opacity, shadings, images, text objects with an
  embedded font and a text matrix).

#### Callers

`PdfRenderer` calls `Draw` from `DrawPicture`, inside the marked content of the figure element of the picture (or inside
a layout artifact for a decorative picture), when the placed picture holds a drawing instead of an image.
