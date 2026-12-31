using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests for the cancellation of the layout: the paginator checks the token and reports before every part and every page,
///     before every run, and the block layouter checks it at the start of every block, so that a part of thousands of blocks
///     stops at the next block once the token is cancelled.
/// </summary>
public class PaginatorCancellationTests
{
    /// <summary>
    ///     Makes parts of several pages each.
    /// </summary>
    /// <param name="count">The number of parts.</param>
    /// <returns>The parts.</returns>
    private static List<PartInput> Parts(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new PartInput(
            "part" + index,
            index,
            null,
            index > 0,
            LayoutTestSupport.Doc([.. Enumerable.Range(0, 80).Select(line => LayoutTestSupport.Para(LayoutTestSupport.Words(40), line + 1))])))];

    /// <summary>
    ///     Lays the parts out with a control.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <param name="control">The control.</param>
    /// <returns>The layout.</returns>
    private static PageLayout Paginate(List<PartInput> parts, CompileControl control) =>
        Paginator.Paginate(parts, LayoutTestSupport.DefaultTheme(), FontLibrary.Default, MetaMap.Empty, false, LayoutOptions.Default with { Control = control });

    /// <summary>
    ///     Proves that a layout with no control, and one with a control that is never cancelled, give the same pages and
    ///     report every part once and every page once, in order.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_LiveControl_ReportsEveryPartAndPageAndChangesNothing()
    {
        // Arrange
        var parts = Parts(2);
        var progress = new RecordingProgress();

        // Act
        var plain = Paginate(parts, CompileControl.None);
        var observed = Paginate(parts, new CompileControl(TestContext.Current.CancellationToken, progress));

        // Assert: the same number of pages, each announced once with the part that it is of, after the parts were announced
        Assert.Equal(plain.PageCount, observed.PageCount);
        Assert.Equal(2, observed.PartCount);
        Assert.Equal(
            [(CompilePhase.Layout, 1, 0), (CompilePhase.Layout, 2, 0)],
            progress.Reports.Where(report => report.Phase == CompilePhase.Layout).Select(report => (report.Phase, report.Part, report.Page)).ToArray());
        var pages = progress.Reports.Where(report => report.Phase == CompilePhase.Pagination).ToList();
        Assert.Equal(Enumerable.Range(1, observed.PageCount), pages.Select(report => report.Page));
        Assert.Equal("part0", pages[0].PartId);
        Assert.Equal("part1", pages[^1].PartId);
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report of the first part stops the layout there: the second part is
    ///     never announced or laid out.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_CancelledAtTheFirstPart_Throws()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Layout, Part: 1 });

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => Paginate(Parts(2), new CompileControl(source.Token, progress)));
        Assert.Equal([CompilePhase.Layout], progress.Reports.Select(report => report.Phase));
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report of the first page stops the layout in its second pass: every
    ///     part was laid out, and no second page is announced.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_CancelledAtTheFirstPage_Throws()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Pagination, Page: 1 });

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => Paginate(Parts(2), new CompileControl(source.Token, progress)));
        Assert.Equal(2, progress.Reports.Count(report => report.Phase == CompilePhase.Layout));
        Assert.Single(progress.Reports, report => report.Phase == CompilePhase.Pagination);
    }

    /// <summary>
    ///     Proves that a token that is cancelled before the layout starts ends it before the first run: nothing is reported.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_CancelledBeforeTheFirstRun_ThrowsWithoutAReport()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        source.Cancel();
        var progress = new RecordingProgress();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => Paginate(Parts(2), new CompileControl(source.Token, progress)));
        Assert.Empty(progress.Reports);
    }

    /// <summary>
    ///     Proves that the block layouter stops at the first block when its token is cancelled, so that a part of thousands of
    ///     blocks stops without laying the others out, and lays the same blocks out with a live token.
    /// </summary>
    [Fact]
    public void BlockLayouter_Layout_CancelledToken_ThrowsAtTheFirstBlock()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        source.Cancel();
        var document = LayoutTestSupport.Doc(LayoutTestSupport.Para("One"), LayoutTestSupport.Para("Two"));
        var cancelled = new BlockLayouter(LayoutTestSupport.DefaultTheme(), FontLibrary.Default, null, source.Token);
        var live = new BlockLayouter(LayoutTestSupport.DefaultTheme(), FontLibrary.Default, null, TestContext.Current.CancellationToken);

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => cancelled.Layout(document));
        Assert.NotEmpty(live.Layout(document));
    }
}
