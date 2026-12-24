### SvgTranslator Verification

This document describes the unit-level verification strategy for the `SvgTranslator` unit.

#### Verification Approach

The unit is verified by unit tests that call `SvgTranslator.TryTranslate` with SVG text written inline in the test, so
that every scenario is about one feature of the SVG and its exact result: `Layout/SvgTranslatorTests.cs` (shapes, paths,
transforms, paint, text, unsupported features, limits, robustness, and determinism),
`Layout/SvgTranslatorMarkerTests.cs` (markers), `Layout/SvgTranslatorFilterTests.cs` (the label background),
`Layout/SvgTranslatorPlacementTests.cs` (the size and the background that an SVG file is placed with),
`Layout/SvgTranslatorStyleTests.cs` (style sheets, which are a partial file of the translator class and not a unit of
their own, see the *Unit boundary* of the design), `Layout/SvgTranslatorClipTests.cs` (clip paths),
`Layout/SvgTranslatorUseTests.cs` (the `use` element), `Layout/SvgTranslatorPaintTests.cs` (gradients), and
`Layout/SvgTranslatorImageTests.cs` (embedded images), which share the helpers of `Layout/SvgTestKit.cs`. The tests
assert on the `VectorDrawing` that comes out: the verbs and coordinates of the paths after the transforms are applied
(to a small tolerance), the colors, opacities, and line settings, the gradients with their points, transforms, and
stops, the text runs with their face, size, matrix, and color, the images with their transforms, the clips, the size of
the drawing, and, for every unsupported or hostile input, that there is no drawing and that the reason names the
feature. The real `FontLibrary` (the Liberation faces and the fallback chain of the font packages) is used because the
text strategy is part of the unit; nothing else is mocked, and PdfKit is not involved: the unit knows no CanvasNet and
no file (it holds a `PdfImage` only for an embedded image, which the tests make from the byte arrays of the test
images), so the tests need no files and no scratch folder (one scenario calls the public arc converter of CanvasNet as
the reference for the arcs that the pixel drawing uses, and the table of color names is checked against the table of the
platform, which the test enumerates itself). The SVG that CanvasNet writes for diagrams is covered by tests that feed
the unit the text of that shape (`SvgTranslator_TryTranslate_Text_AsCanvasNetWritesIt_PlacedByTheGroup`), and the real
export of every diagram kind is translated in the tests of the `ImageLibrary` unit, which prove that the diagrams the
package writes are drawable (see *ImageLibrary Verification*).

#### Test Environment

No setup beyond the standard test runner. The tests need no files, network, or installed fonts: the faces are embedded
in the library assembly.

#### Acceptance Criteria

All scenarios below pass on every target framework. A shape, path, or text at another place or size than the SVG
defines, a color, opacity, or line setting that differs from the SVG, text that is not text (or in another face than the
font family, weight, and style choose), a drawing for a picture that uses a feature that the unit cannot draw exactly, a
reason that does not name the feature, a picture that is drawn in part, an exception for any content, a picture that
exceeds a documented limit (the size of the text, the number of drawing operations, the depth, the number of markers and
filters, or the entries of a dash list) and is drawn, or is refused without a reason, or two different drawings for
equal text is a failure. The unit bounds its work by those limits (a refusal when one is passed), and the tests prove
the refusal at and beyond each limit; they do not measure time or memory, and no scenario claims a threshold for either.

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
- `SvgTranslator_TryTranslate_Path_Arc_FarFromTheOrigin_KeepsDoublePrecision`: a half circle whose start is nine million
  units from the origin, with fractional coordinates and radius, has its end point and its control points to
  `1e-6` (a single precision number at that distance cannot hold them).
- `SvgTranslator_TryTranslate_Path_Arc_SameCurvesAsTheCanvasNetConverter`: for large and small arcs, both sweeps, a
  turned ellipse, radii that are too small, and negative radii, the number of curves and every control point equal those
  of the converter that draws the pixels (within `1e-3`, the single precision of the converter).
- `SvgTranslator_TryTranslate_Path_Arc_ZeroRadiusOrNoDistance_LineOrNothing`: a radius of zero is a line to the end
  point, and an arc that ends where it starts draws nothing.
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

**Colors** (`PrintMark-SvgTranslator-Colors`):

