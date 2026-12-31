using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     System tests for the cancellation and the progress of the library: a token that is cancelled before the call, during a
///     load, between the parts, in the middle of the page layout, while a diagram is drawn, while the pages are rendered, and
///     just before the output is written all end the call with an <see cref="OperationCanceledException"/> that is never a
///     diagnostic and write nothing (no stream bytes, no file, no temporary file, an existing file untouched); the progress
///     reports come in order, synchronously, and without any effect on the bytes; a callback that throws ends the compilation;
///     and canceling one compilation of a loaded project leaves another compilation of it intact. Every trigger is
///     deterministic: a token that is cancelled up front, a progress callback or a resolver that cancels at a chosen report or
///     file, never a timer.
/// </summary>
public class PrintMarkLibraryCancellationTests
{
    /// <summary>
    ///     The theme that names an image of a page layer, so that loading a project asks its resolver for the image.
    /// </summary>
    private const string LogoTheme = "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n";

    /// <summary>
    ///     A chart whose data file is <c>first.csv</c>.
    /// </summary>
    private const string FirstChart = "```vega-lite\n{\"data\":{\"url\":\"first.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    /// <summary>
    ///     A chart whose data file is <c>second.csv</c>.
    /// </summary>
    private const string SecondChart = "```vega-lite\n{\"data\":{\"url\":\"second.csv\"},\"mark\":\"bar\",\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    /// <summary>
    ///     Makes the compiler of the tests, with the fixed date and uncompressed streams so that the bytes are comparable.
    /// </summary>
    /// <param name="resources">The resolver of the content, or <see langword="null"/> for none.</param>
    /// <returns>The compiler.</returns>
    private static PrintMarkCompiler Compiler(IResourceResolver? resources = null) => CancellationCompiler.Create(resources);

    /// <summary>
    ///     Calls one of the six overloads of <c>Compile</c> with a progress sink and a token.
    /// </summary>
    /// <param name="overload">Which one: <c>sources-stream</c>, <c>sources-file</c>, <c>sources-bytes</c>, <c>project-stream</c>, <c>project-file</c>, or <c>project-bytes</c>.</param>
    /// <param name="workspace">The workspace whose scope and output folder are used.</param>
    /// <param name="stream">The stream of the stream overloads.</param>
    /// <param name="progress">The progress sink, or <see langword="null"/>.</param>
    /// <param name="token">The token.</param>
    /// <returns>The bytes of the overloads that return them, or <see langword="null"/>.</returns>
    private static byte[]? Run(string overload, CancellationWorkspace workspace, Stream stream, IProgress<CompileProgress>? progress, CancellationToken token) =>
        CancellationCompiler.Run(overload, workspace, stream, progress, token);

    /// <summary>
    ///     Proves that a token that is cancelled before any of the three loading overloads is called ends the call with an
    ///     <see cref="OperationCanceledException"/>, even though the same call with a live token would return a project (with
    ///     errors, for a folder with no project file) rather than throw.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [InlineData("load")]
    [InlineData("load-host-content")]
    [InlineData("load-files")]
    public void PrintMarkLibrary_Cancellation_LoadCancelledBeforeLoad_Throws(string overload)
    {
        // Arrange: an empty folder (nothing to read) and a token that is cancelled already
        using var workspace = new CancellationWorkspace();
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: the call throws instead of reporting a missing file as a diagnostic
        Assert.ThrowsAny<OperationCanceledException>(() => _ = overload switch
        {
            "load" => PrintMarkProject.Load(workspace.Scope, "printmark.yaml", null, source.Token),
            "load-host-content" => PrintMarkProject.Load(workspace.Scope, workspace.Scope, "printmark.yaml", null, source.Token),
            _ => PrintMarkProject.LoadFiles(workspace.Scope, ["a.md"], null, source.Token)
        });
    }

