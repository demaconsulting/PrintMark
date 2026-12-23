### TableLayouter

The TableLayouter unit decides how wide the columns of a table are. Its source file is `Layout/TableLayouter.cs`.

#### Purpose

Column widths are pure arithmetic: given the narrowest and widest width that each column needs and the width that the
table has, choose widths that fit. The unit is kept apart from the rows it feeds so that the arithmetic can be verified
on numbers alone, without fonts, cells, or pages. It knows nothing about text: the caller measures the cells and passes
the numbers in.

#### Data Model

- **`CellMeasure`** (`Column`, `Span`, `Min`, `Max`, `HardMin`): a measured cell. `Column` is the zero-based index of
  its first column, `Span` the number of columns (at least 1), `Min` the narrowest width including padding (the longest
  unbreakable word), `Max` the widest (the whole text on one line), and `HardMin` (optional, `Min` when absent) the
  narrowest width when long tokens break at their natural points.
- A column is described by two numbers, its narrowest and widest width, held in parallel arrays by the caller, and
  optionally a third, its hard minimum (never above the narrowest); the widest width is never below the narrowest. The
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
this method without the third array.

##### TableLayouter.AllocateWidths(min, max, relative, width, fullWidth, out squeezed, hardMin = null)

Chooses the widths in the first case that applies:

1. **Relative widths given** (one positive value per column): every column gets its share of the width, scaled when the
   values do not add up to the whole. A column that would be narrower than its narrowest width is lifted to it, and the
   room comes from the columns that have more than their narrowest width, each giving in proportion to how much more it
   has. When the missing width is more than the spare width, the narrowest widths are scaled down to the table and
   `squeezed` is set; when a hard minimum is given, the lifting is first tried again with the hard minimums in place of
   the narrowest widths, and `squeezed` is set only when those do not fit either.
2. **Everything fits at the widest widths**: every column gets its widest width. A full-width table scales them all by
   the same factor to fill the width.
3. **The narrowest widths do not fit** (by more than the tolerance): when a hard minimum is given and its sum fits,
   every column gets its hard minimum and the rest of the width is shared in proportion to how much wider each column
   would like to be than its hard minimum (the same sharing as in case 4, with the hard minimum as the base), and
   `squeezed` is not set; otherwise the narrowest widths are scaled down to the width of the table, and `squeezed` is
   set when the scaling is more than a rounding tolerance of 0.01 point.
4. **In between**: every column gets its narrowest width and the rest of the width is shared in proportion to how much
   wider each column would like to be, so that long text wraps and short columns keep their width.

Without a hard minimum (`null`, which the signer tables pass) the cases are those of the table without tokens, so a
table that fits with whole words is laid out exactly as before.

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
