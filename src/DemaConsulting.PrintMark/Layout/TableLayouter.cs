namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Decides how wide the columns of a table are: the pure arithmetic of table layout, kept apart from the rows it
///     feeds so that it can be verified on numbers alone.
/// </summary>
/// <remarks>
///     <para>
///         Every column has a widest width (its longest cell on a single line, plus padding) and five narrower widths, one
///         for each rung of the break ladder (see <see cref="ColumnTiers"/>): the width at which every word stays whole, the
///         width at which the author's break hints are used, the width at which long tokens break at their natural points,
///         the width at which all natural points of short tokens and the hyphens before digits also break, and the floor,
///         one character per line. A table that
///         fits at the widest widths uses them. Otherwise the table takes the first rung whose narrow widths fit and shares
///         the width between the widths of the rung before and the rung itself, so each column gives up width only in
///         proportion to what it can give at that rung: a column of short IDs gives last, and a column of long test names
///         gives first. The one exception is the last step, down to one character per line
///         (rung 5): it takes the room from the widest columns first, not in proportion, starting from the whole words, so
///         that a column whose words fit is not cut because another column holds a word far wider than the page. When
///         the table fits at the whole words but wraps, a lower rung that saves a line in its tallest cell is taken (a tie
///         keeps the words whole). When even the floors
///         do not fit, the result says that the text of the table has to be scaled down.
///     </para>
///     <para>
///         All members are pure functions of their arguments and safe for concurrent use.
///     </para>
/// </remarks>
internal static class TableLayouter
{
    /// <summary>
    ///     The rung of <see cref="TableFit"/> at which the columns break between characters (the fifth rung of the break
    ///     ladder).
    /// </summary>
    internal const int CharacterRung = 5;

    /// <summary>
    ///     The rung of <see cref="TableFit"/> at which even one character per line does not fit and the text is scaled down.
    /// </summary>
    internal const int ScaledRung = 6;

    /// <summary>
    ///     A measured cell: where it starts, how many columns it spans, and how narrow and how wide it can be.
    /// </summary>
    /// <param name="Column">The zero-based index of the first column of the cell.</param>
    /// <param name="Span">The number of columns of the cell, at least 1.</param>
    /// <param name="Min">The narrowest width of the cell including padding when every word stays whole.</param>
    /// <param name="Max">The widest width of the cell including padding.</param>
    /// <param name="HintMin">The narrowest width including padding when the pieces between break hints are the units, or <see langword="null"/> when it is the same as <paramref name="Min"/>.</param>
    /// <param name="NaturalMin">The narrowest width including padding when long tokens break at their natural points, or <see langword="null"/> when it is the same as <paramref name="HintMin"/>.</param>
    /// <param name="HyphenMin">The narrowest width including padding when the natural points of short tokens and the hyphens before digits break too, or <see langword="null"/> when it is the same as <paramref name="NaturalMin"/>.</param>
    /// <param name="GlyphMin">The narrowest width including padding when the text breaks between characters (one glyph per line), or <see langword="null"/> when it is the same as <paramref name="HyphenMin"/>.</param>
    internal readonly record struct CellMeasure(
        int Column,
        int Span,
        double Min,
        double Max,
        double? HintMin = null,
        double? NaturalMin = null,
        double? HyphenMin = null,
        double? GlyphMin = null);

    /// <summary>
    ///     The widths of every column of a table at each rung of the break ladder, in points including padding.
    /// </summary>
    /// <remarks>
    ///     In every column each width is never above the one before it: <see cref="Whole"/>, <see cref="Hint"/>,
    ///     <see cref="Natural"/>, <see cref="Hyphen"/>, <see cref="Glyph"/>; and <see cref="Max"/> is never below
    ///     <see cref="Whole"/>. A column's width at a rung is the widest that any of its cells needs at that rung, so a
    ///     column follows the lowest rung that its words really need.
    /// </remarks>
    /// <param name="Max">The widest width of each column.</param>
    /// <param name="Whole">The narrowest width of each column when every word stays whole (rung 1).</param>
    /// <param name="Hint">The narrowest width of each column when the pieces between break hints are the units (rung 2).</param>
    /// <param name="Natural">The narrowest width of each column when long tokens break at their natural points (rung 3).</param>
    /// <param name="Hyphen">The narrowest width of each column when the natural points of short tokens and the hyphens before digits break too (rung 4).</param>
    /// <param name="Glyph">The narrowest width of each column at one glyph per line, the floor (rung 5).</param>
    internal sealed record ColumnTiers(double[] Max, double[] Whole, double[] Hint, double[] Natural, double[] Hyphen, double[] Glyph)
    {
        /// <summary>
        ///     Gets the five minimums in the order of the rungs.
        /// </summary>
        internal IReadOnlyList<double[]> Minimums => [Whole, Hint, Natural, Hyphen, Glyph];
    }

