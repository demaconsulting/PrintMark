### BoxMath Verification

This document describes the unit-level verification strategy for the `BoxMath` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/BoxMathTests.cs` that build boxes of each kind with lengths in points and
percent, resolve them against a known page and content frame, and assert on the rectangles. The unit is made of pure
functions; the box kinds and lengths are plain values, so nothing is mocked or stubbed.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A rectangle that differs from the one the rules give, a negative
size, a picture that is not covered, contained, or stretched as asked, a picture that loses its proportions where it
should keep them, or a focus that does not share the free room is a failure.

#### Test Scenarios

- `BoxMath_Edges_ResolveAgainstThePage`: two edges per axis fix the box, and percentages are a part of the page along
  their own axis.
- `BoxMath_ContentReference_UsesTheFrame`: a box that refers to the content frame lies inside the frame, not the page.
- `BoxMath_MissingSize_IsAutoOrWhatIsLeft`: a missing height is the automatic height when given and the room that is
  left otherwise.
- `BoxMath_Anchor_PlacesTheBoxInwardFromThePoint`: an anchored box is centered on its axis and offsets move it inward
  from the anchor.
- `BoxMath_AnchorCenter_IsCentered`: a box anchored at the center is placed in the middle of the reference.
- `BoxMath_NegativeRemainder_ClampsToZero`: distances that leave no room, and negative sizes, give a size of zero on
  either axis, never a negative size.
- `BoxMath_NegativeOffsets_AreCountedAsZeroSoTheBoxStaysInside`: a negative distance from an edge and a negative offset
  from an anchor (corner or center) count as zero, so the box stays inside its page or frame.
- `BoxMath_EmLengths_UseTheFontSizeGiven`: 2 em and 3 em are 20 and 30 points at a font size of 10, 40 and 60 at 20,
  and 22 and 33 at the default of 11.
- `BoxMath_FitImage_Cover_FillsTheBoxKeepingProportions`: a wide and a tall picture in a square box fill it in both
  directions, centered, with their proportions kept.
- `BoxMath_FitImage_Contain_ShowsAllOfThePictureKeepingProportions`: the same pictures sit inside the box at the largest
  size that fits.
- `BoxMath_FitImage_Stretch_IsTheBox`: a stretched picture is the box whatever its proportions (and so is a picture of
  no size).
- `BoxMath_FitImage_CoverContainStretch`: cover scales up to fill and overflows evenly (centered), contain scales down
  and sits inside, and stretch is the box.
- `BoxMath_FitImage_CoverFocus`: the focus chooses which part of an overflowing picture stays visible (0 is the left
  edge, 0.5 the middle, and 1 the right edge), and a focus outside 0 to 1 counts as the nearer end.
- `BoxMath_MinAndMaxHeight_BoundTheHeightOfAnyBox` and `BoxMath_MinAndMaxHeight_BoundAnAnchoredBox`
  (`PrintMark-BoxMath-HeightLimits`): a fixed height of 300 with a greatest height of 120 is 120, a box that is fixed at
  its bottom 50 points above the foot of an 800 point page is raised to 80 and lowered to 200 and keeps its bottom at y
  750, a least height of 300 with a greatest of 200 is 200, and the percentages of an anchored box are of the height of
  the page (80 and 200 of 800).
- `BoxMath_FitHeight_TakesTheContentAtTheBottomEdgeAndStopsAtTheTop` (`PrintMark-BoxMath-HeightLimits`): with a top of
  200 and a bottom of 100, `FitHeight` gives 50 points at the bottom edge for content of 50, the space between the edges
  (500) for content of 5000, and without `FitHeight` the space between the edges for both.
- `BoxMath_AutoHeightLimit_IsTheContentFrameFromTheEdgeThatIsFixed`, `BoxMath_AutoHeightLimit_OutsideTheFrame_IsZero`,
  `BoxMath_AutoHeightLimit_MaxHeightReplacesTheFrameButNotTheEdges`, and
  `BoxMath_AutoHeightLimit_AnchoredBoxes_AreLimitedByTheFrame` (`PrintMark-BoxMath-AutoHeightLimit`): in a page of 800
  points with a frame from 50 to 750, a box with a top of 300 is limited to 450 (400 in the content), a box with a
  bottom of 66 to 684 (634 in the content), and one with no vertical edge to the frame; a top of 780 and a bottom of 790
  leave 0; a `max-height` of 720 replaces the 684, and with `FitHeight` it never exceeds the space between the
  edges (500) and may lower it (300); the anchored boxes give 650, 684, and 700.
