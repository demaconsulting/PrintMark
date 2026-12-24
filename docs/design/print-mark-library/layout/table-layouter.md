### TableLayouter

The TableLayouter unit decides how wide the columns of a table are. Its source file is `Layout/TableLayouter.cs`.

#### Purpose

Column widths are pure arithmetic: given the narrowest and widest width that each column needs and the width that the
table has, choose widths that fit. The unit is kept apart from the rows it feeds so that the arithmetic can be verified
on numbers alone, without fonts, cells, or pages. It knows nothing about text: the caller measures the cells and passes
the numbers in.

#### Data Model

- **`CellMeasure`** (`Column`, `Span`, `Min`, `Max`, `HardMin`, `SoftMin`): a measured cell. `Column` is the zero-based
  index of its first column, `Span` the number of columns (at least 1), `Min` the narrowest width including padding (the
  longest unbreakable word), `Max` the widest (the whole text on one line), `HardMin` (optional, `Min` when absent) the
  narrowest width when every token breaks at its natural points, and `SoftMin` (optional, `Min` when absent) the
  narrowest width when only the long tokens (more than 20 characters) break at their natural points and short tokens
  such as `REQ-001` stay whole.
- A column is described by two numbers, its narrowest and widest width, held in parallel arrays by the caller, and
  optionally a soft and a hard minimum (the hard minimum never above the soft one, the soft one never above the
  narrowest); the widest width is never below the narrowest. The
  unit has no state. All members are pure functions of their arguments and are safe for concurrent use.
- Widths are in points. The result of an allocation has one width per column; the widths add up to the width of the
  table, or to less when the content is narrower and the table is not full width.

#### Key Methods

##### TableLayouter.MeasureColumns(columns, cells, floor)

Starts every column at the floor (the padding of a cell) and lets the cells that occupy one column decide it: the
column is as wide as its widest cell, for the narrowest and for the widest width separately. A cell that spans several
columns is then considered: when the columns together are narrower than the cell needs, each column of the span is
widened by the same amount, which is the missing width divided by the span; when the columns are wide enough nothing
changes. Cells outside the columns are ignored and a span that runs past the last column is cut off. Finally the widest
width of every column is raised to its narrowest if it is below it. Precondition: `cells` is not null. Postcondition:
two arrays of the length `columns`.

##### TableLayouter.MeasureColumnsWithBreaks(columns, cells, floor)

The same as `MeasureColumns` with a third array, the hard minimum of each column: it starts at the floor, is decided by
the hard minimum of the cells of the column (`HardMin`, or `Min` for a cell without one), spreads a spanning cell's hard
minimum like the others, and is finally cut to the narrowest width of the column if it is above it. `MeasureColumns` is
this method without the third array; `MeasureColumnsWithBreaks` is `MeasureColumnTiers` without the soft minimum.

##### TableLayouter.MeasureColumnTiers(columns, cells, floor)

The same with both minimums: the soft minimum of each column is decided like the hard one by the `SoftMin` of its cells
(`Min` for a cell without one) and spreads a spanning cell like the others; each cell's hard minimum is first cut to its
own soft minimum, and the soft minimum of the column is finally cut to the narrowest width, the hard minimum to the soft
one. Result: the narrowest, widest, soft, and hard minimum of each column.

##### TableLayouter.AllocateWidths(min, max, relative, width, fullWidth, out squeezed, hardMin = null, softMin = null)

Chooses the widths in the first case that applies:

1. **Relative widths given** (one positive value per column): every column gets its share of the width, scaled when the
   values do not add up to the whole. A column that would be narrower than its narrowest width is lifted to it, and the
   room comes from the columns that have more than their narrowest width, each giving in proportion to how much more it
   has. When the missing width is more than the spare width, the narrowest widths are scaled down to the table and
   `squeezed` is set; when a soft minimum is given, the lifting is tried again with the soft minimums in place of the
   narrowest widths, then, when a hard minimum is given, with the hard minimums, and `squeezed` is set only when the
   last of them does not fit either.
2. **Everything fits at the widest widths**: every column gets its widest width. A full-width table scales them all by
   the same factor to fill the width.
3. **The narrowest widths do not fit** (by more than the tolerance), tried in three steps. (a) When a soft minimum is
   given and its sum fits, every column gets a width between its narrowest width and its soft minimum so that the widths
   add up to the table (`Interpolate`): each column falls below its narrowest width in proportion to the room between
   its two numbers, so a column whose soft minimum equals its narrowest width (only short tokens, such as a column of
   IDs) does not shrink, and the columns of long tokens take the loss. (b) Otherwise, when a hard minimum is given and
   its sum fits, with a soft minimum every column gets a width between its soft and its hard minimum (the same
   interpolation), and without one every column gets its hard minimum and the rest of the width is shared in proportion
   to how much wider each column would like to be than its hard minimum (the same sharing as in case 4, with the hard
   minimum as the base); `squeezed` is not set. (c) Otherwise the narrowest widths are scaled down to the width of the
   table, and `squeezed` is set when the scaling is more than a rounding tolerance of 0.01 point. A table that is
   exactly as wide as the narrowest widths (or as the soft minimums) gets exactly those widths.
4. **In between**: every column gets its narrowest width and the rest of the width is shared in proportion to how much
   wider each column would like to be, so that long text wraps and short columns keep their width.

Without a hard or a soft minimum (`null`, which the signer tables pass) the cases are those of the table without tokens,
so a table that fits with whole words is laid out exactly as before, and without a soft minimum the cases are those of
the two minimums.

A table without columns gets an empty result. Postcondition: the widths add up to `width` in the cases that wrap or
scale, and `squeezed` tells the caller that words have to be broken between characters.

#### Error Handling

Null arguments raise `ArgumentNullException`. Every other input (no columns, zero widths, a span past the last column,
a table narrower than its narrowest widths) gives a result; the only condition the caller must handle is the
`squeezed` flag, which the block layouter turns into a warning (`PM0027`).

#### Dependencies

None: the unit uses no other unit, subsystem, OTS item, or Shared Package; it depends only on the .NET base class
library.

#### Callers

`BlockLayouter`, for the columns of tables (`LayoutTable`) and of the signer tables of the signatory blocks
(`ColumnPositions`).
