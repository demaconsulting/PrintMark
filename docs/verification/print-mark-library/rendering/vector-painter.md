### VectorPainter Verification

This document describes the unit-level verification strategy for the `VectorPainter` unit.

#### Verification Approach

The unit is verified by unit tests in `Rendering/VectorPainterTests.cs` and `Rendering/VectorPainterShadingTests.cs`
(gradients, images, and the clip rule), and `Rendering/VectorPainterSpacingTests.cs` (character and word spacing, and a
stroke under a transform of its own). The tests build a `VectorDrawing` by hand (paths, text runs, gradients, images,
and clips with known numbers and the bundled font faces), draw it with `VectorPainter.Draw` into the page of a real
`PdfDocument` of PdfKit, save the document, and read the page back in two ways: the operators of the page content
(`PdfReadback.cs`, the operator list of the page and its operands), and the effect of those operators, with the
transforms and the graphics states applied (`Rendering/PageContentReadback.cs`, which interprets the content stream from
the PDF specification and resolves the graphics states in the resources of the page, and the glyphs of the saved file
with their origin and direction from the text extraction of PdfKit). Writing the drawing by hand makes each scenario
about one operation at a known place, and reading the file back shows what a reader of the file would see, independently
of the code under test. PdfKit and the font faces are used for real; the drawing has no other dependency, so nothing is
mocked. How the painter is used inside the figure element, the tagging, and the accessibility and PDF/A checks are
verified at the level of the renderer (see *PdfRenderer Verification*) and of the system.

#### Test Environment

No setup beyond the standard test runner. The tests need no files, network, or installed fonts.

#### Acceptance Criteria

All scenarios below pass on every target framework. A drawing that is written as one image of the whole drawing, that is
not scaled to its box, that is mirrored, that is not clipped to its box or not backed with white, a path with a paint
operator that does not match its fill and stroke, a setting that leaks from one path to the next, a setting that is
written again without having changed, a text run that is mirrored, in a font that is not embedded, or that is not at its
position or does not run in its direction, a coordinate that lands at another place of the box than the drawing gives
it, an opacity that has another value than the drawing states for its item (or is applied to the stroke instead of the
fill) or that stays on after its item, a clip that is not lifted or that leaves the page content unbalanced, a clip with
the wrong fill rule, a gradient that is not clipped to its path, whose transform is not the one of the drawing, or that
leaves a setting in force, an image that is not turned upright or is written twice or whose opacity stays on, or two
different operator lists for one drawing is a failure.

#### Test Scenarios

- `VectorPainter_Draw_Box_ClippedBackedWhiteAndTransformedOnce`: a box is clipped to its rectangle, backed with a white
  rectangle of the same size, and the drawing is placed with one transformation that scales and flips it into the box.
- `VectorPainter_Draw_TransparentDrawing_HasNoWhiteBacking` (`PrintMark-VectorPainter-Backing`): a drawing that is
  marked transparent is clipped to its box and placed with one transformation, with the operators `q`, `re`, `W`, `n`,
  and `cm` in that order, no rectangle is added before its first paint, and the state is restored at the end.
- `VectorPainter_Draw_Drawing_NoImageOperators`: a drawing of a path and a text run writes no `Do` operator and no image
  object.
- `VectorPainter_Draw_Box_EveryCoordinateLandsAtTheScaledPlaceInThePage`: in four boxes (other origins, sizes, and
  aspect ratios, one the whole page, from drawings of other sizes) every vertex and control point of a rectangle and of
  a curve, and the corners of the white backing, are at the place that the box gives them: the box origin plus the
  drawing coordinate times the ratio of box to drawing, with y measured from the top of the box. The places are read
  back with a small interpreter of the content stream (`Rendering/PageContentReadback.cs`) that applies `q`, `Q`, and
  `cm` as the PDF specification defines them, so the expected places do not come from the painter.
- `VectorPainter_Draw_Text_FirstGlyphAtTheTransformedPointAndBaselineInTheTransformedDirection`: in a box with another
  aspect ratio, a run with the identity matrix, both quarter turns, a half turn, and a diagonal turn starts at the
  transformed point of the matrix translation (read from the saved file as the origin of its first glyph), every glyph
  runs in the transformed direction (the rotation of the glyph, read from the file, equals the angle that the matrix and
  the box ratio give), and the glyph lies on the up side of its baseline, so no run is mirrored.
- `VectorPainter_Draw_Path_PaintOperatorFollowsFillStrokeAndRule`: fill only, stroke only, fill and stroke, and the
  even-odd rule write the operator that fits each.
- `VectorPainter_Draw_Path_CurveWritesSixNumbers`: a curve is written with its two control points and its end point.
- `VectorPainter_Draw_Stroke_SettingsWrittenOnceWhileUnchanged` and
  `VectorPainter_Draw_Colors_WrittenOnlyWhenTheyChange`: the line width, cap, join, miter limit, dash, and colors of
  consecutive paths have the values of the drawing, and (a design decision of the unit, see its design) are written once
  while they stay the same.
- `VectorPainter_Draw_Stroke_SolidAfterDashedResetsTheDash`: a solid line after a dashed one writes an empty dash.
- `VectorPainter_Draw_Path_OnlyAMove_DrawsNothing`: a path with only a move writes no painting operator.
- `VectorPainter_Draw_Text_FontSizeMatrixAndText`: a run is a text object with the embedded font at its size, the text
  matrix with the flip undone, and its text.
