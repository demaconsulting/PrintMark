using System.Collections;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the custom properties of the Compiler unit: the options (<see cref="CompileOptions.CustomProperties"/>
///     and its companions), the reading of the <c>custom-properties</c> block of plain sources and of a project, the
///     precedence of the host, the diagnostics PM0059 and PM0060 with their severities, strict mode, PDF/A, and identical
///     bytes for identical input.
/// </summary>
public class PrintMarkCompilerCustomPropertiesTests
{
    private const string DefaultNamespace = CompileOptions.DefaultCustomPropertyNamespace;

    private static CompileOptions Options(IReadOnlyDictionary<string, string>? facts = null) =>
        new() { CompressStreams = false, CustomProperties = facts ?? new Dictionary<string, string>() };

    private static byte[] Compile(string markdown, CompileOptions options, out CompileResult result) =>
        new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", markdown)], out result);

    private static Dictionary<string, string> Facts(PdfReadback pdf, string? ns = null) =>
        pdf.Document.GetXmpProperties(ns ?? DefaultNamespace).ToDictionary(p => p.Key, p => p.Value);

    private static Dictionary<string, string> Info(PdfReadback pdf) =>
        pdf.Document.Info.GetCustomEntries().ToDictionary(e => e.Key, e => e.Value);

    private static void Write(ScratchDirectory scratch, string relative, string text)
    {
        var path = Path.Join(scratch.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>
    ///     Compiles a project of one file (<c>a.md</c>) that a scratch folder holds.
    /// </summary>
    private static PdfReadback Build(string yaml, string markdown, CompileOptions options, out CompileResult result, ProjectOverrides? overrides = null)
    {
        using var scratch = ScratchDirectory.Create("printmark_test_");
        Write(scratch, "a.md", markdown);
        Write(scratch, "printmark.yaml", yaml);
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
        Assert.False(project.HasErrors, string.Join("; ", project.Diagnostics.Select(d => d.Message)));
        return PdfReadback.Open(new PrintMarkCompiler(options).Compile(project, out result));
    }

    /// <summary>
    ///     A dictionary that holds one entry with a null key, which the standard dictionary cannot.
    /// </summary>
    private sealed class NullKeyDictionary : IReadOnlyDictionary<string, string>
    {
        public IEnumerable<string> Keys => [null!];

        public IEnumerable<string> Values => ["v"];

        public int Count => 1;

        public string this[string key] => "v";

        public bool ContainsKey(string key) => true;

        public bool TryGetValue(string key, out string value)
        {
            value = "v";
            return true;
        }

        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => new List<KeyValuePair<string, string>> { new(null!, "v") }.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    ///     Proves that the facts of the front matter of plain sources are written to the XMP packet under the default
    ///     namespace, read back exactly, expanded from static fields, and not copied to the information dictionary by default.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_FrontMatterProperties_AreWrittenToXmpOnly()
    {
        // Arrange
        const string Markdown = "---\ntitle: Report\ndocnumber: D-100\ncustom-properties:\n  values:\n    DocNumber: \"{docnumber}\"\n    Digest: \"sha256:9f2c\"\n---\n# Report\n\nText.\n";

        // Act
        var bytes = Compile(Markdown, Options(), out var result);

        // Assert
        Assert.True(result.Success);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(new Dictionary<string, string> { ["DocNumber"] = "D-100", ["Digest"] = "sha256:9f2c" }, Facts(pdf));
        Assert.Equal("D-100", pdf.Document.FindXmpProperty(DefaultNamespace, "DocNumber"));
        Assert.Empty(Info(pdf));
        Assert.Contains("printmark:DocNumber", pdf.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>info: true</c> also writes the facts to the information dictionary, with the standard entries
    ///     unchanged.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_InfoTrue_CopiesTheFactsToTheInformationDictionary()
    {
        // Arrange
        const string Markdown = "---\ntitle: Report\ncustom-properties:\n  info: true\n  values:\n    Digest: abc\n---\n# Report\n";

        // Act
        var bytes = Compile(Markdown, Options(), out var result);

        // Assert
        Assert.True(result.Success);
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(new Dictionary<string, string> { ["Digest"] = "abc" }, Info(pdf));
        Assert.Equal("abc", pdf.Document.FindXmpProperty(DefaultNamespace, "Digest"));
        Assert.Equal("Report", pdf.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that a project gathers the facts of its metadata and of the front matter of its files (the project metadata
    ///     is the higher level), and that a path of <see cref="ProjectOverrides.Meta"/> (the command line) is higher still.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_ProjectMetadataAndFrontMatter_MergeByNameWithTheProjectWinning()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: T\n  custom-properties:\n    values:\n      A: project\n      B: project\n";
        const string Markdown = "---\ncustom-properties:\n  values:\n    A: front-matter\n    C: front-matter\n---\n# T\n";
        var overrides = new ProjectOverrides { Meta = new Dictionary<string, string> { ["custom-properties.values.B"] = "command-line" } };

        // Act
        using var pdf = Build(Yaml, Markdown, Options(), out var result, overrides);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal(new Dictionary<string, string> { ["A"] = "project", ["B"] = "command-line", ["C"] = "front-matter" }, Facts(pdf));
    }

    /// <summary>
    ///     Proves that a fact of <see cref="CompileOptions.CustomProperties"/> wins over the front matter of plain sources
    ///     and over the metadata of a project, and that the other facts of the content stay.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostProperties_WinOverFrontMatterAndProjectMetadata()
    {
        // Arrange
        var host = new Dictionary<string, string> { ["Digest"] = "from-the-host" };
        const string Markdown = "---\ncustom-properties:\n  values:\n    Digest: from-the-content\n    Other: kept\n---\n# T\n";
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  custom-properties:\n    values:\n      Digest: from-the-project\n      Other: kept\n";

        // Act
        using var plain = PdfReadback.Open(Compile(Markdown, Options(host), out var plainResult));
        using var project = Build(Yaml, "# T\n", Options(host), out var projectResult);

        // Assert
        Assert.DoesNotContain(plainResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.DoesNotContain(projectResult.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var expected = new Dictionary<string, string> { ["Digest"] = "from-the-host", ["Other"] = "kept" };
        Assert.Equal(expected, Facts(plain));
        Assert.Equal(expected, Facts(project));
    }

    /// <summary>
    ///     Proves that a value of the host is literal (no field expansion, so a digest or a template-like text is exact),
    ///     while a value of the content expands.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostValues_AreLiteralAndContentValuesExpand()
    {
        // Arrange
        var host = new Dictionary<string, string> { ["Literal"] = "{docnumber} {{x}}" };
        const string Markdown = "---\ndocnumber: D-7\ncustom-properties:\n  values:\n    Expanded: \"{docnumber}\"\n---\n# T\n";

        // Act
        using var pdf = PdfReadback.Open(Compile(Markdown, Options(host), out _));

        // Assert
        Assert.Equal(new Dictionary<string, string> { ["Expanded"] = "D-7", ["Literal"] = "{docnumber} {{x}}" }, Facts(pdf));
    }

    /// <summary>
    ///     Proves that the namespace and the prefix of the host move the facts to another address, and that the host wins over
    ///     the <c>namespace</c> and <c>prefix</c> keys of the content.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_HostNamespaceAndPrefix_ChangeTheAddress()
    {
        // Arrange
        const string Other = "https://example.com/ns/report/1.0/";
        const string Markdown = "---\ncustom-properties:\n  namespace: https://content.example/ns/\n  prefix: cnt\n  values:\n    Digest: abc\n---\n# T\n";
        var options = new CompileOptions { CompressStreams = false, CustomPropertyNamespace = Other, CustomPropertyPrefix = "rep" };

        // Act
        using var host = PdfReadback.Open(Compile(Markdown, options, out var result));
        using var content = PdfReadback.Open(Compile(Markdown, Options(), out _));

        // Assert
        Assert.True(result.Success);
        Assert.Equal("abc", host.Document.FindXmpProperty(Other, "Digest"));
        Assert.Null(host.Document.FindXmpProperty(DefaultNamespace, "Digest"));
        Assert.Null(host.Document.FindXmpProperty("https://content.example/ns/", "Digest"));
        Assert.Contains("rep:Digest", host.Raw, StringComparison.Ordinal);
        Assert.Equal("abc", content.Document.FindXmpProperty("https://content.example/ns/", "Digest"));
        Assert.Contains("cnt:Digest", content.Raw, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <see cref="CompileOptions.CustomPropertiesInInfo"/> set to false beats <c>info: true</c> of the content,
    ///     and set to true beats a content that does not ask.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_CustomPropertiesInInfo_BeatsTheContent()
    {
        // Arrange
        const string AsksForInfo = "---\ncustom-properties:\n  info: true\n  values:\n    A: v\n---\n# T\n";
        const string Silent = "---\ncustom-properties:\n  values:\n    A: v\n---\n# T\n";

        // Act
        using var off = PdfReadback.Open(Compile(AsksForInfo, new CompileOptions { CompressStreams = false, CustomPropertiesInInfo = false }, out _));
        using var on = PdfReadback.Open(Compile(Silent, new CompileOptions { CompressStreams = false, CustomPropertiesInInfo = true }, out _));

        // Assert
        Assert.Empty(Info(off));
        Assert.Equal("v", Facts(off)["A"]);
        Assert.Equal("v", Info(on)["A"]);
    }

    /// <summary>
    ///     Proves that a fact that is not valid is reported as PM0059 at the file and line of its key, makes the result fail,
    ///     and leaves only that fact out: the PDF file is still produced with the others.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_InvalidFact_ReportsPM0059AtTheKeyAndKeepsTheRest()
    {
        // Arrange: the invalid key is at line 6 of a.md
        const string Markdown = "---\ntitle: T\ncustom-properties:\n  values:\n    Good: v\n    Bad name: x\n---\n# T\n";

        // Act
        var bytes = Compile(Markdown, Options(), out var result);

        // Assert
        Assert.False(result.Success);
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PropertyProblem);
        Assert.Equal((DiagnosticSeverity.Error, "a.md", 6), (report.Severity, report.Source, report.Line));
        using var pdf = PdfReadback.Open(bytes);
        Assert.Equal(new Dictionary<string, string> { ["Good"] = "v" }, Facts(pdf));
        Assert.Equal("T", pdf.Document.Info.Title);
    }

    /// <summary>
    ///     Proves that a severity override lowers PM0059 to a warning (the result succeeds) and that the fact is still left
    ///     out: the override changes the severity only.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_SeverityOverride_LowersPM0059ButTheFactStaysOut()
    {
        // Arrange
        const string Markdown = "---\ncustom-properties:\n  values:\n    Bad name: x\n---\n# T\n";
        var options = new CompileOptions
        {
            CompressStreams = false,
            SeverityOverrides = new Dictionary<string, DiagnosticSeverity> { [DiagnosticCodes.PropertyProblem] = DiagnosticSeverity.Warning }
        };

        // Act
        using var pdf = PdfReadback.Open(Compile(Markdown, options, out var result));

        // Assert
        Assert.True(result.Success);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PropertyProblem).Severity);
        Assert.Empty(Facts(pdf));
    }

    /// <summary>
    ///     Proves that an invalid name of the host is reported as PM0059 without a file, that the name is reserved against
    ///     the front matter, and that the error makes the result fail.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_InvalidHostName_ReportsPM0059WithoutAFile()
    {
        // Arrange
        var host = new Dictionary<string, string> { ["1st"] = "x" };
        const string Markdown = "---\ncustom-properties:\n  values:\n    1st: from-the-content\n---\n# T\n";

        // Act
        using var pdf = PdfReadback.Open(Compile(Markdown, Options(host), out var result));

        // Assert
        Assert.False(result.Success);
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PropertyProblem);
        Assert.Null(report.Source);
        Assert.Contains("CompileOptions.CustomProperties", report.Message, StringComparison.Ordinal);
        Assert.Empty(Facts(pdf));
    }

    /// <summary>
    ///     Proves that a standard key of the information dictionary stays in XMP and is reported as PM0060, a warning that
    ///     does not fail the result; in a strict project it is an error.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_StandardInfoKey_ReportsPM0060AndStrictMakesItAnError()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: T\n  custom-properties:\n    info: true\n    values:\n      Author: someone\n      Note: kept\n";
        var strictYaml = Yaml.Replace("files:", "strict: true\nfiles:", StringComparison.Ordinal);

        // Act
        using var lenient = Build(Yaml, "# T\n", Options(), out var lenientResult);
        using var strict = Build(strictYaml, "# T\n", Options(), out var strictResult);

        // Assert
        Assert.True(lenientResult.Success);
        var warning = Assert.Single(lenientResult.Diagnostics, d => d.Code == DiagnosticCodes.PropertyNotInInfo);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(("printmark.yaml", 8), (warning.Source, warning.Line));
        Assert.Equal(new Dictionary<string, string> { ["Author"] = "someone", ["Note"] = "kept" }, Facts(lenient));
        Assert.Equal(new Dictionary<string, string> { ["Note"] = "kept" }, Info(lenient));
        Assert.False(strictResult.Success);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strictResult.Diagnostics, d => d.Code == DiagnosticCodes.PropertyNotInInfo).Severity);
        Assert.Equal(new Dictionary<string, string> { ["Author"] = "someone", ["Note"] = "kept" }, Facts(strict));
    }

    /// <summary>
    ///     Proves that the facts, with and without the copy, keep each PDF/A-3 level valid: a strict project has no PDF/A
    ///     finding (PM0034) and no other warning, and the file passes both checkers.
    /// </summary>
    [Theory]
    [InlineData(PdfALevel.A3a, false)]
    [InlineData(PdfALevel.A3b, true)]
    [InlineData(PdfALevel.A3u, true)]
    public void PrintMarkCompiler_CompileProject_PdfA3WithProperties_HasNoFindingsInStrictMode(PdfALevel level, bool copy)
    {
        // Arrange
        var yaml = "printmark: 1\nstrict: true\nfiles: [a.md]\nmetadata:\n  title: T\n  date: 2026-11-30\n  docnumber: D-9\n  custom-properties:\n    info: "
            + (copy ? "true" : "false") + "\n    values:\n      DocNumber: \"{docnumber}\"\n      Digest: sha256:00\n";

        // Act
        using var pdf = Build(yaml, "# T\n\nText.\n", new CompileOptions { CompressStreams = false, PdfA = level }, out var result);

        // Assert
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.PdfAFinding);
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Empty(PdfAChecker.Check(pdf.Document));
        Assert.Empty(pdf.AccessibilityIssues);
        Assert.Equal("D-9", pdf.Document.FindXmpProperty(DefaultNamespace, "DocNumber"));
        Assert.Equal(copy ? 2 : 0, Info(pdf).Count);
    }

    /// <summary>
    ///     Proves that the value that a template expands to is the text that the page shows: the document number in the
    ///     running header and the fact of the same name are the same text, from one source.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CompileProject_DocNumberFact_EqualsTheVisibleHeaderField()
    {
        // Arrange
        const string Yaml = "printmark: 1\nfiles: [a.md]\nmetadata:\n  title: T\n  docnumber: REQ-2026-014\n  custom-properties:\n    values:\n      DocNumber: \"{docnumber}\"\n"
            + "overrides:\n  page-templates: {default: {header: {all: {left: \"{docnumber}\"}}}}\n";

        // Act
        using var pdf = Build(Yaml, "# T\n\nBody text.\n", Options(), out var result);

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        var fact = pdf.Document.FindXmpProperty(DefaultNamespace, "DocNumber");
        Assert.Equal("REQ-2026-014", fact);
        Assert.Contains("REQ-2026-014", pdf.Text(0), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text in the body that imitates a fact does not become one: only the block and the options write facts.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_BodyTextThatImitatesAFact_DoesNotChangeTheProperty()
    {
        // Arrange
        const string Markdown = "---\ncustom-properties:\n  values:\n    Digest: real\n---\n# T\n\nDigest: sha256:fake\n\n```yaml\ncustom-properties:\n  values:\n    Digest: fake\n```\n";

        // Act
        using var pdf = PdfReadback.Open(Compile(Markdown, Options(), out var result));

        // Assert
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity != DiagnosticSeverity.Info);
        Assert.Equal("real", pdf.Document.FindXmpProperty(DefaultNamespace, "Digest"));
        Assert.Equal(new Dictionary<string, string> { ["Digest"] = "real" }, Facts(pdf));
    }

    /// <summary>
    ///     Proves that two compiles give the same bytes, and that a front matter with its facts in another order (and a host
    ///     dictionary filled in another order) gives the same bytes too.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_Properties_GiveIdenticalBytesWhateverTheOrder()
    {
        // Arrange
        const string One = "---\ncustom-properties:\n  info: true\n  values:\n    B: 2\n    A: 1\n    C: 3\n---\n# T\n";
        const string Two = "---\ncustom-properties:\n  info: true\n  values:\n    C: 3\n    A: 1\n    B: 2\n---\n# T\n";
        var hostOne = new Dictionary<string, string> { ["Y"] = "y", ["X"] = "x" };
        var hostTwo = new Dictionary<string, string> { ["X"] = "x", ["Y"] = "y" };

        // Act
        var first = Compile(One, Options(hostOne), out _);
        var again = Compile(One, Options(hostOne), out _);
        var reordered = Compile(Two, Options(hostTwo), out _);

        // Assert
        Assert.Equal(first, again);
        Assert.Equal(first, reordered);
    }

    /// <summary>
    ///     Proves that a compile without facts, and one with an empty block, give the same bytes as before the feature.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_NoProperties_OutputIsUnchanged()
    {
        // Act
        var plain = Compile("# T\n\nText.\n", new CompileOptions { CompressStreams = false }, out _);
        var empty = Compile("---\ncustom-properties:\n  values: {}\n---\n# T\n\nText.\n", Options(), out _);
        var withFacts = Compile("# T\n\nText.\n", Options(new Dictionary<string, string> { ["A"] = "b" }), out _);

        // Assert: the front matter block does not print, so the pages are the same; only the metadata differs with a fact
        Assert.Equal(plain, empty);
        Assert.NotEqual(plain, withFacts);
    }

    /// <summary>
    ///     Proves the checks of the option: a null dictionary, a null key, and a null value are refused when the option is
    ///     set, and a change of the source dictionary afterwards has no effect.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_CustomProperties_NullAndLaterChanges_AreHandled()
    {
        // Arrange
        var source = new Dictionary<string, string> { ["A"] = "1" };
        var options = new CompileOptions { CustomProperties = source };
        source["B"] = "2";
        source["A"] = "changed";

        // Act / Assert
        Assert.Equal(new Dictionary<string, string> { ["A"] = "1" }, options.CustomProperties);
        Assert.False(options.CustomProperties is IDictionary<string, string> { IsReadOnly: false });
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)options.CustomProperties).Add("C", "3"));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)new CompileOptions().CustomProperties).Add("C", "3"));
        Assert.Throws<ArgumentNullException>(() => new CompileOptions { CustomProperties = null! });
        Assert.Throws<ArgumentException>(() => new CompileOptions { CustomProperties = new Dictionary<string, string> { ["A"] = null! } });
        Assert.Throws<ArgumentException>(() => new CompileOptions { CustomProperties = new NullKeyDictionary() });
        Assert.Empty(new CompileOptions().CustomProperties);
        Assert.Null(new CompileOptions().CustomPropertyNamespace);
        Assert.Null(new CompileOptions().CustomPropertiesInInfo);
    }

    /// <summary>
    ///     Proves that an invalid namespace of the host writes no fact, is reported once as PM0059, and fails the result,
    ///     while the file is still produced.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_InvalidNamespace_WritesNoFactAndReportsPM0059()
    {
        // Arrange
        var options = new CompileOptions { CompressStreams = false, CustomPropertyNamespace = "not a uri", CustomProperties = new Dictionary<string, string> { ["A"] = "b" } };

        // Act
        using var pdf = PdfReadback.Open(Compile("# T\n", options, out var result));

        // Assert
        Assert.False(result.Success);
        Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.PropertyProblem);
        Assert.Empty(Facts(pdf));
        Assert.Equal(1, pdf.PageCount);
    }
}
