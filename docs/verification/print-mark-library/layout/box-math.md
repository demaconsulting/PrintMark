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
- `BoxMath_NegativeRemainder_ClampsToZero`: distances that leave no room give a size of zero, never a negative size.
- `BoxMath_FitImage_CoverContainStretch`: cover scales up to fill and overflows evenly (centered), contain scales down
  and sits inside, and stretch is the box.
- `BoxMath_FitImage_CoverFocus`: the focus chooses which part of an overflowing picture stays visible (0 is the left
  edge, 0.5 the middle, and 1 the right edge).
