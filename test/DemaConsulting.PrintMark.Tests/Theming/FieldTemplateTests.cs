using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the FieldTemplate unit and the FieldContext extension point: static fields, paths, wildcards,
///     defaults, escapes, missing fields, and late fields.
/// </summary>
public class FieldTemplateTests
{
    private static readonly MetaMap Meta = Load(
        "title: Guide\nversion: \"1.0\"\nauthor:\n  - {name: A. Writer}\n  - {name: B. Editor}\nsubtitle: none\nkeywords: [x, y]\n");

    private static MetaMap Load(string yaml)
    {
        var diagnostics = new List<Diagnostic>();
        return DocumentMetadata.FromRoot(YamlReader.Read(yaml, "m.yaml", diagnostics), diagnostics, DiagnosticSeverity.Error);
    }

    private static string Expand(string template, out List<Diagnostic> diagnostics, FieldContext? context = null, Func<string, string>? filter = null)
    {
        diagnostics = [];
        return FieldTemplate.Expand(template, context ?? new FieldContext(Meta), diagnostics, "t.yaml", 7, filter);
    }

    /// <summary>
    ///     Proves that text without fields is unchanged and that fields and paths expand.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_FieldsAndPaths_ExpandFromMetadata()
    {
        // Act
        var result = Expand("{title} v{version} by {author.0.name}.pdf", out var diagnostics);

        // Assert
        Assert.Equal("Guide v1.0 by A. Writer.pdf", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a wildcard joins all matches and that a list expands to its values.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_WildcardAndList_JoinWithComma()
    {
        // Act
        var names = Expand("{author.*.name}", out _);
        var keywords = Expand("{keywords}", out _);

        // Assert
        Assert.Equal("A. Writer, B. Editor", names);
        Assert.Equal("x, y", keywords);
    }

    /// <summary>
    ///     Proves that defaults apply to missing and empty values only.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_Default_AppliesWhenMissingOrEmpty()
    {
        // Act
        var result = Expand("{edition|A}|{subtitle|S}|{title|T}|{edition|}", out var diagnostics);

        // Assert: missing and none-empty use the default; present keeps its value; an empty default is silent
        Assert.Equal("A|S|Guide|", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the break tags and the line endings that an author wrote in a value become line feeds, whatever the case
    ///     and the spacing of the tag, and that a value without a break is unchanged.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_BrVariants_BecomeLineFeed()
    {
        // Arrange
        var meta = Load("a: \"One<br>Two\"\nb: \"One<br/>Two\"\nc: \"One <BR /> Two\"\nd: \"One\\r\\nTwo\"\ne: \"One\\nTwo\"\nf: Plain\n");
        var context = new FieldContext(meta);

        // Act
        var result = Expand("{a}|{b}|{c}|{d}|{e}|{f}", out var diagnostics, context);

        // Assert
        Assert.Equal("One\nTwo|One\nTwo|One \n Two|One\nTwo|One\nTwo|Plain", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the template text is never changed (a break tag in a template stays as written), and that the value of
    ///     a theme constant is literal text that is not changed either.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_TemplateBr_Untouched()
    {
        // Arrange
        var context = new FieldContext(Meta, null, false, new Dictionary<string, string> { ["tag"] = "x<br>y" });

        // Act
        var result = Expand("a<br>b {title} {theme.tag}", out var diagnostics, context);

        // Assert
        Assert.Equal("a<br>b Guide x<br>y", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the one line feed that a block scalar keeps at its end is dropped, while the line feeds inside stay, and
    ///     that a list of such values is joined as before.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_BlockScalarTrailingNewline_Dropped()
    {
        // Arrange
        var meta = Load("role: |\n  Head of Design\n  Program Office\nplain: |-\n  Keep\nlist:\n  - |\n    A\n    B\n  - C\n");
        var context = new FieldContext(meta);

        // Act
        var result = Expand("[{role}] [{plain}] [{list}]", out var diagnostics, context);

        // Assert
        Assert.Equal("[Head of Design\nProgram Office] [Keep] [A\nB, C]", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that only the expanded text changes: a reader of the metadata (the title of the PDF file) still sees the
    ///     value as it was written.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_OtherConsumers_MetadataKeepsTheTextAsWritten()
    {
        // Arrange
        var meta = Load("title: \"Guide<br>Part\"\n");

        // Act
        var expanded = Expand("{title}", out _, new FieldContext(meta));

        // Assert
        Assert.Equal("Guide\nPart", expanded);
        Assert.True(meta.TryGet("title", out var raw));
        Assert.Equal("Guide<br>Part", Assert.Single(raw.Leaves()).Text);
    }

    /// <summary>
    ///     Proves that the copy of a metadata tree has the line breaks of every text turned into line feeds, in maps and
    ///     lists, and that the original is not changed.
    /// </summary>
    [Fact]
    public void FieldTemplate_WithLineBreaks_CopiesTheTreeAndKeepsTheOriginal()
    {
        // Arrange
        var meta = Load("a: \"One<br>Two\"\nlist:\n  - {role: \"X <br/> Y\"}\n  - plain\n");

        // Act
        var copy = FieldTemplate.WithLineBreaks(meta);

        // Assert
        Assert.True(copy.TryGet("a", out var a));
        Assert.Equal("One\nTwo", Assert.Single(a.Leaves()).Text);
        Assert.True(copy.TryGet("list.0.role", out var role));
        Assert.Equal("X \n Y", Assert.Single(role.Leaves()).Text);
        Assert.True(copy.TryGet("list.1", out var plain));
        Assert.Equal("plain", Assert.Single(plain.Leaves()).Text);
        Assert.True(meta.TryGet("a", out var original));
        Assert.Equal("One<br>Two", Assert.Single(original.Leaves()).Text);
    }

    /// <summary>
    ///     Proves that doubled braces are literal braces.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_DoubledBraces_AreLiteral()
    {
        // Act
        var result = Expand("{{title}} = {title}", out var diagnostics);

        // Assert
        Assert.Equal("{title} = Guide", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a missing field expands to nothing with an Info, a Warning in strict mode, and that a deliberate
    ///     empty value is silent.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_MissingField_ReportsInfoOrWarningWhenStrict()
    {
        // Act
        var normal = Expand("a{missing}b{subtitle}c", out var normalDiagnostics);
        Expand("{missing}", out var strictDiagnostics, new FieldContext(Meta, null, strict: true));

        // Assert: nothing for the field and the none value; PM0015 with the place
        Assert.Equal("abc", normal);
        var info = Assert.Single(normalDiagnostics);
        Assert.Equal(DiagnosticCodes.MissingField, info.Code);
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Equal(("t.yaml", 7), (info.Source, info.Line ?? 0));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(strictDiagnostics).Severity);
    }

    /// <summary>
    ///     Proves that a late field in a static context is an error that expands to nothing, for every late field name.
    /// </summary>
    [Theory]
    [InlineData("{page}")]
    [InlineData("{page.number}")]
    [InlineData("{pages}")]
    [InlineData("{pages.total}")]
    [InlineData("{section}")]
    [InlineData("{section-number}")]
    [InlineData("{physical-page}")]
    [InlineData("{part}")]
    public void FieldTemplate_Expand_LateFieldInStaticContext_IsPm0016(string template)
    {
        // Act
        var result = Expand("x" + template, out var diagnostics);

        // Assert
        Assert.Equal("x", result);
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.BadField, error.Code);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
    }

    /// <summary>
    ///     Proves the extension point: a derived context supplies late fields, and the part fields are static.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_LateContext_SuppliesLateFieldsAndPartFields()
    {
        // Arrange
        var context = new LateContext(Meta, new Dictionary<string, string> { ["id"] = "chapters", ["index"] = "2" });

        // Act
        var result = Expand("Page {page} of {pages} - {part.id}/{part.index} {title}", out var diagnostics, context);

        // Assert
        Assert.Equal("Page 3 of 12 - chapters/2 Guide", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that malformed syntax is reported as an error with the bad-field code and that the text around the
    ///     malformed part is still expanded.
    /// </summary>
    [Theory]
    [InlineData("{title", "")]
    [InlineData("a{title", "a")]
    [InlineData("title}", "title")]
    [InlineData("{}", "")]
    [InlineData("a{a..b}b", "ab")]
    public void FieldTemplate_Expand_BadSyntax_IsPm0016ErrorWithEmptyExpansion(string template, string expected)
    {
        // Act
        var result = Expand(template, out var diagnostics);

        // Assert
        Assert.Equal(expected, result);
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.BadField, error.Code);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
    }

    /// <summary>
    ///     Proves that a wildcard whose matched values are all deliberately empty is a value that exists: it expands to
    ///     nothing without a missing-field report, and a default applies to it like to any empty value.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_WildcardOfOnlyEmptyValues_IsDeliberateAndSilent()
    {
        // Arrange
        var context = new FieldContext(Load("list:\n  - {v: none}\n  - {v: none}\n"));

        // Act
        var plain = Expand("[{list.*.v}]", out var plainDiagnostics, context);
        var withDefault = Expand("[{list.*.v|D}]", out var defaultDiagnostics, context);

        // Assert
        Assert.Equal("[]", plain);
        Assert.Empty(plainDiagnostics);
        Assert.Equal("[D]", withDefault);
        Assert.Empty(defaultDiagnostics);
    }

    /// <summary>
    ///     Proves that a wildcard that matches nothing is a missing field, and that a wildcard that mixes empty and filled
    ///     values joins only the filled ones.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_WildcardMatchingNothingOrMixed_ReportsOnlyTheMissing()
    {
        // Arrange
        var context = new FieldContext(Load("list:\n  - {v: none}\n  - {v: x}\n"));

        // Act
        var mixed = Expand("{list.*.v}", out var mixedDiagnostics, context);
        var nothing = Expand("{nothing.*.v}", out var nothingDiagnostics, context);

        // Assert
        Assert.Equal("x", mixed);
        Assert.Empty(mixedDiagnostics);
        Assert.Equal(string.Empty, nothing);
        Assert.Equal(DiagnosticCodes.MissingField, Assert.Single(nothingDiagnostics).Code);
    }

    /// <summary>
    ///     Proves that a path with a negative or non-numeric list index does not throw: it is a field that is not there,
    ///     reported as missing, and expands to nothing.
    /// </summary>
    [Theory]
    [InlineData("{author.-1.name}")]
    [InlineData("{author.-0.name}")]
    [InlineData("{author.9.name}")]
    [InlineData("{author.x.name}")]
    [InlineData("{author.*.-1}")]
    public void FieldTemplate_Expand_BadListIndex_IsMissingFieldAndExpandsToNothing(string template)
    {
        // Act
        var result = Expand("[" + template + "]", out var diagnostics);

        // Assert
        Assert.Equal("[]", result);
        Assert.Equal(DiagnosticCodes.MissingField, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the filter changes field values only and not the template text.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_Filter_AppliesToValuesOnly()
    {
        // Act
        var result = Expand("a/{title}/b", out _, filter: value => value.ToUpperInvariant());

        // Assert
        Assert.Equal("a/GUIDE/b", result);
    }

    /// <summary>
    ///     Proves that the fields of a document that headers and footers show expand from the metadata, and that any other
    ///     key of the metadata is a field too.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_StandardDocumentFields_ExpandFromMetadata()
    {
        // Arrange
        var metadata = Load("""
            title: Guide
            docnumber: DOC-42
            version: "1.2"
            date: "2026-01-31"
            customer: Acme
            """);

        // Act
        var result = Expand("{docnumber}-{version} | {title} | {date} | {customer}", out var diagnostics, new FieldContext(metadata));

        // Assert
        Assert.Equal("DOC-42-1.2 | Guide | 2026-01-31 | Acme", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that every page field is taken from the context that knows the pages, so that a header can show the page,
    ///     the number of pages, and the section.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_EveryLateField_IsSuppliedByTheContext()
    {
        // Arrange
        var context = new EchoContext(Meta);

        // Act
        var result = Expand("{page}|{page.number}|{pages}|{pages.total}|{physical-page}|{section}|{section-number}|{part}", out var diagnostics, context);

        // Assert
        Assert.Equal("<page>|<page.number>|<pages>|<pages.total>|<physical-page>|<section>|<section-number>|<part>", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a page field is not taken from a metadata key of the same name.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_LateFieldName_TakesPrecedenceOverMetadata()
    {
        // Arrange
        var metadata = Load("title: Guide\npage: from-metadata\n");

        // Act
        var result = Expand("{page}", out var diagnostics, new LateContext(metadata, new Dictionary<string, string>()));

        // Assert
        Assert.Equal("3", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a part field that the part does not have expands to nothing and is reported like a missing field.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_UnknownPartField_ReportsMissingField()
    {
        // Arrange
        var context = new FieldContext(Meta, new Dictionary<string, string> { ["id"] = "intro" });

        // Act
        var result = Expand("{part.id}/{part.other}", out var diagnostics, context);

        // Assert
        Assert.Equal("intro/", result);
        Assert.Equal(DiagnosticCodes.MissingField, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a context made without part fields has none and is not strict.
    /// </summary>
    [Fact]
    public void FieldTemplate_Context_Defaults_HaveNoPartFieldsAndAreNotStrict()
    {
        // Act
        var context = new FieldContext(Meta);

        // Assert
        Assert.Empty(context.Part);
        Assert.False(context.Strict);
        Assert.False(context.TryGetLateField("page", out var value));
        Assert.Equal(string.Empty, value);
    }

    /// <summary>
    ///     Proves that a template without a span marker is one piece that holds the whole template unchanged (fields,
    ///     doubled braces, and lone brackets included), so that text without spans is expanded exactly as before.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_NoMarker_IsOnePieceOfTheWholeTemplate()
    {
        // Act
        var plain = FieldTemplate.SplitSpans("Page {page} of {pages} [draft] {{x}}");
        var empty = FieldTemplate.SplitSpans(string.Empty);

        // Assert
        Assert.Equal([new TemplateSpan("Page {page} of {pages} [draft] {{x}}", null)], plain);
        Assert.Equal([new TemplateSpan(string.Empty, null)], empty);
    }

    /// <summary>
    ///     Proves that a missing template is rejected.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_NullTemplate_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => FieldTemplate.SplitSpans(null!));
    }

    /// <summary>
    ///     Proves that a span is split off before any field is expanded: its text may hold fields, adjacent spans and the text
    ///     between them are separate pieces in order, and the text of a piece is kept unexpanded for the caller.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_SpansAndFields_AreSplitBeforeExpansion()
    {
        // Act
        var pieces = FieldTemplate.SplitSpans("[Document: ]{.label}{docnumber} [{page}]{.num}[/]{.dim}{{done}}");

        // Assert
        Assert.Equal(
            [
                new TemplateSpan("Document: ", "label"),
                new TemplateSpan("{docnumber} ", null),
                new TemplateSpan("{page}", "num"),
                new TemplateSpan("/", "dim"),
                new TemplateSpan("{{done}}", null)
            ],
            pieces);

        // Assert: expanding each piece gives the text with the fields filled in
        var context = new FieldContext(Meta);
        var diagnostics = new List<Diagnostic>();
        var text = string.Concat(FieldTemplate.SplitSpans("[v]{.label}{version}").Select(piece => FieldTemplate.Expand(piece.Text, context, diagnostics)));
        Assert.Equal("v1.0", text);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the text of a value never makes a span, because only the template is split: a value that holds a
    ///     marker is plain text after the expansion.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_ValueThatHoldsAMarker_StaysPlainText()
    {
        // Arrange
        var context = new FieldContext(Load("title: \"[x]{.c}\"\n"));

        // Act
        var value = FieldTemplate.Expand("{title}", context, []);
        var pieces = FieldTemplate.SplitSpans("{title}");

        // Assert
        Assert.Equal("[x]{.c}", value);
        Assert.Equal([new TemplateSpan("{title}", null)], pieces);
    }

    /// <summary>
    ///     Proves that a closing bracket without an opener, an opener without a marker, and an empty span stay literal text.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_UnmatchedBracketsAndEmptySpan_StayLiteral()
    {
        // Act / Assert
        Assert.Equal([new TemplateSpan("a]{.x} b", null)], FieldTemplate.SplitSpans("a]{.x} b"));
        Assert.Equal([new TemplateSpan("[a {.x}", null)], FieldTemplate.SplitSpans("[a {.x}"));
        Assert.Equal([new TemplateSpan("[]{.x}", null)], FieldTemplate.SplitSpans("[]{.x}"));
    }

    /// <summary>
    ///     Proves that a marker with a class that is not a letter followed by letters, digits, underscores, and hyphens stays
    ///     literal text, and that a valid class makes a span.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_InvalidClass_StaysLiteral()
    {
        // Act / Assert
        Assert.Equal([new TemplateSpan("[a]{.1x}", null)], FieldTemplate.SplitSpans("[a]{.1x}"));
        Assert.Equal([new TemplateSpan("[a]{.}", null)], FieldTemplate.SplitSpans("[a]{.}"));
        Assert.Equal([new TemplateSpan("[a]{.x y}", null)], FieldTemplate.SplitSpans("[a]{.x y}"));
        Assert.Equal([new TemplateSpan("a", "Two_part-3")], FieldTemplate.SplitSpans("[a]{.Two_part-3}"));
    }

    /// <summary>
    ///     Proves that a bracket in the default of a field is not an opener and that doubled braces hide a marker.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_BracketInAFieldAndDoubledBraces_StayText()
    {
        // Act / Assert
        Assert.Equal([new TemplateSpan("{x|[}t]{.c}", null)], FieldTemplate.SplitSpans("{x|[}t]{.c}"));
        Assert.Equal([new TemplateSpan("[a]{{.c}}", null)], FieldTemplate.SplitSpans("[a]{{.c}}"));
    }

    /// <summary>
    ///     Proves that the closest open bracket takes the marker, so that spans do not nest in a template.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_ClosestOpenBracket_TakesTheMarker()
    {
        // Act / Assert
        Assert.Equal([new TemplateSpan("[a ", null), new TemplateSpan("b", "x"), new TemplateSpan(" c", null)], FieldTemplate.SplitSpans("[a [b]{.x} c"));
    }

    /// <summary>
    ///     Proves the grammar of a class name: a letter followed by letters, digits, underscores, and hyphens.
    /// </summary>
    [Theory]
    [InlineData("label", true)]
    [InlineData("A", true)]
    [InlineData("a_b-9", true)]
    [InlineData("", false)]
    [InlineData("9a", false)]
    [InlineData("-a", false)]
    [InlineData("a b", false)]
    [InlineData("a.b", false)]
    public void FieldTemplate_SplitSpans_ClassNames_FollowTheGrammar(string name, bool valid)
    {
        // Act / Assert
        Assert.Equal(valid, FieldTemplate.IsClassName(name));
    }

    /// <summary>
    ///     Proves that a missing template, context, or list of diagnostics is rejected.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        var context = new FieldContext(Meta);
        var diagnostics = new List<Diagnostic>();

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => FieldTemplate.Expand(null!, context, diagnostics));
        Assert.Throws<ArgumentNullException>(() => FieldTemplate.Expand("x", null!, diagnostics));
        Assert.Throws<ArgumentNullException>(() => FieldTemplate.Expand("x", context, null!));
    }

    /// <summary>
    ///     A context that knows the late fields, as the page layout step will supply.
    /// </summary>
    private sealed class LateContext(MetaMap metadata, IReadOnlyDictionary<string, string> part) : FieldContext(metadata, part)
    {
        public override bool TryGetLateField(string name, out string value)
        {
            value = name switch
            {
                "page" => "3",
                "pages" => "12",
                _ => string.Empty
            };
            return value.Length > 0;
        }
    }

    /// <summary>
    ///     A context that answers every late field with its own name in angle brackets.
    /// </summary>
    private sealed class EchoContext(MetaMap metadata) : FieldContext(metadata)
    {
        public override bool TryGetLateField(string name, out string value)
        {
            value = "<" + name + ">";
            return true;
        }
    }

    /// <summary>
    ///     The theme constants of the tests.
    /// </summary>
    private static readonly Dictionary<string, string> Constants = new()
    {
        ["template-pn"] = "OI-TPL-2207",
        ["template.rev"] = "D",
        ["blank"] = string.Empty,
        ["braces"] = "{title} and {{x}}",
        ["slashed"] = "a/b:c"
    };

    private static FieldContext WithConstants(bool strict = false, MetaMap? metadata = null) =>
        new(metadata ?? Meta, null, strict, Constants);

    /// <summary>
    ///     Proves that a theme constant expands, that a default is not used for a defined constant, that literal braces
    ///     around it still work, and that nothing is reported.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_ThemeConstant_ExpandsWithDefaultAndLiteralBraces()
    {
        // Act
        var result = Expand("{{{theme.template-pn}}} Rev {theme.template.rev|X} {theme.nothing|none yet}", out var diagnostics, WithConstants());

        // Assert
        Assert.Equal("{OI-TPL-2207} Rev D none yet", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a name with the prefix theme. always reads the constants and never the metadata, and that a
    ///     metadata value at the same path is reported as a warning with the bad-field code.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_ThemePrefix_NeverReadsMetadataAndWarnsWhenShadowed()
    {
        // Arrange: the metadata has a map named theme with a child that is also a constant, and one that is not
        var metadata = Load("title: Guide\ntheme:\n  template-pn: FROM-METADATA\n  other: from-metadata\n");

        // Act
        var shadowed = Expand("{theme.template-pn}", out var shadowedDiagnostics, WithConstants(metadata: metadata));
        var notAConstant = Expand("[{theme.other}]", out var otherDiagnostics, WithConstants(metadata: metadata));

        // Assert: the constant wins with a warning; the metadata child is not readable through the prefix
        Assert.Equal("OI-TPL-2207", shadowed);
        var warning = Assert.Single(shadowedDiagnostics);
        Assert.Equal((DiagnosticCodes.BadField, DiagnosticSeverity.Warning), (warning.Code, warning.Severity));
        Assert.Equal(("t.yaml", 7), (warning.Source, warning.Line ?? 0));
        Assert.Contains("theme.template-pn", warning.Message, StringComparison.Ordinal);
        Assert.Equal("[]", notAConstant);
        Assert.Contains(otherDiagnostics, d => d.Code == DiagnosticCodes.BadField && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains(otherDiagnostics, d => d.Code == DiagnosticCodes.MissingField);
    }

    /// <summary>
    ///     Proves that the bare name theme is still a metadata key, and that a map named theme in the metadata is not
    ///     reachable through the constants.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_BareThemeKey_StillReadsMetadata()
    {
        // Arrange
        var metadata = Load("theme: Dark\n");

        // Act
        var result = Expand("{theme}", out var diagnostics, WithConstants(metadata: metadata));

        // Assert
        Assert.Equal("Dark", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a missing constant expands to nothing with a missing-field Info (Warning when strict) that
    ///     names the constant and how to define it.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_MissingThemeConstant_ReportsPm0015InfoOrWarningWhenStrict()
    {
        // Act
        var normal = Expand("a{theme.nothing}b", out var normalDiagnostics, WithConstants());
        Expand("{theme.nothing}", out var strictDiagnostics, WithConstants(strict: true));
        Expand("{theme.template}", out var groupDiagnostics, WithConstants());

        // Assert
        Assert.Equal("ab", normal);
        var info = Assert.Single(normalDiagnostics);
        Assert.Equal((DiagnosticCodes.MissingField, DiagnosticSeverity.Info), (info.Code, info.Severity));
        Assert.Equal(("t.yaml", 7), (info.Source, info.Line ?? 0));
        Assert.Contains("theme constant", info.Message, StringComparison.Ordinal);
        Assert.Contains("constants", info.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(strictDiagnostics).Severity);

        // A group of dotted names is not itself a value
        Assert.Equal(DiagnosticCodes.MissingField, Assert.Single(groupDiagnostics).Code);
    }

    /// <summary>
    ///     Proves that a constant that is deliberately empty is silent and takes the default.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_EmptyConstant_IsSilentAndTakesTheDefault()
    {
        // Act
        var plain = Expand("[{theme.blank}]", out var plainDiagnostics, WithConstants());
        var withDefault = Expand("[{theme.blank|D}]", out var defaultDiagnostics, WithConstants());

        // Assert
        Assert.Equal("[]", plain);
        Assert.Empty(plainDiagnostics);
        Assert.Equal("[D]", withDefault);
        Assert.Empty(defaultDiagnostics);
    }

    /// <summary>
    ///     Proves that the value of a constant is literal text: braces inside it are not expanded again.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_ConstantValueWithBraces_IsNotReExpanded()
    {
        // Act
        var result = Expand("{theme.braces}", out var diagnostics, WithConstants());

        // Assert
        Assert.Equal("{title} and {{x}}", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the value filter of the caller applies to the value of a constant but not to the literal text.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_ConstantWithFilter_FilterAppliesToValue()
    {
        // Act
        var result = Expand("a/{theme.slashed}", out var diagnostics, WithConstants(), value => value.Replace('/', '-').Replace(':', '-'));

        // Assert
        Assert.Equal("a/a-b-c", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a conditional group is left out with its literal text when every field in it is unset (issue 38).
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupAllFieldsEmpty_OmitsWholeGroup()
    {
        // Act
        var result = Expand("{title}{? Rev {revision}}", out var diagnostics);

        // Assert: no text of the group, and no note about the missing field
        Assert.Equal("Guide", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a conditional group is written when a field in it has a value, with its whitespace as written.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupAnyFieldSet_RendersWithLiteralsAndWhitespaceAsWritten()
    {
        // Act
        var result = Expand("{title}{? Rev {version}}|{title}{?  x{version} }", out var diagnostics);

        // Assert
        Assert.Equal("Guide Rev 1.0|Guide  x1.0 ", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a field with a default is never empty, and that an empty default is.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupWithDefaults_DefaultDecidesEmptiness()
    {
        // Act
        var withDefault = Expand("a{? Rev {revision|n/a}}", out _);
        var emptyDefault = Expand("a{? Rev {revision|}}", out var diagnostics);
        var noneValue = Expand("a{? S {subtitle}}", out _);

        // Assert
        Assert.Equal("a Rev n/a", withDefault);
        Assert.Equal("a", emptyDefault);
        Assert.Equal("a", noneValue);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a group with several fields is written when any one of them has a value.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupSeveralFields_AnyNonEmptyRenders()
    {
        // Act
        var one = Expand("{? {missing}, {version}}", out _);
        var none = Expand("{? {missing}, {other}}", out _);

        // Assert: the whole group is written, the empty field expands to nothing
        Assert.Equal(" , 1.0", one);
        Assert.Equal(string.Empty, none);
    }

    /// <summary>
    ///     Proves that a group without a field has no condition: it is always written and nothing is reported.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupWithoutFields_AlwaysRendersAndReportsNothing()
    {
        // Act
        var result = Expand("a{? literal} b", out var diagnostics);

        // Assert
        Assert.Equal("a literal b", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that a group inside a group is a bad-field error and that the outer group is left out.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_NestedGroup_IsPm0016Error()
    {
        // Act
        var result = Expand("a{? x{title}{? y{version} } }b", out var diagnostics);

        // Assert: reported once, the text outside the group stays
        Assert.Equal("ab", result);
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.BadField, DiagnosticSeverity.Error), (error.Code, error.Severity));
        Assert.Contains("inside another", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a group that is never closed is a bad-field error that names the doubled brace rule.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_UnclosedGroup_IsPm0016Error()
    {
        // Act
        var result = Expand("a{? x{title}", out var diagnostics);

        // Assert
        Assert.Equal("a", result);
        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.BadField, DiagnosticSeverity.Error), (error.Code, error.Severity));
        Assert.Contains("never closed", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a stray closing brace outside a group is still reported as before.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_StrayBraceNextToGroup_StillPm0016()
    {
        // Act
        var result = Expand("{? x{title}} }", out var diagnostics);

        // Assert: the group closes after the field, and the brace after the space is stray
        Assert.Equal(" xGuide ", result);
        Assert.Equal(DiagnosticCodes.BadField, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that doubled braces are literal in a group, that <c>{{?</c> writes a literal <c>{?</c>, and that the
    ///     scan is left to right: a brace after a field closes the field, so <c>}}}</c> leaves the group open.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_EscapesAndLeftToRightRule_AreFollowed()
    {
        // Act
        var literal = Expand("{{? x}}", out var literalDiagnostics);
        var braces = Expand("{? a{{b}}c{version}}", out var braceDiagnostics);
        var open = Expand("{? a {version}}}", out var openDiagnostics);

        // Assert
        Assert.Equal("{? x}", literal);
        Assert.Empty(literalDiagnostics);
        Assert.Equal(" a{b}c1.0", braces);
        Assert.Empty(braceDiagnostics);
        Assert.Equal(string.Empty, open);
        Assert.Contains("never closed", Assert.Single(openDiagnostics).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a field of a group that stays is reported when it is missing, as before, and that the report is a
    ///     warning in a strict context.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_RenderedGroupWithMissingField_ReportsMissingFieldAsBefore()
    {
        // Act
        Expand("{? {version} {missing}}", out var normal);
        Expand("{? {version} {missing}}", out var strict, new FieldContext(Meta, null, strict: true));

        // Assert
        Assert.Equal((DiagnosticCodes.MissingField, DiagnosticSeverity.Info), (Assert.Single(normal).Code, normal[0].Severity));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(strict).Severity);
    }

    /// <summary>
    ///     Proves that a malformed field in a group that is left out is still reported once.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_OmittedGroupWithBadField_ReportsTheBadFieldOnce()
    {
        // Act
        var result = Expand("a{? {a..b}}", out var diagnostics);

        // Assert
        Assert.Equal("a", result);
        Assert.Equal(DiagnosticCodes.BadField, Assert.Single(diagnostics).Code);
    }

    /// <summary>
    ///     Proves that a late field decides a group in a page context and that the static context reports it as an error
    ///     and leaves the group out.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupWithLateField_PageContextAndStaticContext()
    {
        // Act
        var page = Expand("p{? {page}}", out var pageDiagnostics, new LateContext(Meta, new Dictionary<string, string>()));
        var fixedText = Expand("p{? {page}}", out var staticDiagnostics);

        // Assert
        Assert.Equal("p 3", page);
        Assert.Empty(pageDiagnostics);
        Assert.Equal("p", fixedText);
        Assert.Equal(DiagnosticCodes.BadField, Assert.Single(staticDiagnostics).Code);
    }

    /// <summary>
    ///     Proves that the value filter applies to the values and not to the literal text of a group, and that the
    ///     filter does not decide whether the group is empty.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_GroupWithFilter_FiltersValuesNotLiterals()
    {
        // Act
        var result = Expand("{title}{?/{version}}{?/{missing}}", out var diagnostics, null, value => value.Replace('.', '-'));

        // Assert
        Assert.Equal("Guide/1-0", result);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that resolving groups changes nothing the second time and that line tokens are not fields of a group.
    /// </summary>
    [Fact]
    public void FieldTemplate_ResolveGroups_IsIdempotentAndTokenPredicateSkipsLineTokens()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var context = new FieldContext(Meta);
        static bool IsToken(string expression) => expression.StartsWith("signature-line", StringComparison.Ordinal);

        // Act
        var once = FieldTemplate.ResolveGroups("a{? {missing}}{? {version}}{{? c}}", context, diagnostics);
        var twice = FieldTemplate.ResolveGroups(once, context, diagnostics);
        var withToken = FieldTemplate.ResolveGroups("[{? {signature-line}}]", context, diagnostics, null, null, IsToken);

        // Assert
        Assert.Equal("a {version}{{? c}}", once);
        Assert.Equal(once, twice);
        Assert.Equal("[ {signature-line}]", withToken);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the opener of a group is not an opaque field to the span splitter, so a span inside a group is found.
    /// </summary>
    [Fact]
    public void FieldTemplate_SplitSpans_SpanInsideGroup_IsFound()
    {
        // Act
        var pieces = FieldTemplate.SplitSpans("{title}{? [Rev ]{.label}{version}}");

        // Assert
        Assert.Contains(pieces, piece => piece is { Class: "label", Text: "Rev " });
    }

    /// <summary>
    ///     Proves that a span inside a group survives resolving the group first and splitting afterwards, and that a group
    ///     with no value takes its span along.
    /// </summary>
    [Fact]
    public void FieldTemplate_ResolveGroups_SpanInsideGroup_IsKeptOrDroppedWithTheGroup()
    {
        // Arrange
        var diagnostics = new List<Diagnostic>();
        var context = new FieldContext(Meta);

        // Act
        var kept = FieldTemplate.ResolveGroups("{? [Rev: ]{.label}{version}}", context, diagnostics);
        var dropped = FieldTemplate.ResolveGroups("{? [Rev: ]{.label}{missing}}", context, diagnostics);

        // Assert
        Assert.Equal(" [Rev: ]{.label}{version}", kept);
        Assert.Equal(string.Empty, dropped);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the field names of a template are listed with their defaults, that literal braces, the opener and the
    ///     end of a conditional group, character style markers, and line tokens are not fields, that a field inside a group
    ///     is listed, and that a template with no field (or only an unclosed brace) lists nothing.
    /// </summary>
    [Fact]
    public void FieldTemplate_FieldNames_FieldsGroupsAndMarkers_ListsOnlyFields()
    {
        // Act
        var plain = FieldTemplate.FieldNames("{title} and {edition|} and {a.b | x } {{literal}} }}");
        var grouped = FieldTemplate.FieldNames("{name}{?, {role}}{?Company: {company|none}}[{page}]{.num} {{?} {line:10}", expression => expression.StartsWith("line", StringComparison.Ordinal));
        var none = FieldTemplate.FieldNames("no fields {{ here }} {unclosed");

        // Assert
        Assert.Equal(
            [new TemplateField("title", false), new TemplateField("edition", true), new TemplateField("a.b", true)],
            plain);
        Assert.Equal(
            [new TemplateField("name", false), new TemplateField("role", false), new TemplateField("company", true), new TemplateField("page", false)],
            grouped);
        Assert.Empty(none);
        Assert.Empty(FieldTemplate.FieldNames(string.Empty));
        Assert.Throws<ArgumentNullException>(() => FieldTemplate.FieldNames(null!));
    }

    /// <summary>
    ///     Proves that the names of a template with widths are listed without the width and the alignment and that the texts
    ///     of both are kept: the colon splits at the first one and at the next, a default follows the width or the alignment,
    ///     a gap and a line token are not fields, and a field inside a conditional group is listed with its width; without the
    ///     option a colon stays in the name.
    /// </summary>
    [Fact]
    public void FieldTemplate_FieldNames_Widths_ListsTheNameTheWidthAndTheAlignment()
    {
        // Arrange
        const string template = "{group:60pt}{gap:5mm}{signature-line:100pt}{name}{?, {role:30pt}}{x:5pt|d}{y:|}{{z:1}} {a.b:12ch | none}{c:20pt:right}{d:20pt:Center|e}{e:20pt:}";
        static bool NotAField(string expression) => SignatoryRowToken.IsNotAField(expression);

        // Act
        var withWidths = FieldTemplate.FieldNames(template, NotAField, widths: true);
        var without = FieldTemplate.FieldNames("{a:b} {c:d|e} {f:g:h}", null);

        // Assert
        Assert.Equal(
            [
                new TemplateField("group", false, "60pt"),
                new TemplateField("name", false, null),
                new TemplateField("role", false, "30pt"),
                new TemplateField("x", true, "5pt"),
                new TemplateField("y", true, string.Empty),
                new TemplateField("a.b", true, "12ch"),
                new TemplateField("c", false, "20pt", "right"),
                new TemplateField("d", true, "20pt", "Center"),
                new TemplateField("e", false, "20pt", string.Empty)
            ],
            withWidths);
        Assert.Equal([new TemplateField("a:b", false), new TemplateField("c:d", true), new TemplateField("f:g:h", false)], without);
    }

    /// <summary>
    ///     Proves how a name is split from its width and its alignment: at the first colon and at the next one, trimmed, with
    ///     an empty width for a trailing colon, an empty alignment for a second trailing colon, and none for no colon.
    /// </summary>
    [Theory]
    [InlineData("group:60pt", "group", "60pt", null)]
    [InlineData(" group : 60pt ", "group", "60pt", null)]
    [InlineData("a:b:c", "a", "b", "c")]
    [InlineData("group:80pt:right", "group", "80pt", "right")]
    [InlineData(" group : 80pt : right ", "group", "80pt", "right")]
    [InlineData("name:80pt:", "name", "80pt", "")]
    [InlineData("a:b:c:d", "a", "b", "c:d")]
    [InlineData("name:", "name", "", null)]
    [InlineData("name::right", "name", "", "right")]
    [InlineData("name", "name", null, null)]
    [InlineData(":60pt", "", "60pt", null)]
    public void FieldTemplate_SplitWidth_SplitsAtTheFirstColon(string namePart, string name, string? width, string? align)
    {
        // Act
        var split = FieldTemplate.SplitWidth(namePart, out var text, out var alignText);

        // Assert
        Assert.Equal(name, split);
        Assert.Equal(width, text);
        Assert.Equal(align, alignText);
        Assert.Throws<ArgumentNullException>(() => FieldTemplate.SplitWidth(null!, out _, out _));
    }

    /// <summary>
    ///     Proves that a template with widths expands as the template without them (the width is cut off the name, also with
    ///     a default), that a conditional group is decided by the name and not by the width, and that without the option a name
    ///     with a colon is a field of that name (a missing one), as before.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_Widths_StripTheWidthFromTheName()
    {
        // Arrange
        var context = new FieldContext(Load("title: T\nauthor: A\n"));
        var diagnostics = new List<Diagnostic>();

        // Act
        var plain = FieldTemplate.Expand("{title:60pt}|{missing:5pt|d}|{?x{author:10ch}}|{?y{none:5pt}}", context, diagnostics, widths: true);
        var kept = FieldTemplate.Expand("{title:60pt}|", context, diagnostics);

        // Assert
        Assert.Equal("T|d|xA|", plain);
        Assert.Equal("|", kept);
        Assert.Single(diagnostics);
        Assert.Contains("title:60pt", diagnostics[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the alignment after the width is cut off the name as the width is: the template expands to the value
    ///     of the name, also with a default and inside a conditional group.
    /// </summary>
    [Fact]
    public void FieldTemplate_Expand_Widths_StripTheAlignmentFromTheName()
    {
        // Arrange
        var context = new FieldContext(Load("title: T\nauthor: A\n"));
        var diagnostics = new List<Diagnostic>();

        // Act
        var text = FieldTemplate.Expand("{title:80pt:right}|{missing:5pt:center|d}|{?x{author:10ch:left}}|{title:80pt:bogus}", context, diagnostics, widths: true);

        // Assert
        Assert.Equal("T|d|xA|T", text);
        Assert.Empty(diagnostics);
    }

    /// <summary>
    ///     Proves that the groups of a template with widths are decided on the name without the width, and that a gap and a
    ///     line token, which are not fields, neither keep a group nor remove it.
    /// </summary>
    [Fact]
    public void FieldTemplate_ResolveGroups_Widths_DecideByTheNameWithoutTheWidth()
    {
        // Arrange
        var context = new FieldContext(Load("role: Lead\n"));
        var diagnostics = new List<Diagnostic>();

        // Act
        var kept = FieldTemplate.ResolveGroups("{?, {role:40pt}}", context, diagnostics, isNotAField: SignatoryRowToken.IsNotAField, widths: true);
        var dropped = FieldTemplate.ResolveGroups("{?, {company:40pt}}", context, diagnostics, isNotAField: SignatoryRowToken.IsNotAField, widths: true);
        var gapOnly = FieldTemplate.ResolveGroups("{?{gap:10pt}{signature-line:20pt}}", context, diagnostics, isNotAField: SignatoryRowToken.IsNotAField, widths: true);
        var asField = FieldTemplate.ResolveGroups("{?, {role:40pt}}", context, diagnostics);

        // Assert
        Assert.Equal(", {role:40pt}", kept);
        Assert.Equal(string.Empty, dropped);
        Assert.Equal("{gap:10pt}{signature-line:20pt}", gapOnly);
        Assert.Equal(string.Empty, asField);
        Assert.Empty(diagnostics);
    }
}
