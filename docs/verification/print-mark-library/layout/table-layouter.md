### TableLayouter Verification

This document describes the unit-level verification strategy for the `TableLayouter` unit.

#### Verification Approach

The unit is pure arithmetic and is verified by unit tests in `Layout/TableLayouterTests.cs` (the narrowest and widest
widths) and `Layout/TableLayouterTokenTests.cs` and `Layout/TableLayouterLadderTests.cs` (the break ladder) that call
`MeasureColumns`, `MeasureColumnTiers`, `Fit`, and `AllocateWidths` directly with numbers (`CellMeasure` values and
`ColumnTiers`) and assert on the numbers that come back: no fonts, cells, or pages are involved, and nothing is mocked.
The tests cover the cases of the allocation separately (content fits, redistribution, narrowest widths that do not fit,
relative widths, every rung of the ladder and its boundaries) and add one generated set of many table shapes that checks
the sum of the widths. The use of the unit by the block layouter is verified by the table tests of `BlockLayouter`.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A column narrower than its measured cells allow without being
reported as squeezed, widths that do not add up to the width of the table where they must, a spanning cell that distorts
columns that already have room, a column below its floor (one glyph per line) at any rung but the last, a rung that is
wider than the one before it, a column of short tokens that loses width before the columns of long tokens do, a column
that fits and is cut because another column is far wider than the page, a lower rung taken that saves no line, a scale
that does not make the floors fit, or an exception for any of the inputs listed is a failure.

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
- `TableLayouter_Fit_FullWidthWithZeroMaxima_FillsTheWidthInEqualShares` (`PrintMark-TableLayouter-FittingTables`): two
  columns without any widest width in a full-width table of 100 points get 50 and 50 at rung 1, and the same columns in
  a table that is not full width get 0 and 0.
- `TableLayouter_AllocateWidths_Redistributes_ByWantedExtra`: narrowest widths plus a share of the rest in proportion to
  the wanted extra.
- `TableLayouter_AllocateWidths_ManyShapes_SumToWidthWhenWrapping`: for many shapes of tables the widths add up to the
  width of the table when columns wrap.
- `TableLayouter_AllocateWidths_RelativeWidths_HonoredRenormalizedAndLifted`: relative widths are followed, scaled to
  the width, and a column below its narrowest width is lifted at the cost of the others.
- `TableLayouter_AllocateWidths_NarrowestDoNotFit_ScaledAndSqueezed`: narrowest widths that do not fit are scaled down
  and the squeeze is signaled (the legacy allocation, which the signer tables use, is `Fit` with the narrowest width as
  every rung).
- `TableLayouter_MeasureColumnTiers_Rungs_FollowTheCellsAndNeverExceedTheOneBefore`
  (`PrintMark-TableLayouter-BreakTokens`, `PrintMark-TableLayouter-Ladder`): the five widths of a column are its widest
  cell's at each rung (a cell without one counts with the rung before), a spanning cell widens each rung by the missing
  width shared evenly (75, 70, 45, and 30 points each for the whole, hint, natural, and hyphen rung of the example,
  nothing for the floor), each rung is never above the one before, a rung of a cell above the rung before it counts as
  that, and `MeasureColumns` returns the whole and widest widths.
- `TableLayouter_Fit_NaturalPointsFit_SharesTheWidthAtRungThreeAndNoCharacterBreaks`
  (`PrintMark-TableLayouter-BreakTokens`): columns of 300 and 100 points whose natural widths are 100 in a width of 300
  get 200 and 100 at rung 3 and break no character; the same columns without natural points go to rung 5, add up to
  300, and are not below their floors.
- `TableLayouter_Fit_WholeWordsFit_AreUnchangedByTheLowerRungs` (`PrintMark-TableLayouter-BreakTokensUnchanged`): a
  table that fits with whole words, or at its widest widths, gets the widths of the legacy allocation at rung 1.
- `TableLayouter_Fit_FloorsDoNotFit_IsScaledAndReportsTheScale` (`PrintMark-TableLayouter-GlyphFloorScale`,
  `PrintMark-TableLayouter-BreakTokensSqueezed`): floors of 200 and 200 in a table of 300 are rung 6 with the scale 0.75
  and the widths 150 and 150, and the legacy allocation squeezes the same table.
