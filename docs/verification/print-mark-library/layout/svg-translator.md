### SvgTranslator Verification

This document describes the unit-level verification strategy for the `SvgTranslator` unit.

#### Verification Approach

The unit is verified by unit tests that call `SvgTranslator.TryTranslate` with SVG text written inline in the test, so
that every scenario is about one feature of the SVG and its exact result: `Layout/SvgTranslatorTests.cs` (shapes, paths,
transforms, paint, text, unsupported features, limits, robustness, and determinism),
`Layout/SvgTranslatorMarkerTests.cs` (markers), and `Layout/SvgTranslatorFilterTests.cs` (the label background). The
tests assert on the `VectorDrawing` that comes out: the verbs and coordinates of the paths after the transforms are
applied (to a small tolerance), the colors, opacities, and line settings, the text runs with their face, size, matrix,
and color, the clips of markers, the size of the drawing, and, for every unsupported or hostile input, that there is no
drawing and that the reason names the feature. The real `FontLibrary` (the bundled Liberation faces) is used because the
text strategy is part of the unit; nothing else is mocked, and CanvasNet and PdfKit are not involved: the unit knows
neither, so the tests need no files and no scratch folder. The SVG that CanvasNet writes for diagrams is covered by
tests that feed the unit the text of that shape
(`SvgTranslator_TryTranslate_Text_AsCanvasNetWritesIt_PlacedByTheGroup`), and the real export of every diagram kind is
translated in the tests of the `ImageLibrary` unit, which prove that the diagrams the package writes are drawable (see
*ImageLibrary Verification*).

#### Test Environment

No setup beyond the standard test runner. The tests need no files, network, or installed fonts: the faces are embedded
in the library assembly.

#### Acceptance Criteria

All scenarios below pass on every target framework. A shape, path, or text at another place or size than the SVG
defines, a color, opacity, or line setting that differs from the SVG, text that is not text (or in another face than the
font family, weight, and style choose), a drawing for a picture that uses a feature that the unit cannot draw exactly, a
reason that does not name the feature, a picture that is drawn in part, an exception for any content, an unbounded time
or memory for a hostile picture, or two different drawings for equal text is a failure.

#### Test Scenarios

**Shapes** (`PrintMark-SvgTranslator-Shapes`):

- `SvgTranslator_TryTranslate_Rect_FilledAndStroked_OneClosedPath`: a rectangle is one closed path with the fill and the
  stroke of the SVG.
- `SvgTranslator_TryTranslate_Rect_RoundedCorners_CurvesLimitedToHalfTheSide`: rounded corners are curves, and a radius
  larger than half a side is limited to half the side.
- `SvgTranslator_TryTranslate_Circle_FourCurvesFromTheRightmostPoint` and
  `SvgTranslator_TryTranslate_Ellipse_ReachesItsExtremes`: a circle is four curves, and an ellipse reaches its four
  extreme points.
- `SvgTranslator_TryTranslate_Line_StrokeOnly` and `SvgTranslator_TryTranslate_PolygonAndPolyline_ClosedAndOpen`: a line
  has a stroke and no fill, a polygon is closed and a polyline is open.
- `SvgTranslator_TryTranslate_ShapeThatDrawsNothing_NoOperations`: a shape with no extent leaves no operation.

**Paths** (`PrintMark-SvgTranslator-Paths`):

- `SvgTranslator_TryTranslate_Path_LinesRelativeAndAbsolute`,
  `SvgTranslator_TryTranslate_Path_SmoothCurve_ReflectsTheControlPoint`,
  `SvgTranslator_TryTranslate_Path_QuadraticCurves_BecomeEquivalentCubicCurves`, and
  `SvgTranslator_TryTranslate_Path_Arc_BecomesCurvesEndingAtTheEndPoint`: every command in both forms gives the points
  that the SVG defines, quadratic curves become the equal cubic curves, and an arc ends at its end point.
- `SvgTranslator_TryTranslate_Path_CompactNumbers_Read`: numbers written without separators (`1-2`, `.5.5`) are read.
- `SvgTranslator_TryTranslate_Path_MalformedData_ReasonNoDrawing`: malformed data gives a reason and no drawing.

**Transforms and the view box** (`PrintMark-SvgTranslator-Transforms`):

- `SvgTranslator_TryTranslate_Transform_TranslateAndScale_AppliedToPoints`,
  `SvgTranslator_TryTranslate_Transform_RotateMatrixSkew_ExactPoints`, and
  `SvgTranslator_TryTranslate_Transform_RotateAboutPoint_KeepsThePoint`: the transform functions give the exact points,
  and a rotation about a point keeps that point.
- `SvgTranslator_TryTranslate_ViewBox_ScaledAndCentered` and
  `SvgTranslator_TryTranslate_NoViewBox_PixelsWhenTheSizeAgrees`: the view box is scaled and centered into the natural
  size, and a picture with no view box and the size of the pixels is drawn one to one.
