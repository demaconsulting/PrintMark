using System.Reflection;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.HelpCards.Testing;

namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the diagnostic catalog of the Compiler unit: the public <see cref="DiagnosticCodes"/> constants, the
///     <see cref="DiagnosticInfo"/> entries, and the <see cref="DiagnosticCatalog"/> that lists them, including the
///     executable form of the promise that a released code is never renumbered, reused, or removed.
/// </summary>
public partial class DiagnosticCatalogTests
{
    /// <summary>
    ///     One code as it was released: the code, the name of its constant, and its default severity. The codes of 0.1.0
    ///     to 0.2.0 are listed here on purpose (and a code added later is appended on purpose), so that renumbering,
    ///     renaming, or changing the default severity of a released code fails a test.
    /// </summary>
    /// <param name="Code">The code.</param>
    /// <param name="Name">The name of the constant.</param>
    /// <param name="Severity">The default severity.</param>
    public sealed record ReleasedCode(string Code, string Name, DiagnosticSeverity Severity);

    /// <summary>
    ///     The codes that were released through 0.2.0, in ordinal order of the code.
    /// </summary>
    public static readonly IReadOnlyList<ReleasedCode> ReleasedCodes =
    [
        new("PM0001", "UnsupportedTable", DiagnosticSeverity.Info),
        new("PM0002", "UnsupportedImage", DiagnosticSeverity.Warning),
        new("PM0003", "UnsupportedHtmlBlock", DiagnosticSeverity.Warning),
        new("PM0004", "UnsupportedInlineHtml", DiagnosticSeverity.Warning),
        new("PM0005", "UnsupportedFootnote", DiagnosticSeverity.Warning),
        new("PM0006", "UnsupportedLinkTarget", DiagnosticSeverity.Warning),
        new("PM0007", "UnsupportedConstruct", DiagnosticSeverity.Warning),
        new("PM0008", "UnencodableCharacter", DiagnosticSeverity.Warning),
        new("PM0009", "EmptyDocument", DiagnosticSeverity.Info),
        new("PM0010", "LinkNotWritten", DiagnosticSeverity.Warning),
        new("PM0011", "AccessibilityFinding", DiagnosticSeverity.Warning),
        new("PM0012", "ProjectFileProblem", DiagnosticSeverity.Error),
        new("PM0013", "UnknownKey", DiagnosticSeverity.Warning),
        new("PM0014", "PandocKeyIgnored", DiagnosticSeverity.Info),
        new("PM0015", "MissingField", DiagnosticSeverity.Info),
        new("PM0016", "BadField", DiagnosticSeverity.Error),
        new("PM0017", "LaterFeature", DiagnosticSeverity.Warning),
        new("PM0018", "FontProblem", DiagnosticSeverity.Error),
        new("PM0019", "ImageProblem", DiagnosticSeverity.Warning),
        new("PM0020", "ThemeCycle", DiagnosticSeverity.Error),
        new("PM0021", "GeometryMismatch", DiagnosticSeverity.Error),
        new("PM0022", "TextOverflow", DiagnosticSeverity.Warning),
        new("PM0023", "UnknownTemplate", DiagnosticSeverity.Error),
        new("PM0024", "ImageNotFound", DiagnosticSeverity.Warning),
        new("PM0025", "ImageNotDecodable", DiagnosticSeverity.Warning),
        new("PM0026", "DiagramRenderFailed", DiagnosticSeverity.Warning),
        new("PM0027", "TableTooNarrow", DiagnosticSeverity.Warning),
        new("PM0028", "LinkTargetNotFound", DiagnosticSeverity.Warning),
        new("PM0029", "TableOfContentsUnstable", DiagnosticSeverity.Warning),
        new("PM0030", "NothingToList", DiagnosticSeverity.Info),
        new("PM0031", "CodeTooWide", DiagnosticSeverity.Warning),
        new("PM0032", "SignatoryProblem", DiagnosticSeverity.Warning),
        new("PM0033", "NoDocumentDate", DiagnosticSeverity.Info),
        new("PM0034", "PdfAFinding", DiagnosticSeverity.Warning),
        new("PM0035", "MissingGlyph", DiagnosticSeverity.Warning),
        new("PM0036", "SpanClassUnknown", DiagnosticSeverity.Warning),
        new("PM0037", "MetaOverrideIgnored", DiagnosticSeverity.Warning),
        new("PM0038", "VectorFallback", DiagnosticSeverity.Warning),
        new("PM0039", "UnknownReference", DiagnosticSeverity.Warning),
        new("PM0040", "DuplicateLabel", DiagnosticSeverity.Warning),
        new("PM0041", "LabelWithoutNumber", DiagnosticSeverity.Warning),
        new("PM0042", "AppendixMarkerIgnored", DiagnosticSeverity.Warning),
        new("PM0043", "AmbiguousLinkTarget", DiagnosticSeverity.Warning),
        new("PM0044", "PictureOptionIgnored", DiagnosticSeverity.Warning),
        new("PM0045", "MathProblem", DiagnosticSeverity.Warning),
        new("PM0046", "SystemFontUsed", DiagnosticSeverity.Info),
        new("PM0050", "PandocTableNotRecognized", DiagnosticSeverity.Warning),
        new("PM0051", "PandocAttributeIgnored", DiagnosticSeverity.Info),
        new("PM0052", "FaceNotAvailable", DiagnosticSeverity.Warning),
        new("PM0053", "IncludeProblem", DiagnosticSeverity.Warning)
    ];

