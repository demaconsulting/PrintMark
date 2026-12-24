namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     Decides how wide the columns of a table are: the pure arithmetic of table layout, kept apart from the rows it
///     feeds so that it can be verified on numbers alone.
/// </summary>
/// <remarks>
///     <para>
///         Every column has a narrowest width (its longest unbreakable word, plus padding) and a widest width (its
///         longest cell on a single line, plus padding). A table that fits at the widest widths uses them; a table
///         that does not fit gives each column its narrowest width and shares what is left in proportion to how much
///         wider the column would like to be, so that long text wraps and short columns stay short. When even the narrowest widths
///         do not fit, the columns are scaled down and words are broken between characters. Where the tokens of the cells may
///         break at their natural points (after <c>_ . / \ - :</c> and at camelCase boundaries), a table whose whole words do
///         not fit shares the width between the narrowest widths of the broken tokens instead (the hard minimum), and the
///         columns are squeezed only when even those do not fit.
///     </para>
///     <para>
///         All members are pure functions of their arguments and safe for concurrent use.
///     </para>
/// </remarks>
internal static class TableLayouter
{
    /// <summary>
    ///     A measured cell: where it starts, how many columns it spans, and how narrow and how wide it can be.
    /// </summary>
    /// <param name="Column">The zero-based index of the first column of the cell.</param>
    /// <param name="Span">The number of columns of the cell, at least 1.</param>
    /// <param name="Min">The narrowest width of the cell including padding.</param>
    /// <param name="Max">The widest width of the cell including padding.</param>
    /// <param name="HardMin">
    ///     The narrowest width of the cell including padding when its long tokens break at their natural points, or
    ///     <see langword="null"/> when it is the same as <paramref name="Min"/>.
    /// </param>
    /// <param name="SoftMin">
    ///     The narrowest width of the cell including padding when only its long tokens (more than 20 characters) break at
    ///     their natural points and its short tokens stay whole, or <see langword="null"/> when it is the same as
    ///     <paramref name="Min"/>.
    /// </param>
    internal readonly record struct CellMeasure(int Column, int Span, double Min, double Max, double? HardMin = null, double? SoftMin = null);

    /// <summary>
    ///     Tolerance in points below which a width difference is not worth reporting.
    /// </summary>
    private const double Tolerance = 0.01;