- `SvgTranslator_TryTranslate_Stroke_ScaledWithTheTransform`: the line width follows the transform.

**Paint** (`PrintMark-SvgTranslator-Paint`):

- `SvgTranslator_TryTranslate_Fill_ColorForms_Read` and `SvgTranslator_TryTranslate_Style_AttributeAndInheritance`:
  every color form is read, and the `style` attribute and the inheritance of a group give the same result as plain
  attributes.
- `SvgTranslator_TryTranslate_Opacity_FillStrokeAndColorMultiply` and
  `SvgTranslator_TryTranslate_Opacity_Element_AppliedOnlyWhereExact`: the opacities multiply, and an opacity that cannot
  equal the SVG result (several overlapping children) gives a reason.
- `SvgTranslator_TryTranslate_Stroke_CapJoinMiterAndDash`: caps, joins, the miter limit, and dashes are read.

**Text** (`PrintMark-SvgTranslator-Text`):

- `SvgTranslator_TryTranslate_Text_SimpleRun_FaceSizeColorAndPosition` and
  `SvgTranslator_TryTranslate_Text_AsCanvasNetWritesIt_PlacedByTheGroup`: a run is text in the bundled face, at the
  size, color, and position of the SVG, also in the form that CanvasNet writes (a group that places the run).
- `SvgTranslator_TryTranslate_Text_AnchorMiddleAndEnd_ShiftByTheMeasuredWidth` and
  `SvgTranslator_TryTranslate_Text_DominantBaseline_MiddleAndCentral`: the anchor shifts the start by the measured
  width, and the dominant baseline moves the run by the ascent and descent of the face (honored, unlike in the pixel
  drawing).
- `SvgTranslator_TryTranslate_Text_FontChainWeightAndSlant_ChooseTheBundledFace`: the first recognized family of the
  chain, the weight, and the slant choose the face.
- `SvgTranslator_TryTranslate_Text_WhiteSpace_CollapsedUnlessPreserved` and
  `SvgTranslator_TryTranslate_Text_Tspan_RunsFollowAndCanBePositioned`: white space is collapsed unless preserved, and
  the runs of `tspan` follow each other or are positioned.
- `SvgTranslator_TryTranslate_Text_RotatedGroup_MatrixPlacesTheRun`: a rotated group rotates the run.
- `SvgTranslator_TryTranslate_Text_CharacterOutsideTheBundledFonts_ReasonNamesIt`: a character that the face cannot show
  gives no drawing and a reason with its code point.

**Markers** (`PrintMark-SvgTranslator-Markers`): placement at the start, vertices, and end, in the direction of the
lines (`SvgTranslator_TryTranslate_MarkerEnd_Horizontal_ReferencePointOnTheEndInAClip`,
`SvgTranslator_TryTranslate_MarkerEnd_AutoOnALineGoingDown_TurnedByNinetyDegrees`,
`SvgTranslator_TryTranslate_Polyline_StartMidEnd_FirstMiddleLastVertices`,
`SvgTranslator_TryTranslate_MarkerMid_AtACorner_HalfwayBetweenTheDirections`,
`SvgTranslator_TryTranslate_Polygon_StartAndEnd_SameVertexBothSidesOfTheClosingSegment`,
`SvgTranslator_TryTranslate_Marker_Orient_StartAndEndDirections`,
`SvgTranslator_TryTranslate_MarkerMid_OnAnArc_NotAtTheJointsOfItsCurves`,
`SvgTranslator_TryTranslate_MarkerMid_PathWithMoveCurveAndClose_OneMarkerPerVertex`,
`SvgTranslator_TryTranslate_MarkerEnd_OnACurve_FollowsTheFinalTangent`, and
`SvgTranslator_TryTranslate_MarkerEnd_ControlPointOnTheEnd_UsesThePreviousDistinctPoint`); size, units, view box, and
overflow (`SvgTranslator_TryTranslate_Marker_Units_ScaleByStrokeWidthOrNot`,
`SvgTranslator_TryTranslate_Marker_ViewBox_ContentScaledIntoTheBox`,
`SvgTranslator_TryTranslate_Marker_ViewBoxOfAnotherShape_CenteredAndWholeContentVisible`, and
`SvgTranslator_TryTranslate_Marker_Overflow_ClipOnlyWhenNotVisible`); the definition and what the content inherits
(`SvgTranslator_TryTranslate_Marker_DefinedLaterOutsideDefsAndDuplicated_FirstOneUsedAndNeverDrawnItself`,
`SvgTranslator_TryTranslate_Marker_Inherited_AndShapesWithoutMarkersIgnoreIt`, and
`SvgTranslator_TryTranslate_Marker_ContentInheritsFromTheMarkersSurroundingsNotFromTheShape`); the placement under
transforms, strokes, and text content (`SvgTranslator_TryTranslate_Marker_UnderTransformAndScaledRoot_FollowsBoth`,
`SvgTranslator_TryTranslate_Marker_StrokedContentWithDashes_DashesScaledWithTheMarker`,
`SvgTranslator_TryTranslate_Marker_TextContent_PlacedWithTheMarkerTransform`,
`SvgTranslator_TryTranslate_Marker_NoBoxOrNoContent_OnlyTheShapeIsDrawn`, and
`SvgTranslator_TryTranslate_Marker_ZeroStrokeWidthNone_ShapeWithoutPaintStillHasMarkers`); and the cases that give a
reason and no drawing (`SvgTranslator_TryTranslate_Marker_UseThatCannotBeDrawn_ReasonNoDrawing`,
`SvgTranslator_TryTranslate_Marker_AttributeNotUnderstood_ReasonNoDrawing`, and
`SvgTranslator_TryTranslate_Marker_UsesAMarker_ReasonNoDrawingAndNoRecursion`).

