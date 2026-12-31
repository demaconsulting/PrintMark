using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the cancellation of the MarkdownParser unit: a token that is cancelled before the parse, or while the
///     file of an include is read, ends the parse with an <see cref="OperationCanceledException"/> at the next source, and
///     the same sources parse with a live token.
/// </summary>
public class MarkdownParserCancellationTests
{
    /// <summary>
    ///     Makes two sources, each of which includes a file as a listing.
    /// </summary>
    /// <returns>The two sources.</returns>
    private static MarkdownSource[] TwoSourcesWithIncludes() =>
    [
        new("one.md", "# One\n\n```text {include=\"first.txt\"}\n```\n"),
        new("two.md", "# Two\n\n```text {include=\"second.txt\"}\n```\n")
    ];

    /// <summary>
    ///     Proves that a token that is cancelled before the parse ends it with an
    ///     <see cref="OperationCanceledException"/> where the same call with a live token returns the document.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CancelledToken_ThrowsWhereALiveTokenParses()
    {
        // Arrange: a token that is cancelled, and one that is not
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        MarkdownSource[] sources = [new("a.md", "# A\n\nText.\n")];

        // Act
        var live = MarkdownParser.Parse(sources, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the live token parses, the cancelled one throws before any block is made
        Assert.NotEmpty(live.Document.Blocks);
        Assert.ThrowsAny<OperationCanceledException>(() => MarkdownParser.Parse(sources, cancellationToken: cancelled.Token));
    }

    /// <summary>
    ///     Proves that a token that is cancelled while the file of the first source's include is read stops the parse before
    ///     the second source: the file that the second source includes is never asked for, so a document of many sources stops
    ///     at the next source rather than reading the files that are left.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CancelledWhileReadingAnInclude_StopsBeforeTheNextSource()
    {
        // Arrange: the resolver cancels when the first file is opened
        using var source = new CancellationTokenSource();
        var files = new MemoryResources().Add("first.txt", "one\n").Add("second.txt", "two\n");
        var resolver = new CancelOnOpenResolver(files, source, reference => reference.EndsWith("first.txt", StringComparison.Ordinal));

        // Act
        var live = MarkdownParser.Parse(TwoSourcesWithIncludes(), includes: new IncludeReader(new MemoryResources().Add("first.txt", "one\n").Add("second.txt", "two\n")), cancellationToken: TestContext.Current.CancellationToken);
        Assert.ThrowsAny<OperationCanceledException>(() =>
            MarkdownParser.Parse(TwoSourcesWithIncludes(), includes: new IncludeReader(resolver), cancellationToken: source.Token));

        // Assert: the first file was read, the second never, and a live token reads both
        Assert.Equal(2, live.Document.Blocks.Count(block => block is CodeBlock));
        Assert.Single(resolver.Opened);
        Assert.EndsWith("first.txt", resolver.Opened[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the check before each source is parsed is what ends the parse of the third source of three: a seam that
    ///     cancels the live token when that check is reached for the second source stops the parse there, with no later check
    ///     reached and no include read (a source reaches its includes only after every source is parsed), where a parse with
    ///     no cancellation reaches the check once for each source.
    /// </summary>
    [Fact]
    public void MarkdownParser_Parse_CancelledAtThePerSourceCheck_ParsesNoFurtherSourceAndReadsNoInclude()
    {
        // Arrange: three sources that include a file each, a live token, and a seam that cancels at the second per-source check
        MarkdownSource[] sources =
        [
            new("one.md", "# One\n\n```text {include=\"first.txt\"}\n```\n"),
            new("two.md", "# Two\n\n```text {include=\"second.txt\"}\n```\n"),
            new("three.md", "# Three\n\n```text {include=\"third.txt\"}\n```\n")
        ];
        var files = new MemoryResources().Add("first.txt", "one\n").Add("second.txt", "two\n").Add("third.txt", "three\n");
        using var source = new CancellationTokenSource();
        var live = new List<string>();
        var reached = new List<string>();
        var resolver = new CancelOnOpenResolver(files, source, _ => false);

        // Act: a live parse counts the checks; the canceling parse stops at the second
        MarkdownParser.Parse(sources, includes: new IncludeReader(files), cancellationToken: TestContext.Current.CancellationToken, checkpoint: live.Add);
        Assert.ThrowsAny<OperationCanceledException>(() => MarkdownParser.Parse(
            sources,
            includes: new IncludeReader(resolver),
            cancellationToken: source.Token,
            checkpoint: name =>
            {
                reached.Add(name);
                if (reached.Count == 2)
                {
                    source.Cancel();
                }
            }));

        // Assert: one check per source when nothing cancels; when the seam cancels at the second, the parse stops there and reads nothing
        Assert.Equal(3, live.Count(name => name == CompileControl.Checkpoints.ParseSource));
        Assert.Equal([CompileControl.Checkpoints.ParseSource, CompileControl.Checkpoints.ParseSource], reached);
        Assert.Empty(resolver.Opened);
    }
}
