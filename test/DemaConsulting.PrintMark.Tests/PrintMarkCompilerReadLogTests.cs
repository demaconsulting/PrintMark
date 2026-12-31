using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the read log of the Compiler unit (<see cref="CompileOptions.ReadLog"/> and
///     <see cref="ProjectOverrides.ReadLog"/>): every kind of file that a load or a compilation reads is recorded by file
///     identity, and the overloads that write a PDF file refuse a path that is one of them and write nothing.
/// </summary>
public class PrintMarkCompilerReadLogTests
{
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\" viewBox=\"0 0 40 20\"><rect width=\"40\" height=\"20\" fill=\"#336699\"/></svg>";

    private const string Values = "a,b\nAlphaItem,3\nBetaItem,5\nGammaItem,2\n";

    private const string Chart = "# Chart\n\n```vega-lite\n{\"data\":{\"url\":\"values.csv\"},\"mark\":{\"type\":\"bar\",\"color\":\"#336699\"},\"encoding\":{\"x\":{\"field\":\"a\",\"type\":\"nominal\"},\"y\":{\"field\":\"b\",\"type\":\"quantitative\"}}}\n```\n";

    private const string FontTheme = "printmark-theme: 1\nfonts: {body: {regular: Body-Regular.otf}}\nstyles: {body: {font: body}}\n";

    /// <summary>
    ///     Gets the kinds of file that a project run reads.
    /// </summary>
    public static TheoryData<string> ProjectKinds => new()
    {
        "project", "defaults", "theme", "theme-extends", "metadata", "attachment", "include", "image", "diagram-data", "font", "markdown"
    };

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static void WriteFont(ScratchDirectory scratch, string relative)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Path.Join(AppContext.BaseDirectory, "Fixtures", "Fonts", "PrintMarkTestCff-Regular.otf"), path, overwrite: true);
    }

    /// <summary>
    ///     Writes the smallest project that reads a kind of file.
    /// </summary>
    /// <returns>The project file to load, and the file of the kind.</returns>
    private static (string ProjectFile, string ReadFile) WriteProject(ScratchDirectory scratch, string kind)
    {
        switch (kind)
        {
            case "project":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                return ("printmark.yaml", "printmark.yaml");
            case "defaults":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "definition.yaml", "input-files: [a.md]\nx-printmark: {project: shared.yaml}\n");
                Write(scratch, "shared.yaml", "printmark: 1\nparts:\n  - {id: body, files: [\"${input-files}\"]}\n");
                return ("definition.yaml", "shared.yaml");
            case "theme":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "t.yaml", "printmark-theme: 1\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                return ("printmark.yaml", "t.yaml");
            case "theme-extends":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "t.yaml", "printmark-theme: 1\nextends: base.yaml\n");
                Write(scratch, "base.yaml", "printmark-theme: 1\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                return ("printmark.yaml", "base.yaml");
            case "metadata":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "meta.yaml", "title: Kept\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nmetadata-files: [meta.yaml]\nfiles: [a.md]\n");
                return ("printmark.yaml", "meta.yaml");
            case "attachment":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "notes.txt", "notes\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\nattachments: {files: [notes.txt]}\n");
                return ("printmark.yaml", "notes.txt");
            case "include":
                Write(scratch, "a.md", "# A\n\n```cs {include=\"inc.cs\"}\n```\n");
                Write(scratch, "inc.cs", "int included = 1;\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                return ("printmark.yaml", "inc.cs");
            case "image":
                Write(scratch, "a.md", "# A\n\n![A picture](pic.svg)\n");
                Write(scratch, "pic.svg", Svg);
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                return ("printmark.yaml", "pic.svg");
            case "diagram-data":
                Write(scratch, "a.md", Chart);
                Write(scratch, "values.csv", Values);
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                return ("printmark.yaml", "values.csv");
            case "font":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "t.yaml", FontTheme);
                WriteFont(scratch, "Body-Regular.otf");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\ntheme: [t.yaml]\n");
                return ("printmark.yaml", "Body-Regular.otf");
            case "markdown":
                Write(scratch, "a.md", "# A\n\nText.\n");
                Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
                return ("printmark.yaml", "a.md");
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of file.");
        }
    }

    /// <summary>
    ///     Proves that every kind of file that loading and compiling a project reads is recorded in the log of the overrides
    ///     and the options, and that a file that the project does not read is not.
    /// </summary>
    [Theory]
    [MemberData(nameof(ProjectKinds))]
    public void PrintMarkCompiler_Compile_ReadLog_EveryKindOfFileTheProjectReads_IsRecorded(string kind)
    {
        // Arrange: a project that reads one kind of file, and a file that it does not read
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var (projectFile, readFile) = WriteProject(scratch, kind);
        Write(scratch, "unrelated.txt", "not read\n");
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act
        var project = PrintMarkProject.Load(scope, projectFile, new ProjectOverrides { ReadLog = log }, TestContext.Current.CancellationToken);
        var pdf = new PrintMarkCompiler(new CompileOptions { ReadLog = log }).Compile(project, out var result);

        // Assert: the compilation succeeded, and the file of the kind is a read file
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        Assert.True(log.Contains(scope, readFile), $"{readFile} should be a read file");
        Assert.False(log.Contains(scope, "unrelated.txt"));
    }

    /// <summary>
    ///     Proves that a project that is loaded without a log of the caller still keeps its reads, which the overloads that
    ///     write a file use.
    /// </summary>
    [Theory]
    [MemberData(nameof(ProjectKinds))]
    public void PrintMarkCompiler_Compile_ProjectToAFileTheProjectRead_ThrowsAndKeepsTheFile(string kind)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var (projectFile, readFile) = WriteProject(scratch, kind);
        var path = Path.Join(scratch.Path, readFile);
        var before = File.ReadAllBytes(path);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, projectFile, null, TestContext.Current.CancellationToken);

        // Act & Assert: the output path is that file, so nothing is written
        var exception = Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(project, scope, readFile));
        Assert.Contains(readFile, exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Proves that a path that is a hard link of a file that the project read is refused too, and that both names keep
    ///     their content (a hard link needs no privilege, so this runs everywhere).
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ProjectToAHardLinkOfAnIncludedFile_ThrowsAndKeepsBothNames()
    {
        // Arrange: a project with an include, and a hard link to the included file
        using var scratch = ScratchDirectory.Create("printmark_test_");
        var (projectFile, _) = WriteProject(scratch, "include");
        var linked = scratch.CanCreateLink(LinkKind.HardLink, out var reason) && scratch.TryCreateLink(LinkKind.HardLink, "link.pdf", "inc.cs", out _, out reason);
        Assert.True(linked, reason);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, projectFile, null, TestContext.Current.CancellationToken);

        // Act & Assert
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(project, scope, "link.pdf"));
        Assert.Equal("int included = 1;\n", File.ReadAllText(Path.Join(scratch.Path, "link.pdf")));
        Assert.Equal("int included = 1;\n", File.ReadAllText(Path.Join(scratch.Path, "inc.cs")));
    }

    /// <summary>
    ///     Proves that compiling sources to the path of an include, a picture, or diagram data throws and writes nothing,
    ///     and that the source file itself (added by the overload) is refused too.
    /// </summary>
    [Theory]
    [InlineData("include", "inc.cs")]
    [InlineData("image", "pic.svg")]
    [InlineData("diagram-data", "values.csv")]
    [InlineData("markdown", "a.md")]
    public void PrintMarkCompiler_Compile_SourcesToAFileTheCompilationRead_ThrowsAndKeepsTheFile(string kind, string readFile)
    {
        // Arrange: Markdown that reads the file, compiled through the scope that also writes the output
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteProject(scratch, kind);
        var path = Path.Join(scratch.Path, readFile);
        var before = File.ReadAllBytes(path);
        using var scope = Scope.Trusted(scratch.Path);
        var sources = new[] { MarkdownSource.FromFile(scope, "a.md") };

        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(sources, scope, readFile));
        Assert.Contains(readFile, exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Proves that a plain compilation records the includes, pictures, diagram data, and theme fonts that it reads in the
    ///     log of the options.
    /// </summary>
    [Theory]
    [InlineData("include", "inc.cs")]
    [InlineData("image", "pic.svg")]
    [InlineData("diagram-data", "values.csv")]
    [InlineData("font", "Body-Regular.otf")]
    public void PrintMarkCompiler_Compile_ReadLog_PlainSourcesRecordWhatTheyRead(string kind, string readFile)
    {
        // Arrange: a plain compilation with the scope as the resolver, and a theme source for the font
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteProject(scratch, kind);
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();
        IReadOnlyList<ThemeSource> themes = kind == "font" ? [ThemeSource.FromFile(scope, "t.yaml")] : [];
        var compiler = new PrintMarkCompiler(new CompileOptions { Resources = scope, ReadLog = log, Themes = themes });

        // Act
        var pdf = compiler.Compile([MarkdownSource.FromFile(scope, "a.md")], out var result);

        // Assert
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        Assert.True(log.Contains(scope, readFile), $"{readFile} should be a read file");
    }

    /// <summary>
    ///     Proves that the log keeps the reads of a project whose file is unusable (a failed project): see the tests of the
    ///     ProjectLoader unit; here only the compilation side of the log is tested.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ReadLog_ProjectWithoutALogOfTheCaller_StillRefusesAReadFile()
    {
        // Arrange: a project loaded without a log of the caller, and a compiler without one
        using var scratch = ScratchDirectory.Create("printmark_test_");
        WriteProject(scratch, "image");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", null, TestContext.Current.CancellationToken);

        // Act & Assert: the project kept its own log, which the overload that writes a file asks
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(project, scope, "pic.svg"));
        Assert.Equal(Svg, File.ReadAllText(Path.Join(scratch.Path, "pic.svg")));
    }

    /// <summary>
    ///     Proves that a theme made by <see cref="ThemeSource.FromFile"/> (a file that the factory read as text) and handed to
    ///     the options is a read file: the overload that writes a file refuses it and keeps it byte for byte.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_SourcesWithAThemeFromFile_ToTheThemeFile_ThrowsAndKeepsTheFile()
    {
        // Arrange: a theme file read into a source, and Markdown to compile
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\nText.\n");
        Write(scratch, "t.yaml", "printmark-theme: 1\n");
        var path = Path.Join(scratch.Path, "t.yaml");
        var before = File.ReadAllBytes(path);
        using var scope = Scope.Trusted(scratch.Path);
        var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [ThemeSource.FromFile(scope, "t.yaml")] });

        // Act & Assert: the output path is the theme file, so nothing is written
        var exception = Assert.Throws<ArgumentException>(() => compiler.Compile([MarkdownSource.FromFile(scope, "a.md")], scope, "t.yaml"));
        Assert.Contains("t.yaml", exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Proves that a theme made by <see cref="ThemeSource.FromFile"/> and handed to the overrides of a project is a read
    ///     file: the overload that writes the project refuses it and keeps it byte for byte.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ProjectWithAThemeFromFileOverride_ToTheThemeFile_ThrowsAndKeepsTheFile()
    {
        // Arrange: a project, and a theme file that the host reads into a source for the overrides
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\nText.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(scratch, "override.yaml", "printmark-theme: 1\n");
        var path = Path.Join(scratch.Path, "override.yaml");
        var before = File.ReadAllBytes(path);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Themes = [ThemeSource.FromFile(scope, "override.yaml")] }, TestContext.Current.CancellationToken);

        // Act & Assert
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        var exception = Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(project, scope, "override.yaml"));
        Assert.Contains("override.yaml", exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Proves that a theme made by <see cref="ThemeSource.FromFile"/> is also recorded in the log that the host keeps, for
    ///     a host that writes its output itself.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ReadLog_ThemeFromFile_IsRecordedInTheLogOfTheCaller()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "t.yaml", "printmark-theme: 1\n");
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();
        var compiler = new PrintMarkCompiler(new CompileOptions { ReadLog = log, Themes = [ThemeSource.FromFile(scope, "t.yaml")] });

        // Act
        var pdf = compiler.Compile([new MarkdownSource("a.md", "# A\n\nText.\n")], out var result);

        // Assert
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        Assert.True(log.Contains(scope, "t.yaml"));
    }

    /// <summary>
    ///     Proves that a theme made by <see cref="ThemeSource.FromHostFile"/> is a read file, handed to the options or to the
    ///     overrides of a project.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrintMarkCompiler_Compile_ThemeFromHostFile_ToTheThemeFile_ThrowsAndKeepsTheFile(bool inProject)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\nText.\n");
        Write(scratch, "printmark.yaml", "printmark: 1\nfiles: [a.md]\n");
        Write(scratch, "host.yaml", "printmark-theme: 1\n");
        var path = Path.Join(scratch.Path, "host.yaml");
        var before = File.ReadAllBytes(path);
        using var scope = Scope.Trusted(scratch.Path);
        var theme = ThemeSource.FromHostFile(scope, "host.yaml");

        // Act & Assert
        if (inProject)
        {
            var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Themes = [theme] }, TestContext.Current.CancellationToken);
            Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(project, scope, "host.yaml"));
        }
        else
        {
            var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [theme] });
            Assert.Throws<ArgumentException>(() => compiler.Compile([MarkdownSource.FromFile(scope, "a.md")], scope, "host.yaml"));
        }

        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Proves that a Markdown file read through one scope is refused as the output of a compilation that writes through
    ///     another scope (another base folder): the source keeps the file, not the text of its path.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MarkdownFromFileOfAnotherScope_ToTheMarkdownFile_ThrowsAndKeepsTheFile()
    {
        // Arrange: the Markdown lies in one folder and the output is written through a scope of another folder
        using var reading = ScratchDirectory.Create("printmark_test_");
        using var writing = ScratchDirectory.Create("printmark_test_");
        Write(reading, "a.md", "# A\n\nText.\n");
        var path = Path.Join(reading.Path, "a.md");
        var before = File.ReadAllBytes(path);
        using var readScope = Scope.Trusted(reading.Path);
        using var writeScope = Scope.Trusted(writing.Path);
        var sources = new[] { MarkdownSource.FromFile(readScope, "a.md") };

        // Act & Assert: the output is named by its full path, which the writing scope accepts
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(sources, writeScope, path));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Proves that a Markdown file read through a resolver (<see cref="MarkdownSource.FromResource"/>) is refused as the
    ///     output of a compilation that writes through another scope, and that Markdown held in memory is not a file.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MarkdownFromResourceOfAnotherScope_ToTheMarkdownFile_ThrowsAndKeepsTheFile()
    {
        // Arrange
        using var reading = ScratchDirectory.Create("printmark_test_");
        using var writing = ScratchDirectory.Create("printmark_test_");
        Write(reading, "a.md", "# A\n\nText.\n");
        var path = Path.Join(reading.Path, "a.md");
        var before = File.ReadAllBytes(path);
        using var readScope = Scope.Trusted(reading.Path);
        using var writeScope = Scope.Trusted(writing.Path);
        var sources = new[] { MarkdownSource.FromResource(readScope, "a.md") };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler().Compile(sources, writeScope, path));
        Assert.Equal(before, File.ReadAllBytes(path));

        // Markdown that the host holds in memory has no file to protect
        var held = new MemoryResources().Add("held.md", "# Held\n");
        var log = new FileReadLog();
        _ = new PrintMarkCompiler(new CompileOptions { Resources = held, ReadLog = log }).Compile([MarkdownSource.FromResource(held, "held.md")], out var result);
        Assert.True(result.Success);
        Assert.False(log.Contains(readScope, "a.md"));
    }

    /// <summary>
    ///     Proves that a compilation that writes no file still records the files that its Markdown sources were read from in
    ///     the log of the options, for a host that writes its output itself.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ReadLog_MarkdownFromFileWithoutAFileOutput_IsRecorded()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", "# A\n\nText.\n");
        using var scope = Scope.Trusted(scratch.Path);
        var log = new FileReadLog();

        // Act
        var pdf = new PrintMarkCompiler(new CompileOptions { ReadLog = log }).Compile([MarkdownSource.FromFile(scope, "a.md")], out var result);

        // Assert
        Assert.NotEmpty(pdf);
        Assert.True(result.Success);
        Assert.True(log.Contains(scope, "a.md"));
    }

    /// <summary>
    ///     Proves that a font that a theme source reads through a resolver of its own is a read file, even when another scope
    ///     writes the output.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_ThemeSourceWithItsOwnResources_ToTheFontFile_ThrowsAndKeepsTheFile()
    {
        // Arrange: the theme and its font are held by a scope of their own, the output is written through another scope
        using var assets = ScratchDirectory.Create("printmark_test_");
        using var writing = ScratchDirectory.Create("printmark_test_");
        WriteFont(assets, "Body-Regular.otf");
        var path = Path.Join(assets.Path, "Body-Regular.otf");
        var before = File.ReadAllBytes(path);
        using var assetScope = Scope.Trusted(assets.Path);
        using var writeScope = Scope.Trusted(writing.Path);
        var theme = new ThemeSource("own", FontTheme) { Resources = assetScope };
        var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [theme] });

        // Act & Assert
        Assert.Throws<ArgumentException>(() => compiler.Compile([new MarkdownSource("a.md", "# A\n\nText.\n")], writeScope, path));
        Assert.Equal(before, File.ReadAllBytes(path));
    }
}
