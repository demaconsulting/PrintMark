using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Rendering;

namespace DemaConsulting.PrintMark.Tests.Rendering;

/// <summary>
///     Tests for the cancellation of the renderer: every page is announced before it is drawn, a token that is cancelled by
///     the report of a page ends the rendering with an <see cref="OperationCanceledException"/> and no bytes, and a live
///     control changes nothing.
/// </summary>
public class PdfRendererCancellationTests
{
    /// <summary>
    ///     Makes a layout of three empty pages.
    /// </summary>
    /// <returns>The layout.</returns>
    private static PageLayout ThreePages() => RenderingTestSupport.Layout([], [], []);

    /// <summary>
    ///     Proves that the renderer announces every page, in order, with the page count and, for pages with no identity, no
    ///     part, and that the bytes are those of a rendering with no control.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_LiveControl_ReportsEveryPageAndChangesNothing()
    {
        // Arrange
        var layout = ThreePages();
        var progress = new RecordingProgress();
        var settings = RenderingTestSupport.Settings();

        // Act
        var plain = PdfRenderer.Render(layout, settings);
        var observed = PdfRenderer.Render(layout, settings, new CompileControl(TestContext.Current.CancellationToken, progress));

        // Assert
        Assert.Equal(plain.Bytes, observed.Bytes);
        Assert.Equal(
            [(CompilePhase.Rendering, 1, 3), (CompilePhase.Rendering, 2, 3), (CompilePhase.Rendering, 3, 3)],
            progress.Reports.Select(report => (report.Phase, report.Page, report.PageCount)).ToArray());
        Assert.All(progress.Reports, report => Assert.Null(report.PartId));
        Assert.All(progress.Reports, report => Assert.Equal(0, report.Part));
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report of the first page ends the rendering with an
    ///     <see cref="OperationCanceledException"/> before the second page is announced.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CancelledAtThePage_Throws()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report.Page == 1);

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() =>
            PdfRenderer.Render(ThreePages(), RenderingTestSupport.Settings(), new CompileControl(source.Token, progress)));
        Assert.Single(progress.Reports);
    }

    /// <summary>
    ///     Proves that a token that is cancelled before the rendering starts ends it at the first page, without a report.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CancelledBeforeTheFirstPage_ThrowsWithoutAReport()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        source.Cancel();
        var progress = new RecordingProgress();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() =>
            PdfRenderer.Render(ThreePages(), RenderingTestSupport.Settings(), new CompileControl(source.Token, progress)));
        Assert.Empty(progress.Reports);
    }

    /// <summary>
    ///     Proves that the check after the last page, before the file is saved, is what stops a token that is live while the
    ///     pages are drawn and is cancelled just as that check is reached: every page was announced and drawn, the rendering
    ///     ends with an <see cref="OperationCanceledException"/> and no bytes, and the check is the only one that sees the
    ///     cancellation; with no cancellation the same rendering reaches that check once, after the report of the last page.
    /// </summary>
    [Fact]
    public void PdfRenderer_Render_CancelledAtTheCheckBeforeTheSave_ReturnsNoBytes()
    {
        // Arrange: a live token that the seam cancels when, and only when, the check before the save is reached
        using var source = new CancellationTokenSource();
        var live = new List<string>();
        var liveProgress = new RecordingProgress(report => live.Add("page " + report.Page));
        var reached = new List<string>();
        var progress = new RecordingProgress();
        var settings = RenderingTestSupport.Settings();

        // Act
        var plain = PdfRenderer.Render(
            ThreePages(),
            settings,
            new CompileControl(TestContext.Current.CancellationToken, liveProgress) { Checkpoint = name => live.Add(name) });
        Assert.ThrowsAny<OperationCanceledException>(() => PdfRenderer.Render(
            ThreePages(),
            settings,
            new CompileControl(source.Token, progress)
            {
                Checkpoint = name =>
                {
                    reached.Add(name);
                    source.Cancel();
                }
            }));

        // Assert: the live rendering reaches the check after the third page; the cancelled one drew all three pages, and
        // the cancellation was seen by that check alone
        Assert.NotEmpty(plain.Bytes);
        Assert.Equal(["page 1", "page 2", "page 3", CompileControl.Checkpoints.RenderSave], live);
        Assert.Equal([CompileControl.Checkpoints.RenderSave], reached);
        Assert.Equal([1, 2, 3], progress.Reports.Select(report => report.Page));
    }
}
