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