    /// <summary>
    ///     Computes the narrowest and widest width of every column from the cells.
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
        var (min, max, _) = MeasureColumnsWithBreaks(columns, cells, floor);
        return (min, max);
    }

    /// <summary>
    ///     Computes the narrowest and widest width of every column from the cells, and the narrowest width when the long
    ///     tokens of the cells break at their natural points.
    /// </summary>
    /// <remarks>
    ///     Cells of one column decide it; a cell that spans several columns only widens them (evenly) when the columns
    ///     together are narrower than the cell needs. The hard minimum of a column is never above its narrowest width.
    /// </remarks>
    /// <param name="columns">The number of columns.</param>
    /// <param name="cells">The measured cells of all rows.</param>
    /// <param name="floor">The smallest width of any column (the padding of a cell).</param>
    /// <returns>The narrowest width, the widest width, and the hard minimum of each column.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="cells"/> is null.</exception>
    public static (double[] Min, double[] Max, double[] HardMin) MeasureColumnsWithBreaks(int columns, IEnumerable<CellMeasure> cells, double floor)
    {
        var (min, max, _, hard) = MeasureColumnTiers(columns, cells, floor);
        return (min, max, hard);
    }

    /// <summary>
    ///     Computes the narrowest and widest width of every column from the cells, and two narrower widths: the soft minimum
    ///     (only the long tokens break at their natural points) and the hard minimum (every token does).
    /// </summary>
    /// <remarks>
    ///     Cells of one column decide it; a cell that spans several columns only widens them (evenly) when the columns
    ///     together are narrower than the cell needs. In every column the hard minimum is never above the soft minimum, and
    ///     the soft minimum is never above the narrowest width.
    /// </remarks>
    /// <param name="columns">The number of columns.</param>
    /// <param name="cells">The measured cells of all rows.</param>
    /// <param name="floor">The smallest width of any column (the padding of a cell).</param>
    /// <returns>The narrowest width, the widest width, the soft minimum, and the hard minimum of each column.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="cells"/> is null.</exception>
    public static (double[] Min, double[] Max, double[] SoftMin, double[] HardMin) MeasureColumnTiers(int columns, IEnumerable<CellMeasure> cells, double floor)
    {
        ArgumentNullException.ThrowIfNull(cells);

        var min = new double[columns];
        var max = new double[columns];
        var soft = new double[columns];
        var hard = new double[columns];
        Array.Fill(min, floor);
        Array.Fill(max, floor);
        Array.Fill(soft, floor);
        Array.Fill(hard, floor);
        var list = cells.Where(cell => cell.Column >= 0 && cell.Column < columns).ToList();

        // Cells of one column first, because they alone decide it
        foreach (var cell in list.Where(cell => cell.Span <= 1))
        {
            var cellSoft = Math.Min(cell.SoftMin ?? cell.Min, cell.Min);
            min[cell.Column] = Math.Max(min[cell.Column], cell.Min);
            max[cell.Column] = Math.Max(max[cell.Column], cell.Max);
            soft[cell.Column] = Math.Max(soft[cell.Column], cellSoft);
            hard[cell.Column] = Math.Max(hard[cell.Column], Math.Min(cell.HardMin ?? cell.Min, cellSoft));
        }

        // A spanning cell widens its columns evenly by what they lack
        foreach (var cell in list.Where(cell => cell.Span > 1))
        {
            var last = Math.Min(cell.Column + cell.Span, columns);
            var span = last - cell.Column;
            Spread(min, cell.Column, span, cell.Min);
            Spread(max, cell.Column, span, cell.Max);
            var cellSoft = Math.Min(cell.SoftMin ?? cell.Min, cell.Min);
            Spread(soft, cell.Column, span, cellSoft);
            Spread(hard, cell.Column, span, Math.Min(cell.HardMin ?? cell.Min, cellSoft));
        }

        // The widest width is never below the narrowest, the soft minimum never above it, the hard minimum never above that
        for (var i = 0; i < columns; i++)
        {
            max[i] = Math.Max(max[i], min[i]);
            soft[i] = Math.Min(soft[i], min[i]);
            hard[i] = Math.Min(hard[i], soft[i]);
        }

        return (min, max, soft, hard);
    }

    /// <summary>
    ///     Allocates the width of the table to its columns.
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
    ///     Receives <see langword="true"/> when a column is narrower than its narrowest width, so that words have to be broken;
    ///     when <paramref name="hardMin"/> is given, only when a column is narrower than its hard minimum.
    /// </param>
    /// <param name="hardMin">
    ///     The narrowest width of each column when long tokens break at their natural points, or <see langword="null"/> when
    ///     tokens are not broken that way. A table whose columns fit at their narrowest widths is laid out as if this were
    ///     null; a table that does not fit shares the width between the hard minimums, so that long tokens break at their
    ///     natural points and the table is not reported as squeezed.
    /// </param>
    /// <param name="softMin">
    ///     The narrowest width of each column when only the long tokens (more than 20 characters) break at their natural
    ///     points and the short ones (IDs such as <c>REQ-001</c>) stay whole, or <see langword="null"/> when it is the same
    ///     as <paramref name="min"/>. A table that does not fit at the narrowest widths first shrinks the columns from the
    ///     narrowest widths toward this one, in proportion to how much each has to give, and only then toward
    ///     <paramref name="hardMin"/>, so a column of short tokens is the last to lose its whole tokens.
    /// </param>
    /// <returns>The width of each column; they add up to <paramref name="width"/>, or to less when the content is narrower and the table is not full width.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static double[] AllocateWidths(
        IReadOnlyList<double> min,
        IReadOnlyList<double> max,
        IReadOnlyList<double?>? relative,
        double width,
        bool fullWidth,
        out bool squeezed,
        IReadOnlyList<double>? hardMin = null,
        IReadOnlyList<double>? softMin = null)
    {
        ArgumentNullException.ThrowIfNull(min);
        ArgumentNullException.ThrowIfNull(max);

        var count = min.Count;
        var widths = new double[count];
        squeezed = false;
        if (count == 0)
        {
            return widths;
        }

        // The source gave the widths: honor them (renormalized when they do not add up to the whole); a column that
        // would be too narrow for its longest word takes what it needs from the columns that have more than they need
        if (relative is not null && relative.Count == count && relative.All(value => value is > 0))
        {
            var total = relative.Sum(value => value!.Value);
            widths = Relative(relative, total, width);
            widths = LiftNarrowColumns(widths, min, width, out squeezed);
            if (squeezed && softMin is not null)
            {
                // The whole tokens do not fit: lift the columns only to what they need when the long tokens break
                widths = LiftNarrowColumns(Relative(relative, total, width), softMin, width, out squeezed);
            }

            if (squeezed && hardMin is not null)
            {
                // Not even then: lift the columns only to what their tokens need when all of them break
                widths = LiftNarrowColumns(Relative(relative, total, width), hardMin, width, out squeezed);
            }

            return widths;
        }

        var sumMin = min.Sum();
        var sumMax = max.Sum();
        if (sumMax <= width + Tolerance)
        {
            // Everything fits unwrapped; a full-width table grows its columns in proportion
            var scale = fullWidth && sumMax > 0 ? width / sumMax : 1;
            for (var i = 0; i < count; i++)
            {
                widths[i] = max[i] * scale;
            }

            return widths;
        }

        if (sumMin >= width)
        {
            // The whole tokens do not fit: first only the long ones break, the columns shrink toward the soft minimum, a
            // column that holds only short tokens not at all
            if (softMin is not null && sumMin > width + Tolerance && softMin.Sum() <= width + Tolerance)
            {
                return Interpolate(min, softMin, width);
            }

            // Then every token may break at its natural points: the soft minimum shrinks toward the hard minimum
            if (hardMin is not null && sumMin > width + Tolerance && hardMin.Sum() <= width + Tolerance)
            {
                return softMin is not null ? Interpolate(softMin, hardMin, width) : Share(hardMin, max, width);
            }

            // Not even the words fit: scale the narrowest widths down to the table
            squeezed = sumMin > width + Tolerance;
            var scale = width / sumMin;
            for (var i = 0; i < count; i++)
            {
                widths[i] = min[i] * scale;
            }

            return widths;
        }

        // In between: every column gets its narrowest width and the rest goes to the columns that want more
        return Share(min, max, width);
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
    /// <param name="width">The width of the table.</param>
    /// <param name="squeezed">Receives <see langword="true"/> when the narrowest widths together exceed the table width.</param>
    /// <returns>The widths, which add up to <paramref name="width"/>.</returns>
    private static double[] LiftNarrowColumns(double[] widths, IReadOnlyList<double> min, double width, out bool squeezed)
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
            // Not even the narrowest widths fit: scale them down to the table
            squeezed = true;
            var scale = width / min.Sum();
            for (var i = 0; i < widths.Length; i++)
            {
                widths[i] = min[i] * scale;
            }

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
