### TableLayouter Verification

This document describes the unit-level verification strategy for the `TableLayouter` unit.

#### Verification Approach

The unit is pure arithmetic and is verified by unit tests in `Layout/TableLayouterTests.cs` that call `MeasureColumns`
and `AllocateWidths` directly with numbers (`CellMeasure` values and arrays of widths) and assert on the numbers that
come back: no fonts, cells, or pages are involved, and nothing is mocked. The tests cover the cases of the allocation
separately (content fits, redistribution, narrowest widths that do not fit, relative widths) and add one generated set
of many table shapes that checks the sum of the widths. The use of the unit by the block layouter is verified by the
table tests of `BlockLayouter`.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A column narrower than its measured cells allow without being
reported as squeezed, widths that do not add up to the width of the table where they must, a spanning cell that distorts
columns that already have room, or an exception for any of the inputs listed is a failure.

#### Test Scenarios

- `TableLayouter_MeasureColumns_SingleCells_WidestCellDecides`: the widest cell of a column decides its narrowest and
  widest width.
- `TableLayouter_MeasureColumns_SpanningCell_SpreadsExcessEvenly`: a spanning cell widens its columns evenly by what
  they lack.
- `TableLayouter_MeasureColumns_SpanningCellThatFits_ChangesNothing`: a spanning cell that fits changes nothing.
- `TableLayouter_MeasureColumns_SpanBeyondLastColumnOrCellOutsideTable_UsesExistingColumnsOnly`: a span that reaches
  past the last column counts for the existing column only, and cells that start outside the table change nothing.
- `TableLayouter_NullArguments_ThrowArgumentNullException`: missing cells and missing narrowest or widest widths are
  rejected.
- `TableLayouter_AllocateWidths_ContentFits_NaturalOrStretched`: columns get their widest width, or are stretched in
  proportion for a full-width table.
- `TableLayouter_AllocateWidths_NoColumns_Empty`: a table without columns gets no widths.
- `TableLayouter_AllocateWidths_Redistributes_ByWantedExtra`: narrowest widths plus a share of the rest in proportion to
  the wanted extra.
- `TableLayouter_AllocateWidths_ManyShapes_SumToWidthWhenWrapping`: for many shapes of tables the widths add up to the
  width of the table when columns wrap.
- `TableLayouter_AllocateWidths_RelativeWidths_HonoredRenormalizedAndLifted`: relative widths are followed, scaled to
  the width, and a column below its narrowest width is lifted at the cost of the others.
- `TableLayouter_AllocateWidths_NarrowestDoNotFit_ScaledAndSqueezed`: narrowest widths that do not fit are scaled down
  and the squeeze is signaled.
- `TableLayouter_MeasureColumnsWithBreaks_HardMinimum_FollowsTheCellsAndNeverExceedsTheNarrowest`
  (`PrintMark-TableLayouter-BreakTokens`): the hard minimum of a
  column is its widest cell's (a cell without one counts with its narrowest width), a spanning cell widens it by the
  missing width shared evenly, a value above the narrowest width is cut to it, and the other two arrays are those of
  `MeasureColumns`.
- `TableLayouter_AllocateWidths_HardMinimumFits_SharesTheWidthAndIsNotSqueezed`,
  `TableLayouter_AllocateWidths_WholeWordsFit_AreUnchangedByTheHardMinimum`,
  `TableLayouter_AllocateWidths_HardMinimumDoesNotFit_IsSqueezed`, and
  `TableLayouter_AllocateWidths_RelativeWidths_LiftToTheHardMinimumBeforeSqueezing`
  (`PrintMark-TableLayouter-BreakTokens`): columns of 300 and 100
  points with hard minimums of 100 in a width of 300 get 200 and 100 and are not squeezed (without the hard minimum they
  are scaled to 225 and 75 and squeezed); tables that fit with whole words, or at their widest widths, are the same with
  and without the hard minimum; hard minimums that do not fit are scaled down and squeezed; relative widths of 0.5 and
  0.5 in 400 points are lifted to hard minimums of 100 without a squeeze and squeezed when the hard minimums are 250
  each.
- `TableLayouter_MeasureColumnTiers_SoftAndHardMinimum_FollowTheCellsAndAreOrdered`
  (`PrintMark-TableLayouter-WholeTokenMinimum`): the soft and the hard minimum of a column are decided by its cells (a
  cell without them counts with its narrowest width), a spanning cell widens each by the missing width shared evenly
  (150, 120, and 70 points for the narrowest, soft, and hard minimum of the example), the hard is never above the soft
  and the soft never above the narrowest, a cell that gives no soft minimum leaves the result of
  `MeasureColumnsWithBreaks` unchanged, and a cell whose hard minimum is above its own narrowest width counts with that.
- `TableLayouter_AllocateWidths_Tiers_ShortTokenColumnsAreShrunkLast` (`PrintMark-TableLayouter-WholeTokenMinimum`): an
  ID column of 60 points with nothing to give and a column of long names (300 points, soft minimum 100) in 300 points
  get 60 and 240: only the long-name column shrinks, and the widths add up to the table.
- `TableLayouter_AllocateWidths_TierBoundaries_FillTheTableExactly` (`PrintMark-TableLayouter-WholeTokenMinimum`): the
  same columns in a table exactly as wide as the narrowest widths (360) get 60 and 300, as wide as the soft
  minimums (160) get 60 and 100, between the soft and the hard minimums (120) get 45 and 75, as wide as the hard
  minimums (80) get 30 and 50, and none is reported as squeezed.
- `TableLayouter_AllocateWidths_Tiers_OverflowSqueezesAndReports` (`PrintMark-TableLayouter-WholeTokenMinimum`): a table
  of 60 points, narrower than the hard minimums (80), gets the narrowest widths scaled down (10 and 50) and is reported
  as squeezed; one column that fits at the soft minimum gets the width between its narrowest width and its soft minimum;
  no column gives no widths.
- `TableLayouter_AllocateWidths_Tiers_WholeTokensFitOrNothingToGive_AreUnchanged`
  (`PrintMark-TableLayouter-WholeTokenMinimum`): a table that fits with whole tokens is the same with and without the
  soft minimum, and a table of short tokens only (soft minimum equal to the narrowest width) that does not fit gets the
  same widths as the table without a soft minimum, 75 and 75.
- `TableLayouter_AllocateWidths_Tiers_RelativeWidthsLiftThroughTheCascade`
  (`PrintMark-TableLayouter-WholeTokenMinimum`): an ID column given 10 % of the table is lifted to its whole ID where
  the width allows (60 and 340 in 400 points), then to the soft minimums (60 and 240 in 300 points), then to the hard
  minimums (100 points), and is reported as squeezed only in 60 points.
