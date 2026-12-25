### TableLayouter

The TableLayouter unit decides how wide the columns of a table are. Its source file is `Layout/TableLayouter.cs`.

#### Purpose

Column widths are pure arithmetic: given the widths that each column needs at each rung of the break ladder and the
width that the table has, choose widths that fit. The unit is kept apart from the rows it feeds so that the arithmetic
can be verified on numbers alone, without fonts, cells, or pages. It knows nothing about text: the caller measures the
cells and passes the numbers in.

#### Data Model

- **`CellMeasure`** (`Column`, `Span`, `Min`, `Max`, `HintMin`, `NaturalMin`, `HyphenMin`, `GlyphMin`): a measured cell.
  `Column` is the zero-based index of its first column, `Span` the number of columns (at least 1), `Min` the narrowest
  width including padding when every word is whole (rung 1), `Max` the widest (the whole text on one line), and the four
  optional minimums the narrowest width when the pieces between author hints are the units (`HintMin`, rung 2), when
  long tokens break at their natural points (`NaturalMin`, rung 3), when all natural points of short tokens (`REQ-001`,
  `SYS_REQ-001`) and the hyphens before digits break too (`HyphenMin`, rung 4), and at one glyph per line (`GlyphMin`,
  rung 5, the floor). A minimum
  that is absent is the one before it.
- **`ColumnTiers`** (`Max`, `Whole`, `Hint`, `Natural`, `Hyphen`, `Glyph`): the widths of every column, in parallel
  arrays. In every column each of the five minimums is never above the one before it, and `Max` is never below `Whole`.
  A column's width at a rung is the widest that any of its cells needs at that rung, so a column follows the lowest rung
  that its words really need: a column of IDs has `Whole = Hint = Natural` and a lower `Hyphen`, a column of long test
  names a low `Natural`.
- **`TableFit`** (`Widths`, `Rung`, `Scale`): the outcome of `Fit`. `Rung` is 1 when every word fits whole (or the table
  is wide enough for the widest widths), 2 to 4 for the rung whose widths the table needs, `CharacterRung` (5) when some
  word has to be broken between characters, and `ScaledRung` (6) when even one character per line does not fit. `Scale`
  is 1 except at rung 6. `BreaksCharacters` is `Rung >= 5` and `NeedsScaling` is `Rung == 6`.
- The unit has no state. All members are pure functions of their arguments and are safe for concurrent use. Widths are
  in points. The result of a fit has one width per column; the widths add up to the width of the table, or to less when
  the content is narrower and the table is not full width.

#### Key Methods

##### TableLayouter.MeasureColumns(columns, cells, floor)

Starts every column at the floor (the padding of a cell) and lets the cells that occupy one column decide it: the
column is as wide as its widest cell, for the narrowest and for the widest width separately. A cell that spans several
columns is then considered: when the columns together are narrower than the cell needs, each column of the span is
widened by the same amount, which is the missing width divided by the span; when the columns are wide enough nothing
changes. Cells outside the columns are ignored and a span that runs past the last column is cut off. Finally the widest
width of every column is raised to its narrowest if it is below it. Precondition: `cells` is not null. Postcondition:
two arrays of the length `columns`. This is `MeasureColumnTiers` reduced to the whole and widest widths; the signatory
tables use it.

##### TableLayouter.MeasureColumnTiers(columns, cells, floor)

The same with all five minimums: each is decided like the narrowest width by the matching minimum of the cells (a cell's
rungs are first cut so that each is never above the one before, and a missing one counts as the one before), a spanning
cell widens each rung separately, and finally in every column each rung is cut to the rung before it. Result: a
`ColumnTiers`.

##### TableLayouter.Fit(tiers, relative, width, fullWidth)

Chooses the widths in the first case that applies, going down the break ladder only as far as the table needs:

1. **Relative widths given** (one positive value per column): every column gets its share of the width, scaled when the
   values do not add up to the whole. A column that would be narrower than its whole words (rung 1) is lifted to that
   width, and the room comes from the columns that have more than they need, each giving in proportion to how much more
   it has (`LiftNarrowColumns`). When that works the widths are returned at rung 1: an explicit ratio wins, but never
   below a column's minimum while the table has room. When the missing width is more than the spare width, the ratio
   cannot give every column its whole words; if the hyphen rung fits (no word has to break between characters) the ratio
   is **dropped for the table** (`RatioYields`) and the fit continues with cases 2 to 5 as if no relative widths had
   been given, so the ratio never breaks more words than the content layout would, and a table of generated identifiers
   does not grow where the ratio does not fit its content; otherwise the ratio keeps deciding and is lifted rung by
   rung. With no relative widths (the source gave none, or the parser found that the dashes of the separator carry no
   ratio) the content decides, in cases 2 to 5, like an automatic table of CSS: a column is at least as wide as its
   longest unbreakable token and at most as wide as its text on one line.