- `VectorPainter_Draw_Opacity_ValuesAreExactForFillStrokeBothAndTextAndDoNotLeak`: the graphics states are resolved from
  the resources of the saved page. A fill of opacity 0.5 has a fill opacity of 0.5 and an opaque stroke, a stroke of
  0.25 has a stroke opacity of 0.25 and an opaque fill, a path with 0.3 and 0.7 has exactly those values for fill and
  stroke (not swapped), a stroke of 0.4 on a filled path leaves the fill opaque, and text of 0.6 has that opacity; the
  item after each translucent one is fully opaque, and so is the white backing.
- `VectorPainter_Draw_Opacity_GraphicsStateInsideSavedStateAndShared`,
  `VectorPainter_Draw_Opacity_ColorSetAgainAfterTheRestore`, and `VectorPainter_Draw_Text_TranslucentInsideSavedState`:
  a translucent path or run is bracketed by a saved state that holds one graphics state (shared by equal opacities, a
  design decision of the unit), the color is written again after the restore, and nothing after it is translucent.
- `VectorPainter_Draw_Clip_SavedStateClipPathAndRestoredSettings`: a clip is a saved state with a clip path, and the
  remembered settings are valid again after it ends.
- `VectorPainter_Draw_UnbalancedClips_StillBalancedContent`: a clip that is not closed is closed at the end, and an end
  without a start is ignored, so every saved state is restored.
- `VectorPainter_Draw_Clip_UsesTheRuleOfTheClipPath` (`PrintMark-VectorPainter-Clip`, in
  `Rendering/VectorPainterShadingTests.cs`): a clip is `W` by default and `W*` when the clip says even-odd, after the
  clip of the box.
- `VectorPainter_Draw_GradientFill_PathClipTransformAndShadingInOneSavedState` (`PrintMark-VectorPainter-Shadings`): a
  gradient fill is the segments of the path, `W`, `n`, the transform of the gradient (the numbers of the drawing), and
  `sh`, inside one saved state, with no fill operator.
- `VectorPainter_Draw_GradientFill_FileHasTheAxialAndTheRadialShadingExtendedAndAMaskForOpacity`: the saved file has an
  axial and a radial shading, extended at both ends, and a luminosity soft mask for the stops that are not opaque.
- `VectorPainter_Draw_GradientFill_WithAStrokeTheStrokeIsDrawnAfterTheGradient` and
  `VectorPainter_Draw_GradientFill_UsesTheFillRuleOfThePathAndNothingForAPoint`: the stroke of a path with a gradient
  comes after the shading, the clip has the fill rule of the path, and a path of one point draws nothing.
- `VectorPainter_Draw_Image_TransformedAndTurnedInASavedStateWithItsOpacity` (`PrintMark-VectorPainter-Images`): an
  image is a saved state with its transform, the turn that makes its top edge the top, and `Do`; a translucent image has
  its graphics state first, and the next image is opaque.
- `VectorPainter_Draw_Image_FileHasTheImageObjectOnceAndTheMaskOfAnAlphaChannel`: an image that is drawn twice is one
  image object in the file, and an image with an alpha channel has its soft mask.
- `VectorPainter_Draw_SameDrawing_SameOperations` and `VectorPainter_Draw_GradientImageAndClip_SameDrawingSameFile`:
  drawing the same drawing twice writes the same operators (the second with a gradient, an image, and a clip: the same
  file).
- `VectorPainter_Draw_PathWithTransform_StrokeUnderTheTransformInItsOwnSavedState`,
  `VectorPainter_Draw_PathWithTransform_PointsLandThroughBothTransforms`,
  `VectorPainter_Draw_PathWithTransform_PenStateBeforeItIsRestored`,
  `VectorPainter_Draw_PathWithTransform_OpacityStaysInsideItsState`, and
  `VectorPainter_Draw_PathWithTransform_FillAndStrokeTogether` (`PrintMark-VectorPainter-LocalStroke`, in
  `Rendering/VectorPainterSpacingTests.cs`): a path with a transform is a saved state, the transform, the settings, the
  segments, and the stroke, with the width and the dashes in the coordinates of the path; its points land where the two
  transforms put them; the settings known before it are known after it (a width and a color are written once more only
  where they differ, and not again for the path after); the opacity is inside the state; and a fill with a stroke is
  painted together.
- `VectorPainter_Draw_CharacterSpacing_WrittenInsideTheTextObjectAndPutBack`,
  `VectorPainter_Draw_CharacterSpacing_Negative_WrittenAsItIs`, and
  `VectorPainter_Draw_CharacterSpacing_EveryGlyphIsMovedBySpacing` (`PrintMark-VectorPainter-CharacterSpacing`): the
  character spacing is written after the text matrix and put back to zero before the end of the text object, a run
  without spacing has no such operator, a negative value is written as it is, and the origin of every glyph is the
  advance of the one before plus the spacing in the scale of the page.
- `VectorPainter_Draw_WordSpacing_AdjustmentAfterEachSpace` and `VectorPainter_Draw_WordSpacing_NextWordMovesBySpacing`
  (`PrintMark-VectorPainter-WordSpacing`): the word spacing is an adjustment (in thousandths of the font size, negative
  for extra width) after each space in an array of strings, never the word spacing operator, and the next word moves by
  the spacing, positive or negative, with the spaces still in the text.
- `VectorPainter_Draw_Spacing_BothFallbackFaceAndOpacity_DoNotLeak` and
  `VectorPainter_Draw_SpacingAndTransformedStrokes_AreDeterministic`: both spacings with a no-break space and a symbol
  from a fallback face inside a translucent run do not leak into the next run, the save and restore are balanced, and
  the same drawing, built twice from scratch and painted into two separate PDF files, gives byte-identical files.
- `VectorPainter_Draw_NullArguments_Throw`: a missing content builder or drawing is refused.
