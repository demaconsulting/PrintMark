using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the per-code severity overrides of the Compiler unit: <see cref="CompileOptions.SeverityOverrides"/>
///     and <see cref="ProjectOverrides.SeverityOverrides"/> on plain sources and on loaded projects, the layers
///     (project file, project overrides, compile options), the interplay with strict mode, and the checks of the options.
/// </summary>
public class PrintMarkCompilerSeverityTests
{
    /// <summary>
    ///     A Markdown text with one character that no font has (PM0035), at line 3.
    /// </summary>
    private const string MissingGlyphMarkdown = "# Intro\n\nA private-use character \uE000 here.\n";

    /// <summary>
    ///     A Markdown text with a link to a file outside the document, which is PM0006 (a warning; an error in a strict project).
    /// </summary>
    private const string FileLinkMarkdown = "# Intro\n\nSee [the other file](other/file.md).\n";

    /// <summary>
    ///     The project file of a strict project with one file.
    /// </summary>
    private const string StrictProject = "printmark: 1\nstrict: true\nfiles: [a.md]\n";

    /// <summary>
    ///     The project file of a project that is not strict, with one file.
    /// </summary>
    private const string LenientProject = "printmark: 1\nfiles: [a.md]\n";

    /// <summary>
    ///     Makes the overrides of one code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="severity">The severity.</param>
    /// <returns>The map.</returns>
    private static Dictionary<string, DiagnosticSeverity> One(string code, DiagnosticSeverity severity) => new() { [code] = severity };

    /// <summary>
    ///     Compiles one Markdown text as plain sources with the given overrides.
    /// </summary>
    /// <param name="markdown">The text of <c>a.md</c>.</param>
    /// <param name="overrides">The overrides of the options, or <see langword="null"/> for none.</param>
    /// <returns>The result.</returns>
    private static CompileResult CompilePlain(string markdown, Dictionary<string, DiagnosticSeverity>? overrides)
    {
        var options = new CompileOptions { CompressStreams = false, SeverityOverrides = overrides ?? [] };
        new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", markdown)], out var result);
        return result;
    }

    /// <summary>
    ///     Writes a project and its Markdown file in a scratch folder, loads the project with the overrides, and compiles it.
    /// </summary>
    /// <param name="yaml">The project file.</param>
    /// <param name="markdown">The text of <c>a.md</c>.</param>
    /// <param name="projectOverrides">The overrides of the project, or <see langword="null"/> for none.</param>
    /// <param name="compilerOptions">The options of the compiler, or <see langword="null"/> for none.</param>
    /// <param name="project">Receives the loaded project.</param>
    /// <returns>The result; null when the project has errors and was not compiled.</returns>
    private static CompileResult? CompileProject(string yaml, string markdown, ProjectOverrides? projectOverrides, CompileOptions? compilerOptions, out PrintMarkProject project)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("a.md", markdown);
        scratch.WriteText("printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        project = PrintMarkProject.Load(scope, "printmark.yaml", projectOverrides);
        if (project.HasErrors)
        {
            return null;
        }

        new PrintMarkCompiler(compilerOptions ?? new CompileOptions { CompressStreams = false }).Compile(project, out var result);
        return result;
    }

