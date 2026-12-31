namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Tests for the carrier of the token and the progress sink of a compilation: the order in which it checks and reports,
///     and the control that does neither.
/// </summary>
public class CompileControlTests
{
    private static readonly CompileProgress Report = new(CompilePhase.Layout, "body", 1, 1, 0, 0);

    /// <summary>
    ///     Proves that the control that is never cancelled and reports nothing is inert: it does not throw, and it has no sink.
    /// </summary>
    [Fact]
    public void CompileControl_None_ChecksAndAdvancesWithoutEffect()
    {
        // Act / Assert
        CompileControl.None.Check();
        CompileControl.None.Advance(Report);
        Assert.Null(CompileControl.None.Progress);
        Assert.False(CompileControl.None.Token.CanBeCanceled);
    }

    /// <summary>
    ///     Proves that the progress sink sees the reports in the order of the calls, and that a token that is never cancelled
    ///     lets them all through.
    /// </summary>
    [Fact]
    public void CompileControl_Advance_LiveToken_ReportsInCallOrder()
    {
        // Arrange
        var progress = new RecordingProgress();
        var control = new CompileControl(TestContext.Current.CancellationToken, progress);

        // Act
        control.Advance(Report);
        control.Advance(Report with { Part = 2 });
        control.Advance(Report with { Phase = CompilePhase.Pagination, Page = 1 });

        // Assert
        Assert.Equal([1, 2, 1], progress.Reports.Select(report => report.Part));
        Assert.Equal([CompilePhase.Layout, CompilePhase.Layout, CompilePhase.Pagination], progress.Reports.Select(report => report.Phase));
    }

    /// <summary>
    ///     Proves that a token that is cancelled already makes the control throw before the report is made (the first check).
    /// </summary>
    [Fact]
    public void CompileControl_Advance_CancelledBeforeTheReport_ThrowsWithoutReporting()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        source.Cancel();
        var progress = new RecordingProgress();
        var control = new CompileControl(source.Token, progress);

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => control.Advance(Report));
        Assert.Empty(progress.Reports);
    }

    /// <summary>
    ///     Proves that a sink that cancels from inside its report makes the control throw after that report (the second
    ///     check), so that no further unit of work starts after the report that cancelled.
    /// </summary>
    [Fact]
    public void CompileControl_Advance_CancelledByTheReport_ThrowsAfterTheReport()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, _ => true);
        var control = new CompileControl(source.Token, progress);

        // Act / Assert: the report was made, and then the control threw
        Assert.ThrowsAny<OperationCanceledException>(() => control.Advance(Report));
        Assert.Single(progress.Reports);
    }

    /// <summary>
    ///     Proves that the check throws when the token is cancelled and does not when it is not.
    /// </summary>
    [Fact]
    public void CompileControl_Check_ThrowsOnlyWhenCancelled()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        var control = new CompileControl(source.Token, null);

        // Act
        control.Check();
        source.Cancel();

        // Assert
        Assert.ThrowsAny<OperationCanceledException>(control.Check);
    }
}
