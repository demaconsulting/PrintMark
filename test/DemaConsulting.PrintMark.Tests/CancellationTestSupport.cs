using System.Diagnostics.CodeAnalysis;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     A progress sink for the tests of cancellation: it records every report in call order and then runs an action, so
///     that a test can cancel a token (or throw) at a chosen report, which is deterministic because the compiler reports
///     synchronously on the compiling thread.
/// </summary>
internal sealed class RecordingProgress : IProgress<CompileProgress>
{
    /// <summary>
    ///     The action that runs after a report is recorded, or <see langword="null"/> for none.
    /// </summary>
    private readonly Action<CompileProgress>? _onReport;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RecordingProgress"/> class.
    /// </summary>
    /// <param name="onReport">What to do after each report is recorded, or <see langword="null"/> for nothing.</param>
    public RecordingProgress(Action<CompileProgress>? onReport = null)
    {
        _onReport = onReport;
    }

    /// <summary>
    ///     Gets the reports in the order they were made.
    /// </summary>
    public List<CompileProgress> Reports { get; } = [];

    /// <summary>
    ///     Makes a sink that cancels a token source when a report matches.
    /// </summary>
    /// <param name="source">The source to cancel.</param>
    /// <param name="when">Tells whether the report is the one to cancel at.</param>
    /// <returns>The sink.</returns>
    public static RecordingProgress CancelWhen(CancellationTokenSource source, Func<CompileProgress, bool> when) =>
        new(report =>
        {
            if (when(report))
            {
                source.Cancel();
            }
        });

    /// <inheritdoc/>
    public void Report(CompileProgress value)
    {
        Reports.Add(value);
        _onReport?.Invoke(value);
    }

    /// <summary>
    ///     Tells whether a phase was reported at all.
    /// </summary>
    /// <param name="phase">The phase.</param>
    /// <returns><see langword="true"/> when at least one report is of the phase.</returns>
    public bool Saw(CompilePhase phase) => Reports.Any(report => report.Phase == phase);
}

/// <summary>
///     A resolver that cancels a token source when a chosen reference is opened and then answers like the resolver it wraps:
///     the deterministic trigger for canceling in the middle of reading a file (the data of a diagram, the image of a
///     theme) without any timing.
/// </summary>
internal sealed class CancelOnOpenResolver : IResourceResolver
{
    /// <summary>
    ///     The resolver that answers.
    /// </summary>
    private readonly IResourceResolver _inner;

    /// <summary>
    ///     The source that is cancelled.
    /// </summary>
    private readonly CancellationTokenSource _source;

    /// <summary>
    ///     Tells whether a reference is the one that cancels.
    /// </summary>
    private readonly Func<string, bool> _when;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CancelOnOpenResolver"/> class.
    /// </summary>
    /// <param name="inner">The resolver that answers.</param>
    /// <param name="source">The source to cancel.</param>
    /// <param name="when">Tells whether a reference is the one that cancels, or <see langword="null"/> for every reference.</param>
    public CancelOnOpenResolver(IResourceResolver inner, CancellationTokenSource source, Func<string, bool>? when = null)
    {
        _inner = inner;
        _source = source;
        _when = when ?? (_ => true);
    }

    /// <summary>
    ///     Gets the references that were asked for, in order.
    /// </summary>
    public List<string> Opened { get; } = [];

    /// <inheritdoc/>
    public bool TryOpen(string reference, ContentLocation referrer, [NotNullWhen(true)] out Resource? resource, out PathDecision decision)
    {
        Opened.Add(reference);
        if (_when(reference))
        {
            _source.Cancel();
        }

        return _inner.TryOpen(reference, referrer, out resource, out decision);
    }
}

/// <summary>
///     The compiler and the six overloads of <c>Compile</c> as the cancellation tests call them, shared by the unit tests of the
///     Compiler and the system tests of the library so that each calls the same thing in the same way.
/// </summary>
internal static class CancellationCompiler
{
    /// <summary>
    ///     The names of the six overloads of <c>Compile</c>, as <see cref="Run"/> knows them.
    /// </summary>
    public static readonly string[] Overloads = ["sources-stream", "sources-file", "sources-bytes", "project-stream", "project-file", "project-bytes"];

