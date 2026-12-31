### MathRenderer

![Layout Structure](LayoutView.svg)

The MathRenderer unit draws TeX math with CanvasNet and hands it to the layout as vector graphics together with its
measures, or says why it cannot. Its source file is `Layout/MathRenderer.cs`, which holds the `MathRenderer` class and
the `RenderedMath` record.

#### Purpose

An equation in a document is a drawing of glyphs of a math font whose parts stand at exact places: the height above the
baseline and the depth below it decide how a line that holds an inline equation grows, and the width decides where the
words after it stand. CanvasNet lays out TeX math (`MathMlDocument.ParseTex`) and writes it as SVG (`RenderSvg`) with
the baseline, the ascent, and the descent of the result; this unit asks for that, translates the SVG into a
`VectorDrawing` with the `SvgTranslator` (paths and text of the bundled math font, never an image), and gives the layout
one answer per equation. The unit also decides what an equation that cannot be drawn is: no drawing and the reasons,
which the layout turns into the TeX source in the text and the diagnostic `PM0045`.

#### Data Model

`RenderedMath` is the result: the `Drawing` (null when the equation cannot be drawn), the `Width`, the `Ascent` (the
height above the baseline), and the `Descent` (the height below it) in points, and the `Problems` (the reasons, empty
when the equation was drawn exactly). The drawing keeps the units of the equation as it was laid out, a quarter of a
CSS pixel (`Resolution` is 4, so that the whole-pixel baseline and size that CanvasNet reports are fine enough to place
the equation, 0.19 point); the layout scales the drawing to points when it places it. The drawing is transparent
(`VectorDrawing.Transparent`): an equation stands in text on the color of its place (a table header, a box, a panel),
so the renderer of the page does not paint a white box behind it. The `MathRenderer` holds the font
library for the text of the drawing, and the equations drawn so far, kept by the TeX text, the display mode, the size,
and the color. The size is the size of the text of the place of the equation (the body, a heading, a table cell, a
caption), so the same TeX in places of different sizes is drawn once for each size, and the equation of a heading is
bigger than the one in the body. An instance belongs to one layout and is not thread-safe.

#### Key Methods

##### MathRenderer.Render(tex, display, size, color)

Draws an equation, or reports why it cannot be drawn. The equation is laid out at the font size of the text around it
(`size` points times 96/72 are the CSS pixels of CanvasNet, limited to 1000) at `Resolution` times the natural size, as
inline math or, when `display` is true, as display math (larger operators, limits above and below), in the color of the
text. The SVG that CanvasNet writes is translated by `SvgTranslator.TryTranslate` into a drawing of at most 50,000
operations; the width, the ascent (the `Baseline` that CanvasNet reports), and the descent are converted from pixels at
`Resolution` to points. The result of every call is kept by (tex, display, size, color), so that an equation that is
used many times, or in a layout that runs again for a reference that looks ahead, is drawn once; the same input gives
the same drawing, because CanvasNet does not depend on the culture, the clock, or the fonts of the machine.
Preconditions: `tex` is not null and `size` is a finite number more than 0, otherwise `ArgumentNullException` or
`ArgumentOutOfRangeException` is thrown. Postcondition: the result is never null, and it has a drawing exactly when it
has no problems.

#### Limits

The equation of a document is a line or a block of formulas, so the limits are lower than the defaults of CanvasNet: a
TeX text of at most 20,000 characters, at most 20,000 elements, a nesting of 64 levels, a token of 2,000 characters,
2,000,000 units of layout work, 20,000 painted glyphs, 50 diagnostics, and 2,000 table cells (`MathMlLimits`), and at
most 50,000 drawing operations after the translation. An equation beyond a limit is a problem, never a hang.

##### Cancellation

The constructor takes an optional `CancellationToken` (the token of the compilation, given by the `BlockLayouter` that
owns it). `Render` hands it to `MathMlDocument.RenderSvg(options, token)`, so CanvasNet stops inside the drawing of a
long equation, and also to the `SvgTranslator` that turns the SVG of the equation into a drawing (an equation never
embeds an image, so the translator does not read that token there; it is given so that the translator is never run
without the token of the compilation). An `OperationCanceledException` is not one of the failures that become a problem
of the equation: the
equation is not drawn as its TeX source, and nothing is kept for it.

#### Error Handling

Nothing that the author writes makes the unit fail. A problem is an equation with no drawing and the reasons:

- an empty text (only white space);
- a text longer than 20,000 characters;
- a syntax error (`MathMlSyntaxException`), with the message of CanvasNet;
- an equation that is too large or too complex for the limits (`MathMlRenderException`);
- a command or an environment that CanvasNet does not support, which CanvasNet reports through its handlers (the unit
  asks for no exception): every one is named once, with the column in the TeX text where it first happens, and the
  remark of CanvasNet that it draws an error marker is left out, because the equation is not drawn at all;
- a character that no bundled font has (CanvasNet reports that it has no glyph);
- a drawing that the translator refuses.

Only the exceptions that CanvasNet documents for a text that cannot be laid out (`InvalidDataException`,
`FormatException`, `ArgumentException`, `InvalidOperationException`, `IOException`, and `OverflowException`) are caught
besides the two above; any other exception is a defect and is not hidden. The arguments of `Render` are validated and
refused with an exception, as above.

#### Dependencies

- **CanvasNet** (Shared Package `DemaConsulting.CanvasNet.MathMl`, reached through `DemaConsulting.CanvasNet.Viewer`):
  the TeX parser, the layout, and the SVG of the equation with its baseline, ascent, and descent.
- **SvgTranslator**: the translation of the SVG into a `VectorDrawing`.
- **FontLibrary**: the faces that the text of the drawing is resolved with.
- **Theming** (`Rgb`): the color of the equation.

#### Callers

`BlockLayouter`, which draws an inline equation as a word of a line (in a paragraph, a heading, a table cell, a caption,
a definition term, link text, and the entries of the table of contents and the lists), a display equation as a row of
its own, and writes the source of an equation that has a problem. A page of the output holds the equation as a figure
drawing inside a `Formula` element (see *StructureTagger Design*).