    /// <summary>
    ///     Proves that a token that is cancelled in the middle of a load (by the resolver of a theme, when the loader asks for
    ///     the image that the theme names) ends the load with an <see cref="OperationCanceledException"/> rather than a
    ///     project with a diagnostic about the missing image.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [InlineData("load")]
    [InlineData("load-host-content")]
    [InlineData("load-files")]
    public void PrintMarkLibrary_Cancellation_LoadCancelledDuringLoad_Throws(string overload)
    {
        // Arrange: a project whose theme names an image, asked for through a resolver that cancels when it is asked
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md]}\n");
        workspace.Write("a.md", "# A\n\nText.\n");
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(new MemoryResources(), source);
        var overrides = new ProjectOverrides { Themes = [new ThemeSource("logo", LogoTheme) { Resources = resolver }] };

        // Act / Assert: the load throws, and it was the resolver that cancelled it
        Assert.ThrowsAny<OperationCanceledException>(() => _ = overload switch
        {
            "load" => PrintMarkProject.Load(workspace.Scope, "printmark.yaml", overrides, source.Token),
            "load-host-content" => PrintMarkProject.Load(workspace.Scope, workspace.Scope, "printmark.yaml", overrides, source.Token),
            _ => PrintMarkProject.LoadFiles(workspace.Scope, ["a.md"], overrides, source.Token)
        });
        Assert.NotEmpty(resolver.Opened);
    }

    /// <summary>
    ///     Proves that a token that is cancelled before any of the six overloads of <c>Compile</c> is called ends the call with
    ///     an <see cref="OperationCanceledException"/> before a single report is made and leaves nothing behind: the stream has
    ///     no bytes, and the output folder has neither the destination file nor a temporary file.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [InlineData("sources-stream")]
    [InlineData("sources-file")]
    [InlineData("sources-bytes")]
    [InlineData("project-stream")]
    [InlineData("project-file")]
    [InlineData("project-bytes")]
    public void PrintMarkLibrary_Cancellation_CompileCancelledBeforeCompile_WritesNothing(string overload)
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        using var output = new MemoryStream();
        using var source = new CancellationTokenSource();
        source.Cancel();
        var progress = new RecordingProgress();

        // Act / Assert: the call throws, and nothing was reported, written, or left
        Assert.ThrowsAny<OperationCanceledException>(() => Run(overload, workspace, output, progress, source.Token));
        Assert.Empty(progress.Reports);
        Assert.Equal(0, output.Length);
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report that starts the layout of the first part of a project stops the
    ///     compilation there: the second part is never laid out, no page is placed or drawn, and nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledBetweenParts_WritesNothing()
    {
        // Arrange: a project of three parts, and a callback that cancels when the first part starts its layout
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Layout, Part: 1 });

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => Compiler().Compile(project, workspace.Scope, null, progress, source.Token));

        // Assert: the first part was announced and the second never was, no page was placed, and nothing was written
        Assert.Equal(CompilePhase.Layout, progress.Reports[^1].Phase);
        Assert.DoesNotContain(progress.Reports, report => report is { Phase: CompilePhase.Layout, Part: > 1 });
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.False(progress.Saw(CompilePhase.Rendering));
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report of the first page that the layout places stops the compilation in
    ///     the middle of the page layout: every part was laid out, but no page was drawn and nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledMidPageLayout_WritesNothing()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Pagination, Page: 1 });

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => Compiler().Compile(project, workspace.Scope, null, progress, source.Token));

        // Assert: the layout of the blocks was done, the second page was never placed, no page was drawn, and nothing was written
        Assert.Equal(3, progress.Reports.Count(report => report.Phase == CompilePhase.Layout));
        Assert.Equal(CompilePhase.Pagination, progress.Reports[^1].Phase);
        Assert.Single(progress.Reports, report => report.Phase == CompilePhase.Pagination);
        Assert.False(progress.Saw(CompilePhase.Rendering));
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report of the second page that is drawn stops the compilation while the
    ///     pages are rendered: the third page is never drawn, the file is never checked or written, and nothing is left.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledDuringPageRendering_WritesNothing()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report is { Phase: CompilePhase.Rendering, Page: 2 });

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => Compiler().Compile(project, workspace.Scope, null, progress, source.Token));

        // Assert: the pages were drawn up to the second one, and the later phases never started
        Assert.Equal(2, progress.Reports.Count(report => report.Phase == CompilePhase.Rendering));
        Assert.Equal(CompilePhase.Rendering, progress.Reports[^1].Phase);
        Assert.False(progress.Saw(CompilePhase.Checking));
        Assert.False(progress.Saw(CompilePhase.Writing));
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled while CanvasNet draws the first of two diagrams (when it asks for the data file
    ///     of the chart) ends the compilation with an <see cref="OperationCanceledException"/>, that this is not turned into a
    ///     diagnostic about a diagram that cannot be drawn, that the second diagram's data is never asked for, that no page is
    ///     placed, and that nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledDuringDiagramRendering_WritesNothing()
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
            Compiler(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, source.Token));

        // Assert: the first chart was read, the second never was, the layout did not go on to place a page, and nothing was written
        Assert.Contains(resolver.Opened, reference => reference.EndsWith("first.csv", StringComparison.Ordinal));
        Assert.DoesNotContain(resolver.Opened, reference => reference.EndsWith("second.csv", StringComparison.Ordinal));
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled while the first of two pictures is read stops the layout at the next block:
    ///     the picture of the second block is never read, so a long document stops without drawing every picture that is left.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledAfterFirstPicture_StopsBeforeTheNextBlock()
    {
        // Arrange: two pictures with a paragraph between them, the first of which cancels when it is read
        using var workspace = new CancellationWorkspace();
        var pictures = new MemoryResources().Add("docs/first.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\"><rect width=\"40\" height=\"20\"/></svg>")
            .Add("docs/second.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\"><rect width=\"40\" height=\"20\"/></svg>");
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(pictures, source, reference => reference.EndsWith("first.svg", StringComparison.Ordinal));
        var progress = new RecordingProgress();
        var sources = new[] { new MarkdownSource("docs/pictures.md", "# Pictures\n\n![First](first.svg)\n\nA paragraph between the pictures.\n\n![Second](second.svg)\n") };

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() =>
            Compiler(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, source.Token));

        // Assert: only the first picture was read, no page was placed, and nothing was written
        Assert.Contains(resolver.Opened, reference => reference.EndsWith("first.svg", StringComparison.Ordinal));
        Assert.DoesNotContain(resolver.Opened, reference => reference.EndsWith("second.svg", StringComparison.Ordinal));
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled while the file that the first source includes is read stops the compilation
    ///     before the next source: the file that the second source includes is never asked for, no page is placed, and
    ///     nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledWhileReadingAnInclude_StopsBeforeTheNextSource()
    {
        // Arrange: two sources that include a file each, the first of which cancels when it is read
        using var workspace = new CancellationWorkspace();
        var files = new MemoryResources().Add("docs/first.txt", "one\n").Add("docs/second.txt", "two\n");
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(files, source, reference => reference.EndsWith("first.txt", StringComparison.Ordinal));
        var progress = new RecordingProgress();
        var sources = new[]
        {
            new MarkdownSource("docs/one.md", "# One\n\n```text {include=\"first.txt\"}\n```\n"),
            new MarkdownSource("docs/two.md", "# Two\n\n```text {include=\"second.txt\"}\n```\n")
        };

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() =>
            Compiler(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, source.Token));

        // Assert: only the first file was read, no page was placed, and nothing was written
        Assert.Contains(resolver.Opened, reference => reference.EndsWith("first.txt", StringComparison.Ordinal));
        Assert.DoesNotContain(resolver.Opened, reference => reference.EndsWith("second.txt", StringComparison.Ordinal));
        Assert.False(progress.Saw(CompilePhase.Pagination));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report that the finished file is checked stops the compilation before
    ///     anything is written: the report of the writing is never made, and the destination does not exist.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_CompileCancelledAtChecking_WritesNothing()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report.Phase == CompilePhase.Checking);

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => Compiler().Compile(project, workspace.Scope, null, progress, source.Token));

        // Assert: every page was drawn, the file was never written
        Assert.False(progress.Saw(CompilePhase.Writing));
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }

    /// <summary>
    ///     Proves that a token that is cancelled by the report that comes just before the write (the last chance to stop) ends the
    ///     call without a write: the stream has no bytes, a file that exists at the destination is exactly as it was, and no
    ///     temporary file is left beside it.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    [Theory]
    [InlineData("sources-stream")]
    [InlineData("sources-file")]
    [InlineData("project-stream")]
    [InlineData("project-file")]
    public void PrintMarkLibrary_Cancellation_CompileCancelledAtWriting_LeavesTheDestinationUntouched(string overload)
    {
        // Arrange: a destination that exists already
        using var workspace = new CancellationWorkspace();
        workspace.Write(CancellationWorkspace.OutputPath, "OLD");
        using var output = new MemoryStream();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report.Phase == CompilePhase.Writing);

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => Run(overload, workspace, output, progress, source.Token));

        // Assert: the writing was announced (that is where the cancel was), nothing was written, and the old file is as it was
        Assert.Equal(CompilePhase.Writing, progress.Reports[^1].Phase);
        Assert.Equal(0, output.Length);
        Assert.Equal("OLD", File.ReadAllText(workspace.DestinationOnDisk));
        Assert.Equal([workspace.DestinationOnDisk], workspace.OutputEntries);
    }

    /// <summary>
    ///     Proves the order of the progress reports of a compilation of three parts to a file: one report that the Markdown is
    ///     parsed, one for each part as its layout starts, one for each page that is placed and one for each that is drawn (with
    ///     the part of the page and the page count of the document), one for the checks, and one for the writing, and no
    ///     repeat.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_ProgressReportsPhasesPartsAndPagesInOrder()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        var progress = new RecordingProgress();

        // Act
        var result = Compiler().Compile(project, workspace.Scope, null, progress, TestContext.Current.CancellationToken);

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

        // Assert: the file was written
        Assert.True(File.Exists(workspace.DestinationOnDisk));
    }

    /// <summary>
    ///     Proves that the stream overload ends its reports with the writing, and that the overload that returns the bytes
    ///     writes nothing and so has no report of the writing: its last report is the checking.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_ProgressWritingIsReportedOnlyByTheOverloadsThatWrite()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        using var output = new MemoryStream();
        var streamProgress = new RecordingProgress();
        var bytesProgress = new RecordingProgress();

        // Act
        Compiler().Compile(CancellationWorkspace.LongSources(), output, streamProgress, TestContext.Current.CancellationToken);
        Compiler().Compile(CancellationWorkspace.LongSources(), out _, bytesProgress, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(CompilePhase.Writing, streamProgress.Reports[^1].Phase);
        Assert.Equal(CompilePhase.Checking, bytesProgress.Reports[^1].Phase);
        Assert.False(bytesProgress.Saw(CompilePhase.Writing));
        Assert.Equal("body", bytesProgress.Reports.First(report => report.Phase == CompilePhase.Layout).PartId);
    }

    /// <summary>
    ///     Proves that when the layout has to run again (a cross-reference to an equation that stands below it) the reports of
    ///     the layout and of the pagination are made again for every part and page, as the documentation says, while the
    ///     parsing, the rendering, the checking, and the writing are reported once, and the pages are drawn once, in order.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_ProgressWithAForwardReference_RepeatsLayoutAndPaginationButNotRendering()
    {
        // Arrange: a reference to a label that is defined later, which the layout learns only in a second run
        using var workspace = new CancellationWorkspace();
        var markdown = "# Equations\n\nSee @eq:later.\n\n" + string.Join("\n\n", Enumerable.Range(1, 60).Select(index => $"Filler paragraph {index} with a few words in it.")) + "\n\n$$x$$ {#eq:later}\n";
        var progress = new RecordingProgress();

        // Act
        var bytes = Compiler().Compile([new MarkdownSource("eq.md", markdown)], out var result, progress, TestContext.Current.CancellationToken);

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
    ///     Proves that a progress sink and a token that is never cancelled change nothing in the output: the bytes of every
    ///     overload are those of the call without them.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_ProgressAndToken_DoNotChangeTheBytes()
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        using var source = new CancellationTokenSource();
        var project = workspace.ThreePartProject();
        var sources = CancellationWorkspace.LongSources();
        var plainSources = Compiler().Compile(sources, out _, null, TestContext.Current.CancellationToken);
        var plainProject = Compiler().Compile(project, out _, null, TestContext.Current.CancellationToken);

        // Act
        var observedSources = Compiler().Compile(sources, out _, new RecordingProgress(), source.Token);
        var observedProject = Compiler().Compile(project, out _, new RecordingProgress(), source.Token);
        using var stream = new MemoryStream();
        Compiler().Compile(sources, stream, new RecordingProgress(), source.Token);
        Compiler().Compile(project, workspace.Scope, null, new RecordingProgress(), source.Token);

        // Assert: the same bytes with and without the progress sink and the token, whichever overload wrote them
        Assert.Equal(plainSources, observedSources);
        Assert.Equal(plainProject, observedProject);
        Assert.Equal(plainSources, stream.ToArray());
        Assert.Equal(plainProject, File.ReadAllBytes(workspace.DestinationOnDisk));
    }

    /// <summary>
    ///     Proves that an exception that the progress callback throws ends the compilation with that exception (it is not
    ///     swallowed and not turned into a diagnostic) and that nothing is written.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_ProgressCallbackThrows_PropagatesAndWritesNothing()
    {
        // Arrange: a callback that fails when the first page is drawn
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        var progress = new RecordingProgress(report =>
        {
            if (report is { Phase: CompilePhase.Rendering, Page: 1 })
            {
                throw new InvalidOperationException("the callback failed");
            }
        });

        // Act
        var thrown = Assert.Throws<InvalidOperationException>(() => Compiler().Compile(project, workspace.Scope, null, progress, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("the callback failed", thrown.Message);
        Assert.False(progress.Saw(CompilePhase.Writing));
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
    public async Task PrintMarkLibrary_Cancellation_SharedProject_CancelingOneCompilationLeavesAnotherIntact()
    {
        // Arrange: one project, the bytes of an undisturbed compilation of it, and one compiler shared by both
        using var workspace = new CancellationWorkspace();
        var project = workspace.ThreePartProject();
        var compiler = Compiler();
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

    /// <summary>
    ///     Gets the overloads that write and every phase of them, which the theory of the phases runs.
    /// </summary>
    public static TheoryData<string, CompilePhase> PhaseCases { get; } =
        CancellationCompiler.PhaseCases("sources-stream", "sources-file", "project-stream", "project-file");

    /// <summary>
    ///     Proves that a token that is cancelled by a synchronous progress sink at the first report of any phase (the parsing,
    ///     the layout, the pagination, the rendering, the checking, or the writing) ends the call through the public
    ///     overloads with an <see cref="OperationCanceledException"/> and writes nothing: the stream has no bytes, the file is
    ///     absent and the folder is empty, and no phase after the canceling one is reported.
    /// </summary>
    /// <param name="overload">Which overload is called.</param>
    /// <param name="phase">The phase whose first report cancels.</param>
    [Theory]
    [MemberData(nameof(PhaseCases))]
    public void PrintMarkLibrary_Cancellation_CompileCancelledAtEachPhase_ThrowsAndWritesNothing(string overload, CompilePhase phase) =>
        CancellationCompiler.AssertCancelledAtPhaseWritesNothing(overload, phase);

    /// <summary>
    ///     Proves that the progress reports are made synchronously, in step with the work: with a picture whose file read is
    ///     logged beside the reports, the log shows the report of the layout, then the read of the picture, then the report of
    ///     the first page, and the last report (the writing) is already made when the call returns.
    /// </summary>
    [Fact]
    public void PrintMarkLibrary_Cancellation_ProgressIsSynchronous_ReportsComeInStepWithTheWork()
    {
        // Arrange: one log that both the sink and the resolver write to
        using var workspace = new CancellationWorkspace();
        var log = new List<string>();
        var pictures = new MemoryResources().Add("docs/first.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\"><rect width=\"40\" height=\"20\"/></svg>");
        using var unused = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(pictures, unused, reference =>
        {
            log.Add("open " + reference[(reference.LastIndexOf('/') + 1)..]);
            return false;
        });
        var progress = new RecordingProgress(report => log.Add(report.Phase.ToString()));
        var sources = new[] { new MarkdownSource("docs/pictures.md", "# Pictures\n\n![First](first.svg)\n") };

        // Act
        Compiler(resolver).Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, TestContext.Current.CancellationToken);

        // Assert: each report came before the work of its phase, and the call returned only after the last report
        var layout = log.IndexOf("Layout");
        var open = log.IndexOf("open first.svg");
        var pagination = log.IndexOf("Pagination");
        Assert.True(layout >= 0 && layout < open, "the layout is reported before the picture is read");
        Assert.True(open < pagination, "the picture is read before the first page is reported");
        Assert.Equal("Writing", log[^1]);
    }
}
