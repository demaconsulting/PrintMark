### MathRenderer Verification

This document describes the unit-level verification strategy for the `MathRenderer` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/MathRendererTests.cs` that call `MathRenderer.Render` directly with the
font library of the package, so that CanvasNet really lays out and draws the TeX and the translator really translates
it; nothing is mocked or stubbed, because the unit is the glue between those two and the measures that it reports are
what matters. The tests assert on the kinds of the operations of the drawing (paths and text of the math font, never an
image), on the measures, on a dump of everything that decides a drawing (to compare two drawings), and on the problems
that are reported. The use of the result by the layout is verified with the unit `BlockLayouter`, and the whole path
from the text of a document to the PDF file with the system tests of the library.

#### Test Environment

No setup beyond the standard test runner. The bundled fonts and CanvasNet are part of the package.

#### Acceptance Criteria

All scenarios below pass on every target framework. A drawing that has an image operation, a baseline that is not the
one that CanvasNet reports, a result that differs between two runs, an equation that is lost without a problem, an
exception for any TeX text, or a hang is a failure.

#### Test Scenarios

- `MathRenderer_Render_SupportedTex_IsVectorGraphicsWithNoProblems`: plain letters, a subscript with an asterisk, a
  superscript, Greek letters, a blackboard letter, an overline, a root with an index, a fraction, a sum, an integral
  with limits, a matrix, and a limit, inline and display, are drawings of paths and text only (no image), with no
  problem, a width and an ascent more than 0, and a height that is the ascent and the descent.
- `MathRenderer_Render_Letters_AreTextInTheBundledMathFont`: the characters of an equation are text runs of a math face
  of the bundled fonts (`=` and `2` among them), which is why the layout gives the TeX as replacement text.
- `MathRenderer_Render_Baseline_IsTheBaselineOfCanvasNet`: the ascent of the result is the baseline that CanvasNet
  reports for the same TeX and size, and the descent and the width follow from the same picture, all in points, for a
  letter, a fraction, a display sum, and a subscript.
- `MathRenderer_Render_TallMath_HasAscentAndDescentBeyondALetter`: a fraction has more above and below its baseline than
  a letter, display style is taller than inline style for the same fraction, and a larger font size gives a larger
  equation.
- `MathRenderer_Render_SameInput_GivesTheSameDrawingAndIsCached`: the same TeX gives the same drawing every time, with
  one renderer and with two, and the result is kept for the same text, mode, size, and color (the same object) but not
  for another.
- `MathRenderer_Render_Color_IsTheColorOfTheText`: the color that is passed is the color of every text run and every
  path of the drawing.
- `MathRenderer_Render_Drawing_IsTransparent`: the drawing of an equation is marked transparent, so that no white box is
  painted behind it.
- `MathRenderer_Render_SeveralSizes_AreEachDrawnOnceAndGrowWithTheSize`: the same TeX at the sizes 9, 11, and 24 points
  is three drawings, each kept (the same object when asked again), the drawing at 24 points is more than twice as wide
  and as high as the one at 11 points, and the one at 9 points is smaller than it.
- `MathRenderer_Render_UnsupportedCommand_IsAProblemThatNamesIt`: an unsupported command is reported by name, the
  equation has no drawing (it is neither dropped silently nor drawn with a marker, and the problem does not mention
  one), and two different unsupported commands are two problems, while a command that is used twice is named once.
- `MathRenderer_Render_MalformedOrMissingGlyph_IsAProblemWithNoDrawing`: a missing brace, a doubled caret, an open
  `\left`, and an environment that is closed by another one each give a syntax error, a Chinese character that no
  bundled font has gives a problem about the glyph, and an equation of white space is empty; each has no drawing and
  exactly one problem.
- `MathRenderer_Render_HostileTex_OnlyProducesProblemsAndDrawings`: a text beyond 20,000 characters, thousands of
  braces, hundreds of nested fractions, scripts, roots, and `\left`, matrices of thousands of cells and rows, thousands
  of `\text` and unknown commands, lone backslashes, braces, dollar signs, a NUL, and a lone surrogate all end with a
  result that is a drawing without problems or no drawing with problems, never an exception; the text beyond the limit
  is reported as too large.
- `MathRenderer_Render_BadArguments_Throw`: a null text throws `ArgumentNullException`, a font size of 0, of a negative
  number, of NaN, and of infinity throws `ArgumentOutOfRangeException`, and a null font library for the constructor
  throws `ArgumentNullException`.

#### Cancellation (`Layout/ImageLibraryCancellationTests.cs`)

- `MathRenderer_Render_CancelledToken_ThrowsAndIsNotAProblemOfTheEquation` (`PrintMark-MathRenderer-Cancellation-Token`,
  `-NotAProblem`): a TeX equation that is drawn by the real CanvasNet with a cancelled token ends with an
  `OperationCanceledException`, not with a problem of the equation (the TeX source is not written in its place), and a
  renderer with a live token draws the same equation, so nothing is kept for the cancelled one.
