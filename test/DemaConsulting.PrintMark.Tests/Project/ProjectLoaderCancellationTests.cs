using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the cancellation of the ProjectLoader unit: a token that is cancelled before the load, or while the
///     theme of the project asks for its image, ends the load with an <see cref="OperationCanceledException"/> (never a
///     diagnostic about the file that was being read), and the same loads with a live token return the project.
/// </summary>
public class ProjectLoaderCancellationTests
{
    /// <summary>
    ///     A theme that draws the image <c>logo.png</c> on every page of the default template.
    /// </summary>
    private const string LogoTheme = "printmark-theme: 1\npage-templates:\n  default:\n    layers:\n      - {id: logo, kind: image, src: logo.png, box: {left: 10, top: 10, width: 30, height: 30}}\n";

    /// <summary>
    ///     A theme that names the font file <c>fonts/brand.ttf</c> for the family Brand and no image.
    /// </summary>
    private const string FontTheme = "printmark-theme: 1\nfonts:\n  Brand:\n    regular: fonts/brand.ttf\nstyles:\n  body: {font: Brand}\n";

    /// <summary>
    ///     Proves that the loader checks the token before it reads anything: three loads that would return a project for a live
    ///     token throw for a cancelled one, and the same files load for a live token.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_CancelledBeforeTheLoad_ThrowsWhereALiveTokenLoads()
    {
        // Arrange: a project and a Markdown file that load without a problem
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md]}\n");
        workspace.Write("a.md", "# A\n");
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act
        var live = ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), TestContext.Current.CancellationToken);
        var liveFiles = ProjectLoader.LoadFiles(workspace.Scope, ["a.md"], new ProjectOverrides(), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(live.HasErrors);
        Assert.False(liveFiles.HasErrors);
        Assert.ThrowsAny<OperationCanceledException>(() => ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), source.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => ProjectLoader.Load(workspace.Scope, workspace.Scope, "printmark.yaml", new ProjectOverrides(), source.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => ProjectLoader.LoadFiles(workspace.Scope, ["a.md"], new ProjectOverrides(), source.Token));
    }

    /// <summary>
    ///     Proves that the loader notices a token that is cancelled while it reads the theme (the resolver of the theme source
    ///     cancels when it is asked for the image of the page layer) and ends the load, for the loader of a list of files as
    ///     well as for the loader of a project file.
    /// </summary>
    /// <param name="files">Whether the project is a list of files (otherwise a project file).</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProjectLoader_Load_CancelledByTheThemeStage_Throws(bool files)
    {
        // Arrange
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md]}\n");
        workspace.Write("a.md", "# A\n");
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(new MemoryResources(), source);
        var overrides = new ProjectOverrides { Themes = [new ThemeSource("logo", LogoTheme) { Resources = resolver }] };

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => _ = files
            ? ProjectLoader.LoadFiles(workspace.Scope, ["a.md"], overrides, source.Token)
            : ProjectLoader.Load(workspace.Scope, "printmark.yaml", overrides, source.Token));
        Assert.NotEmpty(resolver.Opened);
    }

    /// <summary>
    ///     Proves that the parse of the front matter, which the load runs to layer the metadata, is cancelled by the token of the
    ///     load: a seam that cancels the live token when the parser reaches its check for the second of three files stops the
    ///     load there, with the third file never parsed, for a list of files as well as for a project file, where a load with no
    ///     cancellation reaches the parser check once for each file. A load that kept the token from the parser would parse all
    ///     three files (the seam would see three checks, or none).
    /// </summary>
    /// <param name="files">Whether the project is a list of files (otherwise a project file).</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProjectLoader_Load_CancelledAtTheParserCheckOfTheMetadata_ParsesNoFurtherFile(bool files)
    {
        // Arrange: three files in one part, a live token, and a seam that cancels at the second parser check
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md, b.md, c.md]}\n");
        workspace.Write("a.md", "# A\n");
        workspace.Write("b.md", "# B\n");
        workspace.Write("c.md", "# C\n");
        using var source = new CancellationTokenSource();
        var live = new List<string>();
        var reached = new List<string>();
        void Seam(string name)
        {
            reached.Add(name);
            if (name == CompileControl.Checkpoints.ParseSource && reached.Count(item => item == name) == 2)
            {
                source.Cancel();
            }
        }

        // Act
        _ = files
            ? ProjectLoader.LoadFiles(workspace.Scope, ["a.md", "b.md", "c.md"], new ProjectOverrides(), TestContext.Current.CancellationToken, live.Add)
            : ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), TestContext.Current.CancellationToken, live.Add);
        Assert.ThrowsAny<OperationCanceledException>(() => _ = files
            ? ProjectLoader.LoadFiles(workspace.Scope, ["a.md", "b.md", "c.md"], new ProjectOverrides(), source.Token, Seam)
            : ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), source.Token, Seam));

        // Assert: one parser check for each file when nothing cancels; cancelled at the second, the load read all three files
        // (they are read before the metadata) and stopped in the parser right there
        Assert.Equal(3, live.Count(name => name == CompileControl.Checkpoints.ParseSource));
        Assert.Equal(2, reached.Count(name => name == CompileControl.Checkpoints.ParseSource));
        Assert.Equal(CompileControl.Checkpoints.ParseSource, reached[^1]);
    }

    /// <summary>
    ///     Proves that the check before each part is what ends the load of the third part of three: a seam that cancels the
    ///     live token when that check is reached for the second part stops the load there, with no file of the second part
    ///     read (the check before a file is not reached), where a load with no cancellation reaches the check once for each
    ///     part.
    /// </summary>
    [Fact]
    public void ProjectLoader_Load_CancelledAtThePartCheck_ReadsNoFileOfTheNextPart()
    {
        // Arrange: three content parts of one file each, a live token, and a seam that cancels at the second part check
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: one, files: [a.md]}\n  - {id: two, files: [b.md]}\n  - {id: three, files: [c.md]}\n");
        workspace.Write("a.md", "# A\n");
        workspace.Write("b.md", "# B\n");
        workspace.Write("c.md", "# C\n");
        using var source = new CancellationTokenSource();
        var live = new List<string>();
        var reached = new List<string>();

        // Act
        var project = ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), TestContext.Current.CancellationToken, live.Add);
        Assert.ThrowsAny<OperationCanceledException>(() => ProjectLoader.Load(
            workspace.Scope,
            "printmark.yaml",
            new ProjectOverrides(),
            source.Token,
            name =>
            {
                reached.Add(name);
                if (name == CompileControl.Checkpoints.LoadPart && reached.Count(item => item == name) == 2)
                {
                    source.Cancel();
                }
            }));

        // Assert: a part check and a file check for each part when nothing cancels (then the metadata parse checks each of the
        // three files); cancelled at the second part, the load reached the file of the first part and nothing of the second
        Assert.False(project.HasErrors);
        Assert.Equal(
            [.. Enumerable.Repeat((string[])[CompileControl.Checkpoints.LoadPart, CompileControl.Checkpoints.LoadFile], 3).SelectMany(pair => pair), .. Enumerable.Repeat(CompileControl.Checkpoints.ParseSource, 3)],
            live);
        Assert.Equal([CompileControl.Checkpoints.LoadPart, CompileControl.Checkpoints.LoadFile, CompileControl.Checkpoints.LoadPart], reached);
    }

    /// <summary>
    ///     Proves that the check before each file is what ends the load of the third file of three: a seam that cancels the
    ///     live token when that check is reached for the second file stops the load there, with no later check reached (no
    ///     further file is read), for a list of files as well as for a project file, where a load with no cancellation reaches
    ///     the check once for each file.
    /// </summary>
    /// <param name="files">Whether the project is a list of files (otherwise a project file).</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProjectLoader_Load_CancelledAtTheFileCheck_ReadsNoFurtherFile(bool files)
    {
        // Arrange: three files in one part, a live token, and a seam that cancels at the second file check
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md, b.md, c.md]}\n");
        workspace.Write("a.md", "# A\n");
        workspace.Write("b.md", "# B\n");
        workspace.Write("c.md", "# C\n");
        using var source = new CancellationTokenSource();
        var live = new List<string>();
        var reached = new List<string>();
        void Seam(string name)
        {
            reached.Add(name);
            if (name == CompileControl.Checkpoints.LoadFile && reached.Count(item => item == name) == 2)
            {
                source.Cancel();
            }
        }

        // Act
        _ = files
            ? ProjectLoader.LoadFiles(workspace.Scope, ["a.md", "b.md", "c.md"], new ProjectOverrides(), TestContext.Current.CancellationToken, live.Add)
            : ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), TestContext.Current.CancellationToken, live.Add);
        Assert.ThrowsAny<OperationCanceledException>(() => _ = files
            ? ProjectLoader.LoadFiles(workspace.Scope, ["a.md", "b.md", "c.md"], new ProjectOverrides(), source.Token, Seam)
            : ProjectLoader.Load(workspace.Scope, "printmark.yaml", new ProjectOverrides(), source.Token, Seam));

        // Assert: one file check for each file when nothing cancels; cancelled at the second, the load stopped right there
        Assert.Equal(3, live.Count(name => name == CompileControl.Checkpoints.LoadFile));
        Assert.Equal([CompileControl.Checkpoints.LoadPart, CompileControl.Checkpoints.LoadFile, CompileControl.Checkpoints.LoadFile], reached);
    }

    /// <summary>
    ///     Proves that the loader notices a token that is cancelled while it reads the font files of the theme (the resolver
    ///     of the theme source cancels when it is asked for the font file, which is the last file that the load reads: the
    ///     theme has no layer image), so that the checks that follow the fonts are what ends the load, not a later read.
    /// </summary>
    /// <param name="files">Whether the project is a list of files (otherwise a project file).</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProjectLoader_Load_CancelledByTheFontStage_Throws(bool files)
    {
        // Arrange: a theme that names a font file, which is asked for through a resolver that cancels
        using var workspace = new CancellationWorkspace();
        workspace.Write("printmark.yaml", "printmark: 1\nparts:\n  - {id: body, files: [a.md]}\n");
        workspace.Write("a.md", "# A\n");
        using var source = new CancellationTokenSource();
        var resolver = new CancelOnOpenResolver(new MemoryResources(), source);
        var overrides = new ProjectOverrides { Themes = [new ThemeSource("brand", FontTheme) { Resources = resolver }] };

        // Act / Assert: the load ends with the cancellation although the font that is missing is only a diagnostic
        Assert.ThrowsAny<OperationCanceledException>(() => _ = files
            ? ProjectLoader.LoadFiles(workspace.Scope, ["a.md"], overrides, source.Token)
            : ProjectLoader.Load(workspace.Scope, "printmark.yaml", overrides, source.Token));
        Assert.NotEmpty(resolver.Opened);
    }
}
