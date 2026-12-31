using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the cancellation and the progress of the Compiler unit: on each of the six overloads of
///     <c>Compile</c> a token that is cancelled before the call, or by a synchronous progress sink at the first report of each
///     phase, or while a picture or a diagram is read, ends the call with an <see cref="OperationCanceledException"/> that is
///     never a diagnostic and writes nothing (no stream bytes, no file, no temporary file, an existing file untouched); the
///     reports come in order, only the overloads that write report the writing, and neither a sink nor a token that is not
///     cancelled changes the bytes; a callback that throws ends the compilation; the two named checkpoints of the entry of the
///     pipeline stop it when they alone see the cancellation; and canceling one compilation of a loaded project leaves another
///     compilation of it intact. Every trigger is deterministic: a token that is cancelled up front, a sink or a resolver that
///     cancels at a chosen report or file, or the checkpoint seam, never a timer.
/// </summary>
public class PrintMarkCompilerCancellationTests
{
    /// <summary>
    ///     A chart whose data file is <c>first.csv</c>.
    /// </summary>
    private const string FirstChart = "```vega-lite\n{\"data\":{\"url\":\"first.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    /// <summary>
    ///     A chart whose data file is <c>second.csv</c>.
    /// </summary>
    private const string SecondChart = "```vega-lite\n{\"data\":{\"url\":\"second.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    /// <summary>
    ///     A picture file of an SVG with one rectangle.
    /// </summary>
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\"><rect width=\"40\" height=\"20\"/></svg>";

    /// <summary>
    ///     Gets the cases of the test over the phases: every overload with every phase that it reports.
    /// </summary>
    public static TheoryData<string, CompilePhase> PhaseCases { get; } = CancellationCompiler.PhaseCases();

    /// <summary>
    ///     Gets the names of the six overloads, as cases of a test.
    /// </summary>
    public static TheoryData<string> OverloadCases { get; } = new(CancellationCompiler.Overloads);

    /// <summary>
    ///     Gets the names of the overloads that write the file or the stream, as cases of a test.
    /// </summary>
    public static TheoryData<string> WritingOverloadCases { get; } = new(CancellationCompiler.Overloads.Where(CancellationCompiler.Writes));

    /// <summary>
    ///     Proves that a token that is cancelled before any of the six overloads is called ends the call with an
    ///     <see cref="OperationCanceledException"/> before a single report is made, and leaves nothing behind: the stream has no
    ///     bytes, and the output folder has neither the destination file nor a temporary file.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [MemberData(nameof(OverloadCases))]
    public void PrintMarkCompiler_Compile_CancelledBeforeStart_ThrowsWithoutAReportAndWritesNothing(string overload)
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        using var output = new MemoryStream();
        using var source = new CancellationTokenSource();
        source.Cancel();
        var progress = new RecordingProgress();

        // Act / Assert: the call throws, and nothing was reported, written, or left
        Assert.ThrowsAny<OperationCanceledException>(() => CancellationCompiler.Run(overload, workspace, output, progress, source.Token));
        Assert.Empty(progress.Reports);
        Assert.Equal(0, output.Length);
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by a synchronous progress sink at the first report of any phase ends every
    ///     overload that reports the phase with an <see cref="OperationCanceledException"/> (never a diagnostic: no result is
    ///     returned), that no phase after the canceling one is reported, and that nothing is written.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    /// <param name="phase">The phase whose first report cancels.</param>
    [Theory]
    [MemberData(nameof(PhaseCases))]
    public void PrintMarkCompiler_Compile_CancelledAtEachPhase_ThrowsAndWritesNothing(string overload, CompilePhase phase) =>
        CancellationCompiler.AssertCancelledAtPhaseWritesNothing(overload, phase);