- `TableLayouter_Fit_RelativeWidths_LiftToTheLowestRungThatFits` (`PrintMark-TableLayouter-BreakTokens`,
  `PrintMark-TableLayouter-RatioYields`): relative widths of 0.5 and 0.5 in 400 points that cannot give both columns
  their whole words (300 and 300): when the natural widths fit (rung 3) the ratio is dropped and the content decides
  (200 and 200), and when words must be broken between characters (rung 5) the ratio keeps deciding and the columns are
  lifted to the floors; rung 6 when even the floors do not fit.
- `TableLayouter_Fit_RelativeWidths_FloorAtTheMinimumAndYieldToTheContent` (`PrintMark-TableLayouter-RelativeWidths`,
  `PrintMark-TableLayouter-RatioYields`): equal shares for an ID column (100 whole, 150 widest) and a name column (300
  whole) are lifted to 150 and 300 in 450 points and to 100 and 300 in 400 points (rung 1, the explicit ratio never
  below a column's minimum), and in 300 points, where the whole words (400) do not fit but the natural widths do, the
  ratio is dropped and the widths 100 and 200 at rung 3 equal those of the same columns without relative widths.
- `TableLayouter_Fit_Rungs_ShortTokenColumnsAreShrunkLast` (`PrintMark-TableLayouter-WholeTokenMinimum`,
  `PrintMark-TableLayouter-Ladder`): an ID column of 60 points with nothing to give and a column of long names (300
  points, natural width 100) in 300 points get 60 and 240: only the long-name column shrinks, and the widths add up to
  the table.
- `TableLayouter_Fit_RungBoundaries_FillTheTableExactly` (`PrintMark-TableLayouter-WholeTokenMinimum`): the same columns in
  a table exactly as wide as the whole widths (360) get 60 and 300 at rung 1, as wide as the natural widths (160) get 60
  and 100 at rung 3, between the natural and the hyphen widths (120) get 45 and 75 at rung 4, as wide as the hyphen widths
  (80) get 30 and 50, and none breaks characters.
- `TableLayouter_Fit_BelowTheHyphenRung_BreaksCharactersThenScales` (`PrintMark-TableLayouter-WholeTokenMinimum`,
  `PrintMark-TableLayouter-GlyphFloorScale`): a table of 60 points, narrower than the hyphen widths (80), is rung 5,
  breaks characters, and keeps every column between its floor and its hyphen width; a table exactly as wide as the
  floors (20) gets them; a narrower one (10) is rung 6 with the scale 0.5 and the floors scaled to 5 and 5; one column
  fits at the natural rung; no columns give no widths.
- `TableLayouter_Fit_WholeTokensFitOrNothingToGive_AreUnchangedOrWaterFilled`
  (`PrintMark-TableLayouter-WholeTokenMinimum`): a table that fits with whole tokens is the same as the legacy
  allocation, and a table of short tokens only, with nothing to give at the middle rungs, that does not fit gets 75 and
  75 at rung 5.
- `TableLayouter_Fit_RelativeWidths_LiftThroughTheCascade` (`PrintMark-TableLayouter-WholeTokenMinimum`,
  `PrintMark-TableLayouter-RatioYields`, `PrintMark-TableLayouter-GlyphFloorScale`): an ID column given 10 % of the
  table is lifted to its whole ID where the width allows (60 and 340 in 400 points, rung 1); where the whole words do
  not fit the ratio is dropped and the table takes the natural widths (60 and 240 in 300 points, rung 3), then the
  hyphen widths (100 points, rung 4), then the floors (60 points, rung 5), and is rung 6 with the scale 0.75 in 15
  points.
- `TableLayouter_Fit_CharacterRung_ShrinksTheWidestColumnFirst` (`PrintMark-TableLayouter-Ladder`): an ID column (whole
  width 100, hyphen width 54) and a hash column that holds a word far wider than the table, in 468 points, get 100 and
  368 (the ID column keeps its whole width while room is left), and in 100 points both are at one common level, never
  below their floors (the widest column is cut first; the cut is not in proportion to the widths).
- `TableLayouter_Fit_BreakingSavesNoLine_KeepsWholeWords` (`PrintMark-TableLayouter-FewestLines`): an ID column (whole
  200, hyphen width 80) and a text column (40 whole, 300 widest) in 468 points wrap once either way, so the whole words
  stay (rung 1, 200 for the ID column).
- `TableLayouter_Fit_BreakingSavesLessThanALine_IsATieAndKeepsWholeWords` (`PrintMark-TableLayouter-FewestLines`): an ID
  column (whole 240, hyphen width 80) and a text column (40 whole, 600 widest) in 468 points: whole words leave the
  text 2.63 lines and the natural rung 1.93, a saving of 0.70 line, which is a tie because real lines are whole, so the
  whole words stay (rung 1, 240 for the ID column).
- `TableLayouter_Fit_NaturalRungSavesLines_IsBalancedByTheFewestLines` (`PrintMark-TableLayouter-FewestLines`): an ID
  column (394 points widest, 342 whole, 102 natural) and a title column (1236 widest, 185 whole, 114 natural) with two
  narrow columns in 468 points get the natural rung with the title column wider than the 151 points of the
  interpolation (about five lines for the title, not eight), and no character break.
- `TableLayouter_Fit_RatioThatForcesBreaksBelowTheWholeWords_YieldsToTheContentWhenItSavesLines`
  (`PrintMark-TableLayouter-FewestLines`): the columns of the generic trace matrix (an identifier of 461 points widest
  and 59 points whole, three narrow numeric columns) with the ratio 2:12:3:3:3 in 468 points: the ratio lifts the
  identifier column only to 59 points (eight lines), so the content layout is taken, the identifier column has at least
  its whole width, the identifier needs at most three lines, and nothing breaks between characters.
- `TableLayouter_Fit_RatioLiftedToTheWholeWordsThatCostsNoLine_IsKept` (`PrintMark-TableLayouter-FewestLines`): the
  ratio 0.1:0.9 for an ID column of 100 points whole and widest and a text column of 300 widest in 380 points lifts the
  ID column from 38 to 100 points; the content layout would not save a line, so the ratio result (100 and 280, rung 1)
  is kept.
- `BlockLayouter_Layout_GeneratedMatrixWithRatioForcingTinyIdColumn_UsesContentWidths`
  (`PrintMark-TableLayouter-FewestLines`, in `TableLayoutTests.cs`): the generic repro (the separator
  `| :- | -----------: | :-: | :-: | :-: |`, three identifiers of 76 to 93 characters, rows over 72 characters, so the
  ratio is read) has every body row on one to three lines, the lines of each identifier join to the identifier, the
  identifier column is more than 30 % of the frame, the numeric columns are narrow, and nothing is reported as too
  narrow.
- `TableLayouter_Fit_BreakingSavesLines_TakesTheLowerRung` (`PrintMark-TableLayouter-FewestLines`): an ID column (whole
  240, hyphen width 80) and a text column of 1000 points widest in 468 points: whole words leave the text about four
  lines, the natural rung about three, so the table takes rung 3 (no character break), the ID column between 80 and
  239 points and the text column more than the 228 points that whole words leave it.
- `BlockLayouter_Layout_HintPieces_SetTheColumnMinimumBeforeNaturalPoints` (`PrintMark-TableLayouter-Ladder`, in
  `TableLayouterLadderTests.cs`): a table of four columns whose cells hold a token of three camelCase pieces with
  `<wbr>`, a zero-width space, or `&shy;` between them is reported as nothing and breaks every token at its hints (each
  piece is a whole piece, with the hyphen after it only for the soft hyphen), although the pieces have natural points of
  their own, and no segment holds a hint character.
- `BlockLayouter_Layout_CodeBlock_DoesNotInterpretHints` (`PrintMark-Layout-BreakHints`, in
  `TableLayouterLadderTests.cs`): a fenced code block with a zero-width space and a soft hyphen inside a word is one
  whole line with no fragment and no drawn hyphen, and nothing is reported: code does not interpret hints.
