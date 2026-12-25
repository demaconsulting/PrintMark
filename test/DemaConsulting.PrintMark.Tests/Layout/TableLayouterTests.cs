using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the column width allocation of tables: the narrowest and widest width of each column, and how the
///     width of the table is shared out.
/// </summary>
public class TableLayouterTests
{
    /// <summary>
    ///     Proves that the widest cell of a column decides its narrowest and widest width, and that a column has at least the floor.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumns_SingleCells_WidestCellDecides()
    {
        // Arrange
        TableLayouter.CellMeasure[] cells =
        [
            new(0, 1, 20, 50),
            new(0, 1, 30, 40),
            new(1, 1, 10, 15)
        ];

        // Act
        var (min, max) = TableLayouter.MeasureColumns(3, cells, 4);

        // Assert
        Assert.Equal([30, 10, 4], min);
        Assert.Equal([50, 15, 4], max);
    }

    /// <summary>
    ///     Proves that a cell spanning columns spreads only the width the columns lack evenly over them.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumns_SpanningCell_SpreadsExcessEvenly()
    {
        // Arrange: two columns of 20 and 10 under a cell that needs 50 (narrowest) and 80 (widest)
        TableLayouter.CellMeasure[] cells =
        [
            new(0, 1, 20, 20),
            new(1, 1, 10, 10),
            new(0, 2, 50, 80)
        ];

        // Act
        var (min, max) = TableLayouter.MeasureColumns(2, cells, 0);

        // Assert: the lack of 20 (narrowest) and 50 (widest) is shared in halves
        Assert.Equal([30, 20], min);
        Assert.Equal([45, 35], max);
    }

    /// <summary>
    ///     Proves that a spanning cell that already fits changes nothing.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumns_SpanningCellThatFits_ChangesNothing()
    {
        // Arrange
        TableLayouter.CellMeasure[] cells = [new(0, 1, 40, 60), new(1, 1, 40, 60), new(0, 2, 30, 50)];

        // Act
        var (min, max) = TableLayouter.MeasureColumns(2, cells, 0);

        // Assert
        Assert.Equal([40, 40], min);
        Assert.Equal([60, 60], max);
    }

    /// <summary>
    ///     Proves that a table that fits unwrapped takes the widest widths, and that a full-width table grows the columns in proportion.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_ContentFits_NaturalOrStretched()
    {
        // Arrange
        double[] min = [10, 10];
        double[] max = [100, 200];

        // Act
        var natural = TableLayouter.AllocateWidths(min, max, null, 600, false, out var naturalSqueezed);
        var full = TableLayouter.AllocateWidths(min, max, null, 600, true, out var fullSqueezed);

        // Assert
        Assert.Equal([100, 200], natural);
        Assert.Equal([200, 400], full);
        Assert.False(naturalSqueezed);
        Assert.False(fullSqueezed);
    }

    /// <summary>
    ///     Proves that a table that is too wide gives every column its narrowest width and shares the rest in proportion to
    ///     how much more the column wants, filling the width exactly.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_Redistributes_ByWantedExtra()
    {
        // Arrange: widths to share out: 300 over narrowest 20+20+20, widest 40+100+220
        double[] min = [20, 20, 20];
        double[] max = [40, 100, 220];

        // Act
        var widths = TableLayouter.AllocateWidths(min, max, null, 300, false, out var squeezed);

        // Assert: the sum is the table width, each column keeps its narrowest width, and the wanted extra decides the rest
        Assert.False(squeezed);
        Assert.Equal(300, widths.Sum(), 6);
        Assert.All(widths.Zip(min), pair => Assert.True(pair.First >= pair.Second));
        Assert.Equal(20 + (240.0 * 20 / 300), widths[0], 6);
        Assert.Equal(20 + (240.0 * 80 / 300), widths[1], 6);
        Assert.Equal(20 + (240.0 * 200 / 300), widths[2], 6);
    }

    /// <summary>
    ///     Proves that columns whose narrowest widths do not fit are scaled down to the table width and reported as squeezed.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_NarrowestDoNotFit_ScaledAndSqueezed()
    {
        // Act
        var widths = TableLayouter.AllocateWidths([100, 300], [200, 400], null, 200, false, out var squeezed);

        // Assert
        Assert.True(squeezed);
        Assert.Equal(200, widths.Sum(), 6);
        Assert.Equal(50, widths[0], 6);
        Assert.Equal(150, widths[1], 6);
    }

