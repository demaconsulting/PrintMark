using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the location of a missing field (PM0015): the report names the metadata of the document as its file
///     and line, the message names the theme file and line of the template that reads the field where they are known, the
///     theme keeps the places of its templates, and a context that does not know the place behaves as before.
/// </summary>
public class FieldTemplateLocationTests
{
    private static readonly SourcePlace Metadata = new("printmark.yaml", 5);

    private static MetaMap Load(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        return DocumentMetadata.FromRoot(YamlReader.Read(yaml, "m.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);
    }

    private static Theme Bind(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "my.theme.yaml", diagnostics)
            ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        Assert.Empty(diagnostics);
        return theme;
    }

    /// <summary>
    ///     Proves that a missing field with a metadata place is reported at that file and line (information, a warning
    ///     when strict, never an error), and that the message names the theme file and line of the template.
    /// </summary>
    /// <param name="strict">Whether the context is strict.</param>
    /// <param name="severity">The expected severity.</param>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info)]
    [InlineData(true, DiagnosticSeverity.Warning)]
    public void FieldTemplate_Expand_MissingFieldWithMetadataPlace_IsReportedAtTheMetadataAndNamesTheTemplate(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        var context = new FieldContext(Load("title: T\n"), null, strict) { MetadataPlace = Metadata };
        var diagnostics = new List<Diagnostic>();

        // Act
        var text = FieldTemplate.Expand("N/A: {reason}", context, diagnostics, "my.theme.yaml", 12);

        // Assert
        Assert.Equal("N/A: ", text);
        var report = Assert.Single(diagnostics);
        Assert.Equal((severity, DiagnosticCodes.MissingField, "printmark.yaml", 5), (report.Severity, report.Code, report.Source, report.Line));
        Assert.Contains("{reason}", report.Message, StringComparison.Ordinal);
        Assert.Contains("my.theme.yaml:12", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a template of a surface that has no theme place (the caller gave a name and no line) is still
    ///     reported at the metadata, and that the message has no place of a template to name.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_MissingFieldWithMetadataPlaceAndNoTemplateLine_NamesNoTemplate()
    {
        // Arrange
        var context = new FieldContext(MetaMap.Empty) { MetadataPlace = Metadata };
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = FieldTemplate.Expand("{reason}", context, diagnostics, "signatories");

        // Assert
        var report = Assert.Single(diagnostics);
        Assert.Equal(("printmark.yaml", 5), (report.Source, report.Line));
        Assert.DoesNotContain("template is at", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a theme constant that is not defined is reported at the template that reads it when the template
    ///     place is known (the metadata is not what is missing), and at the metadata otherwise.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_UndefinedConstant_IsReportedAtTheTemplateWhenKnownAndAtTheMetadataOtherwise()
    {
        // Arrange
        var context = new FieldContext(MetaMap.Empty) { MetadataPlace = Metadata };
        var known = new List<Diagnostic>();
        var unknown = new List<Diagnostic>();

        // Act
        _ = FieldTemplate.Expand("{theme.company}", context, known, "my.theme.yaml", 12);
        _ = FieldTemplate.Expand("{theme.company}", context, unknown, "page layer");

        // Assert
        Assert.Equal(("my.theme.yaml", 12), (Assert.Single(known).Source, known[0].Line));
        Assert.Contains("theme constant", known[0].Message, StringComparison.Ordinal);
        Assert.Equal(("printmark.yaml", 5), (Assert.Single(unknown).Source, unknown[0].Line));
    }

    /// <summary>
    ///     Proves that a caller that asks gets the names of the fields without a value (a default is a value, and the fields
    ///     of a conditional group that is left out are not listed), and that the nearest existing key of the field gives
    ///     the place of a report, else the place of the metadata.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_MissingFieldsCollector_ListsTheFieldsWithoutValueButNotTheOnesOfALeftOutGroup()
    {
        // Arrange: 'author.0' was written at line 4 of a front matter
        var diagnostics = new List<Diagnostic>();
        var root = YamlReader.Read("title: T\nauthor:\n  - name: Ann\n", "a.md", diagnostics, 1);
        var metadata = DocumentMetadata.FromRoot(root, diagnostics, DiagnosticSeverity.Error);
        var missing = new List<(string Name, bool IsConstant)>();
        var context = new FieldContext(metadata, null, false, new Dictionary<string, string>()) { MetadataPlace = Metadata, MissingFields = missing };

        // Act
        var text = FieldTemplate.Expand("{title}{rev}{kept|x}{? {group}}{theme.nothing}{author.0.email}", context, diagnostics);

        // Assert
        Assert.Equal("Tx", text);
        Assert.Equal([("rev", false), ("theme.nothing", true), ("author.0.email", false)], missing);
        Assert.Equal(Metadata, context.PlaceOfField("rev"));
        Assert.Equal(new SourcePlace("a.md", 4), context.PlaceOfField("author.0.email"));
        Assert.Equal(new SourcePlace("a.md", 3), context.PlaceOfField("author.*.email"));
        Assert.Equal(new SourcePlace("a.md", 2), context.PlaceOfField("title.x"));
    }

    /// <summary>
    ///     Proves that a context without a metadata place reports at the place the caller gave, as before.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_MissingFieldWithoutMetadataPlace_KeepsTheCallerSourceAndLine()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = FieldTemplate.Expand("{reason}", new FieldContext(MetaMap.Empty), diagnostics, "page furniture");

        // Assert
        var report = Assert.Single(diagnostics);
        Assert.Equal(("page furniture", (int?)null), (report.Source, report.Line));
    }

    /// <summary>
    ///     Proves that the theme records the file and line of each text with a field (the first place of a text wins), that a
    ///     text without a field is not recorded, and that the index is no part of what makes two themes equal.
    /// </summary>
    [Fact]
    public void Theme_TemplateOrigins_RecordsFileAndLineOfEachFieldTemplate()
    {
        // Arrange
        const string yaml = "constants: {company: Acme}\npage-templates:\n  default:\n    header:\n      all: {left: \"Doc {docnumber}\", right: Plain}\n    footer:\n      all: {left: \"Doc {docnumber}\"}\n";

        // Act
        var theme = Bind(yaml);
        var withoutOrigins = theme with { TemplateOrigins = TemplateOrigins.None };

        // Assert
        Assert.True(theme.TemplateOrigins.TryGet("Doc {docnumber}", out var place));
        Assert.Equal(new SourcePlace("my.theme.yaml", 6), place);
        Assert.False(theme.TemplateOrigins.TryGet("Plain", out _));
        Assert.False(withoutOrigins.TemplateOrigins.TryGet("Doc {docnumber}", out _));
        Assert.True(theme.Equals(withoutOrigins));
        Assert.Equal(theme.GetHashCode(), withoutOrigins.GetHashCode());
    }

    /// <summary>
    ///     Proves that the theme also records a malformed template that holds only a closing brace (PM0016 reports it), so
    ///     that the report names the theme file and line of the text.
    /// </summary>
    [Fact]
    public void Theme_TemplateOrigins_TemplateWithOnlyAClosingBrace_IsRecorded()
    {
        // Arrange
        const string yaml = "page-templates:\n  default:\n    header:\n      all: {left: \"}\", right: \"a } b\"}\n";

        // Act
        var theme = Bind(yaml);

        // Assert
        Assert.True(theme.TemplateOrigins.TryGet("}", out var place));
        Assert.Equal(new SourcePlace("my.theme.yaml", 5), place);
        Assert.True(theme.TemplateOrigins.TryGet("a } b", out _));
    }

    /// <summary>
    ///     Proves that the page furniture reports a missing field at the metadata place of the layout options and names the
    ///     theme file and line of the header cell, and that a layout with no place keeps the pseudo source and no line.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_HeaderFieldWithoutValue_IsReportedAtTheMetadataAndNamesTheCell()
    {
        // Arrange
        var theme = Bind("page-templates:\n  default:\n    header:\n      all: {left: \"Doc {docnumber}\"}\n");
        var document = MarkdownParser.Parse([new MarkdownSource("a.md", "# Intro\n\ntext\n")]).Document;
        PartInput[] parts = [new PartInput("body", 0, null, false, document)];

        // Act
        var placed = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty, false, LayoutOptions.Default with { MetadataPlace = Metadata });
        var strict = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty, true, LayoutOptions.Default with { MetadataPlace = Metadata });
        var unplaced = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty);

        // Assert
        var report = placed.Diagnostics.First(d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal((DiagnosticSeverity.Info, "printmark.yaml", 5), (report.Severity, report.Source, report.Line));
        Assert.Contains("my.theme.yaml:5", report.Message, StringComparison.Ordinal);
        Assert.All(strict.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField), d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        var plain = unplaced.Diagnostics.First(d => d.Code == DiagnosticCodes.MissingField);
        Assert.NotEqual("printmark.yaml", plain.Source);
    }

    /// <summary>
    ///     Proves the place of the metadata that a plain list of sources and a project give: the first front matter block
    ///     (its first line of metadata) or the first source, and the project file at the line of its <c>metadata</c> key.
    /// </summary>
    [Fact]
    public void DocumentMetadata_PlaceOfMetadata_ChoosesTheFrontMatterOrTheProjectFile()
    {
        // Arrange
        var front = new FrontMatter("docs/a.md", "title: T\n", 1);
        MarkdownSource[] sources = [new MarkdownSource("docs/a.md", "x"), new MarkdownSource("docs/b.md", "y")];
        SourcePlace[] files = [new SourcePlace("m1.yaml", 1), new SourcePlace("m2.yaml", 3)];

        // Act
        var fromFront = DocumentMetadata.PlaceOfMetadata(null, [], string.Empty, [front], sources);
        var fromSource = DocumentMetadata.PlaceOfMetadata(null, [], string.Empty, [], sources);
        var fromNothing = DocumentMetadata.PlaceOfMetadata(null, [], string.Empty, [], []);
        var fromProject = DocumentMetadata.PlaceOfMetadata(new SourcePlace("printmark.yaml", 7), files, "printmark.yaml", [front], sources, "--meta");
        var fromFiles = DocumentMetadata.PlaceOfMetadata(null, files, "printmark.yaml", [front], sources, "--meta");
        var fromProjectFront = DocumentMetadata.PlaceOfMetadata(null, [], "printmark.yaml", [front], sources, "--meta");
        var fromOption = DocumentMetadata.PlaceOfMetadata(null, [], "printmark.yaml", [], sources, "--meta");
        var fromProjectWithoutKey = DocumentMetadata.PlaceOfMetadata(null, [], "printmark.yaml", [], sources);

        // Assert
        Assert.Equal(new SourcePlace("docs/a.md", 2), fromFront);
        Assert.Equal(new SourcePlace("docs/a.md", 1), fromSource);
        Assert.Null(fromNothing);
        Assert.Equal(new SourcePlace("printmark.yaml", 7), fromProject);
        Assert.Equal(new SourcePlace("m2.yaml", 3), fromFiles);
        Assert.Equal(new SourcePlace("docs/a.md", 2), fromProjectFront);
        Assert.Equal(new SourcePlace("--meta", null), fromOption);
        Assert.Equal("--meta", fromOption!.ToString());
        Assert.Equal(new SourcePlace("printmark.yaml", 1), fromProjectWithoutKey);
    }

    /// <summary>
    ///     Proves, through the compiler, that a missing field of a header is reported at the project file and the line of its
    ///     <c>metadata</c> key (information; a warning when the project is strict) with the theme file and line of the cell in
    ///     the message, and that the build is not failed by it.
    /// </summary>
    /// <param name="strict">Whether the project is strict.</param>
    /// <param name="severity">The expected severity.</param>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info)]
    [InlineData(true, DiagnosticSeverity.Warning)]
    public void PrintMarkCompiler_CompileProject_MissingFieldInHeader_IsReportedAtTheMetadataKeyOfTheProject(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\ntext\n");
        File.WriteAllText(Path.Join(scratch.Path, "t.yaml"), "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      all: {left: \"Doc {docnumber}\"}\n");
        File.WriteAllText(Path.Join(scratch.Path, "printmark.yaml"), $"printmark: 1\nstrict: {(strict ? "true" : "false")}\ntheme: [t.yaml]\nfiles: [a.md]\nmetadata:\n  title: T\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");

        // Act
        _ = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert
        Assert.True(result.Success);
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal(severity, report.Severity);
        Assert.EndsWith("printmark.yaml", report.Source, StringComparison.Ordinal);
        Assert.Equal(5, report.Line);
        Assert.Contains("t.yaml:5", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the checks of the rows and of the empty rows of the signatories report a field that nothing defines
    ///     at the metadata key of the project (information; a warning when strict, never an error), with the theme file and
    ///     line of the template in the message.
    /// </summary>
    /// <param name="strict">Whether the project is strict.</param>
    /// <param name="severity">The expected severity.</param>
    [Theory]
    [InlineData(false, DiagnosticSeverity.Info)]
    [InlineData(true, DiagnosticSeverity.Warning)]
    public void PrintMarkCompiler_CompileProject_UnknownSignatoryRowFields_AreReportedAtTheMetadataKeyAndNameTheTemplate(bool strict, DiagnosticSeverity severity)
    {
        // Arrange
        using var scratch = ScratchDirectory.Create("printmark_test_");
        File.WriteAllText(Path.Join(scratch.Path, "a.md"), "# Intro\n\ntext\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "t.yaml"),
            "printmark-theme: 1\nsignatories:\n  layout: stacked\n  groups: [{id: a, key: author, heading: Author}, {id: b, key: approver, heading: Approver}]\n  rows: [\"{ghost} {name}\"]\n  empty-rows: [\"{group} {name}\"]\n");
        File.WriteAllText(
            Path.Join(scratch.Path, "printmark.yaml"),
            $"printmark: 1\nstrict: {(strict ? "true" : "false")}\ntheme: [t.yaml]\nmetadata:\n  title: T\n  author: [{{name: Ann}}]\n  approver: []\nparts: [{{id: body, files: [a.md]}}, {{id: sign, kind: signatories}}]\n");
        using var scope = Scope.Trusted(scratch.Path);
        var project = PrintMarkProject.Load(scope, "printmark.yaml");

        // Act
        _ = new PrintMarkCompiler(new CompileOptions { CompressStreams = false }).Compile(project, out var result);

        // Assert
        Assert.True(result.Success);
        var reports = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.MissingField).ToList();
        Assert.Equal(2, reports.Count);
        Assert.All(reports, report => Assert.Equal((severity, 4), (report.Severity, report.Line)));
        Assert.All(reports, report => Assert.EndsWith("printmark.yaml", report.Source, StringComparison.Ordinal));
        Assert.Contains("{ghost}", reports[0].Message, StringComparison.Ordinal);
        Assert.Contains("t.yaml:5", reports[0].Message, StringComparison.Ordinal);
        Assert.Contains("'empty-rows'", reports[1].Message, StringComparison.Ordinal);
        Assert.Contains("t.yaml:6", reports[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that plain sources report a missing field at the front matter of the first source.
    /// </summary>
    [Fact]
    public void PrintMarkCompiler_Compile_MissingFieldInHeaderOfPlainSources_IsReportedAtTheFrontMatter()
    {
        // Arrange
        MarkdownSource[] sources = [new MarkdownSource("docs/a.md", "---\ntitle: T\n---\n\n# Intro\n\ntext\n")];
        var theme = new ThemeSource("t.yaml", "printmark-theme: 1\npage-templates:\n  default:\n    header:\n      all: {left: \"Doc {docnumber}\"}\n");
        var compiler = new PrintMarkCompiler(new CompileOptions { CompressStreams = false, Themes = [theme] });

        // Act
        _ = compiler.Compile(sources, out var result);

        // Assert
        var report = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.MissingField);
        Assert.Equal(("docs/a.md", 2), (report.Source, report.Line));
        Assert.Contains("t.yaml:5", report.Message, StringComparison.Ordinal);
    }
}