- `SvgTranslator_TryTranslate_Fill_EveryCssColorName_ReadExactly`: one case for each of the 148 color names (the grey
  spellings included), compared with the color that the platform's own table gives the name; the test enumerates that
  table itself, so a name or a value that the translator lacks or has wrong is a failure.
- `SvgTranslator_TryTranslate_Paint_CurrentColor_FollowsTheColorOfTheElement`: `currentColor` for fill, stroke, and text
  takes the `color` of the element that is painted whatever the order of the attributes, a child that sets its own
  `color` is painted with that (the keyword is inherited, not the color), `color="currentColor"` keeps the inherited
  color, the opacity of the color is carried, and no `color` at all gives black.

**Keyword properties** (`PrintMark-SvgTranslator-KeywordProperties`):

- `SvgTranslator_TryTranslate_FillRule_InvalidValueIsIgnoredAndTheInheritedRuleKept`: an invalid `fill-rule` (as an
  attribute, in a `style` attribute, empty, or on a nested group) keeps the even-odd rule of the parent, a valid value
  in any case replaces it, and an invalid value without a parent rule leaves nonzero.
- `SvgTranslator_TryTranslate_KeywordProperties_InvalidValueIsIgnoredAndTheInheritedValueKept`: an invalid
  `text-anchor`, `font-style`, and `visibility` keep the centered, italic, and hidden state of the parent.

**Importance** (`PrintMark-SvgTranslator-Importance`):
`SvgTranslator_TryTranslate_Style_Important_WinsOverLaterDeclarations` (an important declaration wins before and after a
later one, with white space and any letter case in the marker, over the presentation attribute, the last of two
important ones wins, and without the marker the last one wins) and, in the parameterized unsupported scenario, a stray
exclamation mark (`!imp`, a doubled `!important`) gives a reason that names the style.

**Font weight** (`PrintMark-SvgTranslator-FontWeight`):
`SvgTranslator_TryTranslate_Text_RelativeFontWeight_FollowsTheParentWeight` (eleven cases from the table of CSS: a light
parent made `bolder` stays regular, a heavy parent made `lighter` stays bold) and, in the unsupported scenario, a weight
of 0 and of 1001 give a reason.

**Hidden picture** (`PrintMark-SvgTranslator-HiddenPicture`):
`SvgTranslator_TryTranslate_Root_DisplayNoneOrHidden_DrawsNothing` (a root with `display` as an attribute or in the
style, and with `visibility` hidden, has no operation but keeps its size, and a root with `display="inline"` is drawn)
and `SvgTranslator_TryTranslate_Root_VisibilityOverriddenOrStyleSheetInHiddenRoot_FollowsTheSvg` (a visible child of a
hidden root is drawn, a rule of a style sheet that selects a root that is not displayed and displays it is drawn, and a
rule that does not select it leaves it hidden).

**Text** (`PrintMark-SvgTranslator-Text`):

- `SvgTranslator_TryTranslate_Text_SimpleRun_FaceSizeColorAndPosition` and
  `SvgTranslator_TryTranslate_Text_AsCanvasNetWritesIt_PlacedByTheGroup`: a run is text in the face of the font library,
  at the size, color, and position of the SVG, also in the form that CanvasNet writes (a group that places the run).
- `SvgTranslator_TryTranslate_Text_AnchorMiddleAndEnd_ShiftByTheMeasuredWidth` and
  `SvgTranslator_TryTranslate_Text_DominantBaseline_MiddleAndCentral`: the anchor shifts the start by the measured
  width, and the dominant baseline moves the run by the ascent and descent of the face (honored, unlike in the pixel
  drawing).
- `SvgTranslator_TryTranslate_Text_FontChainWeightAndSlant_ChooseTheBundledFace`: the first family of the list that the
  font resolver finds (also a common name such as Arial or Segoe UI), the weight, and the slant choose the face.
- `SvgTranslator_TryTranslate_Text_WhiteSpace_CollapsedUnlessPreserved` and
  `SvgTranslator_TryTranslate_Text_Tspan_RunsFollowAndCanBePositioned`: white space is collapsed unless preserved, and
  the runs of `tspan` follow each other or are positioned.
- `SvgTranslator_TryTranslate_Text_RotatedGroup_MatrixPlacesTheRun`: a rotated group rotates the run.
- `SvgTranslator_Text_SymbolInDiagramText_RendersWithFallbackFace`: a label with a check mark and an arrow between Latin
  letters gives a drawing (not a fallback to pixels), the text keeps the symbols as written, its width is the sum of the
  widths of the stretches of the faces that have the glyphs, and the stretches that the painter draws use a face of the
  fallback chain for the symbols.