    /// <summary>
    ///     Proves that the relative widths of the source are honored exactly, renormalized when they do not add up to one,
    ///     that a column narrower than its narrowest width takes the room from the others, and that columns whose narrowest
    ///     widths cannot fit together are reported.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_RelativeWidths_HonoredRenormalizedAndLifted()
    {
        // Act
        var exact = TableLayouter.AllocateWidths([10, 10], [500, 500], [0.25, 0.75], 400, false, out var exactSqueezed);
        var scaled = TableLayouter.AllocateWidths([10, 10], [500, 500], [0.2, 0.2], 400, false, out _);
        var lifted = TableLayouter.AllocateWidths([150, 10], [500, 500], [0.25, 0.75], 400, false, out var liftedSqueezed);
        var squeezedWidths = TableLayouter.AllocateWidths([300, 300], [500, 500], [0.5, 0.5], 400, false, out var squeezed);

        // Assert
        Assert.Equal([100, 300], exact);
        Assert.False(exactSqueezed);
        Assert.Equal([200, 200], scaled);
        Assert.Equal(150, lifted[0], 6);
        Assert.Equal(250, lifted[1], 6);
        Assert.False(liftedSqueezed);
        Assert.Equal([200, 200], squeezedWidths);
        Assert.True(squeezed);
    }

    /// <summary>
    ///     Proves that the widths of the allocation always add up to the table width when the content does not fit, for many shapes.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_ManyShapes_SumToWidthWhenWrapping()
    {
        foreach (var columns in new[] { 1, 2, 5, 9 })
        {
            // Arrange: narrowest 10 each, widest growing per column, width in the middle
            var min = Enumerable.Repeat(10.0, columns).ToArray();
            var max = Enumerable.Range(1, columns).Select(i => 100.0 * i).ToArray();
            var width = (min.Sum() + max.Sum()) / 2;

            // Act
            var widths = TableLayouter.AllocateWidths(min, max, null, width, true, out var squeezed);

            // Assert
            Assert.False(squeezed);
            Assert.Equal(width, widths.Sum(), 6);
        }
    }

    /// <summary>
    ///     Proves that an empty table has no widths.
    /// </summary>
    [Fact]
    public void TableLayouter_AllocateWidths_NoColumns_Empty()
    {
        // Act
        var widths = TableLayouter.AllocateWidths([], [], null, 100, true, out var squeezed);

        // Assert
        Assert.Empty(widths);
        Assert.False(squeezed);
    }

    /// <summary>
    ///     Proves that a full-width table whose columns have no widest width still fills the width, in equal shares, while a
    ///     table that is not full width keeps the zero widths.
    /// </summary>
    [Fact]
    public void TableLayouter_Fit_FullWidthWithZeroMaxima_FillsTheWidthInEqualShares()
    {
        // Arrange
        var tiers = new TableLayouter.ColumnTiers([0, 0], [0, 0], [0, 0], [0, 0], [0, 0], [0, 0]);

        // Act
        var full = TableLayouter.Fit(tiers, null, 100, true);
        var content = TableLayouter.Fit(tiers, null, 100, false);

        // Assert
        Assert.Equal(1, full.Rung);
        Assert.Equal([50.0, 50.0], full.Widths);
        Assert.Equal([0.0, 0.0], content.Widths);
    }

    /// <summary>
    ///     Proves the documented rejection of null arguments: the cells of a measurement and the narrowest and widest widths
    ///     of an allocation.
    /// </summary>
    [Fact]
    public void TableLayouter_NullArguments_ThrowArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => TableLayouter.MeasureColumns(2, null!, 0));
        Assert.Throws<ArgumentNullException>(() => TableLayouter.AllocateWidths(null!, [1.0], null, 100, false, out _));
        Assert.Throws<ArgumentNullException>(() => TableLayouter.AllocateWidths([1.0], null!, null, 100, false, out _));
    }

    /// <summary>
    ///     Proves how spans that reach past the last column are handled: the cell counts for the columns that exist (here
    ///     only the last one, so it is a plain cell of that column), and a cell that starts outside the table is ignored.
    /// </summary>
    [Fact]
    public void TableLayouter_MeasureColumns_SpanBeyondLastColumnOrCellOutsideTable_UsesExistingColumnsOnly()
    {
        // Arrange: a cell at column 1 spanning three columns of a two-column table, and cells at columns 5 and -1
        TableLayouter.CellMeasure[] cells = [new(1, 3, 40, 60), new(5, 1, 500, 900), new(-1, 1, 500, 900)];

        // Act
        var (min, max) = TableLayouter.MeasureColumns(2, cells, 4);

        // Assert: only column 1 is widened (by all the cell needs), column 0 keeps the floor, the outside cells change nothing
        Assert.Equal([4, 40], min);
        Assert.Equal([4, 60], max);
    }
}
