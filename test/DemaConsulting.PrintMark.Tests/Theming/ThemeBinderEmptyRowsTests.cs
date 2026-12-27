using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests of the ThemeBinder unit and the theme model for the <c>empty-rows</c> key of the <c>signatories</c> section and
///     of a <c>signatories</c> layer: the row templates of a group without signers in the stacked layout.
/// </summary>
public class ThemeBinderEmptyRowsTests
{
    private static Theme Bind(string yaml, List<Diagnostic> diagnostics)
    {
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics);
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
    }

    /// <summary>
    ///     Proves that a theme that says nothing has no empty rows, so that the empty text of a group is one paragraph as before.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_NoEmptyRows_GivesNull()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("signatories:\n  layout: stacked\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Null(theme.Signatories.EmptyRows);
        Assert.Null(SignatoryStyle.Default.EmptyRows);
    }

    /// <summary>
    ///     Proves that the theme key reads one to eight templates, including the <c>{empty}</c> field, widths, and spans.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ThemeEmptyRows_ReadsTheTemplates()
    {
        // Arrange
        const string yaml = """
            signatories:
              layout: stacked
              empty-rows: ["{group:99pt:right}{gap:20pt}{empty}", "[{empty}]{.label}"]
            styles:
              spans:
                label: {bold: true}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(["{group:99pt:right}{gap:20pt}{empty}", "[{empty}]{.label}"], theme.Signatories.EmptyRows);
        Assert.Equal(SignatoryStyle.Default.Rows, theme.Signatories.Rows);
    }

    /// <summary>
    ///     Proves that an empty list, a list of nine, a row that is not text or is empty, and a scalar
    ///     are each an error with the file and line, and leave the empty rows unset.
    /// </summary>
    [Theory]
    [InlineData("[]")]
    [InlineData("[a, b, c, d, e, f, g, h, i]")]
    [InlineData("[\"\"]")]
    [InlineData("[\"{empty}\", \"\"]")]
    [InlineData("[none]")]
    [InlineData("name")]
    public void ThemeBinder_Bind_ThemeEmptyRowsInvalid_IsAnErrorWithTheLine(string value)
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("signatories:\n  empty-rows: " + value + "\n", diagnostics);

        // Assert
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(3, error.Line);
        Assert.Null(theme.Signatories.EmptyRows);
    }

    /// <summary>
    ///     Proves that a span class that the theme does not define in the empty rows of the theme is an error with the file and
    ///     line, once the styles are read.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ThemeEmptyRowsSpanClassNotDefined_IsAnError()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        _ = Bind("signatories:\n  empty-rows: [\"[x]{.ghost} {empty}\"]\n", diagnostics);

        // Assert
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Line == 3 && d.Message.Contains("ghost", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a line token with an invalid length in the empty rows is reported like one in the rows.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_ThemeEmptyRowsBadLineToken_IsAnError()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        _ = Bind("signatories:\n  empty-rows: [\"{signature-line:0ch}\"]\n", diagnostics);

        // Assert
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Line == 3 && d.Message.Contains("'0ch'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a <c>signatories</c> layer reads its own empty rows (checked against the classes of its theme), that a
    ///     layer that says nothing has none (the theme applies), and that a wrong value is an error with the file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoriesLayerEmptyRows_AreReadAndInvalidOnesReported()
    {
        // Arrange
        const string good = """
            page-templates:
              cover:
                layers:
                  - id: sign
                    kind: signatories
                    layout: stacked
                    empty-rows: ["[{empty}]{.label}", "{gap:10pt}{empty}"]
                    box: {of: content, left: 0, right: 0, top: 10}
                  - {id: plain, kind: signatories, box: {of: content, left: 0, right: 0, top: 200}}
            styles:
              spans:
                label: {bold: true}

            """;
        const string bad = """
            page-templates:
              cover:
                layers:
                  - kind: signatories
                    empty-rows: ["[x]{.ghost} {empty}", ""]
                    box: {of: content, left: 0, right: 0, top: 10}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(good, diagnostics);
        var problems = new List<Diagnostic>();
        _ = Bind(bad, problems);

        // Assert
        Assert.Empty(diagnostics);
        var layers = theme.Templates["cover"].Layers.OfType<SignatoriesLayer>().ToList();
        Assert.Equal(["[{empty}]{.label}", "{gap:10pt}{empty}"], layers[0].EmptyRows);
        Assert.Null(layers[1].EmptyRows);
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 6 && d.Message.Contains("ghost", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 6 && d.Message.Contains("Every row", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a key next to the empty rows that no section has is still reported as unknown (the key set grew by
    ///     one key only) and that <c>empty-rows</c> is not reported in the theme or in a layer.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_EmptyRowsKey_IsKnownAndANeighbourTypoIsReported()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        _ = Bind(
            "signatories:\n  empty-rows: [\"{empty}\"]\n  empty-row: [\"{empty}\"]\n"
            + "page-templates:\n  cover:\n    layers:\n      - {kind: signatories, empty-rows: [\"{empty}\"], box: {of: content, left: 0, right: 0, top: 10}}\n",
            diagnostics);

        // Assert
        var unknown = Assert.Single(diagnostics);
        Assert.Equal(4, unknown.Line);
        Assert.Contains("empty-row", unknown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the style and the layer keep their own copy of the empty rows, default to null, take part in equality
    ///     and the hash code, and reject a null row.
    /// </summary>
    [Fact]
    public void Theme_SignatoryEmptyRows_DefaultToNullAreCopiedAndTakePartInEqualityAndHash()
    {
        // Arrange
        var plain = SignatoryStyle.Default;
        string[] source = ["{group}{empty}"];
        var set = plain with { EmptyRows = source };
        var same = plain with { EmptyRows = ["{group}{empty}"] };

        // Act
        source[0] = "changed";

        // Assert
        Assert.Null(plain.EmptyRows);
        Assert.Equal(["{group}{empty}"], set.EmptyRows);
        Assert.Equal(set, same);
        Assert.Equal(set.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(plain, set);
        Assert.NotEqual(set, plain with { EmptyRows = ["{empty}"] });
        Assert.Throws<NotSupportedException>(() => ((IList<string>)set.EmptyRows)[0] = "x");
        Assert.Throws<ArgumentException>(() => plain with { EmptyRows = [null!] });
        Assert.Null((plain with { EmptyRows = null }).EmptyRows);

        var box = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var layer = new SignatoriesLayer(null, LayerZ.Under, null, null, 1, box, null, null, null, null, null, new Insets(0, 0, 0, 0), null, 0.75, EmptyRows: ["{empty}"]);
        Assert.Equal(["{empty}"], layer.EmptyRows);
        Assert.Null((layer with { EmptyRows = null }).EmptyRows);
        Assert.Throws<ArgumentException>(() => layer with { EmptyRows = [null!] });
    }
}