    /// <summary>
    ///     The outcome of fitting the columns of a table into its width.
    /// </summary>
    /// <param name="Widths">The width of each column; they add up to the table width, or to less when the content is narrower and the table is not full width.</param>
    /// <param name="Rung">
    ///     The rung of the break ladder that the table needs: 1 when every word fits whole (or the table is wide enough for the
    ///     widest widths), 2 for break hints, 3 for natural points, 4 for the natural points of short tokens, 5 when words have to be
    ///     broken between characters, and 6 when even one character per line does not fit.
    /// </param>
    /// <param name="Scale">The factor by which the text (and the padding) must shrink for the floors to fit; 1 unless <paramref name="Rung"/> is 6.</param>
    internal readonly record struct TableFit(double[] Widths, int Rung, double Scale)
    {
        /// <summary>
        ///     Gets a value indicating whether some word is broken between characters (rung 5 or 6): a column is narrower
        ///     than the widest stretch that the rungs before leave in it.
        /// </summary>
        public bool BreaksCharacters => Rung >= CharacterRung;

        /// <summary>
        ///     Gets a value indicating whether the text has to be scaled down because even one character per line does not fit.
        /// </summary>
        public bool NeedsScaling => Rung >= ScaledRung;
    }

    /// <summary>
    ///     The index in <see cref="ColumnTiers.Minimums"/> of the hyphen rung (rung 4), the last rung before words break
    ///     between characters.
    /// </summary>
    private const int HyphenRungIndex = 3;

    /// <summary>
    ///     Tolerance in points below which a width difference is not worth reporting.
    /// </summary>
    private const double Tolerance = 0.01;

    /// <summary>
    ///     Computes the narrowest and widest width of every column from the cells (the narrowest width is the one at which
    ///     every word stays whole).
    /// </summary>
    /// <remarks>
    ///     Cells of one column decide it; a cell that spans several columns only widens them (evenly) when the columns
    ///     together are narrower than the cell needs.
    /// </remarks>
    /// <param name="columns">The number of columns.</param>
    /// <param name="cells">The measured cells of all rows.</param>
    /// <param name="floor">The smallest width of any column (the padding of a cell).</param>
    /// <returns>The narrowest and widest width of each column.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="cells"/> is null.</exception>
    public static (double[] Min, double[] Max) MeasureColumns(int columns, IEnumerable<CellMeasure> cells, double floor)
    {
        var tiers = MeasureColumnTiers(columns, cells, floor);
        return (tiers.Whole, tiers.Max);
    }

