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