- `SvgTranslator_Text_EmojiAndJoinerSequences_AreTextOfTheFallbackFaces`: an emoji (a surrogate pair), an emoji
  sequence with a zero-width joiner, and a check mark give a drawing; every character of every stretch is in the face
  of its stretch, and the width is the sum of the stretches.
- `SvgTranslator_Text_ThemeFontWithoutSpace_WinsAndKeepsTheSpaceAdvance`: a theme family that has the name of an alias
  is the face of the run, and its missing space is a stretch of a chain face that the width includes.
- `SvgTranslator_TryTranslate_Text_CharacterOutsideTheBundledFonts_ReasonNamesIt`: a character that no face can show
  gives no drawing and a reason with its code point.

**Markers** (`PrintMark-SvgTranslator-Markers`): placement at the start, vertices, and end, in the direction of the
lines (`SvgTranslator_TryTranslate_MarkerEnd_Horizontal_ReferencePointOnTheEndInAClip`,
`SvgTranslator_TryTranslate_MarkerEnd_AutoOnALineGoingDown_TurnedByNinetyDegrees`,
`SvgTranslator_TryTranslate_Polyline_StartMidEnd_FirstMiddleLastVertices`,
`SvgTranslator_TryTranslate_Marker_TwoSubpaths_StartOnceEndOnceMidAtEveryOtherVertex` (a path of two subpaths has one
start marker, one end marker, and middle markers at the end of the first subpath and at the start of the second, as the
SVG definition says and as CanvasNet draws it; the scenario was checked against the pixel drawing),
`SvgTranslator_TryTranslate_MarkerMid_AtACorner_HalfwayBetweenTheDirections`,
`SvgTranslator_TryTranslate_Polygon_StartAndEnd_SameVertexBothSidesOfTheClosingSegment`,
`SvgTranslator_TryTranslate_Marker_Orient_StartAndEndDirections`,
`SvgTranslator_TryTranslate_MarkerMid_OnAnArc_NotAtTheJointsOfItsCurves`,
`SvgTranslator_TryTranslate_MarkerMid_PathWithMoveCurveAndClose_OneMarkerPerVertex`,
`SvgTranslator_TryTranslate_MarkerEnd_OnACurve_FollowsTheFinalTangent`,
`SvgTranslator_TryTranslate_MarkerEnd_ControlPointOnTheEnd_UsesThePreviousDistinctPoint`, and
`SvgTranslator_TryTranslate_Marker_ManyVerticesWithoutLength_AllPlacedWithoutSlowdown` (a polyline of 40,000 vertices on
one point gets all 39,998 middle markers; the scenario shows that every vertex is placed, and measures no time)); size,
units, view box, and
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

**Style sheets** (`PrintMark-SvgTranslator-StyleSheets`, `-StyleSheetsUnsupported`, and `-StyleSheetsLimits`), in
`Layout/SvgTranslatorStyleTests.cs`:

- `SvgTranslator_TryTranslate_StyledSvg_ClassRuleResolvedToTheShape_StaysVector`: the picture of the issue (a class rule
  with a fill and a stroke, and a label) is a drawing with the fill and stroke of the rule and the label as text.
- `SvgTranslator_TryTranslate_StyleSheet_SelectorsSelectTheirElementsOnly` (eight cases): a type, a class (also among
  several), an id, `*`, a list, a type with a class and an id, and two classes select the elements that they name and no
  other.
- `SvgTranslator_TryTranslate_StyleSheet_AnyPlaceCdataCommentsAndType_Applies`: a `style` element in `defs`, in the
  middle of the picture, after the shapes, with CDATA, comments, and `text/css` in any letter case.
- `SvgTranslator_TryTranslate_StyleSheet_SpecificityIdOverClassOverType_LaterRuleOfEqualSpecificity` and
  `SvgTranslator_TryTranslate_StyleSheet_RuleBeatsAttributeInlineStyleBeatsRuleImportantBeatsInline`: the cascade, with
  rules written in the order that a "last wins" reading would get wrong.
- `SvgTranslator_TryTranslate_StyleSheet_InheritedAndFontPropertiesAndDisplay` and
  `SvgTranslator_TryTranslate_StyleSheet_UnknownAndCustomPropertiesIgnored_EmptySheetChangesNothing`: a rule on a group
  is inherited, the font properties and `display` of a rule apply, custom and unknown properties are ignored.