    /// <summary>
    ///     Makes the compiler of the tests, with the fixed date and uncompressed streams so that the bytes are comparable.
    /// </summary>
    /// <param name="resources">The resolver of the content, or <see langword="null"/> for none.</param>
    /// <returns>The compiler.</returns>
    public static PrintMarkCompiler Create(IResourceResolver? resources = null) =>
        new(new CompileOptions { CompressStreams = false, CreationDate = CancellationWorkspace.FixedDate, Resources = resources });

    /// <summary>
    ///     Tells whether an overload writes the PDF file (to a stream or a file) and so reports the writing.
    /// </summary>
    /// <param name="overload">The name of the overload.</param>
    /// <returns><see langword="false"/> for the two overloads that return the bytes.</returns>
    public static bool Writes(string overload) => !overload.EndsWith("-bytes", StringComparison.Ordinal);

    /// <summary>
    ///     Makes the cases of a test over the phases at which a compilation can be cancelled: every overload with every phase
    ///     that it reports (the overloads that return the bytes never report the writing).
    /// </summary>
    /// <param name="overloads">The overloads to use, or <see langword="null"/> for all six.</param>
    /// <returns>The cases: the overload and the phase.</returns>
    public static TheoryData<string, CompilePhase> PhaseCases(params string[] overloads)
    {
        var cases = new TheoryData<string, CompilePhase>();
        foreach (var overload in overloads.Length == 0 ? Overloads : overloads)
        {
            foreach (var phase in Enum.GetValues<CompilePhase>().Where(phase => phase != CompilePhase.Writing || Writes(overload)))
            {
                cases.Add(overload, phase);
            }
        }

        return cases;
    }

    /// <summary>
    ///     Calls one of the six overloads of <c>Compile</c> with a progress sink and a token.
    /// </summary>
    /// <param name="overload">Which one: <c>sources-stream</c>, <c>sources-file</c>, <c>sources-bytes</c>, <c>project-stream</c>, <c>project-file</c>, or <c>project-bytes</c>.</param>
    /// <param name="workspace">The workspace whose scope and output folder are used.</param>
    /// <param name="stream">The stream of the stream overloads.</param>
    /// <param name="progress">The progress sink, or <see langword="null"/>.</param>
    /// <param name="token">The token.</param>
    /// <returns>The bytes of the overloads that return them, or <see langword="null"/>.</returns>
    public static byte[]? Run(string overload, CancellationWorkspace workspace, Stream stream, IProgress<CompileProgress>? progress, CancellationToken token)
    {
        var compiler = Create();
        var sources = CancellationWorkspace.LongSources();
        switch (overload)
        {
            case "sources-stream":
                compiler.Compile(sources, stream, progress, token);
                return null;
            case "sources-file":
                compiler.Compile(sources, workspace.Scope, CancellationWorkspace.OutputPath, progress, token);
                return null;
            case "sources-bytes":
                return compiler.Compile(sources, out _, progress, token);
            case "project-stream":
                compiler.Compile(workspace.ThreePartProject(), stream, progress, token);
                return null;
            case "project-file":
                compiler.Compile(workspace.ThreePartProject(), workspace.Scope, null, progress, token);
                return null;
            case "project-bytes":
                return compiler.Compile(workspace.ThreePartProject(), out _, progress, token);
            default:
                throw new ArgumentOutOfRangeException(nameof(overload), overload, "Unknown overload.");
        }
    }

    /// <summary>
    ///     Cancels a compilation at the first report of a phase, with a progress sink that cancels synchronously, and checks
    ///     what is left: the call threw an <see cref="OperationCanceledException"/>, the canceling report was the last one
    ///     (no later phase was reported), and nothing was written (no stream bytes, no file, no temporary file).
    /// </summary>
    /// <param name="overload">The overload to call.</param>
    /// <param name="phase">The phase whose first report cancels.</param>
    public static void AssertCancelledAtPhaseWritesNothing(string overload, CompilePhase phase)
    {
        // Arrange: a sink that cancels the token when the phase is reported
        using var workspace = new CancellationWorkspace();
        using var output = new MemoryStream();
        using var source = new CancellationTokenSource();
        var progress = RecordingProgress.CancelWhen(source, report => report.Phase == phase);

        // Act
        Assert.ThrowsAny<OperationCanceledException>(() => Run(overload, workspace, output, progress, source.Token));

        // Assert: the work stopped at that report, and nothing was written or left
        Assert.Equal(phase, progress.Reports[^1].Phase);
        Assert.DoesNotContain(progress.Reports, report => report.Phase > phase);
        Assert.Equal(0, output.Length);
        Assert.False(File.Exists(workspace.DestinationOnDisk));
        Assert.True(workspace.OutputIsEmpty());
    }
}