    /// <summary>
    ///     Proves that a token that is cancelled by the report that starts the layout of the first part of a project stops the
    ///     compilation there: the second part is never laid out, and no page is placed or drawn.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CancelledAtTheFirstPart_LaysOutNoFurtherPart()
    {
        // Arrange: a project of three parts, and a callback that cancels when the first part starts its layout
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Layout, Part: 1 });

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => CancellationCompiler.Create().Compile(project, workspace.Scope, null, progress, source.Token));

        // Assert
        Assert.Equal(CompilePhase.Layout, progress.Reports[^1].Phase);
        Assert.DoesNotContain(progress.Reports, report => report is { Phase: CompilePhase.Layout, Part: > 1 });
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.False(progress.Saw(CompilePhase.Rendering));
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report of the second page that is drawn stops the compilation while the
    ///     pages are rendered: the third page is never drawn, and the file is never checked or written.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CancelledAtASecondPage_DrawsNoFurtherPage()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Rendering, Page: 2 });

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => CancellationCompiler.Create().Compile(project, workspace.Scope, null, progress, source.Token));

        // Assert: the pages were drawn up to the second one, and the later phases never started
        Assert.Equal(2, progress.Reports.Count(report => report.Phase == CompilePhase.Rendering));
        Assert.False(progress.Saw(CompilePhase.Checking));
        Assert.False(progress.Saw(CompilePhase.Writing));
    }

    /// <summary>
    ///     Proves that a token that is cancelled while CanvasNet draws the first of two diagrams (when it asks for the data file
    ///     of the chart) ends the compilation with an <see cref="OperationCanceledException"/> that is not turned into a
    ///     diagnostic about a diagram that cannot be drawn, that the data of the second diagram is never asked for, and that
    ///     no page is placed.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CancelledWhileADiagramIsDrawn_StopsInsideAndIsNotADiagnostic()
    {
        // Arrange: two real Vega-Lite charts through the real CanvasNet, whose data files come from a resolver that cancels when the first is read
        using var workspace = new CancellationWorkspace();
        var data = new MemoryResources().Add("docs/first.csv", "a,b\nA,3\nB,5\n").Add("docs/second.csv", "a,b\nA,4\nB,6\n");
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(data, source, reference => reference.EndsWith("first.csv", StringComparison.Ordinal));
        var progress = new RecordingProgress();
        var sources = new[] { new MarkdownSource("docs/report.md", "# Charts\n\n" + FirstChart + "\n" + SecondChart) };

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() =>
            CancellationCompiler.Create(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, source.Token));

        // Assert: the first chart was read, the second never was, the layout did not go on to place a page, and nothing was written
        Assert.Contains(resolver.Opened, reference => reference.EndsWith("first.csv", StringComparison.Ordinal));
        Assert.DoesNotContain(resolver.Opened, reference => reference.EndsWith("second.csv", StringComparison.Ordinal));
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled while the first of two pictures is read stops the layout at the next block:
    ///     the picture of the second block is never read.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CancelledAfterAPicture_ReadsNoFurtherPicture()
    {
        // Arrange: two pictures with a paragraph between them, the first of which cancels when it is read
        using var workspace = new CancellationWorkspace();
        var pictures = new MemoryResources().Add("docs/first.svg", Svg).Add("docs/second.svg", Svg);
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(pictures, source, reference => reference.EndsWith("first.svg", StringComparison.Ordinal));
        var progress = new RecordingProgress();
        var sources = new[] { new MarkdownSource("docs/pictures.md", "# Pictures\n\n![First](first.svg)\n\nA paragraph between the pictures.\n\n![Second](second.svg)\n") };

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() =>
            CancellationCompiler.Create(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, source.Token));

        // Assert: only the first picture was read, no page was placed, and nothing was written
        Assert.Contains(resolver.Opened, reference => reference.EndsWith("first.svg", StringComparison.Ordinal));
        Assert.DoesNotContain(resolver.Opened, reference => reference.EndsWith("second.svg", StringComparison.Ordinal));
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report that comes just before the write (the last chance to stop) ends
    ///     the call without a write: the stream has no bytes, a file that exists at the destination is exactly as it was, and no
    ///     temporary file is left beside it.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [MemberData(nameof(WritingOverloadCases))]
    public void PrintMarkCompiler_Compile_CancelledAtTheWritingReport_LeavesAnExistingFileUntouched(string overload)
    {
        // Arrange: a destination that exists already
        using var workspace = new CancellationWorkspace();
        workspace.Write(CancellationWorkspace.OutputPath, "OLD");
        using var output = new MemoryStream();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report.Phase == CompilePhase.Writing);

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => CancellationCompiler.Run(overload, workspace, output, progress, source.Token));

        // Assert: the writing was announced (that is where the cancel was), nothing was written, and the old file is as it was
        Assert.Equal(CompilePhase.Writing, progress.Reports[^1].Phase);
        Assert.Equal(0, output.Length);
        Assert.Equal("OLD", File.ReadAllText(workspace.DestinationOnDisk));
        Assert.Equal([workspace.DestinationOnDisk], workspace.OutputEntries);
    }

    /// <summary>
    ///     Proves that the refusal of an output that is a file the compilation read comes before the writing is reported and
    ///     before any write: the call throws <see cref="ArgumentException"/>, no <see cref="CompilePhase.Writing"/> report is
    ///     made, and the file is exactly as it was, with no temporary file beside it (the staged output of the tool relies on the
    ///     same order).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_OutputThatWasRead_IsRefusedBeforeTheWritingReport()
    {
        // Arrange: the one source file is also the destination
        using var workspace = new CancellationWorkspace();
        workspace.Write(CancellationWorkspace.OutputPath, "# Title\n\nText.\n");
        var progress = new RecordingProgress();

        // Act
        Assert.Throws<ArgumentException>(() => CancellationCompiler.Create().Compile(
            [MarkdownSource.FromFile(workspace.Scope, CancellationWorkspace.OutputPath)],
            workspace.Scope,
            CancellationWorkspace.OutputPath,
            progress,
            TestContext.Current.CancellationToken));

        // Assert: the pipeline ran to the end, the write was never announced, and the file is as it was
        Assert.True(progress.Saw(CompilePhase.Checking));
        Assert.False(progress.Saw(CompilePhase.Writing));
        Assert.Equal("# Title\n\nText.\n", File.ReadAllText(workspace.DestinationOnDisk));
        Assert.Equal([workspace.DestinationOnDisk], workspace.OutputEntries);
    }

    /// <summary>
    ///     Proves that a cancellation wins over the refusal of an output that is a file the compilation read, and writes
    ///     nothing: a token that is cancelled at the first report ends the call with an
    ///     <see cref="OperationCanceledException"/>, not an <see cref="ArgumentException"/>, and the file is as it was.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CancelledWhileTheOutputIsAFileThatWasRead_ThrowsCancellationAndLeavesTheFile()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        workspace.Write(CancellationWorkspace.OutputPath, "# Title\n\nText.\n");
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report.Phase == CompilePhase.Layout);

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => CancellationCompiler.Create().Compile(
            [MarkdownSource.FromFile(workspace.Scope, CancellationWorkspace.OutputPath)],
            workspace.Scope,
            CancellationWorkspace.OutputPath,
            progress,
            source.Token));
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.Equal("# Title\n\nText.\n", File.ReadAllText(workspace.DestinationOnDisk));
        Assert.Equal([workspace.DestinationOnDisk], workspace.OutputEntries);
    }

    /// <summary>
    ///     Proves that the check at the entry of the shared pipeline is what stops a token that is live when the call starts
    ///     and is cancelled just as that check is reached: nothing runs after it (no further checkpoint, no report), where the
    ///     checks that follow would also throw.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileCore_CancelledAtTheEntryCheck_RunsNothingAfterIt()
    {
        // Arrange: the token is live; the seam cancels it when, and only when, the entry check is reached
        using var source = new CancellationTokenSource();
        var log = new List<string>();
        var progress = new RecordingProgress(report => log.Add("report " + report.Phase));
        var control = new CompileControl(source.Token, progress)
        {
            Checkpoint = name =>
            {
                log.Add("checkpoint " + name);
                if (name == CompileControl.Checkpoints.Entry)
                {
                    source.Cancel();
                }
            }
        };

        // Act / Assert: the call throws at the entry check, and the log ends there
        Assert.False(source.IsCancellationRequested);
        Assert.ThrowsAny<OperationCanceledException>(() =>
            CancellationCompiler.Create().CompileCore(CancellationWorkspace.LongSources(), null, null, control, out _));
        Assert.Equal(["checkpoint " + CompileControl.Checkpoints.Entry], log);
    }

    /// <summary>
    ///     Proves that the entry check is reached before anything else on a live compilation: it is the first entry of the log,
    ///     ahead of the first report and of the check of the parser, so that the test of the cancellation at the entry check
    ///     stops the compilation where a live one goes on.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileCore_LiveToken_ReachesTheEntryCheckBeforeAnyReport()
    {
        // Arrange
        var log = new List<string>();
        var progress = new RecordingProgress(report => log.Add("report " + report.Phase));
        var control = new CompileControl(TestContext.Current.CancellationToken, progress) { Checkpoint = name => log.Add("checkpoint " + name) };

        // Act
        var bytes = CancellationCompiler.Create().CompileCore(CancellationWorkspace.LongSources(), null, null, control, out _);

        // Assert: the entry check, then the report of the parsing and the check of the parser's first source
        Assert.NotEmpty(bytes);
        Assert.Equal(
            ["checkpoint " + CompileControl.Checkpoints.Entry, "report Parsing", "checkpoint " + CompileControl.Checkpoints.ParseSource],
            log.Take(3));
    }

    /// <summary>
    ///     Proves the order of the progress reports of a compilation of three parts to a file: one report that the Markdown is
    ///     parsed, one for each part as its layout starts, one for each page that is placed and one for each that is drawn (with
    ///     the part of the page and the page count of the document), one for the checks, and one for the writing, and no
    ///     repeat.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Progress_ReportsPhasesPartsAndPagesInOrder()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        var progress = new RecordingProgress();

        // Act
        var result = CancellationCompiler.Create().Compile(project, workspace.Scope, null, progress, TestContext.Current.CancellationToken);

        // Assert: the phases come in the order of the enumeration, and each phase has the reports that it should
        var reports = progress.Reports;
        Assert.Equal(reports.OrderBy(report => report.Phase), reports);
        Assert.Single(reports, report => report.Phase == CompilePhase.Parsing);
        Assert.Single(reports, report => report.Phase == CompilePhase.Checking);
        Assert.Equal(CompilePhase.Writing, reports[^1].Phase);
        Assert.Single(reports, report => report.Phase == CompilePhase.Writing);
        var ids = new[] { "one", "two", "three" };
        Assert.Equal(
            [(1, "one"), (2, "two"), (3, "three")],
            reports.Where(report => report.Phase == CompilePhase.Layout).Select(report => (report.Part, report.PartId!)).ToArray());
        Assert.All(reports.Where(report => report.Phase == CompilePhase.Layout), report => Assert.Equal(3, report.PartCount));

        // Assert: the pages are placed and then drawn, once each and in order, each with its part and the count of the document
        foreach (var phase in new[] { CompilePhase.Pagination, CompilePhase.Rendering })
        {
            var pages = reports.Where(report => report.Phase == phase).ToList();
            Assert.Equal(Enumerable.Range(1, result.PageCount), pages.Select(report => report.Page));
            Assert.All(pages, report => Assert.Equal(result.PageCount, report.PageCount));
            Assert.All(pages, report => Assert.Equal(3, report.PartCount));
            Assert.All(pages, report => Assert.Equal(ids[report.Part - 1], report.PartId));
            Assert.Equal(pages.Select(report => report.Part).Order(), pages.Select(report => report.Part));
            Assert.Equal(3, pages.Select(report => report.Part).Distinct().Count());
        }
    }

    /// <summary>
    ///     Proves that the overloads that write the file or the stream end their reports with the writing, and that the
    ///     overloads that return the bytes write nothing and so have no report of the writing: their last report is the
    ///     checking.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [MemberData(nameof(OverloadCases))]
    public void PrintMarkCompiler_Compile_Progress_ReportsTheWritingOnlyWhenItWrites(string overload)
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        using var output = new MemoryStream();
        var progress = new RecordingProgress();

        // Act
        CancellationCompiler.Run(overload, workspace, output, progress, TestContext.Current.CancellationToken);

        // Assert
        var writes = CancellationCompiler.Writes(overload);
        Assert.Equal(writes, progress.Saw(CompilePhase.Writing));
        Assert.Equal(writes ? CompilePhase.Writing : CompilePhase.Checking, progress.Reports[^1].Phase);
    }

    /// <summary>
    ///     Proves that when the layout has to run again (a cross-reference to an equation that stands below it) the reports of
    ///     the layout and of the pagination are made again for every part and page, while the parsing, the rendering, the
    ///     checking, and the writing are reported once, and the pages are drawn once, in order.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Progress_ForwardReference_RepeatsLayoutAndPaginationButNotRendering()
    {
        // Arrange: a reference to a label that is defined later, which the layout learns only in a second run
        var markdown = "# Equations\n\nSee @eq:later.\n\n" + string.Join("\n\n", Enumerable.Range(1, 60).Select(index => $"Filler paragraph {index} with a few words in it.")) + "\n\n$$x$$ {#eq:later}\n";
        var progress = new RecordingProgress();

        // Act
        var bytes = CancellationCompiler.Create().Compile([new MarkdownSource("eq.md", markdown)], out var result, progress, TestContext.Current.CancellationToken);

        // Assert: the layout started more than once, the rest of the phases once, the pages were drawn once and in order
        Assert.NotEmpty(bytes);
        Assert.True(progress.Reports.Count(report => report.Phase == CompilePhase.Layout) >= 2);
        Assert.True(progress.Reports.Count(report => report.Phase == CompilePhase.Pagination) >= 2 * result.PageCount);
        Assert.Single(progress.Reports, report => report.Phase == CompilePhase.Parsing);
        Assert.Single(progress.Reports, report => report.Phase == CompilePhase.Checking);
        Assert.Equal(
            Enumerable.Range(1, result.PageCount),
            progress.Reports.Where(report => report.Phase == CompilePhase.Rendering).Select(report => report.Page));
    }

    /// <summary>
    ///     Proves that the reports are made synchronously, in step with the work: with a picture whose file read is logged
    ///     beside the reports, the log shows the report of the layout, then the read of the picture, then the report of the
    ///     first page, and the last report (the writing) is already made when the call returns.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Progress_IsSynchronous_ReportsComeInStepWithTheWork()
    {
        // Arrange: one log that both the sink and the resolver write to
        using var workspace = new CancellationWorkspace();
        var log = new List<string>();
        var pictures = new MemoryResources().Add("docs/first.svg", Svg);
        using var unused = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(pictures, unused, reference =>
        {
            log.Add("open " + reference[(reference.LastIndexOf('/') + 1)..]);
            return false;
        });
        var progress = new RecordingProgress(report => log.Add(report.Phase.ToString()));
        var sources = new[] { new MarkdownSource("docs/pictures.md", "# Pictures\n\n![First](first.svg)\n") };

        // Act
        CancellationCompiler.Create(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, TestContext.Current.CancellationToken);

        // Assert: each report came before the work of its phase, and the call returned only after the last report
        var layout = log.IndexOf("Layout");
        var open = log.IndexOf("open first.svg");
        var pagination = log.IndexOf("Pagination");
        Assert.True(layout >= 0 && layout < open, "the layout is reported before the picture is read");
        Assert.True(open < pagination, "the picture is read before the first page is reported");
        Assert.Equal("Writing", log[^1]);
    }

    /// <summary>
    ///     Proves that a progress sink and a token that is never cancelled change nothing in the output: the bytes of every
    ///     overload are those of the call without them.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ProgressAndToken_DoNotChangeTheBytes()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        using var source = new CancellationTokenSource();
        var project = workspace.ThreePartProject();
        var sources = CancellationWorkspace.LongSources();
        var compiler = CancellationCompiler.Create();
        var plainSources = compiler.Compile(sources, out _, null, TestContext.Current.CancellationToken);
        var plainProject = compiler.Compile(project, out _, null, TestContext.Current.CancellationToken);

        // Act
        var observedSources = compiler.Compile(sources, out _, new RecordingProgress(), source.Token);
        var observedProject = compiler.Compile(project, out _, new RecordingProgress(), source.Token);
        using var stream = new MemoryStream();
        compiler.Compile(sources, stream, new RecordingProgress(), source.Token);
        compiler.Compile(project, workspace.Scope, null, new RecordingProgress(), source.Token);

        // Assert: the same bytes with and without the progress sink and the token, whichever overload wrote them
        Assert.Equal(plainSources, observedSources);
        Assert.Equal(plainProject, observedProject);
        Assert.Equal(plainSources, stream.ToArray());
        Assert.Equal(plainProject, File.ReadAllBytes(workspace.DestinationOnDisk));
    }

    /// <summary>
    ///     Proves that an exception that the progress callback throws ends the compilation of every overload with that exception
    ///     (it is not swallowed and not turned into a diagnostic) and that nothing is written.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [MemberData(nameof(OverloadCases))]
    public void PrintMarkCompiler_Compile_ProgressCallbackThrows_PropagatesAndWritesNothing(string overload)
    {
        // Arrange: a callback that fails when the first page is drawn
        using var workspace = new CancellationWorkspace();
        using var output = new MemoryStream();
        var progress = new RecordingProgress(report =>
        {
            if (report is { Phase: CompilePhase.Rendering, Page: 1 })
            {
                throw new InvalidOperationException("the callback failed");
            }
        });

        // Act
        var thrown = Assert.Throws<InvalidOperationException>(() => CancellationCompiler.Run(overload, workspace, output, progress, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("the callback failed", thrown.Message);
        Assert.False(progress.Saw(CompilePhase.Writing));
        Assert.Equal(0, output.Length);
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that two compilations of one loaded project, one of which is cancelled while the other runs, are independent:
    ///     the cancelled one throws and writes nothing, the other completes with exactly the bytes of a compilation that was
    ///     never disturbed, and the project compiles again afterwards with the same bytes.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task PrintMarkCompiler_Compile_CancelingOneCompilation_LeavesAnotherOfTheSameProjectIntact()
    {
        // Arrange: one project, the bytes of an undisturbed compilation of it, and one compiler shared by both
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        var compiler = CancellationCompiler.Create();
        var expected = compiler.Compile(project, out _, null, TestContext.Current.CancellationToken);
        using var source = new CancellationTokenSource();
        var cancelled = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Rendering, Page: 2 });

        // Act: the cancelled compilation runs beside one that completes, then the project is compiled once more
        var other = Task.Run(() => compiler.Compile(project, out _, null, TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        var thrown = Record.Exception(() => compiler.Compile(project, out _, cancelled, source.Token));
        var completed = await other;
        var again = compiler.Compile(project, out _, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(thrown);
        Assert.Equal(expected, completed);
        Assert.Equal(expected, again);
    }
}