**Label background** (`PrintMark-SvgTranslator-LabelBackground`): the flat box behind a label is the character cell of
its text in the color and opacity of the flood
(`SvgTranslator_TryTranslate_LabelFilter_WhiteBoxBehindTheTextFromItsBoundingBox`,
`SvgTranslator_TryTranslate_LabelFilter_DominantBaselineMiddle_BoxFollowsTheText`,
`SvgTranslator_TryTranslate_Filter_FloodColorAndOpacity_InTheBox`,
`SvgTranslator_TryTranslate_Filter_DefinedLaterPercentRegionNamedResultAndStyleProperty_Works`,
`SvgTranslator_TryTranslate_Filter_ScaledRootTransformAndTwoChunks_BoxIsTheUnionInTheDrawing`,
`SvgTranslator_TryTranslate_Filter_TextThatDrawsNothing_NoBox`,
`SvgTranslator_TryTranslate_Filter_NoneAndUnused_NoBox`, and
`SvgTranslator_TryTranslate_Filter_SeveralTexts_EachHasItsOwnBox`), and every other filter gives a reason
(`SvgTranslator_TryTranslate_Filter_NotTheFlatBackground_ReasonNoDrawing` and
`SvgTranslator_TryTranslate_Filter_UseThatCannotBeDrawn_ReasonNoDrawing`).

**Unsupported features** (`PrintMark-SvgTranslator-Unsupported`):
`SvgTranslator_TryTranslate_UnsupportedFeature_ReasonNamesItNoDrawing` and its companion over text features (a
parameterized scenario each: gradients, patterns, masks, clip paths, filters, a missing marker, images, `use`, style
sheets, `foreignObject`, nested `svg`, `switch`, colors and values that are not understood, and text with an outline, a
position for each character, letter spacing, decoration, or a baseline that is not understood: no drawing and a reason
that names the feature), `SvgTranslator_TryTranslate_RootThatCannotBePlaced_ReasonNoDrawing`,
`SvgTranslator_TryTranslate_StyleSheetReference_ReasonNoDrawing`, and
`SvgTranslator_TryTranslate_ForeignNamespaceElement_Skipped` (an element of another namespace is skipped).

**Limits** (`PrintMark-SvgTranslator-Limits`): `SvgTranslator_TryTranslate_TooManyOperations_ReasonNoDrawing` and
`SvgTranslator_TryTranslate_ManyArcs_CountedByTheirCurves` (the operation limit, with an arc counted by its curves),
`SvgTranslator_TryTranslate_DeepNesting_ReasonNoDrawing` (the depth), and
`SvgTranslator_TryTranslate_Marker_NestedTooDeeplyOrTooManyDefinitions_ReasonNoDrawing` and
`SvgTranslator_TryTranslate_Marker_HugeCounts_ReasonNoDrawing` (the number of markers and filters).

**Robustness** (`PrintMark-SvgTranslator-Robustness`):
`SvgTranslator_TryTranslate_DocumentTypeDeclaration_RefusedNothingExpanded` (a document type declaration with an entity
is refused and nothing is expanded), `SvgTranslator_TryTranslate_NotXmlEmptyOrTooLarge_ReasonNoDrawing`,
`SvgTranslator_TryTranslate_HugeOrNonFiniteNumbers_ReasonNoDrawing`,
`SvgTranslator_TryTranslate_GarbageValues_NeverThrow` (a parameterized scenario over values that no check anticipates:
no exception), `SvgTranslator_TryTranslate_Marker_ManyVerticesWithoutLength_AllPlacedWithoutSlowdown` (a polyline of
tens of thousands of vertices on one point is placed in a single pass), and
`SvgTranslator_TryTranslate_NullArguments_Throw`.

**Determinism** (`PrintMark-SvgTranslator-Determinism`): `SvgTranslator_TryTranslate_SameInput_SameDrawing` and
`SvgTranslator_TryTranslate_Marker_SameInputTwice_EqualDrawings`: translating the same text twice gives equal drawings
(the operations compare by value).