    /// <summary>
    ///     Computes the widest width of every column from the cells, and its narrow width at each of the five rungs of the
    ///     break ladder.
    /// </summary>
    /// <remarks>
    ///     Cells of one column decide it; a cell that spans several columns only widens them (evenly) by what they lack, at
    ///     every rung. In every column each rung is never wider than the one before.
    /// </remarks>
    /// <param name="columns">The number of columns.</param>
    /// <param name="cells">The measured cells of all rows.</param>
    /// <param name="floor">The smallest width of any column (the padding of a cell).</param>
    /// <returns>The widths of each column.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="cells"/> is null.</exception>
    public static ColumnTiers MeasureColumnTiers(int columns, IEnumerable<CellMeasure> cells, double floor)
    {
        ArgumentNullException.ThrowIfNull(cells);

        var max = new double[columns];
        var minimums = new double[5][];
        for (var k = 0; k < minimums.Length; k++)
        {
            minimums[k] = new double[columns];
            Array.Fill(minimums[k], floor);
        }

        Array.Fill(max, floor);
        var list = cells.Where(cell => cell.Column >= 0 && cell.Column < columns).ToList();

        // Cells of one column first, because they alone decide it
        foreach (var cell in list.Where(cell => cell.Span <= 1))
        {
            max[cell.Column] = Math.Max(max[cell.Column], cell.Max);
            var cellTiers = CellTiers(cell);
            for (var k = 0; k < minimums.Length; k++)
            {
                minimums[k][cell.Column] = Math.Max(minimums[k][cell.Column], cellTiers[k]);
            }
        }

        // A spanning cell widens its columns evenly by what they lack
        foreach (var cell in list.Where(cell => cell.Span > 1))
        {
            var last = Math.Min(cell.Column + cell.Span, columns);
            var span = last - cell.Column;
            Spread(max, cell.Column, span, cell.Max);
            var cellTiers = CellTiers(cell);
            for (var k = 0; k < minimums.Length; k++)
            {
                Spread(minimums[k], cell.Column, span, cellTiers[k]);
            }
        }

        // The widest width is never below the narrowest, and every rung is never above the one before it
        for (var i = 0; i < columns; i++)
        {
            max[i] = Math.Max(max[i], minimums[0][i]);
            for (var k = 1; k < minimums.Length; k++)
            {
                minimums[k][i] = Math.Min(minimums[k][i], minimums[k - 1][i]);
            }
        }

        return new ColumnTiers(max, minimums[0], minimums[1], minimums[2], minimums[3], minimums[4]);
    }

    /// <summary>
    ///     Gets the five narrow widths of a cell, each never above the one before it and a missing one taken from the one
    ///     before.
    /// </summary>
    private static double[] CellTiers(CellMeasure cell)
    {
        var whole = cell.Min;
        var hint = Math.Min(cell.HintMin ?? whole, whole);
        var natural = Math.Min(cell.NaturalMin ?? hint, hint);
        var hyphen = Math.Min(cell.HyphenMin ?? natural, natural);
        var glyph = Math.Min(cell.GlyphMin ?? hyphen, hyphen);
        return [whole, hint, natural, hyphen, glyph];
    }

