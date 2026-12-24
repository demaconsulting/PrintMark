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
