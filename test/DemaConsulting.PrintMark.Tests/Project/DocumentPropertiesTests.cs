using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Project;

/// <summary>
///     Unit tests for the DocumentMetadata unit that concern the custom properties (<see cref="DocumentProperties"/>): the
///     <c>custom-properties</c> block, the facts of the host, the precedence of the host, the rules for names, values,
///     namespaces, and prefixes, the limits, the copy to the information dictionary, the order, and the diagnostics.
/// </summary>
public class DocumentPropertiesTests
{
    private const string DefaultNamespace = "urn:demaconsulting:printmark:properties:";

    private static readonly IReadOnlyDictionary<string, string> NoHost = new Dictionary<string, string>();

    private static MetaMap Load(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        return DocumentMetadata.FromRoot(YamlReader.Read(yaml, "m.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);
    }

    private static ResolvedProperties Resolve(
        MetaMap metadata,
        List<Diagnostic> diagnostics,
        IReadOnlyDictionary<string, string>? host = null,
        string? hostNamespace = null,
        string? hostPrefix = null,
        bool? hostInInfo = null,
        bool infoAllowed = true,
        bool strict = false,
        IReadOnlyDictionary<string, string>? constants = null) =>
        DocumentProperties.Resolve(metadata, constants, host ?? NoHost, hostNamespace, hostPrefix, hostInInfo, infoAllowed, strict, new SourcePlace("m.yaml", 1), diagnostics);

    private static ResolvedProperties Resolve(string yaml, List<Diagnostic> diagnostics, IReadOnlyDictionary<string, string>? host = null) =>
        Resolve(Load(yaml), diagnostics, host);

    private static Dictionary<string, string> Host(params (string Name, string Value)[] facts) =>
        facts.ToDictionary(fact => fact.Name, fact => fact.Value, StringComparer.Ordinal);

    private static string[] Names(ResolvedProperties properties) => [.. properties.Facts.Select(fact => fact.Key)];

    /// <summary>
    ///     Proves that the facts of the block are read with the default namespace and prefix, expanded, and given in ordinal
    ///     order of the name, with no copy to the information dictionary and no report.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_FrontMatterValues_AreReadWithDefaultNamespaceAndPrefix()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve("title: T\ndocnumber: D-100\ncustom-properties:\n  values:\n    DocNumber: \"{docnumber}\"\n    Digest: sha256:9f2c\n", diagnostics);

        // Assert
        Assert.Equal(DefaultNamespace, resolved.Namespace);
        Assert.Equal("printmark", resolved.Prefix);
        Assert.Equal([new("Digest", "sha256:9f2c"), new("DocNumber", "D-100")], resolved.Facts);
        Assert.Empty(resolved.InfoEntries);
        Assert.Empty(diagnostics);
        Assert.Equal(CompileOptions.DefaultCustomPropertyNamespace, DefaultNamespace);
        Assert.Equal("printmark", CompileOptions.DefaultCustomPropertyPrefix);
    }

    /// <summary>
    ///     Proves that the <c>namespace</c>, <c>prefix</c>, and <c>info</c> keys of the block replace the defaults, and that
    ///     every YAML 1.2 Core spelling of a boolean is read.
    /// </summary>
    [Theory]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("TRUE", true)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData("FALSE", false)]
    public void DocumentProperties_Resolve_NamespacePrefixAndInfoKeys_OverrideTheDefaults(string info, bool copied)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve($"custom-properties:\n  namespace: https://example.com/ns/report/1.0/\n  prefix: rep\n  info: {info}\n  values:\n    Digest: abc\n", diagnostics);