2. **Everything fits at the widest widths**: every column gets its widest width, rung 1. A full-width table scales them
   all by the same factor to fill the width; when no column has any widest width (all zero) a full-width table gives
   every column the same share of the width.
3. **The whole widths fit** (their sum is less than the width): every column gets its whole width and the rest of the
   width is shared in proportion to how much wider each column would like to be (`Share`), rung 1. A table exactly as
   wide as the whole widths (within the tolerance of 0.01 point) gets exactly those widths.
4. **The first rung k whose widths fit** (rungs 2 to 5, their sum is at most the width): every column gets a width
   between the widths of the rung before and of rung k so that the widths add up to the table (`Interpolate`): each
   column falls below its width at the rung before in proportion to the room between the two, so a column of short IDs,
   whose widths are equal at rungs 1 to 3, does not shrink before rung 4, and the columns of long tokens take the loss.
   The last step, down to one glyph per line (rung 5), is a *water fill* (`WaterFill`): every column gets a width
   between its floor and its whole width so that no column is wider than a common level unless its floor is, the widest
   columns being cut first, not in proportion to their widths. A column whose words fit is not cut because another
   column holds a word that is far wider than the page, and a short ID such as `REQ-001` keeps its whole width (it is
   not cut at its hyphen before a digit) while any room is left, so a word descends only as far as it needs.
5. **Not even the floors fit**: rung 6, with `Scale = width / sum(floors)` and the floors scaled by it (`Scaled`); they
   add up to the width of the table. The caller shrinks the text and the padding by the scale and fits again.
6. **Fewest lines** (`Fit`, after cases 1 to 5, when the result is not at the character rung (rung 5 or 6), the table
   has two or more columns and does not fit at the widest widths): the table wraps without breaking between characters,
   so the natural rungs 2 to 4 (never between characters; a rung whose widths are not below the whole widths is skipped)
   are tried as well, each as the whole widths replaced by that rung's narrow widths plus the shared rest (`Share`, the
   explicit ratio is not applied). When relative widths were given and their shares give some column less than its whole
   words (`RatioGivesLessThanWholeWords`; the ratio lifted that column to its whole words, or to the widest piece of a
   token of more than 70 characters, which counts only so wide), the content layout (`Fit` without relative widths) is
   tried first and replaces the ratio result when it is at least one line below it; a ratio that lifts a column and
   costs no line is kept, and so is every ratio that gives each column at least its whole words. Without that rule a
   generated matrix with the separator `| :- | -----------: | :-: | :-: | :-: |` (ratio 2:12:3:3:3) and identifiers of
   83 characters left the identifier column at 59 points and each identifier on eight lines; the content layout gives it
   about 255 points and three lines. The estimate of a layout is the lines of its tallest cell, the widest width of a
   column over its width at the most of all columns (`EstimatedLines`, at least 1, not rounded). Real lines are whole
   numbers, so an estimated saving of less than one line is a tie, and a tie keeps the whole words: a lower rung
   replaces the result only when its estimate is at least one line below the best so far (`lines <= best - 1`, within
   the tolerance of 0.001): with a 240-point ID column (80 at its hyphens) and a 600-point text column whole words leave
   the text 2.63 lines and the natural rung 1.93 (a saving of 0.70 line, a tie, the whole words stay), while with a
   1000-point text column the saving is more than a line and the natural rung is taken. A generated requirements table
   whose ID column would take 40 % of the page and leave the title a third of the lines more is laid out with the IDs
   broken after their hyphens; a table whose IDs cost no line keeps them whole.

A table without columns gets an empty result at rung 1. Postcondition: the widths add up to `width` in the cases that
wrap or scale, and no column is ever narrower than its floor except at rung 6.

##### TableLayouter.AllocateWidths(min, max, relative, width, fullWidth, out squeezed)

The allocation for the narrowest and widest widths alone, which the signer tables use. It is `Fit` with the narrowest
width as every rung, so `squeezed` is set when the narrowest widths do not fit (rung 6) and the columns are scaled down
to the table; a table that fits is laid out exactly as before.

#### Error Handling

Null arguments raise `ArgumentNullException`. Every other input (no columns, zero widths, a span past the last column,
a table narrower than its floors) gives a result; the only conditions the caller must handle are `BreaksCharacters` and
`NeedsScaling` of the fit, which the block layouter turns into warnings (`PM0027`, with two messages) and a scale of the
text.

#### Dependencies

None: the unit uses no other unit, subsystem, OTS item, or Shared Package; it depends only on the .NET base class
library.

#### Callers

`BlockLayouter`, for the columns of tables (`LayoutTable`, through `MeasureColumnTiers` and `Fit`) and of the signer
tables of the signatory blocks (`ColumnPositions`, through `MeasureColumns` and `AllocateWidths`).