- `SvgTranslator_TryTranslate_StyleSheet_UnsupportedConstruct_ReasonNamesIt` (sixteen cases: descendant and child and
  sibling combinators, pseudo-classes and pseudo-elements, attribute selectors, namespaces, an escape, and the at-rules
  `@import`, `@font-face`, `@media`, `@keyframes`, `@charset`), `..._NotUnderstood_ReasonAndNoDrawing` (another type, a
  medium, blocks that are not closed or nested, declarations without a colon or a value, a comment or string that is not
  closed, selectors that are empty or have two ids, and text that is not a rule), and
  `SvgTranslator_TryTranslate_StyleSheet_ReferenceToAFile_ReasonNoDrawing`: a reason that names the construct.
- `SvgTranslator_TryTranslate_StyleSheet_Limits_AtTheLimitReadOneMoreRefused`: the sheet with the most rules and the
  most declarations that are allowed is read, one more of each, a sheet one comment too long, a selector of 301
  characters, and 65 `style` elements are refused.
- `SvgTranslator_TryTranslate_StyleSheet_Hostile_NeverThrowsAndIsBounded` (a hundred thousand open braces, parentheses,
  quotes, commas, unclosed comments, at signs) and `..._ManyRulesManyElements_Translated` (2,000 rules and 5,000
  shapes), `..._ElementWithVeryManyClasses_SelectedOnce` (a class list of 100,000 names is looked up as a set), and
  `SvgTranslator_TryTranslate_StyleSheet_SameInput_SameDrawing`.

**Clip paths** (`PrintMark-SvgTranslator-ClipPaths` and `-ClipPathsUnsupported`), in `Layout/SvgTranslatorClipTests.cs`:
a rectangle clip is a clip around the shape with the coordinates of the rectangle (`..._Rectangle_ClipAroundTheShape`);
a path, circle, ellipse, polygon, and polyline with the clip rule of the shape or the clip path, and a shape that is not
displayed adds nothing (`..._PathCircleEllipsePolygon_ShapeAndRule`, nine cases); the transforms of the groups above, of
the element, of the clip path, and of its shape (`..._Group_NestedTransformsApplyToTheClip` and
`..._TransformsOfTheClipPathItsShapeAndTheElement`, with exact coordinates); the units of the bounding box with the
exact box of a rectangle, a circle, and a path of no width (`..._ObjectBoundingBox_FractionOfTheBoxOfTheShape`); a clip
around nothing is left out, `none` is no clip, a clip defined later is found, an empty clip path hides, and clips nest
(`..._EmptyNoneForwardReferenceAndNesting`); text is clipped (`..._TextIsClipped`); and thirteen cases that give a
reason that names what is wrong (`..._CannotBeDrawnExactly_ReasonNamesIt`) and one for the root
(`..._OnTheRoot_ReasonNoDrawing`); `..._SameInput_SameDrawing`.

**Use** (`PrintMark-SvgTranslator-Use`, `-UseUnsupported`, and `-UseLimits`), in `Layout/SvgTranslatorUseTests.cs`: the
referenced element moved by `x` and `y` for `href` and `xlink:href`, before or after its definition
(`..._SimpleElement_MovedByXAndY`); the transform of the use, the position, and the own transform in that order; the
properties that come from the use and not from the definition; the subtree of a group and nested uses; a `symbol` with a
`viewBox` and a size is fitted and cut off, and a `symbol` without a size, with `overflow: visible`, and a nested `svg`
with a size of its own are drawn in their viewports; a use that cannot be drawn gives a reason (fourteen cases: another
file or address, an element that is not defined, cycles directly and through two uses, a `symbol` with a transform or
another alignment or an overflow that is not understood, a size inside another symbol, a marker, an opacity, a position
in percent); a use without a reference or of a hidden element draws nothing; a chain of twelve groups that use the next
ten times and a nest of uses deeper than the nesting limit end in a reason
(`..._ExponentialExpansionAndDeepNesting_BoundedWithAReason`), and 300 elements that are used and operations beyond the
limit are refused.