    /// <summary>
    ///     Fits the columns of a table into its width, going down the break ladder only as far as the table needs.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A table that fits at the widest widths keeps them (a full-width table grows them in proportion). Otherwise
    ///         the table takes the first rung whose narrow widths add up to no more than the width, and shares the width
    ///         between the narrow widths of the rung before (what a column would like) and the narrow widths of that rung
    ///         (what it needs), so each column gives up width only in proportion to what it can give at that rung. The last
    ///         step, to one glyph per line, belongs to breaking between characters: it shrinks the widest columns first
    ///         from their whole words (see <c>WaterFill</c>), so a column whose words fit is not cut because another column
    ///         holds a word far wider than the page, and a short identifier stays whole while any room is left; no column
    ///         is ever narrower than its floor. When even the
    ///         floors do not fit, the result has the rung 6, a scale that makes them fit, and the floors scaled by it.
    ///     </para>
    ///     <para>
    ///         When the source gave relative widths they are honored: a column that is too narrow for the words of the table
    ///         takes what it needs from the columns that have more (rung 1 is never broken while the ratio can give every
    ///         column its whole words). A ratio is a request, not a promise: when even that lifting cannot give every column
    ///         its whole words and the content needs no break between characters (rung 4 fits), the ratio is dropped for
    ///         this table and the content decides (the layout above), so a table with ratios that its words cannot honor is
    ///         not broken up more than the same table without them. When words must be broken between characters anyway,
    ///         the ratio keeps deciding: a column is lifted rung by rung, as before.
    ///     </para>
    ///     <para>
    ///         Whole words are kept for their own sake only while that costs a line: when the table wraps without breaking
    ///         between characters (the ladder chose a rung up to the hyphen rung), the layout is also tried at the natural
    ///         rungs (hints, natural points, hyphens; never between characters) and takes the rung with the fewest lines in
    ///         its tallest cell, estimated as the widest width of a column over its width. A lower rung must save at least
    ///         one line; otherwise the choice stays, so a table whose identifiers cost the other columns no line keeps them
    ///         whole. When the shares of a ratio give some column less than its whole words (the ratio lifts it to them, or
    ///         to a piece of a very long token), the content layout is tried too and wins when it saves a line; a ratio
    ///         that costs no line is kept.
    ///     </para>
    /// </remarks>
    /// <param name="tiers">The widths of the columns at the rungs.</param>
    /// <param name="relative">
    ///     The width of each column as a fraction of the table when the source gave them, or <see langword="null"/>
    ///     to size the columns by their content.
    /// </param>
    /// <param name="width">The width available to the table.</param>
    /// <param name="fullWidth">Whether the table fills <paramref name="width"/> even when its content needs less.</param>
    /// <returns>The widths, the rung, and the scale.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static TableFit Fit(ColumnTiers tiers, IReadOnlyList<double?>? relative, double width, bool fullWidth)
    {
        ArgumentNullException.ThrowIfNull(tiers);

        var fit = FitByLadder(tiers, relative, width, fullWidth);
        if (fit.Rung > HyphenRungIndex + 1 || tiers.Whole.Length < 2 || tiers.Max.Sum() <= width + Tolerance)
        {
            return fit;
        }

        // The table wraps without breaking between characters. When the author's ratio gave a column less than its whole
        // words (they are lifted to them, or to a piece of them), the content layout is tried as well: it wins when it saves
        // a line, and a ratio that costs no line is kept
        var best = fit;
        var bestLines = EstimatedLines(tiers.Max, fit.Widths);
        if (relative is not null && RatioGivesLessThanWholeWords(relative, tiers.Whole, width))
        {
            var content = Fit(tiers, null, width, fullWidth);
            var contentLines = EstimatedLines(tiers.Max, content.Widths);
            if (content.Rung <= HyphenRungIndex + 1 && contentLines <= bestLines - 1 + Tolerance)
            {
                return content;
            }
        }

        // A lower rung that saves a line is taken (a tie keeps the whole words, or the rung that the ladder chose)
        for (var k = 1; k <= HyphenRungIndex; k++)
        {
            if (tiers.Minimums[k].Sum() > width + Tolerance || tiers.Minimums[k].Sum() >= tiers.Whole.Sum() - Tolerance)
            {
                // Does not fit, or no column gives up anything at this rung: nothing to try
                continue;
            }

            var widths = Share(tiers.Minimums[k], tiers.Max, width);
            var lines = EstimatedLines(tiers.Max, widths);
            if (lines <= bestLines - 1 + Tolerance)
            {
                best = new TableFit(widths, k + 1, 1);
                bestLines = lines;
            }
        }

        return best;
    }

    /// <summary>
    ///     Determines whether the shares of a ratio give some column less than the width of its whole words.
    /// </summary>
    /// <param name="relative">The relative widths.</param>
    /// <param name="whole">The width of every column when every word is whole.</param>
    /// <param name="width">The width available to the table.</param>
    /// <returns><see langword="true"/> when a column's share is below its whole width.</returns>
    private static bool RatioGivesLessThanWholeWords(IReadOnlyList<double?> relative, IReadOnlyList<double> whole, double width)
    {
        if (relative.Count != whole.Count || relative.Any(value => value is not > 0))
        {
            return false;
        }

        var total = relative.Sum(value => value!.Value);
        return Enumerable.Range(0, whole.Count).Any(i => (width * relative[i]!.Value / total) < whole[i] - Tolerance);
    }

    /// <summary>
    ///     Estimates the lines of the tallest cell of a table: the widest width of a column over its width, at the most of
    ///     all columns (at least one line).
    /// </summary>
    /// <param name="max">The widest width of each column.</param>
    /// <param name="widths">The width of each column.</param>
    /// <returns>The estimated number of lines.</returns>
    private static double EstimatedLines(IReadOnlyList<double> max, IReadOnlyList<double> widths)
    {
        var lines = 1.0;
        for (var i = 0; i < widths.Count; i++)
        {
            lines = Math.Max(lines, max[i] / Math.Max(widths[i], 1));
        }

        return lines;
    }