        // Assert
        Assert.Equal(("https://example.com/ns/report/1.0/", "rep"), (resolved.Namespace, resolved.Prefix));
        Assert.Equal(copied ? [new("Digest", "abc")] : [], resolved.InfoEntries);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that two front matter files merge by name and that the later file wins, as every metadata map does.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_TwoFrontMatterFiles_MergeByNameAndLaterWins()
    {
        // Arrange
        var first = Load("custom-properties:\n  values:\n    A: one\n    B: one\n");
        var second = Load("custom-properties:\n  values:\n    B: two\n    C: two\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(DocumentMetadata.Layer([first, second]), diagnostics);

        // Assert
        Assert.Equal([new("A", "one"), new("B", "two"), new("C", "two")], resolved.Facts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a fact of the host replaces the fact of the content with the same name, and that the other facts of
    ///     the content stay.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_HostValue_BeatsContentValueOfTheSameName()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve("custom-properties:\n  values:\n    Digest: from-the-content\n    Other: kept\n", diagnostics, Host(("Digest", "from-the-host")));

        // Assert
        Assert.Equal([new("Digest", "from-the-host"), new("Other", "kept")], resolved.Facts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the namespace, the prefix, and the copy of the host beat the block, including a host that switches the
    ///     copy off and one that switches it on.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_HostNamespacePrefixAndInfo_BeatContent()
    {
        // Arrange
        var content = Load("custom-properties:\n  namespace: https://content.example/ns/\n  prefix: cnt\n  info: true\n  values:\n    Digest: abc\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var off = Resolve(content, diagnostics, hostNamespace: "https://host.example/ns/", hostPrefix: "hst", hostInInfo: false);
        var on = Resolve(Load("custom-properties:\n  values:\n    Digest: abc\n"), diagnostics, hostInInfo: true);

        // Assert
        Assert.Equal(("https://host.example/ns/", "hst"), (off.Namespace, off.Prefix));
        Assert.Empty(off.InfoEntries);
        Assert.Equal([new("Digest", "abc")], on.InfoEntries);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a name of the host whose fact cannot be written (an invalid name, or an invalid value) still reserves
    ///     the name: the content cannot supply a fact of that name, and only the fact of the host is reported.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_InvalidHostName_StillReservesTheNameAgainstContent()
    {
        // Arrange
        var content = Load("custom-properties:\n  values:\n    Digest: from-the-content\n    1a: from-the-content\n    Other: kept\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(content, diagnostics, Host(("Digest", "bad\u0001value"), ("1a", "x")));

        // Assert
        Assert.Equal(["Other"], Names(resolved));
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticCodes.PropertyProblem, DiagnosticSeverity.Error, null), (d.Code, d.Severity, d.Source)));
        Assert.Contains(diagnostics, d => d.Message.Contains("CompileOptions.CustomProperties", StringComparison.Ordinal) && d.Message.Contains("'Digest'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that valid names are accepted: letters, digits after the first character, <c>.</c>, <c>-</c>, <c>_</c>,
    ///     and non-ASCII letters.
    /// </summary>
    [Theory]
    [InlineData("Digest")]
    [InlineData("doc.number")]
    [InlineData("doc-number")]
    [InlineData("_x")]
    [InlineData("a1")]
    [InlineData("\u00FCn\u00EF")]
    [InlineData("\u65E5\u672C")]
    public void DocumentProperties_Resolve_ValidNames_AreAccepted(string name)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("title: T\n"), diagnostics, Host((name, "v")), hostInInfo: true);

        // Assert
        Assert.Equal([new(name, "v")], resolved.Facts);
        Assert.Equal([new(name, "v")], resolved.InfoEntries);
        Assert.Empty(diagnostics);
        Assert.True(DocumentProperties.IsValidName(name));
        Assert.True(DocumentProperties.IsValidInfoName(name));
    }

    /// <summary>
    ///     Proves that a name that is not an XML name without a colon, or is over 127 UTF-8 bytes, is reported as PM0059 and
    ///     left out, whether it comes from the host or from the content.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("1a")]
    [InlineData("a b")]
    [InlineData("a:b")]
    [InlineData("A/B")]
    [InlineData("-a")]
    public void DocumentProperties_Resolve_InvalidNames_ReportPM0059AndAreLeftOut(string name)
    {
        // Arrange
        var fromHost = new List<Diagnostic>();
        var fromContent = new List<Diagnostic>();

        // Act
        var host = Resolve(Load("title: T\n"), fromHost, Host((name, "v")));
        var content = Resolve(Load("custom-properties:\n  values:\n    \"" + name + "\": v\n    Good: v\n"), fromContent);

        // Assert
        Assert.Empty(host.Facts);
        Assert.Equal(["Good"], Names(content));
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(fromHost).Code);
        Assert.Equal((DiagnosticCodes.PropertyProblem, "m.yaml"), (Assert.Single(fromContent).Code, fromContent[0].Source));
        Assert.False(DocumentProperties.IsValidName(name));
    }

    /// <summary>
    ///     Proves the limit of 127 UTF-8 bytes of a name: 127 ASCII letters pass, 128 do not, and a name of non-ASCII
    ///     letters is measured in bytes, not characters.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_NameOver127Bytes_ReportsPM0059()
    {
        // Arrange
        var fits = new string('a', 127);
        var long128 = new string('a', 128);
        var wide = new string('\u65E5', 43);
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("title: T\n"), diagnostics, Host((fits, "v"), (long128, "v"), (wide, "v")));

        // Assert: 43 characters of three bytes are 129 bytes
        Assert.Equal([fits], Names(resolved));
        Assert.Equal(2, diagnostics.Count);
        Assert.True(DocumentProperties.IsValidInfoName(fits));
        Assert.False(DocumentProperties.IsValidInfoName(long128));
    }

    /// <summary>
    ///     Proves that the nine standard keys of the information dictionary stay in XMP and are reported as PM0060 (a
    ///     warning) when the copy is asked for, and that the same name in another letter case is a custom entry.
    /// </summary>
    [Theory]
    [InlineData("Title")]
    [InlineData("Author")]
    [InlineData("Subject")]
    [InlineData("Keywords")]
    [InlineData("Creator")]
    [InlineData("Producer")]
    [InlineData("CreationDate")]
    [InlineData("ModDate")]
    [InlineData("Trapped")]
    public void DocumentProperties_Resolve_StandardInfoKeys_ReportPM0060AndStayInXmp(string name)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("title: T\n"), diagnostics, Host((name, "v"), (name.ToLowerInvariant(), "w")), hostInInfo: true);

        // Assert
        Assert.Equal(2, resolved.Facts.Count);
        Assert.Equal([new(name.ToLowerInvariant(), "w")], resolved.InfoEntries);
        var report = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.PropertyNotInInfo, DiagnosticSeverity.Warning), (report.Code, report.Severity));
        Assert.Contains($"'{name}'", report.Message, StringComparison.Ordinal);
        Assert.False(DocumentProperties.IsValidInfoName(name));
    }

    /// <summary>
    ///     Proves that an absolute URI of any scheme is a usable namespace, a <c>urn:</c> name ending in a colon as the
    ///     default does, one ending in a slash or a hash, and one that is a <c>urn:</c> without a trailing separator.
    /// </summary>
    [Theory]
    [InlineData("urn:demaconsulting:printmark:properties:")]
    [InlineData("urn:example:report")]
    [InlineData("https://example.com/ns/report/1.0/")]
    [InlineData("http://example.com/ns#")]
    [InlineData("tag:example.com,2026:props/")]
    public void DocumentProperties_Resolve_AbsoluteUriOfAnyScheme_IsAValidNamespace(string text)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("custom-properties:\n  namespace: \"" + text + "\"\n  values:\n    A: v\n"), diagnostics);

        // Assert
        Assert.True(DocumentProperties.IsValidNamespace(text));
        Assert.Equal(text, resolved.Namespace);
        Assert.Equal(["A"], Names(resolved));
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a namespace that is not usable writes no fact at all and is reported once: a relative one, a rooted
    ///     path, one with white space, an empty one, one without a scheme, and one of the namespaces that the PDF library
    ///     manages itself; and that the same is true when it comes from the content, also for a key that is not a text.
    /// </summary>
    [Theory]
    [InlineData("docs/ns")]
    [InlineData("/docs/ns")]
    [InlineData("https://example.com/a b")]
    [InlineData("")]
    [InlineData("no-scheme")]
    [InlineData("1abc:x")]
    [InlineData("http://purl.org/dc/elements/1.1/")]
    public void DocumentProperties_Resolve_InvalidNamespace_ReportsPM0059AndWritesNothing(string text)
    {
        // Arrange
        var fromHost = new List<Diagnostic>();
        var fromContent = new List<Diagnostic>();

        // Act
        var host = Resolve(Load("custom-properties:\n  values:\n    A: v\n"), fromHost, hostNamespace: text);
        var content = Resolve(Load("custom-properties:\n  namespace: \"" + text + "\"\n  values:\n    A: v\n"), fromContent);

        // Assert
        Assert.Empty(host.Facts);
        Assert.Empty(content.Facts);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(fromHost).Code);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(fromContent).Code);
        Assert.False(DocumentProperties.IsValidNamespace(text));
    }

    /// <summary>
    ///     Proves that a namespace that is a list is reported as PM0059 and writes nothing, and that a host namespace that is
    ///     valid takes its place.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_NamespaceThatIsNotText_ReportsPM0059UnlessTheHostGivesOne()
    {
        // Arrange
        var content = Load("custom-properties:\n  namespace: [a, b]\n  values:\n    A: v\n");
        var bad = new List<Diagnostic>();
        var good = new List<Diagnostic>();

        // Act
        var without = Resolve(content, bad);
        var with = Resolve(content, good, hostNamespace: "https://host.example/ns/");

        // Assert
        Assert.Empty(without.Facts);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(bad).Code);
        Assert.Equal(["A"], Names(with));
        Assert.Empty(good);
    }

    /// <summary>
    ///     Proves that a prefix that is not usable writes no fact at all and is reported once: one that starts with xml in any
    ///     letter case, the prefix of a managed namespace, one that is not an XML name, and one with a colon.
    /// </summary>
    [Theory]
    [InlineData("xml-a")]
    [InlineData("XMLx")]
    [InlineData("dc")]
    [InlineData("pdfaid")]
    [InlineData("1a")]
    [InlineData("a:b")]
    [InlineData("")]
    public void DocumentProperties_Resolve_InvalidPrefix_ReportsPM0059AndWritesNothing(string text)
    {
        // Arrange
        var fromHost = new List<Diagnostic>();
        var fromContent = new List<Diagnostic>();

        // Act
        var host = Resolve(Load("custom-properties:\n  values:\n    A: v\n"), fromHost, hostPrefix: text);
        var content = Resolve(Load("custom-properties:\n  prefix: \"" + text + "\"\n  values:\n    A: v\n"), fromContent);

        // Assert
        Assert.Empty(host.Facts);
        Assert.Empty(content.Facts);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(fromHost).Code);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(fromContent).Code);
        Assert.False(DocumentProperties.IsValidPrefix(text));
    }

    /// <summary>
    ///     Proves that the values of the content are field templates: metadata fields, a default, a conditional group, and a
    ///     constant of the theme expand, and the text is not trimmed or collapsed.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_ValueTemplates_ExpandStaticFieldsAndThemeConstants()
    {
        // Arrange
        var metadata = Load("title: The Report\ndocnumber: D-100\nversion: 2.1\nauthor: [{name: Ann}, {name: Bob}]\n"
            + "custom-properties:\n  values:\n    A: \"{docnumber}\"\n    B: \"{title} v{version}\"\n    C: \"{theme.company}\"\n    D: \"{edition|1st}\"\n"
            + "    E: \"{author.*.name}\"\n    F: \"{docnumber}{? rev {docrev}}\"\n    G: \"  {docnumber}   x  \"\n");
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(metadata, diagnostics, constants: new Dictionary<string, string> { ["company"] = "Acme" });

        // Assert
        Assert.Equal(
            [new("A", "D-100"), new("B", "The Report v2.1"), new("C", "Acme"), new("D", "1st"), new("E", "Ann, Bob"), new("F", "D-100"), new("G", "  D-100   x  ")],
            resolved.Facts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a template with a field that has no value leaves the fact out and reports only PM0059 (an error that
    ///     names the field), never a fact that is empty or half expanded.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_TemplateWithMissingField_LeavesTheFactOutWithPM0059()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve("title: T\ncustom-properties:\n  values:\n    A: \"x {nothing} y\"\n    B: ok\n", diagnostics);

        // Assert
        Assert.Equal(["B"], Names(resolved));
        var report = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.PropertyProblem, DiagnosticSeverity.Error, "m.yaml", 4), (report.Code, report.Severity, report.Source, report.Line));
        Assert.Contains("nothing", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a late field such as the page number, and a template with bad syntax, leave the fact out with PM0059.
    /// </summary>
    [Theory]
    [InlineData("{page}")]
    [InlineData("{unclosed")]
    [InlineData("stray }")]
    public void DocumentProperties_Resolve_TemplateWithLateFieldOrBadSyntax_LeavesTheFactOut(string template)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("title: T\ncustom-properties:\n  values:\n    A: \"" + template + "\"\n"), diagnostics);

        // Assert
        Assert.Empty(resolved.Facts);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a template that is not empty and expands to nothing is PM0059, while an empty text (and the YAML
    ///     word none) is a valid, empty fact.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_EmptyTemplateResult_IsAnErrorButAnEmptyTextIsAFact()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve("title: T\ncustom-properties:\n  values:\n    Blank: \"\"\n    Word: none\n    Nothing: \"{edition|}\"\n", diagnostics);

        // Assert
        Assert.Equal([new("Blank", string.Empty), new("Word", string.Empty)], resolved.Facts);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that doubled braces are literal braces in the content.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_EscapedBraces_AreLiteral()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve("custom-properties:\n  values:\n    A: \"{{docnumber}}\"\n", diagnostics);

        // Assert
        Assert.Equal([new("A", "{docnumber}")], resolved.Facts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a value of the host is literal: braces are never expanded, so a digest or a template-like text is
    ///     written as given.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_HostValueWithBraces_IsNotExpanded()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("title: T\ndocnumber: D-1\n"), diagnostics, Host(("A", "{docnumber}"), ("B", "{{x}}"), ("C", "{page}")));

        // Assert
        Assert.Equal([new("A", "{docnumber}"), new("B", "{{x}}"), new("C", "{page}")], resolved.Facts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a value keeps its leading, trailing, and inner white space, and that a carriage return, alone or
    ///     before a line feed, becomes a line feed.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_Values_KeepWhiteSpaceAndCrLfBecomesLf()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("custom-properties:\n  values:\n    Padded: \"  x   y  \"\n"), diagnostics, Host(("Lines", "  a\r\nb\rc\nd\t "), ("Tab", "a\tb")));

        // Assert
        Assert.Equal([new("Lines", "  a\nb\nc\nd\t "), new("Padded", "  x   y  "), new("Tab", "a\tb")], resolved.Facts);
        Assert.Empty(diagnostics);
        Assert.Equal("a\nb\nc", DocumentProperties.NormalizeValue("a\r\nb\rc"));
    }

    /// <summary>
    ///     Proves that a control character, a lone surrogate, and a non-character are PM0059, and that a surrogate pair
    ///     (an emoji) is a valid value.
    /// </summary>
    [Theory]
    [InlineData("a\u0001b", false)]
    [InlineData("a\u0000b", false)]
    [InlineData("a\u007Fb", false)]
    [InlineData("a\uFFFEb", false)]
    [InlineData("a\uD83D\uDE00b", true)]
    public void DocumentProperties_Resolve_ControlCharacterOrSurrogatePair_ReportsPM0059(string value, bool valid)
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("title: T\n"), diagnostics, Host(("A", value)));

        // Assert
        Assert.Equal(valid ? 1 : 0, resolved.Facts.Count);
        Assert.Equal(valid ? 0 : 1, diagnostics.Count);
    }

    /// <summary>
    ///     Proves that a lone high surrogate, a lone low surrogate, and a reversed pair are PM0059 (the values are made in code,
    ///     because a test argument cannot carry a lone surrogate).
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_LoneSurrogate_ReportsPM0059()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var high = "a" + (char)0xD800 + "b";
        var low = "a" + (char)0xDC00 + "b";
        var reversed = "" + (char)0xDC00 + (char)0xD800;

        // Act
        var resolved = Resolve(Load("title: T\n"), diagnostics, Host(("High", high), ("Low", low), ("Reversed", reversed)));

        // Assert
        Assert.Empty(resolved.Facts);
        Assert.Equal(3, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Contains("lone surrogate", d.Message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves the limits: a value of 4,096 characters is written and one of 4,097 is not, and with 300 facts the first
    ///     256 in ordinal order of the name are written and one report says how many were left out.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_ValueOverLimit_AndMoreThan256Facts_ReportPM0059AndKeepTheFirstInOrder()
    {
        // Arrange
        var longFits = new string('x', DocumentProperties.MaxValueLength);
        var tooLong = new string('x', DocumentProperties.MaxValueLength + 1);
        var valueDiagnostics = new List<Diagnostic>();
        var countDiagnostics = new List<Diagnostic>();
        var many = Enumerable.Range(0, 300).Select(index => ($"P{index:D3}", "v")).Reverse().ToArray();

        // Act
        var values = Resolve(Load("title: T\n"), valueDiagnostics, Host(("Fits", longFits), ("Long", tooLong)));
        var capped = Resolve(Load("title: T\n"), countDiagnostics, Host(many));

        // Assert
        Assert.Equal(["Fits"], Names(values));
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(valueDiagnostics).Code);
        Assert.Equal(DocumentProperties.MaxProperties, capped.Facts.Count);
        Assert.Equal("P000", capped.Facts[0].Key);
        Assert.Equal("P255", capped.Facts[^1].Key);
        var report = Assert.Single(countDiagnostics);
        Assert.Contains("300", report.Message, StringComparison.Ordinal);
        Assert.Contains("44", report.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a value that is a list or a map, and a block or a <c>values</c> key of another kind, are PM0059.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_ListOrMapValue_ReportsPM0059()
    {
        // Arrange
        var listOrMap = new List<Diagnostic>();
        var blockText = new List<Diagnostic>();
        var valuesList = new List<Diagnostic>();
        var none = new List<Diagnostic>();

        // Act
        var a = Resolve("custom-properties:\n  values:\n    Tags: [a, b]\n    Nested: {x: y}\n    Ok: fine\n", listOrMap);
        var b = Resolve("custom-properties: abc\n", blockText);
        var c = Resolve("custom-properties:\n  values: [a]\n", valuesList);
        var d = Resolve("custom-properties: none\n", none);

        // Assert
        Assert.Equal(["Ok"], Names(a));
        Assert.Equal(2, listOrMap.Count);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(blockText).Code);
        Assert.Equal(DiagnosticCodes.PropertyProblem, Assert.Single(valuesList).Code);
        Assert.Empty(b.Facts);
        Assert.Empty(c.Facts);
        Assert.Empty(d.Facts);
        Assert.Empty(none);
    }

    /// <summary>
    ///     Proves that a key of the block that is not known is reported as PM0013, a warning (an error when strict) at the
    ///     place of the key, and does not change the facts.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_UnknownKeyInBlock_ReportsPM0013()
    {
        // Arrange
        var lenient = new List<Diagnostic>();
        var strict = new List<Diagnostic>();
        var metadata = Load("custom-properties:\n  values:\n    A: v\n  color: red\n");

        // Act
        var resolved = Resolve(metadata, lenient);
        _ = Resolve(metadata, strict, strict: true);

        // Assert
        Assert.Equal(["A"], Names(resolved));
        var warning = Assert.Single(lenient);
        Assert.Equal((DiagnosticCodes.UnknownKey, DiagnosticSeverity.Warning, "m.yaml", 4), (warning.Code, warning.Severity, warning.Source, warning.Line));
        Assert.Contains("'color'", warning.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(strict).Severity);
    }

    /// <summary>
    ///     Proves that an <c>info</c> that is not a YAML 1.2 boolean (<c>yes</c>, <c>on</c>, a word) is PM0059 and switches
    ///     the copy off, and that the host can still set it.
    /// </summary>
    [Theory]
    [InlineData("yes")]
    [InlineData("on")]
    [InlineData("1")]
    [InlineData("maybe")]
    [InlineData("\"true\"")]
    [InlineData("'false'")]
    public void DocumentProperties_Resolve_InfoNotABoolean_ReportsPM0059(string info)
    {
        // Arrange
        var metadata = Load("custom-properties:\n  info: " + info + "\n  values:\n    A: v\n");
        var diagnostics = new List<Diagnostic>();
        var hostSet = new List<Diagnostic>();

        // Act
        var resolved = Resolve(metadata, diagnostics);
        var overridden = Resolve(metadata, hostSet, hostInInfo: true);

        // Assert
        Assert.Equal(["A"], Names(resolved));
        Assert.Empty(resolved.InfoEntries);
        var report = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.PropertyProblem, 2), (report.Code, report.Line));
        Assert.Equal(["A"], overridden.InfoEntries.Select(entry => entry.Key));
        Assert.Empty(hostSet);
    }

    /// <summary>
    ///     Proves that when the information dictionary may not hold custom entries (PDF/A-4), every fact stays in XMP, no
    ///     entry is written, and each fact is reported once as PM0060.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_InfoNotAllowed_ReportsPM0060ForEachFactAndWritesNoInfoEntry()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var resolved = Resolve(Load("custom-properties:\n  info: true\n  values:\n    A: v\n    B: w\n"), diagnostics, infoAllowed: false);

        // Assert
        Assert.Equal(["A", "B"], Names(resolved));
        Assert.Empty(resolved.InfoEntries);
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticCodes.PropertyNotInInfo, DiagnosticSeverity.Warning), (d.Code, d.Severity)));
        Assert.All(diagnostics, d => Assert.Contains("PDF/A-4", d.Message, StringComparison.Ordinal));
        Assert.Equal([("m.yaml", 4), ("m.yaml", 5)], diagnostics.Select(d => (d.Source!, d.Line!.Value)));
    }

    /// <summary>
    ///     Proves that strict mode makes PM0060 an error, for a standard key and for PDF/A-4.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_StrictMakesPM0060AnError()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = Resolve(Load("custom-properties:\n  info: true\n  values:\n    Title: v\n"), diagnostics, strict: true);
        _ = Resolve(Load("custom-properties:\n  info: true\n  values:\n    A: v\n"), diagnostics, infoAllowed: false, strict: true);

        // Assert
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticCodes.PropertyNotInInfo, DiagnosticSeverity.Error), (d.Code, d.Severity)));
    }

    /// <summary>
    ///     Proves that the order of the facts is the ordinal order of the name (upper case before lower case), whichever
    ///     order the content or the host gave them in.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_OrderIsOrdinalAndIndependentOfInputOrder()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var forward = Resolve(Load("custom-properties:\n  info: true\n  values:\n    b: 1\n    A: 2\n    a: 3\n    B: 4\n"), diagnostics);
        var backward = Resolve(Load("custom-properties:\n  info: true\n  values:\n    B: 4\n    a: 3\n    A: 2\n    b: 1\n"), diagnostics);
        var host = Resolve(Load("title: T\n"), diagnostics, Host(("b", "1"), ("A", "2"), ("a", "3"), ("B", "4")), hostInInfo: true);

        // Assert
        Assert.Equal(["A", "B", "a", "b"], Names(forward));
        Assert.Equal(forward.Facts, backward.Facts);
        Assert.Equal(forward.Facts, host.Facts);
        Assert.Equal(forward.InfoEntries, host.InfoEntries);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that no block and no host value gives the empty set without a report, and that an empty block does too.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_NoBlockNoHostValues_GivesEmpty()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        var none = Resolve("title: T\n", diagnostics);
        var emptyBlock = Resolve("custom-properties:\n  values: {}\n", diagnostics);

        // Assert
        Assert.Same(ResolvedProperties.Empty, none);
        Assert.Empty(emptyBlock.Facts);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a report about a fact of the content names the file and the line of its key, and that a report about
    ///     a fact of the host names no file and says which entry of the dictionary it is.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_Location_NamesTheFileAndLineOfTheKey()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = Resolve(Load("title: T\ncustom-properties:\n  values:\n    Good: v\n    Bad name: v\n"), diagnostics, Host(("X y", "v")));

        // Assert
        var content = Assert.Single(diagnostics, d => d.Source is not null);
        Assert.Equal(("m.yaml", 5), (content.Source, content.Line));
        var host = Assert.Single(diagnostics, d => d.Source is null);
        Assert.Null(host.Line);
        Assert.Contains("CompileOptions.CustomProperties", host.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a name in a message is safe: control characters are shown as a replacement character and a long name is cut.
    /// </summary>
    [Fact]
    public void DocumentProperties_Resolve_NameInAMessage_HasNoControlCharacterAndIsCut()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();

        // Act
        _ = Resolve(Load("title: T\n"), diagnostics, Host(("a\u0001b" + new string('z', 200), "v")));

        // Assert
        var report = Assert.Single(diagnostics);
        Assert.DoesNotContain('\u0001', report.Message);
        Assert.Contains("a\uFFFDb", report.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('z', 100), report.Message, StringComparison.Ordinal);
    }
}