    /// <summary>
    ///     Finds a code: <c>PM</c> and four digits, and nothing else.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"^PM\d{4}$")]
    private static partial Regex CodeShape();

    /// <summary>
    ///     Gets the public constants of <see cref="DiagnosticCodes"/> by reflection.
    /// </summary>
    /// <returns>The fields that are public string constants.</returns>
    private static List<FieldInfo> ConstantFields() =>
    [
        .. typeof(DiagnosticCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
    ];

    /// <summary>
    ///     Test that the catalog lists exactly the constants of <see cref="DiagnosticCodes"/>, in both directions: every
    ///     constant has an entry with its name and value, and no entry has a code that is not a constant.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_All_ListsExactlyTheConstantsOfDiagnosticCodes()
    {
        // Arrange: the constants by reflection, as name and value pairs
        var constants = ConstantFields()
            .Select(field => (field.Name, Code: (string)field.GetRawConstantValue()!))
            .OrderBy(pair => pair.Code, StringComparer.Ordinal)
            .ToList();

        // Act: read the entries the same way
        var entries = DiagnosticCatalog.All.Select(info => (info.Name, info.Code)).ToList();

        // Assert: the same pairs, each code once, each in the form PM and four digits
        Assert.Equal(constants, entries);
        Assert.Equal(DiagnosticCatalog.All.Count, DiagnosticCatalog.All.Select(info => info.Code).Distinct(StringComparer.Ordinal).Count());
        Assert.All(DiagnosticCatalog.All, info => Assert.Matches(CodeShape(), info.Code));
    }

    /// <summary>
    ///     Test that the entries are in ordinal order of the code and that the list cannot be changed by a caller.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_All_IsOrderedAndReadOnly()
    {
        // Arrange: the list as a caller gets it
        var all = DiagnosticCatalog.All;

        // Act: read the codes, and try to add an entry through the collection interface
        var codes = all.Select(info => info.Code).ToList();
        var list = Assert.IsAssignableFrom<IList<DiagnosticInfo>>(all);

        // Assert: ordinal order, a read-only collection, and the same list each time
        Assert.Equal(codes.Order(StringComparer.Ordinal), codes);
        Assert.True(list.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => list.Add(all[0]));
        Assert.Same(all, DiagnosticCatalog.All);
    }

    /// <summary>
    ///     Test that each entry is well formed: a one-line summary of at most 100 characters, a retired entry exactly when
    ///     the constant is marked obsolete, and a name that is the name of the field that holds the code.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_All_EntriesAreWellFormed()
    {
        // Arrange: the constants by name
        var fields = ConstantFields().ToDictionary(field => field.Name, StringComparer.Ordinal);

        // Act and assert: each entry against its constant
        foreach (var info in DiagnosticCatalog.All)
        {
            var field = fields[info.Name];
            Assert.Equal(info.Code, (string)field.GetRawConstantValue()!);
            Assert.False(string.IsNullOrWhiteSpace(info.Summary), $"{info.Code} has no summary.");
            Assert.True(info.Summary.Length <= 100, $"{info.Code} has a summary of {info.Summary.Length} characters.");
            Assert.DoesNotContain('\n', info.Summary);
            Assert.DoesNotContain('\r', info.Summary);
            Assert.Equal(field.GetCustomAttribute<ObsoleteAttribute>() is not null, info.IsRetired);
            Assert.True(Enum.IsDefined(info.DefaultSeverity), $"{info.Code} has an undefined severity.");
        }

        Assert.Equal(["PM0008"], DiagnosticCatalog.All.Where(info => info.IsRetired).Select(info => info.Code));
    }

    /// <summary>
    ///     Test the promise of stable codes: every code that was released through 0.2.0 is still in the catalog with the
    ///     same code, the same constant name, and the same default severity, and the catalog has only those and the codes
    ///     that later releases added at the end.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_ReleasedCodes_AreNeverRenumberedRenamedOrReclassified()
    {
        // Arrange: the table of the released codes, with the last code of each
        var released = ReleasedCodes;

        // Act: read the catalog as the same triples
        var current = DiagnosticCatalog.All.Select(info => new ReleasedCode(info.Code, info.Name, info.DefaultSeverity)).ToList();

        // Assert: the released codes are a prefix of the catalog in order, and anything after them sorts after them
        Assert.Equal(released, current.Take(released.Count));
        Assert.All(current.Skip(released.Count), added => Assert.True(string.CompareOrdinal(added.Code, released[^1].Code) > 0));
    }

    /// <summary>
    ///     Test that the code added in 0.3.0 (<c>PM0054</c>, reported by the command-line tool) is in the catalog after the
    ///     released codes, as a Warning that strict mode does not escalate, and is not retired.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_OutputLooksLikeTemplate_IsAWarningThatStrictDoesNotEscalate()
    {
        // Act: look up the code of the constant
        var info = DiagnosticCatalog.Find(DiagnosticCodes.OutputLooksLikeTemplate);

        // Assert: appended after the released codes, a Warning, not escalated, not retired
        Assert.NotNull(info);
        Assert.Equal("PM0054", info.Code);
        Assert.Equal(nameof(DiagnosticCodes.OutputLooksLikeTemplate), info.Name);
        Assert.Equal(DiagnosticSeverity.Warning, info.DefaultSeverity);
        Assert.False(info.EscalatesInStrict);
        Assert.False(info.IsRetired);
        Assert.DoesNotContain(ReleasedCodes, released => released.Code == info.Code);
        Assert.Same(info, DiagnosticCatalog.All[^7]);
    }

    /// <summary>
    ///     Test that the codes added in 0.3.0 for text inputs (<c>PM0055</c>, <c>PM0056</c>) follow the hint of the output
    ///     path in the catalog: the warning that strict mode escalates, and the note that it never does.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_TextCodes_AreTheWarningAndTheNoteAfterTheHint()
    {
        // Act: look up the two codes
        var notUtf8 = DiagnosticCatalog.Find(DiagnosticCodes.TextNotUtf8);
        var converted = DiagnosticCatalog.Find(DiagnosticCodes.TextConverted);

        // Assert: appended after the released codes, a Warning that escalates and an Info that does not, neither retired
        Assert.NotNull(notUtf8);
        Assert.NotNull(converted);
        Assert.Equal(("PM0055", nameof(DiagnosticCodes.TextNotUtf8), DiagnosticSeverity.Warning, true), (notUtf8.Code, notUtf8.Name, notUtf8.DefaultSeverity, notUtf8.EscalatesInStrict));
        Assert.Equal(("PM0056", nameof(DiagnosticCodes.TextConverted), DiagnosticSeverity.Info, false), (converted.Code, converted.Name, converted.DefaultSeverity, converted.EscalatesInStrict));
        Assert.False(notUtf8.IsRetired);
        Assert.False(converted.IsRetired);
        Assert.DoesNotContain(ReleasedCodes, released => released.Code is "PM0055" or "PM0056");
        Assert.Same(notUtf8, DiagnosticCatalog.All[^6]);
        Assert.Same(converted, DiagnosticCatalog.All[^5]);
    }

    /// <summary>
    ///     Test that the code added in 0.3.0 for a refused lowering of the project file (<c>PM0057</c>) is the entry before
    ///     the last of the catalog: an Info that strict mode never escalates (the code that was kept already fails a strict
    ///     build), not retired.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_SeverityOverrideRefused_IsAnInfoThatStrictDoesNotEscalateAtTheEnd()
    {
        // Act: look up the code of the constant
        var info = DiagnosticCatalog.Find(DiagnosticCodes.SeverityOverrideRefused);

        // Assert: appended after the released codes, Info, not escalated, not retired, and the last of the catalog
        Assert.NotNull(info);
        Assert.Equal(("PM0057", nameof(DiagnosticCodes.SeverityOverrideRefused), DiagnosticSeverity.Info, false), (info.Code, info.Name, info.DefaultSeverity, info.EscalatesInStrict));
        Assert.False(info.IsRetired);
        Assert.DoesNotContain(ReleasedCodes, released => released.Code == info.Code);
        Assert.Same(info, DiagnosticCatalog.All[^4]);
    }

    /// <summary>
    ///     Test that the code added in 0.3.0 for an in-memory attachment that cannot be embedded (<c>PM0058</c>) is the third
    ///     entry from the end of the catalog: an Error by default (so that a PDF/A-3 file that lacks its record does not pass
    ///     unnoticed) that strict mode has nothing to escalate, and not retired.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_AttachmentProblem_IsAnErrorAtTheEnd()
    {
        // Act: look up the code of the constant
        var info = DiagnosticCatalog.Find(DiagnosticCodes.AttachmentProblem);

        // Assert: appended after the released codes, Error, not escalated (it is one already), not retired, and the last of the catalog
        Assert.NotNull(info);
        Assert.Equal(("PM0058", nameof(DiagnosticCodes.AttachmentProblem), DiagnosticSeverity.Error, false), (info.Code, info.Name, info.DefaultSeverity, info.EscalatesInStrict));
        Assert.False(info.IsRetired);
        Assert.DoesNotContain(ReleasedCodes, released => released.Code == info.Code);
        Assert.Same(info, DiagnosticCatalog.All[^3]);
    }

    /// <summary>
    ///     Test that the codes added in 0.3.0 for custom properties are the last entries of the catalog: <c>PM0059</c> (a
    ///     fact or a setting that is not valid) is an Error that strict mode has nothing to escalate, <c>PM0060</c> (a copy
    ///     that cannot be written to the information dictionary) is a Warning that strict mode makes an error, neither is
    ///     retired, and the catalog has the 57 codes of this release (50 released and seven added).
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_PropertyCodes_AreTheLastTwoEntries()
    {
        // Act: look up the codes of the constants
        var problem = DiagnosticCatalog.Find(DiagnosticCodes.PropertyProblem);
        var notInInfo = DiagnosticCatalog.Find(DiagnosticCodes.PropertyNotInInfo);

        // Assert: appended after the released codes, with their severities, not retired, and at the end of the catalog
        Assert.NotNull(problem);
        Assert.NotNull(notInInfo);
        Assert.Equal(("PM0059", nameof(DiagnosticCodes.PropertyProblem), DiagnosticSeverity.Error, false), (problem.Code, problem.Name, problem.DefaultSeverity, problem.EscalatesInStrict));
        Assert.Equal(("PM0060", nameof(DiagnosticCodes.PropertyNotInInfo), DiagnosticSeverity.Warning, true), (notInInfo.Code, notInInfo.Name, notInInfo.DefaultSeverity, notInInfo.EscalatesInStrict));
        Assert.False(problem.IsRetired);
        Assert.False(notInInfo.IsRetired);
        Assert.DoesNotContain(ReleasedCodes, released => released.Code is "PM0059" or "PM0060");
        Assert.Same(problem, DiagnosticCatalog.All[^2]);
        Assert.Same(notInInfo, DiagnosticCatalog.All[^1]);
        Assert.Equal(ReleasedCodes.Count + 7, DiagnosticCatalog.All.Count);
        Assert.Equal(57, DiagnosticCatalog.All.Count);
    }

    /// <summary>
    ///     Test that the constants are reachable by a program: the code, the entry, and the catalog are public, the
    ///     catalog and the code class are static, and every constant is a public string constant.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_PublicSurface_IsPublic()
    {
        // Arrange: the three types
        var types = new[] { typeof(DiagnosticCodes), typeof(DiagnosticInfo), typeof(DiagnosticCatalog) };

        // Act: count the constants, public or not, and look at the shapes of the types
        var all = typeof(DiagnosticCodes).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        var publicConstants = ConstantFields();

        // Assert: public types, static classes, and no constant hidden from callers
        Assert.All(types, type => Assert.True(type.IsPublic, $"{type.Name} is not public."));
        Assert.True(typeof(DiagnosticCodes).IsAbstract && typeof(DiagnosticCodes).IsSealed);
        Assert.True(typeof(DiagnosticCatalog).IsAbstract && typeof(DiagnosticCatalog).IsSealed);
        Assert.True(typeof(DiagnosticInfo).IsSealed);
        Assert.Equal(all.Length, publicConstants.Count);
        Assert.Equal(DiagnosticCatalog.All.Count, publicConstants.Count);
    }

    /// <summary>
    ///     Test that a known code is found with its entry and that an unknown code, a code in another case, and null are
    ///     not (the lookup is ordinal and never throws).
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_Find_KnownAndUnknownCodes()
    {
        // Act: look up a known code and four codes that are not in the catalog
        var known = DiagnosticCatalog.Find(DiagnosticCodes.UnsupportedLinkTarget);
        var unknown = DiagnosticCatalog.Find("PM9999");
        var lower = DiagnosticCatalog.Find("pm0006");
        var nothing = DiagnosticCatalog.Find(null);
        var empty = DiagnosticCatalog.Find(string.Empty);

        // Assert: the entry for the known code and nothing for the others, and Contains agrees
        Assert.NotNull(known);
        Assert.Equal("PM0006", known.Code);
        Assert.Equal("UnsupportedLinkTarget", known.Name);
        Assert.Equal(DiagnosticSeverity.Warning, known.DefaultSeverity);
        Assert.True(known.EscalatesInStrict);
        Assert.False(known.IsRetired);
        Assert.Same(known, DiagnosticCatalog.All.Single(info => info.Code == "PM0006"));
        Assert.Null(unknown);
        Assert.Null(lower);
        Assert.Null(nothing);
        Assert.Null(empty);
        Assert.True(DiagnosticCatalog.Contains(DiagnosticCodes.SystemFontUsed));
        Assert.False(DiagnosticCatalog.Contains("PM9999"));
        Assert.False(DiagnosticCatalog.Contains(null));
    }

    /// <summary>
    ///     Test that the flag of strict mode agrees with what the compiler does in the layout stage: every code whose
    ///     warning the strict step of the layout makes an error has the flag, and a note never has it.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_EscalatesInStrict_AgreesWithTheLayoutStrictStep()
    {
        // Arrange: a warning of every code, given to the strict step of the layout stage
        foreach (var info in DiagnosticCatalog.All)
        {
            var warning = new Diagnostic(DiagnosticSeverity.Warning, info.Code, "probe", null, null);

            // Act: apply the strict step
            var severity = PrintMarkCompiler.ApplyStrictToLayout([warning], true)[0].Severity;

            // Assert: a code that the step escalates has the flag
            Assert.True(
                severity != DiagnosticSeverity.Error || info.EscalatesInStrict,
                $"{info.Code} is escalated by strict mode but its entry says it is not.");
        }

        Assert.DoesNotContain(DiagnosticCatalog.All, info => info.DefaultSeverity == DiagnosticSeverity.Info && info.EscalatesInStrict);
    }

    /// <summary>
    ///     Test that every diagnostic that the compiler reports for a set of documents that cause many kinds of problem has
    ///     a code that is in the catalog, whichever stage reported it: plain Markdown, and a project with a bad key and a
    ///     strict run.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_EmittedCodes_AreAllInTheCatalog()
    {
        // Arrange: documents that cause problems in the parser, the layout, the navigation, and the renderer
        string[] documents =
        [
            "+---+-----+\n| a | b   |\n+===+=====+\n| 1 | - x |\n+---+-----+\n",
            "see ![alt](https://example.org/image.png) here",
            "<div>block</div>\n\ntext <b>bold</b> and <file> here",
            "text\n\n[^1]: never referenced\n",
            "[text](relative.md) and [anchor](#nowhere)",
            new string('>', 100) + " deep",
            "check \uE000",
            "![missing](missing-picture.png)\n\nSee @fig:nothing and @tbl:nothing.\n",
            "# A {.nope}\n\n[x]{.unknown} text\n",
            "# A\n\n$$\\frac{$$\n",
            "| a very long header cell that cannot shrink | another very long header cell that cannot shrink | c |\n| --- | --- | --- |\n| x | y | z |\n",
            string.Empty
        ];
        var compiler = new PrintMarkCompiler(new CompileOptions { PdfA = PdfALevel.A3b });

        // Act: compile each and collect the codes
        var codes = documents
            .SelectMany(document =>
            {
                compiler.Compile([new MarkdownSource("doc.md", document)], out var result);
                return result.Diagnostics.Select(d => d.Code);
            })
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Assert: the documents cause several kinds of problem, and the catalog knows every code that came out
        Assert.True(codes.Count >= 8, $"The documents caused only {codes.Count} kinds of problem.");
        Assert.All(codes, code => Assert.True(DiagnosticCatalog.Contains(code), $"{code} is reported but is not in the catalog."));
    }

    /// <summary>
    ///     Test that every diagnostic of a strict project that has an unknown key, a field without a value, and a document
    ///     with an HTML block has a code that is in the catalog, in the diagnostics of the load and of the compilation.
    /// </summary>
    [Fact]
    public void DiagnosticCatalog_EmittedCodes_OfAStrictProject_AreAllInTheCatalog()
    {
        // Arrange: a project folder whose project file has an unknown key and a metadata field that is not defined
        using var scratch = ScratchDirectory.Create("printmark_catalog_");
        File.WriteAllText(Path.Combine(scratch.Path, "printmark.yaml"), "printmark: 1\nbogus: 1\nfiles: [a.md]\nmetadata:\n  title: \"{nothing}\"\n");
        File.WriteAllText(Path.Combine(scratch.Path, "a.md"), "# A\n\n<div>raw</div>\n");
        using var scope = Scope.Trusted(scratch.Path);

        // Act: load the project in strict mode and compile it when it loaded
        var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Strict = true }, TestContext.Current.CancellationToken);
        var codes = project.Diagnostics.Select(d => d.Code).ToList();
        if (!project.HasErrors)
        {
            new PrintMarkCompiler().Compile(project, out var result);
            codes.AddRange(result.Diagnostics.Select(d => d.Code));
        }

        // Assert: the unknown key was reported, and every code that was reported is in the catalog
        Assert.Contains(DiagnosticCodes.UnknownKey, codes);
        Assert.All(codes, code => Assert.True(DiagnosticCatalog.Contains(code), $"{code} is reported but is not in the catalog."));
    }
}