**Gradients** (`PrintMark-SvgTranslator-Gradients`, `-GradientsUnsupported`, and `-GradientsLimits`), in
`Layout/SvgTranslatorPaintTests.cs`: a linear gradient in the units of the bounding box is the unit square carried to
the box of the shape with its stops; seven cases of the line and the transform (fractions, percentages, user space,
percentages of the viewport, a `gradientTransform`, a `gradientTransform` in user space, and the transform of the
shape); radial gradients with the defaults, a focal point and a focal radius, in user space, and with a radius of 0; the
stops with offsets as numbers and percentages that never decrease, colors and opacities from attributes, the `style`
attribute, and a style sheet, multiplied with the fill opacity and the opacity of the shape; inheritance of stops and
attributes through `href` (also `xlink:href`, and not from a gradient of another kind); no stop, one stop, a line of no
length, a shape of no extent in the units of the box, and a fill that a group gives; one gradient used by two shapes
with a stroke kept; the transform of the root and of the groups; twenty cases that give a reason
(`..._CannotBeDrawnExactly_ReasonNamesIt`: the spread methods `repeat` and `reflect`, a stroke, text, a focal circle
outside its circle, a negative radius, units, a color, a reference that leads back to itself or to another file or to
nothing, another element among the stops, a color space, a transform that cannot be inverted, a missing gradient, a
pattern, a fallback color, and a marker); and the stop and chain limits.

**Images** (`PrintMark-SvgTranslator-Images`, `-ImagesUnsupported`, and `-ImagesLimits`), in
`Layout/SvgTranslatorImageTests.cs`: a PNG in a data address fitted into the box and centered; a JPEG and a PNG with an
alpha channel; thirteen alignments of `preserveAspectRatio` (meet, slice with its clip, `none`) with exact coordinates;
images without a size or with `auto`; the transforms, the opacity, and hidden images; the same address decoded once (the
same image object) and an image with a clip path; thirteen cases that give a reason (a file, a web address, another
media type, data that is not base64 or not valid or not the kind that it says), a damaged PNG, five attributes that are
not understood, and a marker; an image of more than 16 MiB (refused before it is decoded), 257 images (refused) and 256
(read); `..._SameInput_SameDrawing`.

**Unsupported features** (`PrintMark-SvgTranslator-Unsupported`):
`SvgTranslator_TryTranslate_UnsupportedFeature_ReasonNamesItNoDrawing` and its companion over text features (a
parameterized scenario each: patterns, masks, filters, a missing marker, a missing clip path or gradient, a gradient as
a stroke or as the fill of text, an image that is not embedded, a `use` of another file, an unsupported selector of a
style sheet, `foreignObject`, nested `svg`, `switch`, colors and values that are not understood, the joins `miter-clip`
and `arcs`, a font weight outside 1 through 1000, a stray exclamation mark in a style, and text with an outline, a
position for each character, letter spacing, decoration, or a baseline that is not understood: no drawing and a reason
that names the feature), `SvgTranslator_TryTranslate_RootThatCannotBePlaced_ReasonNoDrawing`,
`SvgTranslator_TryTranslate_StyleSheetReference_ReasonNoDrawing`, and
`SvgTranslator_TryTranslate_ForeignNamespaceElement_Skipped` (an element of another namespace is skipped).

**Limits** (`PrintMark-SvgTranslator-Limits`): `SvgTranslator_TryTranslate_TooManyOperations_ReasonNoDrawing` and
`SvgTranslator_TryTranslate_ManyArcs_CountedByTheirCurves` (the operation limit, with an arc counted by its curves),
`SvgTranslator_TryTranslate_PolylineAndPolygon_EverySegmentCountsAgainstTheLimit` (a polyline of ten points costs eleven
operations and a polygon twelve, tested at the limit and one under it),
`SvgTranslator_TryTranslate_HugePolyline_ReasonNoDrawing` (a quarter of a million points, which used to cost one
operation, is refused with the default limit), `SvgTranslator_TryTranslate_DashListTooLong_ReasonNoDrawing` (a dash list
of 300 entries), `SvgTranslator_TryTranslate_ViewBoxWithMoreThanFourNumbers_ReasonNoDrawing` (a `viewBox` of five and of
two million numbers, on the root and on a marker, is refused because of the count),
`SvgTranslator_TryTranslate_TransformWithTooManyArguments_ReasonNoDrawing` (one more than each transform function takes,
and two million, is refused), `SvgTranslator_TryTranslate_UnknownTransformFunctionWithMillionsOfArguments_NotUnderstood`
(an unknown function is refused before its arguments are read),
`SvgTranslator_TryTranslate_ListsOfTheLargestValidLength_AreRead` (a `matrix` of six numbers, a `rotate` of three, and a
`viewBox` of four, with mixed separators, are still read), `SvgTranslator_TryTranslate_DeepNesting_ReasonNoDrawing` (the
depth), and `SvgTranslator_TryTranslate_Marker_NestedTooDeeplyOrTooManyDefinitions_ReasonNoDrawing` and
`SvgTranslator_TryTranslate_Marker_HugeCounts_ReasonNoDrawing` (the number of definitions: markers, filters, gradients,
clip paths, and reused elements).