    /// <summary>
    ///     Proves that the options lower, raise, and keep the severity of the named code in a compilation of plain sources,
    ///     that <see cref="CompileResult.Success"/> follows the final severity, and that the fallback is still applied.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_PlainSources_RaiseAndLowerTheNamedCode()
    {
        // Act: the natural result, the code raised to an error, and the code lowered to information
        var natural = CompilePlain(MissingGlyphMarkdown, null);
        var raised = CompilePlain(MissingGlyphMarkdown, One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error));
        var lowered = CompilePlain(MissingGlyphMarkdown, One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Info));

        // Assert: the same diagnostic with another severity, and the success follows it
        var warning = Assert.Single(natural.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        var error = Assert.Single(raised.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        var note = Assert.Single(lowered.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(warning with { Severity = DiagnosticSeverity.Error }, error);
        Assert.Equal(warning with { Severity = DiagnosticSeverity.Info }, note);
        Assert.True(natural.Success);
        Assert.False(raised.Success);
        Assert.True(lowered.Success);
    }

    /// <summary>
    ///     Proves that an override changes the severity and never the fallback: the question mark is still drawn for a
    ///     character that no font has, whatever the severity says.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_RaisedCode_StillAppliesTheFallback()
    {
        // Arrange
        var options = new CompileOptions { CompressStreams = false, SeverityOverrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error) };

        // Act
        var bytes = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", MissingGlyphMarkdown)], out var result);

        // Assert: the file is complete although the result is not successful
        Assert.False(result.Success);
        using var readback = PdfReadback.Open(bytes);
        Assert.Contains("A private-use character ? here.", readback.FoldedAllText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an override acts on every diagnostic of its code and on no other code, in one result that has several
    ///     codes.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_ActOnEveryDiagnosticOfTheCodeOnly()
    {
        // Arrange: two links that cannot be followed (PM0006 twice) and a character that no font has (PM0035)
        const string Markdown = "# Intro\n\nSee [one](a/one.md) and [two](b/two.md), and \uE000 here.\n";

        // Act
        var result = CompilePlain(Markdown, One(DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Error));

        // Assert: both links are errors, the glyph stays the warning that it is
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.UnsupportedLinkTarget && d.Severity == DiagnosticSeverity.Error));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Severity);
    }

    /// <summary>
    ///     Proves that a strict project alone makes the unresolved file link an error, and that an override beats strict
    ///     mode downwards: with PM0006 set to warning the same project keeps a warning and the result is successful.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_StrictProject_OverrideLowersWhatStrictRaised()
    {
        // Act: strict alone, then strict with the code lowered by the project overrides, and by the compile options
        var strict = CompileProject(StrictProject, FileLinkMarkdown, null, null, out _);
        var byProject = CompileProject(StrictProject, FileLinkMarkdown, new ProjectOverrides { SeverityOverrides = One(DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Warning) }, null, out _);
        var byOptions = CompileProject(StrictProject, FileLinkMarkdown, null, new CompileOptions { SeverityOverrides = One(DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Warning) }, out _);

        // Assert
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.False(strict.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(byProject!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.True(byProject.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(byOptions!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.True(byOptions.Success);
    }

    /// <summary>
    ///     Proves that a strict project with PM0035 set to warning keeps the missing glyph a warning and the result
    ///     successful, while the other codes of the project still follow strict mode, and the question mark is drawn.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_StrictProject_MissingGlyphWarning_KeepsSuccessAndOthersFollowStrict()
    {
        // Arrange: a missing glyph and a link that cannot be followed, so that one code is named and one is not
        const string Markdown = "# Intro\n\nA \uE000 glyph and [a link](other/file.md).\n";
        var overrides = new ProjectOverrides { SeverityOverrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Warning) };

        // Act
        var result = CompileProject(StrictProject, Markdown, overrides, null, out _);

        // Assert: the named code is a warning, the other follows strict mode, so the result is still not successful
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result!.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Severity);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.False(result.Success);

        // Act: the only problem left is the named code
        var onlyGlyph = CompileProject(StrictProject, MissingGlyphMarkdown, overrides, null, out _);

        // Assert: strict mode does not fail the build for it any more
        Assert.True(onlyGlyph!.Success);
    }

    /// <summary>
    ///     Proves that an override beats strict mode upwards too: a code that strict mode leaves a warning (PM0027) becomes an
    ///     error when named, and the result is not successful.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_StrictProject_OverrideRaisesWhatStrictLeavesAWarning()
    {
        // Arrange: a table of forty columns, which is reported as PM0027 and stays a warning in a strict project
        var grid = "| " + string.Join(" | ", Enumerable.Range(1, 40).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat("---|", 40)) + "\n| " + string.Join(" | ", Enumerable.Repeat("WWWWWWWWWW", 40)) + " |\n";
        var markdown = "# Wide\n\n" + grid;

        // Act
        var strict = CompileProject(StrictProject, markdown, null, null, out _);
        var raised = CompileProject(StrictProject, markdown, new ProjectOverrides { SeverityOverrides = One(DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Error) }, null, out _);
        var lowered = CompileProject(LenientProject, markdown, null, new CompileOptions { SeverityOverrides = One(DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Info) }, out _);

        // Assert
        Assert.All(strict!.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Contains(strict.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.True(strict.Success);
        Assert.All(raised!.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.False(raised.Success);
        Assert.All(lowered!.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.True(lowered.Success);
    }

    /// <summary>
    ///     Proves the reproduction of the review (PM0006): a project file that lowers PM0006 to information never lowers it, with
    ///     or without the strict mode of the host and with or without <c>strict: true</c> in the file. The broken link keeps the
    ///     level that the stage gave it, and one note PM0057 names the code and that level (the compilation reports it, as the
    ///     load had nothing to refuse); without any strict mode the link is a warning and the result is still successful.
    /// </summary>
    /// <param name="fileStrict">Whether the file says <c>strict: true</c>.</param>
    /// <param name="hostStrict">Whether the host asks for strict mode.</param>
    /// <param name="kept">The level that stays.</param>
    [Theory]
    [InlineData(true, true, DiagnosticSeverity.Error)]
    [InlineData(true, false, DiagnosticSeverity.Error)]
    [InlineData(false, true, DiagnosticSeverity.Error)]
    [InlineData(false, false, DiagnosticSeverity.Warning)]
    public void PrintMarkCompiler_SeverityRaiseOnly_ProjectFileLowering_KeepsTheLevel(bool fileStrict, bool hostStrict, DiagnosticSeverity kept)
    {
        // Arrange: the file lowers the broken link to information
        var file = $"printmark: 1\n{(fileStrict ? "strict: true\n" : string.Empty)}severity: {{PM0006: info}}\nfiles: [a.md]\n";

        // Act
        var result = CompileProject(file, FileLinkMarkdown, hostStrict ? new ProjectOverrides { Strict = true } : null, null, out var project);

        // Assert: the project loaded without errors, and the compilation keeps the level and explains the refusal once
        Assert.False(project.HasErrors);
        Assert.Equal(kept, Assert.Single(result!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.Equal(kept != DiagnosticSeverity.Error, result.Success);
        var note = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal((DiagnosticSeverity.Info, "printmark.yaml"), (note.Severity, note.Source));
        Assert.Contains($"sets PM0006 to info, but it stays {(kept == DiagnosticSeverity.Error ? "error" : "warning")}", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the file may raise a code with and without strict mode, also one that strict mode leaves alone: the
    ///     project's own <c>strict: true</c> with a map that raises a code, and a file that is not strict and raises the
    ///     broken link to an error; no note.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityRaiseOnly_ProjectFileRaising_WithAndWithoutOwnStrict_Raises()
    {
        // Arrange: a table of forty columns (PM0027, a warning that strict mode leaves alone)
        var grid = "| " + string.Join(" | ", Enumerable.Range(1, 40).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat("---|", 40)) + "\n| " + string.Join(" | ", Enumerable.Repeat("WWWWWWWWWW", 40)) + " |\n";

        // Act
        var table = CompileProject("printmark: 1\nstrict: true\nseverity: {PM0027: error}\nfiles: [a.md]\n", "# Wide\n\n" + grid, null, null, out _);
        var link = CompileProject("printmark: 1\nseverity: {PM0006: error}\nfiles: [a.md]\n", FileLinkMarkdown, null, null, out _);

        // Assert
        Assert.All(table!.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.Contains(table.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.False(table.Success);
        Assert.DoesNotContain(table.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(link!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.False(link.Success);
        Assert.DoesNotContain(link.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
    }

    /// <summary>
    ///     Proves that the overrides of the host lower the code, with and without the strict mode of the host, whatever the
    ///     file says: the overrides of the project load, and the options of the compiler that compiles a project.
    /// </summary>
    /// <param name="hostStrict">Whether the host asks for strict mode.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrintMarkCompiler_SeverityRaiseOnly_HostOverride_LowersAndNothingIsRefused(bool hostStrict)
    {
        // Arrange: the file lowers the code too, so that the host's level must win over a refused entry
        const string File = "printmark: 1\nseverity: {PM0006: info}\nfiles: [a.md]\n";
        var byProject = new ProjectOverrides { Strict = hostStrict, SeverityOverrides = One(DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Warning) };
        var strict = new ProjectOverrides { Strict = hostStrict };
        var byOptions = new CompileOptions { CompressStreams = false, SeverityOverrides = One(DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Info) };

        // Act
        var lowersInTheLoad = CompileProject(File, FileLinkMarkdown, byProject, null, out _);
        var lowersInTheCompiler = CompileProject(File, FileLinkMarkdown, strict, byOptions, out _);

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(lowersInTheLoad!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.True(lowersInTheLoad.Success);
        Assert.DoesNotContain(lowersInTheLoad.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(lowersInTheCompiler!.Diagnostics, d => d.Code == DiagnosticCodes.UnsupportedLinkTarget).Severity);
        Assert.True(lowersInTheCompiler.Success);
        Assert.DoesNotContain(lowersInTheCompiler.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
    }

    /// <summary>
    ///     Proves that the file may raise a code under the strict mode of the host, also one that strict mode leaves alone
    ///     (a table that is too narrow stays a warning in strict mode), with no note.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityRaiseOnly_ProjectFileRaisingUnderHostStrict_Raises()
    {
        // Arrange: a table of forty columns (PM0027), raised to an error by the file
        var grid = "| " + string.Join(" | ", Enumerable.Range(1, 40).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat("---|", 40)) + "\n| " + string.Join(" | ", Enumerable.Repeat("WWWWWWWWWW", 40)) + " |\n";

        // Act
        var result = CompileProject("printmark: 1\nseverity: {PM0027: error}\nfiles: [a.md]\n", "# Wide\n\n" + grid, new ProjectOverrides { Strict = true }, null, out _);

        // Assert
        Assert.All(result!.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.False(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
    }

    /// <summary>
    ///     Proves that the floor is the level that the stage gives, also for a code that strict mode leaves a warning: the
    ///     file cannot lower the table that is too narrow below the warning it is, with or without the strict mode of the host.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityRaiseOnly_CodeThatStrictLeavesAWarning_StaysAWarning()
    {
        // Arrange: the table of forty columns again, lowered to information by the file
        var grid = "| " + string.Join(" | ", Enumerable.Range(1, 40).Select(i => "C" + i)) + " |\n|" + string.Concat(Enumerable.Repeat("---|", 40)) + "\n| " + string.Join(" | ", Enumerable.Repeat("WWWWWWWWWW", 40)) + " |\n";
        const string File = "printmark: 1\nseverity: {PM0027: info}\nfiles: [a.md]\n";

        // Act
        var held = CompileProject(File, "# Wide\n\n" + grid, new ProjectOverrides { Strict = true }, null, out _);
        var lenient = CompileProject(File, "# Wide\n\n" + grid, null, null, out _);

        // Assert: a warning with the note under the strict mode of the host, and without it
        Assert.All(held!.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Single(held.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.True(held.Success);
        Assert.Contains(lenient!.Diagnostics, d => d.Code == DiagnosticCodes.TableTooNarrow);
        Assert.All(lenient.Diagnostics.Where(d => d.Code == DiagnosticCodes.TableTooNarrow), d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Single(lenient.Diagnostics, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.True(lenient.Success);
    }

    /// <summary>
    ///     Proves the layers for one code: the project file (which only raises), then the overrides of the project, then the
    ///     options of the compiler; the last layer that names the code wins, and the host layers may lower.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_Layers_LastLayerThatNamesTheCodeWins()
    {
        // Arrange: the project file says error; the host overrides say warning; the compile options say info
        const string File = "printmark: 1\nseverity: {PM0035: error}\nfiles: [a.md]\n";
        var projectOverrides = new ProjectOverrides { SeverityOverrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Warning) };
        var compileOptions = new CompileOptions { CompressStreams = false, SeverityOverrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Info) };

        // Act
        var fileOnly = CompileProject(File, MissingGlyphMarkdown, null, null, out _);
        var withProjectOverrides = CompileProject(File, MissingGlyphMarkdown, projectOverrides, null, out _);
        var withAllThree = CompileProject(File, MissingGlyphMarkdown, projectOverrides, compileOptions, out _);

        // Assert
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(fileOnly!.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Severity);
        Assert.False(fileOnly.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(withProjectOverrides!.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Severity);
        Assert.Equal(DiagnosticSeverity.Info, Assert.Single(withAllThree!.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Severity);
        Assert.True(withAllThree.Success);
    }

    /// <summary>
    ///     Proves that a project remembers its overrides, so that compiling it with a compiler that has no options applies
    ///     them to the diagnostics of the compilation.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_LoadedProject_AppliesItsOverridesToTheCompilation()
    {
        // Act: the overrides were given when the project was loaded, not to the compiler
        var result = CompileProject(LenientProject, MissingGlyphMarkdown, new ProjectOverrides { SeverityOverrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error) }, null, out var project);

        // Assert
        Assert.False(project.HasErrors);
        Assert.False(result!.Success);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingGlyph).Severity);
    }

    /// <summary>
    ///     Proves that the options of the compiler also reach the diagnostics of loading: a warning of the load (an unknown
    ///     key) raised to an error in the options is an error of the result, the project is still compiled, and the file
    ///     is produced.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_CompileOptions_RaiseAWarningOfTheLoad()
    {
        // Arrange: the key 'outputs' is unknown, which is PM0013 and a warning of the load
        var options = new CompileOptions { CompressStreams = false, SeverityOverrides = One(DiagnosticCodes.UnknownKey, DiagnosticSeverity.Error) };

        // Act
        var result = CompileProject("printmark: 1\nfiles: [a.md]\noutputs: x\n", "# A\n\nText.\n", null, options, out var project);

        // Assert: the load found no error, the result has one
        Assert.False(project.HasErrors);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(project.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(result!.Diagnostics, d => d.Code == DiagnosticCodes.UnknownKey).Severity);
        Assert.False(result.Success);
    }

    /// <summary>
    ///     Proves that a code that the catalog does not define is refused when the compiler is created, naming the options.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_UndefinedCode_ThrowsWhenTheCompilerIsCreated()
    {
        // Arrange
        var options = new CompileOptions { SeverityOverrides = One("PM9999", DiagnosticSeverity.Info) };

        // Act / Assert
        var exception = Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(options));
        Assert.Equal("options", exception.ParamName);
        Assert.Contains("PM9999", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an undefined severity value is refused when the compiler is created.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_UndefinedSeverity_Throws()
    {
        // Arrange
        var options = new CompileOptions { SeverityOverrides = One(DiagnosticCodes.MissingGlyph, (DiagnosticSeverity)42) };

        // Act / Assert
        Assert.Throws<ArgumentException>(() => new PrintMarkCompiler(options));
    }

    /// <summary>
    ///     Proves that a null dictionary is refused, for the options and for the overrides of a project.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_NullDictionary_Throws()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => new CompileOptions { SeverityOverrides = null! });
        Assert.Throws<ArgumentNullException>(() => new ProjectOverrides { SeverityOverrides = null! });
    }

    /// <summary>
    ///     Proves that a code that the catalog does not define is refused when a project is loaded with the overrides, before
    ///     any file is read.
    /// </summary>
    [Fact]
    public void PrintMarkProject_Load_UndefinedSeverityOverrideCode_Throws()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        scratch.WriteText("printmark.yaml", LenientProject);
        using var scope = Scope.Trusted(scratch.Path);
        var overrides = new ProjectOverrides { SeverityOverrides = One("PM0000", DiagnosticSeverity.Info) };

        // Act / Assert
        Assert.Throws<ArgumentException>(() => PrintMarkProject.Load(scope, "printmark.yaml", overrides, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PrintMarkProject.LoadFiles(scope, ["a.md"], overrides, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that the options keep their own copy: changing the dictionary that was set afterwards has no effect.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_AreCopiedWhenSet()
    {
        // Arrange
        var overrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error);
        var options = new CompileOptions { CompressStreams = false, SeverityOverrides = overrides };
        var compiler = new PrintMarkCompiler(options);

        // Act: change the caller's dictionary after the options and the compiler were made
        overrides[DiagnosticCodes.MissingGlyph] = DiagnosticSeverity.Info;
        overrides["PM9999"] = DiagnosticSeverity.Info;
        compiler.Compile([new MarkdownSource("a.md", MissingGlyphMarkdown)], out var result);

        // Assert: the copy decides
        Assert.Equal(DiagnosticSeverity.Error, options.SeverityOverrides[DiagnosticCodes.MissingGlyph]);
        Assert.Single(options.SeverityOverrides);
        Assert.False(result.Success);
    }

    /// <summary>
    ///     Proves that a compiler with overrides may be shared by several threads: every compilation gives the same result.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_SharedCompiler_GivesTheSameResultOnEveryThread()
    {
        // Arrange
        var compiler = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, SeverityOverrides = One(DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error) });
        var sources = new[] { new MarkdownSource("a.md", MissingGlyphMarkdown) };
        var results = new CompileResult[8];

        // Act
        Parallel.For(0, results.Length, i => compiler.Compile(sources, out results[i]));

        // Assert
        Assert.All(results, result => Assert.False(result.Success));
        Assert.All(results, result => Assert.Equal(results[0].Diagnostics, result.Diagnostics));
    }

    /// <summary>
    ///     Proves that the default (no overrides) changes nothing: the diagnostics equal those of a compiler made without
    ///     the option.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_SeverityOverrides_Default_ChangesNothing()
    {
        // Act
        var plain = new PrintMarkCompiler(new CompileOptions { CompressStreams = false });
        plain.Compile([new MarkdownSource("a.md", MissingGlyphMarkdown)], out var expected);
        var empty = CompilePlain(MissingGlyphMarkdown, []);

        // Assert
        Assert.Equal(expected.Diagnostics, empty.Diagnostics);
        Assert.Empty(new CompileOptions().SeverityOverrides);
        Assert.Empty(new ProjectOverrides().SeverityOverrides);
    }
}