/// <summary>
///     A scratch folder for the tests of cancellation, with a folder for the output that starts empty, so that a test can
///     prove that a cancelled compilation left no file and no temporary file there, and with the documents that the tests
///     compile.
/// </summary>
internal sealed class CancellationWorkspace : IDisposable
{
    /// <summary>
    ///     The folder that receives the output, which exists and is empty until something is written.
    /// </summary>
    public const string OutputFolder = "out";

    /// <summary>
    ///     The path of the output file of the tests.
    /// </summary>
    public const string OutputPath = "out/doc.pdf";

    /// <summary>
    ///     The fixed date that makes the bytes of two compilations comparable.
    /// </summary>
    public static readonly DateTimeOffset FixedDate = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <summary>
    ///     The scratch folder.
    /// </summary>
    private readonly ScratchDirectory _scratch = ScratchDirectory.Create("printmark_cancel_");

    /// <summary>
    ///     Initializes a new instance of the <see cref="CancellationWorkspace"/> class and makes the empty output folder.
    /// </summary>
    public CancellationWorkspace()
    {
        _scratch.CreateFolder(OutputFolder);
    }

    /// <summary>
    ///     Gets the scope over the scratch folder.
    /// </summary>
    public Scope Scope => _scratch.Scope;

    /// <summary>
    ///     Gets the path of the output file on disk.
    /// </summary>
    public string DestinationOnDisk => Path.Join(_scratch.Path, OutputFolder, "doc.pdf");

    /// <summary>
    ///     Gets the names of everything in the output folder, files and folders alike (a temporary file included).
    /// </summary>
    public string[] OutputEntries => Directory.GetFileSystemEntries(Path.Join(_scratch.Path, OutputFolder));

    /// <summary>
    ///     Writes a text file of the workspace.
    /// </summary>
    /// <param name="relative">The path in the workspace.</param>
    /// <param name="text">The text.</param>
    public void Write(string relative, string text) => _scratch.WriteText(relative, text);

    /// <summary>
    ///     Writes a project of three content parts (<c>one</c>, <c>two</c>, and <c>three</c>), each of several pages, and
    ///     returns the loaded project.
    /// </summary>
    /// <returns>The project, without errors.</returns>
    public PrintMarkProject ThreePartProject()
    {
        Write("printmark.yaml", $"printmark: 1\noutput: {OutputPath}\nparts:\n  - {{id: one, files: [one.md]}}\n  - {{id: two, files: [two.md]}}\n  - {{id: three, files: [three.md]}}\n");
        Write("one.md", LongMarkdown("One"));
        Write("two.md", LongMarkdown("Two"));
        Write("three.md", LongMarkdown("Three"));
        var project = PrintMarkProject.Load(Scope, "printmark.yaml", null, TestContext.Current.CancellationToken);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(diagnostic => diagnostic.Message)));
        return project;
    }

    /// <summary>
    ///     Makes the sources of a document of several pages.
    /// </summary>
    /// <returns>One source, whose text takes several pages.</returns>
    public static MarkdownSource[] LongSources() => [new MarkdownSource("long.md", LongMarkdown("Long"))];

    /// <summary>
    ///     Makes the Markdown of a document that takes several pages.
    /// </summary>
    /// <param name="title">The title, which is the heading of the first page.</param>
    /// <returns>The Markdown text.</returns>
    public static string LongMarkdown(string title) =>
        $"# {title}\n\n" + string.Join(
            "\n\n",
            Enumerable.Range(1, 45).Select(index => $"Paragraph {index} of {title}: the quick brown fox jumps over the lazy dog, and then it does so again to fill the line."));

    /// <summary>
    ///     Tells whether the output folder is exactly as the workspace made it: nothing in it.
    /// </summary>
    /// <returns><see langword="true"/> when there is no file and no folder in the output folder.</returns>
    public bool OutputIsEmpty() => OutputEntries.Length == 0;

    /// <inheritdoc/>
    public void Dispose() => _scratch.Dispose();
}
