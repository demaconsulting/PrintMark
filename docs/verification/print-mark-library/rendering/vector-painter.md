### VectorPainter Verification

This document describes the unit-level verification strategy for the `VectorPainter` unit.

#### Verification Approach

The unit is verified by unit tests in `Rendering/VectorPainterTests.cs` that build a `VectorDrawing` by hand (paths,
text runs, and clips with known numbers and the bundled font faces), draw it with `VectorPainter.Draw` into the page of
a real `PdfDocument` of PdfKit, save the document, and read the operators of the page content back (`PdfReadback.cs`,
the operator list of the page and its operands). Writing the drawing by hand makes each scenario about one operation at
a known place, and reading the operators back shows what the file holds, independently of the code under test. PdfKit
and the font faces are used for real; the drawing has no other dependency, so nothing is mocked. How the painter is used
inside the figure element, the tagging, and the accessibility and PDF/A checks are verified at the level of the renderer
(see *PdfRenderer Verification*) and of the system.

#### Test Environment

No setup beyond the standard test runner. The tests need no files, network, or installed fonts.

#### Acceptance Criteria

All scenarios below pass on every target framework. A drawing that is written as an image, that is not scaled to its
box, that is mirrored, that is not clipped to its box or not backed with white, a path with a paint operator that does
not match its fill and stroke, a setting that leaks from one path to the next, a setting that is written again without
having changed, a text run that is mirrored, in a font that is not embedded, or that is not at its position, an opacity
that stays on after its item, a clip that is not lifted or that leaves the page content unbalanced, or two different
operator lists for one drawing is a failure.

#### Test Scenarios

- `VectorPainter_Draw_Box_ClippedBackedWhiteAndTransformedOnce`: a box is clipped to its rectangle, backed with a white
  rectangle of the same size, and the drawing is placed with one transformation that scales and flips it into the box.
- `VectorPainter_Draw_Drawing_NoImageOperators`: a drawing of a path and a text run writes no `Do` operator and no image
  object.
- `VectorPainter_Draw_Path_PaintOperatorFollowsFillStrokeAndRule`: fill only, stroke only, fill and stroke, and the
  even-odd rule write the operator that fits each.
- `VectorPainter_Draw_Path_CurveWritesSixNumbers`: a curve is written with its two control points and its end point.
- `VectorPainter_Draw_Stroke_SettingsWrittenOnceWhileUnchanged` and
  `VectorPainter_Draw_Colors_WrittenOnlyWhenTheyChange`: the line width, cap, join, miter limit, dash, and colors of
  consecutive paths are written once while they stay the same.
- `VectorPainter_Draw_Stroke_SolidAfterDashedResetsTheDash`: a solid line after a dashed one writes an empty dash.
- `VectorPainter_Draw_Path_OnlyAMove_DrawsNothing`: a path with only a move writes no painting operator.
- `VectorPainter_Draw_Text_FontSizeMatrixAndText`: a run is a text object with the embedded font at its size, the text
  matrix with the flip undone, and its text.
- `VectorPainter_Draw_Opacity_GraphicsStateInsideSavedStateAndShared`,
  `VectorPainter_Draw_Opacity_ColorSetAgainAfterTheRestore`, and `VectorPainter_Draw_Text_TranslucentInsideSavedState`:
  a translucent path or run is bracketed by a saved state that holds one graphics state (shared by equal opacities), the
  color is written again after the restore, and nothing after it is translucent.
- `VectorPainter_Draw_Clip_SavedStateClipPathAndRestoredSettings`: a clip is a saved state with a clip path, and the
  remembered settings are valid again after it ends.
- `VectorPainter_Draw_UnbalancedClips_StillBalancedContent`: a clip that is not closed is closed at the end, and an end
  without a start is ignored, so every saved state is restored.
- `VectorPainter_Draw_SameDrawing_SameOperations`: drawing the same drawing twice writes the same operators.
- `VectorPainter_Draw_NullArguments_Throw`: a missing content builder or drawing is refused.
