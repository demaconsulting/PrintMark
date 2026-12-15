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
///         do not fit, the columns are scaled down and words are broken between characters.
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
    internal readonly record struct CellMeasure(int Column, int Span, double Min, double Max);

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
        ArgumentNullException.ThrowIfNull(cells);

        var min = new double[columns];
        var max = new double[columns];
        Array.Fill(min, floor);
        Array.Fill(max, floor);
        var list = cells.Where(cell => cell.Column >= 0 && cell.Column < columns).ToList();

        // Cells of one column first, because they alone decide it
        foreach (var cell in list.Where(cell => cell.Span <= 1))
        {
            min[cell.Column] = Math.Max(min[cell.Column], cell.Min);
            max[cell.Column] = Math.Max(max[cell.Column], cell.Max);
        }

        // A spanning cell widens its columns evenly by what they lack
        foreach (var cell in list.Where(cell => cell.Span > 1))
        {
            var last = Math.Min(cell.Column + cell.Span, columns);
            var span = last - cell.Column;
            Spread(min, cell.Column, span, cell.Min);
            Spread(max, cell.Column, span, cell.Max);
        }

        // The widest width is never below the narrowest
        for (var i = 0; i < columns; i++)
        {
            max[i] = Math.Max(max[i], min[i]);
        }

        return (min, max);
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
            for (var i = 0; i < count; i++)
            {
                widths[i] = width * relative[i]!.Value / total;
            }

            return LiftNarrowColumns(widths, min, width, out squeezed);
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
        var extra = width - sumMin;
        var wanted = sumMax - sumMin;
        for (var i = 0; i < count; i++)
        {
            widths[i] = min[i] + (extra * (max[i] - min[i]) / wanted);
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