    /// <summary>
    ///     Fits the columns by the break ladder alone (see <see cref="Fit"/>).
    /// </summary>
    /// <param name="tiers">The widths of the columns at the rungs.</param>
    /// <param name="relative">The relative widths, or <see langword="null"/>.</param>
    /// <param name="width">The width available to the table.</param>
    /// <param name="fullWidth">Whether the table fills <paramref name="width"/>.</param>
    /// <returns>The widths, the rung, and the scale.</returns>
    private static TableFit FitByLadder(ColumnTiers tiers, IReadOnlyList<double?>? relative, double width, bool fullWidth)
    {

        var count = tiers.Whole.Length;
        if (count == 0)
        {
            return new TableFit([], 1, 1);
        }

        var minimums = tiers.Minimums;

        // The source gave the widths: honor them (renormalized when they do not add up to the whole); a column that would
        // be too narrow for its whole words takes what it needs from the columns that have more than they need, and when
        // that is not enough and no word has to break between characters, the ratio is dropped and the content decides
        if (relative is not null && relative.Count == count && relative.All(value => value is > 0))
        {
            var total = relative.Sum(value => value!.Value);
            var first = LiftNarrowColumns(Relative(relative, total, width), minimums[0], out var wholeSqueezed);
            if (!wholeSqueezed)
            {
                return new TableFit(first, 1, 1);
            }

            // A ratio is a request, not a promise: when honoring it would break whole words (rung 1 does not fit in these
            // shares) and the content can do without breaking between characters (rung 4 fits), the ratio is dropped for
            // this table and its content decides. When words must be broken between characters anyway, the shares of the
            // author keep deciding and the rungs are tried with them, as before.
            if (minimums[HyphenRungIndex].Sum() > width + Tolerance)
            {
                for (var k = 1; k < minimums.Count; k++)
                {
                    var lifted = LiftNarrowColumns(Relative(relative, total, width), minimums[k], out var squeezed);
                    if (!squeezed)
                    {
                        return new TableFit(lifted, k + 1, 1);
                    }
                }

                return Scaled(minimums[^1], width);
            }
        }

        var sumMax = tiers.Max.Sum();
        if (sumMax <= width + Tolerance)
        {
            // Everything fits unwrapped; a full-width table grows its columns in proportion (in equal shares when no column
            // has any width, so that it still fills the width)
            var scale = fullWidth && sumMax > 0 ? width / sumMax : 1;
            var widths = new double[count];
            for (var i = 0; i < count; i++)
            {
                widths[i] = tiers.Max[i] * scale;
            }

            if (fullWidth && sumMax <= 0)
            {
                Array.Fill(widths, width / count);
            }

            return new TableFit(widths, 1, 1);
        }

        // The first rung whose narrow widths fit
        for (var k = 0; k < minimums.Count; k++)
        {
            var sum = minimums[k].Sum();
            if (sum > width + Tolerance)
            {
                continue;
            }

            if (k == 0)
            {
                if (sum < width)
                {
                    // In between: every column gets its narrowest width and the rest goes to the columns that want more
                    return new TableFit(Share(minimums[0], tiers.Max, width), 1, 1);
                }

                // The words fit exactly (within the tolerance)
                var exact = new double[count];
                for (var i = 0; i < count; i++)
                {
                    exact[i] = minimums[0][i] * width / sum;
                }

                return new TableFit(exact, 1, 1);
            }

            return new TableFit(k == minimums.Count - 1 ? WaterFill(minimums[0], minimums[k], width) : Interpolate(minimums[k - 1], minimums[k], width), k + 1, 1);
        }

        return Scaled(minimums[^1], width);
    }

