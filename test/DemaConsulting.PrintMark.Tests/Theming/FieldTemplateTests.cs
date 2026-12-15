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
}
