using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the ProjectFile unit: the native project schema, the parts, path resolution, and the diagnostics.
/// </summary>
public class ProjectFileTests
{
    private static (ProjectFile? Model, List<Diagnostic> Diagnostics) Parse(string yaml, string path = "proj/printmark.yaml")
    {
        var diagnostics = new List<Diagnostic>();
        var root = Assert.IsType<YamlMap>(YamlReader.Read(yaml, path, diagnostics));
        Assert.Empty(diagnostics);
        return (ProjectFile.Parse(root, path, diagnostics), diagnostics);
    }

    /// <summary>
    ///     Proves that <c>link-base-url</c> is read for links to files outside the document and must be an absolute web
    ///     address.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_LinkBaseUrl_IsReadAndValidated()
    {
        // Act
        var (good, goodDiagnostics) = Parse("printmark: 1\nlink-base-url: https://example.com/repo/blob/main/\nfiles: [a.md]\n");
        var (bad, badDiagnostics) = Parse("printmark: 1\nlink-base-url: relative/path\nfiles: [a.md]\n");

        // Assert
        Assert.NotNull(good);
        Assert.Empty(goodDiagnostics);
        Assert.Equal("https://example.com/repo/blob/main/", good.LinkBaseUrl);
        Assert.Equal("proj", good.LinkRootFolder);
        Assert.Null(bad);
        Assert.Contains(badDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("link-base-url", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that <c>document-wide-links</c> is read as a switch that is on when the key is absent, and that a value that
    ///     is not true or false is an error.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_DocumentWideLinks_IsReadAndDefaultsOn()
    {
        // Act
        var (absent, _) = Parse("printmark: 1\nfiles: [a.md]\n");
        var (off, offDiagnostics) = Parse("printmark: 1\ndocument-wide-links: false\nfiles: [a.md]\n");
        var (on, onDiagnostics) = Parse("printmark: 1\ndocument-wide-links: true\nfiles: [a.md]\n");
        var (bad, badDiagnostics) = Parse("printmark: 1\ndocument-wide-links: maybe\nfiles: [a.md]\n");

        // Assert
        Assert.True(absent!.DocumentWideLinks);
        Assert.False(off!.DocumentWideLinks);
        Assert.Empty(offDiagnostics);
        Assert.True(on!.DocumentWideLinks);
        Assert.Empty(onDiagnostics);
        Assert.Null(bad);
        Assert.Contains(badDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("document-wide-links", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a complete project file is bound with paths resolved against the project folder.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_CompleteFile_BindsAllKeysAndResolvesPaths()
    {
        // Arrange: a project that uses most keys
        const string yaml = """
            printmark: 1
            output: "out/{title}.pdf"
            language: de-DE
            metadata-files: [meta/title.txt, "${.}/more.yaml"]
            metadata: {title: T, version: "1.0"}
            theme: [themes/a.yaml]
            overrides: {typography: {justify: true}}
            resource-path: [., ../images]
            heading-numbers: {enabled: true}
            strict: true
            parts:
              - {id: one, files: [a.md, "ch/*.md"]}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal("proj", model.Folder);
        Assert.Equal("out/{title}.pdf", model.Output);
        Assert.Equal("de-DE", model.Language);
        Assert.Equal(["proj/meta/title.txt", "proj/more.yaml"], model.MetadataFiles);
        Assert.Equal(["proj/themes/a.yaml"], model.ThemeFiles);
        Assert.Equal(["proj", "images"], model.ResourcePath);
        Assert.True(model.NumberHeadings);
        Assert.True(model.Strict);
        Assert.IsType<YamlMap>(model.Overrides);
        Assert.Equal("1.0", model.Metadata.Flatten()["version"]);
        var part = Assert.Single(model.Parts);
        Assert.Equal(["proj/a.md", "proj/ch/*.md"], part.Sources);
        Assert.Equal(("one", PartKind.Content), (part.Id, part.Kind));
    }

    /// <summary>
    ///     Proves that the top-level files shorthand makes one content part named body.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_FilesShorthand_MakesOneBodyPart()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [a.md, b.md]\n", "printmark.yaml");

        // Assert: folder is empty, runs hold the implicit main run
        Assert.Empty(diagnostics);
        var part = Assert.Single(model!.Parts);
        Assert.Equal("body", part.Id);
        Assert.Equal(["a.md", "b.md"], part.Sources);
        Assert.Equal(string.Empty, model.Folder);
        Assert.Equal(PageNumberStyle.Arabic, model.Runs["main"].Style);
    }

    /// <summary>
    ///     Proves that cover and toc parts are kept without any diagnostic, and the toc keys (title, depth) are read.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_CoverAndTocParts_AreKeptWithoutDiagnostics()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            page-runs:
              front: {style: lower-roman, start: 3, blanks: skip}
            layout: {first-page-side: verso}
            parts:
              - {id: cover, kind: cover, template: splash}
              - {id: toc, kind: toc, run: front, title: Chapters, depth: 2}
              - {id: ch, files: [a.md], each-file: true, start: recto, first-template: opener}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert: parsed and stored, nothing reported (the table of contents is built now)
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Cover, PartKind.Toc, PartKind.Content], model.Parts.Select(p => p.Kind));
        Assert.Equal("Chapters", model.Parts[1].Title);
        Assert.Equal(2, model.Parts[1].Depth);
        Assert.Equal("front", model.Parts[1].Run);
        Assert.Equal(new RunSpec(PageNumberStyle.LowerRoman, 3, BlankPolicy.Skip), model.Runs["front"]);
        Assert.True(model.HasPageRuns);
        Assert.Equal("verso", model.FirstPageSide);
        Assert.Equal(PartStart.Recto, model.Parts[2].Start);
        Assert.Equal("opener", model.Parts[2].FirstTemplate);
        Assert.True(model.Parts[2].EachFile);
    }

    /// <summary>
    ///     Proves that a key that is not valid for the kind of a part is an error that names the kind.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_KeyInvalidForKind_IsErrorNamingKind()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nparts:\n  - {id: c, kind: cover, files: [a.md]}\n  - {files: [b.md]}\n");

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("'files'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'cover'", error.Message, StringComparison.Ordinal);
        Assert.Equal(("proj/printmark.yaml", 3), (error.Source, error.Line ?? 0));
    }

    /// <summary>
    ///     Proves that <c>show-empty</c> on a revisions part is read (<c>false</c> leaves an empty part out), that it defaults
    ///     to <c>true</c>, and that a part of another kind does not take it.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_RevisionsShowEmpty_IsReadAndDefaultsToTrue()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nparts:\n  - {id: a, files: [a.md]}\n  - {id: off, kind: revisions, show-empty: false}\n  - {id: on, kind: revisions, show-empty: true}\n  - {id: plain, kind: revisions}\n  - {id: sign, kind: signatories}\n");

        // Assert: no diagnostic (the key was PM0013 before), and the three revisions parts hold false, true and the default true
        Assert.Empty(diagnostics);
        Assert.NotNull(model);
        Assert.Equal([true, false, true, true, true], model.Parts.Select(part => part.ShowEmpty));
    }

    /// <summary>
    ///     Proves that a value of <c>show-empty</c> that is not <c>true</c> or <c>false</c> is a project file error (PM0012)
    ///     with file and line, and that the key is an error that names the kind on every part that is not a revisions part.
    /// </summary>
    [Theory]
    [InlineData("{id: r, kind: revisions, show-empty: maybe}", "true or false")]
    [InlineData("{id: r, kind: revisions, show-empty: \"false\"}", "true or false")]
    [InlineData("{id: r, kind: revisions, show-empty: 0}", "true or false")]
    [InlineData("{id: r, files: [a.md], show-empty: false}", "not valid for a part of kind 'content'")]
    [InlineData("{id: r, kind: signatories, show-empty: false}", "not valid for a part of kind 'signatories'")]
    [InlineData("{id: r, kind: cover, show-empty: false}", "not valid for a part of kind 'cover'")]
    [InlineData("{id: r, kind: toc, show-empty: false}", "not valid for a part of kind 'toc'")]
    public void ProjectFile_Parse_RevisionsShowEmpty_BadValueOrOtherKind_IsErrorWithLine(string part, string expected)
    {
        // Act
        var (model, diagnostics) = Parse($"printmark: 1\nparts:\n  - {{id: a, files: [a.md]}}\n  - {part}\n");

        // Assert: PM0012 (never PM0013 unknown key) at the line of the part
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 4), (error.Code, error.Line ?? 0));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey);
    }

    /// <summary>
    ///     Proves that unknown keys warn with a suggestion and free-form keys do not.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_UnknownKey_WarnsWithSuggestion()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [a.md]\noutputs: x.pdf\nx-team: ok\n");

        // Assert
        Assert.NotNull(model);
        var warning = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.UnknownKey, 3), (warning.Code, warning.Line ?? 0));
        Assert.Contains("Did you mean 'output'?", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the structural errors: wrong version, no content, both files and parts, duplicate ids, a bad value.
    /// </summary>
    [Theory]
    [InlineData("printmark: 2\nfiles: [a.md]\n", "printmark: 1")]
    [InlineData("printmark: 1\n", "no content")]
    [InlineData("printmark: 1\nfiles: [a.md]\nparts: [{files: [b.md]}]\n", "not both")]
    [InlineData("printmark: 1\nparts:\n  - {id: a, files: [a.md]}\n  - {id: a, files: [b.md]}\n", "more than once")]
    [InlineData("printmark: 1\nfiles: [a.md]\nstrict: maybe\n", "true or false")]
    [InlineData("printmark: 1\nparts:\n  - {id: a}\n", "needs 'files'")]
    [InlineData("printmark: 1\nparts:\n  - {id: a, kind: weird, files: [a.md]}\n", "content, cover, back-cover, toc, list-of-figures, list-of-tables, signatories, or revisions")]
    [InlineData("printmark: 1\nfiles: [a.md]\npage-runs: {m: {style: roman}}\n", "lower-roman")]
    public void ProjectFile_Parse_Mistakes_AreErrors(string yaml, string expected)
    {
        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.Null(model);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a part that joins a page run which the project does not define is an error that lists the runs.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_UndefinedRun_IsError()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\npage-runs: {front: {style: lower-roman}}\nparts:\n  - {id: a, files: [a.md], run: nowhere}\n");

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains("page run 'nowhere'", error.Message, StringComparison.Ordinal);
        Assert.Contains("front, main", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves how path texts are resolved: relative to the folder given, with the file folder token, normalized with
    ///     forward slashes, and an empty text refused.
    /// </summary>
    [Fact]
    public void ProjectFile_Paths_Resolve_RelativeTokenAndEmpty()
    {
        // Act
        var relative = ProjectPaths.TryResolve("a/../b.md", "proj", "proj/sub", out var relativePath, out _);
        var token = ProjectPaths.TryResolve("${.}/x.md", "proj", "proj/sub", out var tokenPath, out _);
        var rootFolder = ProjectPaths.TryResolve("${.}/x.md", string.Empty, string.Empty, out var rootPath, out _);
        var empty = ProjectPaths.TryResolve(" ", "proj", "proj", out _, out var problem);

        // Assert
        Assert.True(relative);
        Assert.Equal("proj/b.md", relativePath);
        Assert.True(token);
        Assert.Equal("proj/sub/x.md", tokenPath);
        Assert.True(rootFolder);
        Assert.Equal("x.md", rootPath);
        Assert.False(empty);
        Assert.Contains("empty", problem, StringComparison.Ordinal);
        Assert.Equal("proj/sub", ProjectPaths.FolderOf("proj/sub/printmark.yaml"));
        Assert.Equal(string.Empty, ProjectPaths.FolderOf("printmark.yaml"));
        Assert.True(ProjectPaths.IsPattern("ch/*.md"));
        Assert.False(ProjectPaths.IsPattern("ch/one.md"));
    }

    /// <summary>
    ///     Proves that a rooted path is kept as written (the scope decides whether it is allowed) and that a malformed path,
    ///     such as one with a NUL character, is refused as a problem and not thrown.
    /// </summary>
    [Fact]
    public void ProjectFile_Paths_Resolve_RootedPathIsKeptAndMalformedIsRefused()
    {
        // Arrange
        var rooted = OperatingSystem.IsWindows() ? "C:/data/a.md" : "/data/a.md";

        // Act
        var kept = ProjectPaths.TryResolve(rooted, "proj", "proj", out var keptPath, out _);
        var malformed = ProjectPaths.TryResolve("bad\0name.md", "proj", "proj", out _, out var problem);
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [\"bad\\0name.md\"]\n");

        // Assert
        Assert.True(kept);
        Assert.Equal(rooted, keptPath);
        Assert.False(malformed);
        Assert.Contains("not a valid path", problem, StringComparison.Ordinal);
        Assert.Null(model);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("not a valid path", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that <c>pdfa</c> reads the four levels and rejects any other value, and that a project without it has no
    ///     level.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_PdfALevel_ReadsLevelsAndRejectsOthers()
    {
        // Act
        var levels = new[] { "none", "a3a", "a3b", "a3u" }.Select(level => Parse($"printmark: 1\nfiles: [a.md]\n" + $"pdfa: {level}\n").Model!.PdfA).ToList();
        var (absent, _) = Parse("printmark: 1\nfiles: [a.md]\n");
        var (bad, badDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\n" + "pdfa: a4\n");

        // Assert
        Assert.Equal([PdfALevel.None, PdfALevel.A3a, PdfALevel.A3b, PdfALevel.A3u], levels);
        Assert.Null(absent!.PdfA);
        Assert.Null(bad);
        Assert.Contains(badDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("none, a3a, a3b, or a3u", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a project whose content is empty is rejected with an error that says so (finding ProjectFile#1, high):
    ///     an empty <c>files</c> list, an empty <c>parts</c> list, and parts that are all generated or template-only.
    /// </summary>
    [Theory]
    [InlineData("printmark: 1\nfiles: []\n", "lists no file")]
    [InlineData("printmark: 1\nparts: []\n", "at least one content part")]
    [InlineData("printmark: 1\nparts:\n  - {id: cover, kind: cover}\n  - {id: toc, kind: toc}\n", "at least one content part")]
    [InlineData("printmark: 1\nparts:\n  - {id: sig, kind: signatories}\n  - {id: rev, kind: revisions}\n  - {id: lof, kind: list-of-figures}\n", "at least one content part")]
    [InlineData("printmark: 1\nparts:\n  - {id: c, files: []}\n", "needs 'files'")]
    public void ProjectFile_Parse_NoUsableContent_IsErrorWithDiagnostic(string yaml, string expected)
    {
        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.Null(model);
        var error = diagnostics.First(d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.True(error.Line > 0);
    }

    /// <summary>
    ///     Proves that one content part among generated parts is enough, in any order.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_OneContentPartAmongGeneratedParts_IsAccepted()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nparts:\n  - {id: toc, kind: toc}\n  - {id: a, files: [a.md]}\n  - {id: sig, kind: signatories}\n");

        // Assert
        Assert.NotNull(model);
        Assert.Empty(diagnostics);
        Assert.Equal([PartKind.Toc, PartKind.Content, PartKind.Signatories], model.Parts.Select(part => part.Kind));
    }

    /// <summary>
    ///     Proves that an empty or white-space part identifier is an error on its own line, while a missing identifier gets
    ///     the generated name and a repeated identifier is still refused (finding ProjectFile#3).
    /// </summary>
    [Theory]
    [InlineData("printmark: 1\nparts:\n  - {id: \"\", files: [a.md]}\n", "must not be empty", 3)]
    [InlineData("printmark: 1\nparts:\n  - {id: \"   \", files: [a.md]}\n", "must not be empty", 3)]
    [InlineData("printmark: 1\nparts:\n  - {id: a, files: [a.md]}\n  - {id: a, files: [b.md]}\n", "more than once", 4)]
    public void ProjectFile_Parse_EmptyOrRepeatedPartId_IsError(string yaml, string expected, int line)
    {
        // Act
        var (model, diagnostics) = Parse(yaml);

        // Assert
        Assert.Null(model);
        var error = diagnostics.First(d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Equal(line, error.Line);
    }

    /// <summary>
    ///     Proves that a part without an identifier is named by its position.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_MissingPartId_IsNamedByPosition()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nparts:\n  - {files: [a.md]}\n  - {files: [b.md]}\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["part-1", "part-2"], model!.Parts.Select(part => part.Id));
    }

    /// <summary>
    ///     Proves that an attachment name that is rooted, drive-relative, has a parent part, an empty part, or a forbidden
    ///     character is an error with the source line at parse time and never reaches the file scope (finding
    ///     ProjectFile#2, high), while a relative name is accepted.
    /// </summary>
    [Theory]
    [InlineData("/etc/passwd")]
    [InlineData("\\\\server\\share\\x")]
    [InlineData("C:x.md")]
    [InlineData("C:/x.md")]
    [InlineData("../x.md")]
    [InlineData("a/../x.md")]
    [InlineData("a//x.md")]
    [InlineData("a/")]
    [InlineData("a:b.md")]
    [InlineData("   ")]
    public void ProjectFile_Parse_InvalidAttachmentName_IsErrorWithLine(string name)
    {
        // Act
        var (model, diagnostics) = Parse($"printmark: 1\nfiles: [a.md]\nattachments:\n  files:\n    - {{path: a.md, name: '{name}'}}\n");

        // Assert
        Assert.Null(model);
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.ProjectFileProblem, error.Code);
        Assert.Contains("attachment name", error.Message, StringComparison.Ordinal);
        Assert.Equal(5, error.Line);
    }

    /// <summary>
    ///     Proves that relative attachment names are accepted as written.
    /// </summary>
    [Theory]
    [InlineData("copy.md")]
    [InlineData("docs/copy of a.md")]
    [InlineData("docs\\a.md")]
    public void ProjectFile_Parse_RelativeAttachmentName_IsAccepted(string name)
    {
        // Act
        var (model, diagnostics) = Parse($"printmark: 1\nfiles: [a.md]\nattachments:\n  files:\n    - {{path: a.md, name: '{name}'}}\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(name, Assert.Single(model!.Attachments!.Files).Name);
    }

    /// <summary>
    ///     Proves the heading-number settings and the table-of-contents defaults, with their boundaries (finding
    ///     ProjectFile#4): the depth is a whole number from 1 to 6, only plain numbers count, and the toc defaults reach
    ///     the table-of-contents parts that do not set their own.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_HeadingNumbersAndTocDefaults_AreBoundAndRangeChecked()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [a.md]\nheading-numbers: {enabled: true, depth: 3}\ntoc: {depth: 4, title: Contents}\n");
        var (withToc, _) = Parse("printmark: 1\ntoc: {depth: 2, title: Chapters}\nparts:\n  - {id: own, kind: toc, depth: 5, title: Mine}\n  - {id: other, kind: toc}\n  - {id: a, files: [a.md]}\n");
        var (low, lowDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\nheading-numbers: {depth: 0}\n");
        var (high, highDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\ntoc: {depth: 7}\n");
        var (quoted, quotedDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\nheading-numbers: {depth: '3'}\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal((true, 3, 4, "Contents"), (model!.NumberHeadings, model.HeadingDepth, model.TocDepth, model.TocTitle));
        Assert.Equal((5, "Mine"), (withToc!.Parts[0].Depth, withToc.Parts[0].Title));
        Assert.Equal((2, "Chapters"), (withToc.Parts[1].Depth, withToc.Parts[1].Title));
        Assert.Null(low);
        Assert.Contains(lowDiagnostics, d => d.Message.Contains("whole number from 1 to 6", StringComparison.Ordinal));
        Assert.Null(high);
        Assert.Contains(highDiagnostics, d => d.Message.Contains("whole number from 1 to 6", StringComparison.Ordinal));
        Assert.Null(quoted);
        Assert.Contains(quotedDiagnostics, d => d.Message.Contains("whole number from 1 to 6", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves every setting of a page run (style, start, blanks, prefix), the boundaries of the start, and the layout
    ///     key with its two sides (finding ProjectFile#4).
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_PageRunsAndLayout_BindEverySettingAndCheckBoundaries()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\nfiles: [a.md]\npage-runs:\n  a: {style: upper-alpha, start: 100000, blanks: skip, prefix: 'A-'}\n  b: {style: upper-roman}\n  c: {style: lower-alpha, start: 2, prefix: ''}\nlayout: {first-page-side: recto}\n");
        var (zero, zeroDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\npage-runs: {a: {start: 0}}\n");
        var (over, overDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\npage-runs: {a: {start: 100001}}\n");
        var (side, sideDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\nlayout: {first-page-side: left}\n");
        var (blanks, blanksDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\npage-runs: {a: {blanks: maybe}}\n");

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(new RunSpec(PageNumberStyle.UpperAlpha, 100000, BlankPolicy.Skip, "A-"), model!.Runs["a"]);
        Assert.Equal(new RunSpec(PageNumberStyle.UpperRoman, 1, BlankPolicy.Count), model.Runs["b"]);
        Assert.Equal(new RunSpec(PageNumberStyle.LowerAlpha, 2, BlankPolicy.Count), model.Runs["c"]);
        Assert.Equal("recto", model.FirstPageSide);
        Assert.Equal(PageNumberStyle.Arabic, model.Runs["main"].Style);
        Assert.Null(zero);
        Assert.Contains(zeroDiagnostics, d => d.Message.Contains("'start' must be a whole number from 1 to 100000", StringComparison.Ordinal));
        Assert.Null(over);
        Assert.Contains(overDiagnostics, d => d.Message.Contains("'start' must be a whole number from 1 to 100000", StringComparison.Ordinal));
        Assert.Null(side);
        Assert.Contains(sideDiagnostics, d => d.Message.Contains("recto or verso", StringComparison.Ordinal));
        Assert.Null(blanks);
        Assert.Contains(blanksDiagnostics, d => d.Message.Contains("count or skip", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that every setting of a content part is bound (template, first template, start, run, restart, each-file,
    ///     numbered) and that the defaults hold when a setting is absent.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_ContentPartSettings_AreBoundWithDefaults()
    {
        // Act
        var (model, diagnostics) = Parse("printmark: 1\npage-runs: {front: {style: lower-roman}}\nparts:\n  - {id: all, files: [a.md], template: t, first-template: f, start: verso, run: front, restart: true, each-file: true, numbered: false}\n  - {id: defaults, files: [b.md]}\n");

        // Assert
        Assert.Empty(diagnostics);
        var all = model!.Parts[0];
        Assert.Equal(("t", "f", PartStart.Verso, "front", true, true, false), (all.Template, all.FirstTemplate, all.Start, all.Run, all.Restart, all.EachFile, all.Numbered));
        var defaults = model.Parts[1];
        Assert.Equal((null, null, PartStart.Any, "main", false, false, true), (defaults.Template, defaults.FirstTemplate, defaults.Start, defaults.Run, defaults.Restart, defaults.EachFile, defaults.Numbered));
    }

    /// <summary>
    ///     Proves that a quoted number is text, not a number, for the numeric keys (finding YamlReader#1): the binder refuses
    ///     it where it needs a whole number.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_QuotedNumber_IsRefusedWhereANumberIsNeeded()
    {
        // Act
        var (plain, plainDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\npage-runs: {a: {start: 5}}\n");
        var (quoted, quotedDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\npage-runs: {a: {start: \"5\"}}\n");

        // Assert
        Assert.Empty(plainDiagnostics);
        Assert.Equal(5, plain!.Runs["a"].Start);
        Assert.Null(quoted);
        Assert.Contains(quotedDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("whole number", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that <c>attachments</c> reads the switches, the relationship, and the extra files (a path, or a map with
    ///     a name, description, media type, and relationship), and reports a missing path, a bad relationship, and an
    ///     unknown key.
    /// </summary>
    [Fact]
    public void ProjectFile_Parse_Attachments_ReadSwitchesRelationshipAndFiles()
    {
        // Arrange
        const string yaml = """
            printmark: 1
            files: [a.md]
            attachments:
              sources: true
              project-files: true
              relationship: data
              files:
                - data/results.csv
                - {path: notes.txt, name: extra/notes.txt, description: Notes, media-type: text/plain, relationship: supplement}
            """;

        // Act
        var (model, diagnostics) = Parse(yaml);
        var (missing, missingDiagnostics) = Parse("printmark: 1\nfiles: [a.md]\nattachments: {files: [{name: x}], relationship: owner, bogus: 1}\n");

        // Assert
        Assert.Empty(diagnostics);
        var spec = model!.Attachments!;
        Assert.True(spec.Sources);
        Assert.True(spec.ProjectFiles);
        Assert.Equal(DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Data, spec.Relationship);
        Assert.Equal(["proj/data/results.csv", "proj/notes.txt"], spec.Files.Select(file => file.Path));
        Assert.Null(spec.Files[0].Name);
        Assert.Equal(("extra/notes.txt", "Notes", "text/plain", DemaConsulting.PdfKit.PdfAssociatedFileRelationship.Supplement), (spec.Files[1].Name, spec.Files[1].Description, spec.Files[1].MediaType, spec.Files[1].Relationship!.Value));
        Assert.Null(missing);
        Assert.Contains(missingDiagnostics, d => d.Message.Contains("needs a 'path'", StringComparison.Ordinal));
        Assert.Contains(missingDiagnostics, d => d.Message.Contains("'relationship' must be", StringComparison.Ordinal));
        Assert.Contains(missingDiagnostics, d => d is { Code: DiagnosticCodes.UnknownKey });
    }
}