    /// <summary>
    ///     Gives every column a width between its floor and its upper width so that the widths add up to the table, taking the
    ///     room from the widest columns first: no column is wider than a common level unless its floor is, and a column that
    ///     is not above the level keeps its whole upper width.
    /// </summary>
    /// <remarks>
    ///     This is the step down to the floors (breaking between characters): a word descends only as far as it needs, so a
    ///     column whose words fit is not cut because another column holds a word that is far wider than the page, and a
    ///     short identifier keeps its whole width while any room is left (it is never cut at its hyphen before a digit then).
    /// </remarks>
    /// <param name="upper">The width each column has at most (its whole words).</param>
    /// <param name="floor">The width each column has at least (one glyph); their sum must not exceed <paramref name="width"/>.</param>
    /// <param name="width">The width of the table; it lies between the sums of <paramref name="floor"/> and <paramref name="upper"/>.</param>
    /// <returns>The widths, which add up to <paramref name="width"/> (to the sum of <paramref name="floor"/> when the table is narrower, and to that of <paramref name="upper"/> when it is wider).</returns>
    private static double[] WaterFill(IReadOnlyList<double> upper, IReadOnlyList<double> floor, double width)
    {
        var count = upper.Count;
        double SumAt(double level)
        {
            var sum = 0.0;
            for (var i = 0; i < count; i++)
            {
                sum += Math.Clamp(level, floor[i], Math.Max(upper[i], floor[i]));
            }

            return sum;
        }

        // The level is where the sum of the clamped widths reaches the table; the sum is piecewise linear in the level, so
        // look for the piece between two neighboring breakpoints and solve it exactly
        var points = floor.Concat(upper).Distinct().Order().ToArray();
        var level = points.Length > 0 ? points[^1] : 0;
        for (var j = 0; j + 1 < points.Length; j++)
        {
            var low = SumAt(points[j]);
            var high = SumAt(points[j + 1]);
            if (width <= high)
            {
                level = high > low ? points[j] + ((points[j + 1] - points[j]) * (width - low) / (high - low)) : points[j];
                break;
            }
        }

        var widths = new double[count];
        for (var i = 0; i < count; i++)
        {
            widths[i] = Math.Clamp(level, floor[i], Math.Max(upper[i], floor[i]));
        }

        return widths;
    }