**Malformed input** (`PrintMark-SvgTranslator-MalformedInput`):
`SvgTranslator_TryTranslate_NotXmlEmptyOrTooLarge_ReasonNoDrawing` (text that is not well-formed, empty text, text one
character over the size limit, and a picture with no size each give no drawing and a reason).

**Document type** (`PrintMark-SvgTranslator-DocumentType`):
`SvgTranslator_TryTranslate_DocumentTypeDeclaration_RefusedNothingExpanded` (a document type declaration with an entity
is refused with a reason and nothing is expanded).

**Number range** (`PrintMark-SvgTranslator-NumberRange`):
`SvgTranslator_TryTranslate_HugeOrNonFiniteNumbers_ReasonNoDrawing`,
`SvgTranslator_TryTranslate_DerivedNumbersOutOfRange_ReasonNoDrawing` (seven cases of numbers that are finite as written
and become infinite or too large after the transforms: a dash that a scale makes infinite or too large, a dash offset, a
miter limit, the factors of a text matrix from one scale, from two nested scales, and from an extreme view box, with the
origin of the text at zero) and `SvgTranslator_TryTranslate_Marker_ContentScaledOutOfRange_ReasonNoDrawing` (the same
for the text and the dashes of a marker that a huge stroke width scales).

**Never throws** (`PrintMark-SvgTranslator-NeverThrows`): `SvgTranslator_TryTranslate_GarbageValues_NeverThrow` (a
parameterized scenario over values that no check anticipates: no exception).

**Arguments** (`PrintMark-SvgTranslator-Arguments`): `SvgTranslator_TryTranslate_NullArguments_Throw` (a missing
argument is an argument exception).

**Picture placement** (`PrintMark-SvgTranslator-PicturePlacement`, `-PictureBackground`, and
`-PictureBackgroundRefused`), in `Layout/SvgTranslatorPlacementTests.cs`:

- `SvgTranslator_TryTranslate_NoPlacementOrNaturalPlacement_IsTheNaturalDrawing`: no placement, and a placement of the
  natural size without a background, give the natural drawing.
- `SvgTranslator_TryTranslate_PlacementOfTwiceTheSize_ScalesCoordinatesAndStrokes` and
  `SvgTranslator_TryTranslate_PlacementOfAPictureWithoutAViewBox_Scales`: a placement of another size scales the
  coordinates and the width of the lines, also for a picture with no view box.
- `SvgTranslator_TryTranslate_PlacementInAnotherBox_FitsTheWholePictureCentered`: a wide picture in a square box is as
  wide as the box and centered between its top and bottom, with the exact coordinates.
- `SvgTranslator_TryTranslate_Background_IsTheFirstFilledRectangleOverThePlacement`: a named color, a hexadecimal color
  with an alpha part, a short hexadecimal color, and `rgba` each give the first operation, a filled rectangle over the
  whole placement in that color and opacity with no stroke, and the picture is drawn over it.
- `SvgTranslator_TryTranslate_TransparentBackground_DrawsNothingExtra`: a transparent background adds no operation, and
  a background on a picture that is not displayed is still drawn.
- `SvgTranslator_TryTranslate_BackgroundColorNotUnderstood_NoDrawingAndAReason`: a color that is not understood gives no
  drawing and a reason that names the color.
- `SvgTranslator_TryTranslate_Background_CountsAsAnOperationAndIsRepeatable`: the background is counted against the
  limit, and the same input and placement give equal drawings.

**Determinism** (`PrintMark-SvgTranslator-Determinism`): `SvgTranslator_TryTranslate_SameInput_SameDrawing` and
`SvgTranslator_TryTranslate_Marker_SameInputTwice_EqualDrawings` (and the same-input tests of each feature above):
translating the same text twice gives equal drawings (every field of every operation, clips and text included, is
compared in a dump of the drawing).