    /// <summary>
    ///     Allocates the width of the table to its columns for the narrowest and widest widths alone (no break ladder): a
    ///     table that does not fit at the narrowest widths is squeezed.
    /// </summary>
    /// <param name="min">The narrowest width of each column.</param>
    /// <param name="max">The widest width of each column.</param>
    /// <param name="relative">
    ///     The width of each column as a fraction of the table when the source gave them, or <see langword="null"/>
    ///     to size the columns by their content.
    /// </param>
    /// <param name="width">The width available to the table.</param>
    /// <param name="fullWidth">Whether the table fills <paramref name="width"/> even when its content needs less.</param>
    /// <param name="squeezed">
    ///     Receives <see langword="true"/> when a column is narrower than its narrowest width, so that words have to be broken.
    /// </param>
    /// <returns>The width of each column; they add up to <paramref name="width"/>, or to less when the content is narrower and the table is not full width.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static double[] AllocateWidths(
        IReadOnlyList<double> min,
        IReadOnlyList<double> max,
        IReadOnlyList<double?>? relative,
        double width,
        bool fullWidth,
        out bool squeezed)
    {
        ArgumentNullException.ThrowIfNull(min);
        ArgumentNullException.ThrowIfNull(max);

        // The same arithmetic as Fit with a single rung: the floor is the narrowest width
        var narrow = min.ToArray();
        var fit = Fit(new ColumnTiers(max.ToArray(), narrow, narrow, narrow, narrow, narrow), relative, width, fullWidth);
        squeezed = fit.NeedsScaling;
        return fit.Widths;
    }

    /// <summary>
    ///     Makes the result for a table whose floors do not fit: the floors scaled down to the table width.
    /// </summary>
    /// <param name="floors">The narrowest width of each column.</param>
    /// <param name="width">The width of the table.</param>
    /// <returns>The scaled floors, the rung 6, and the scale.</returns>
    private static TableFit Scaled(IReadOnlyList<double> floors, double width)
    {
        var sum = floors.Sum();
        var scale = sum > 0 ? Math.Max(width, 0) / sum : 1;
        var widths = new double[floors.Count];
        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = floors[i] * scale;
        }

        return new TableFit(widths, ScaledRung, scale);
    }

    /// <summary>
    ///     Gives every column a width between a lower and an upper width so that the widths add up to the table: each
    ///     column falls below its upper width in proportion to how much room it has between the two.
    /// </summary>
    /// <param name="upper">The width each column has when the table is wide enough.</param>
    /// <param name="lower">The width each column has at least; their sum must not exceed <paramref name="width"/>.</param>
    /// <param name="width">The width of the table; it lies between the sums of <paramref name="lower"/> and <paramref name="upper"/>.</param>
    /// <returns>The widths, which add up to <paramref name="width"/> (to the sum of <paramref name="lower"/> when the table is narrower, and to that of <paramref name="upper"/> when it is wider).</returns>
    private static double[] Interpolate(IReadOnlyList<double> upper, IReadOnlyList<double> lower, double width)
    {
        var widths = new double[upper.Count];
        var sumLower = lower.Sum();
        var room = upper.Sum() - sumLower;
        var share = room > 0 ? Math.Clamp((width - sumLower) / room, 0, 1) : 0;
        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = lower[i] + ((upper[i] - lower[i]) * share);
        }

        return widths;
    }

    /// <summary>
    ///     Gives every column its width fraction of the table.
    /// </summary>
    /// <param name="relative">The fractions; all greater than 0.</param>
    /// <param name="total">The sum of the fractions.</param>
    /// <param name="width">The width of the table.</param>
    /// <returns>The widths, which add up to <paramref name="width"/>.</returns>
    private static double[] Relative(IReadOnlyList<double?> relative, double total, double width)
    {
        var widths = new double[relative.Count];
        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = width * relative[i]!.Value / total;
        }

        return widths;
    }

    /// <summary>
    ///     Gives every column a base width and shares the rest of the table among the columns in proportion to how much
    ///     wider than the base each would like to be.
    /// </summary>
    /// <param name="basis">The width each column gets first; their sum must not exceed <paramref name="width"/>.</param>
    /// <param name="max">The widest width of each column.</param>
    /// <param name="width">The width of the table.</param>
    /// <returns>The widths, which add up to <paramref name="width"/> when the columns want more than the basis.</returns>
    private static double[] Share(IReadOnlyList<double> basis, IReadOnlyList<double> max, double width)
    {
        var widths = new double[basis.Count];
        var extra = Math.Max(width - basis.Sum(), 0);
        var wanted = max.Sum() - basis.Sum();
        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = wanted > 0 ? basis[i] + (extra * (max[i] - basis[i]) / wanted) : basis[i];
        }

        return widths;
    }

    /// <summary>
    ///     Gives every column at least its narrowest width, taking the room from the columns that have more than their
    ///     narrowest width, in proportion to how much more they have.
    /// </summary>
    /// <param name="widths">The wanted widths; changed in place.</param>
    /// <param name="min">The narrowest widths.</param>
    /// <param name="squeezed">Receives <see langword="true"/> when the narrowest widths together exceed the table width (the widths are then not changed).</param>
    /// <returns>The widths, which add up to the table width.</returns>
    private static double[] LiftNarrowColumns(double[] widths, IReadOnlyList<double> min, out bool squeezed)
    {
        squeezed = false;
        var deficit = 0.0;
        var spare = 0.0;
        for (var i = 0; i < widths.Length; i++)
        {
            if (widths[i] < min[i])
            {
                deficit += min[i] - widths[i];
            }
            else
            {
                spare += widths[i] - min[i];
            }
        }

        if (deficit <= Tolerance)
        {
            return widths;
        }

        if (deficit > spare)
        {
            // Not even these narrowest widths fit: the caller goes down to the next rung
            squeezed = true;
            return widths;
        }

        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = widths[i] < min[i] ? min[i] : widths[i] - ((widths[i] - min[i]) * deficit / spare);
        }

        return widths;
    }

    /// <summary>
    ///     Raises the widths of a run of columns so that together they reach a needed width, adding the same amount to each.
    /// </summary>
    /// <param name="widths">The widths of all columns.</param>
    /// <param name="start">The first column of the run.</param>
    /// <param name="span">The number of columns of the run.</param>
    /// <param name="needed">The width the run must have.</param>
    private static void Spread(double[] widths, int start, int span, double needed)
    {
        var have = 0.0;
        for (var i = start; i < start + span; i++)
        {
            have += widths[i];
        }

        if (needed <= have)
        {
            return;
        }

        var each = (needed - have) / span;
        for (var i = start; i < start + span; i++)
        {
            widths[i] += each;
        }
    }
}
