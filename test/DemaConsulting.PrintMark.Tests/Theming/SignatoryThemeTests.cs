using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests for the <c>signatories</c> and <c>revisions</c> sections of a theme: the defaults, a full custom section, the
///     problems the binder reports, and the value equality of the styles.
/// </summary>
public class SignatoryThemeTests
{
    private static Theme Bind(string yaml, List<Diagnostic> diagnostics)
    {
        var tree = ThemeLayers.FromText("printmark-theme: 1\n" + yaml, "test.yaml", diagnostics);
        return ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
    }

    /// <summary>
    ///     Proves that a theme that says nothing has the default signatory and revision styles, so that existing themes are unchanged.
    /// </summary>
    [Fact]
    public void SignatoryStyle_Default_IsWhatAThemeWithoutTheSectionGets()
    {
        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind("name: Plain\n", diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        Assert.Equal(SignatoryStyle.Default, theme.Signatories);
        Assert.Equal(RevisionStyle.Default, theme.Revisions);
        Assert.Equal(["authors", "reviewers", "approvers"], theme.Signatories.Groups.Select(g => g.Id));
        Assert.Equal(@"\s{n}\", theme.Signatories.Anchors.Signature);
        Assert.Equal(@"\d{n}\", theme.Signatories.Anchors.Date);
        Assert.Equal(3, theme.Signatories.Anchors.Size);
    }

    /// <summary>
    ///     Proves that a full custom section binds: groups, columns with order, headers, and weights, the line, the anchors, and the revisions.
    /// </summary>
    [Fact]
    public void SignatoryStyle_CustomSection_Binds()
    {
        // Arrange
        const string yaml = """
            palette: {white: "#FFFFFF"}
            signatories:
              title: Sign-off
              groups:
                - {id: owners, key: owner.list, heading: Owners, empty: "N/A - {reason}", show-empty: false}
              columns:
                - {field: name, header: Who, width: 30%}
                - {field: signature, header: Sign, width: 50, align: center}
              column-headers: false
              row-height: 40
              group-heading-style: h2
              empty-style: furn
              line: {color: "#112233", width: 1, inset: 2, bottom-gap: 5}
              repeat-headings: false
              anchors: {enabled: false, signature: '\sig-{n}\', date: none, color: $white, size: 4, offset-x: 1, offset-y: -2}
              signature-fields: {enabled: true, name: "Sig{n}", height: 30}
            revisions:
              title: Changes
              key: history
              columns: [{field: rev, header: "#", width: 10, align: right}, {field: what, width: 90}]
              empty: Nothing yet.
              newest-first: true

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Empty(diagnostics);
        var s = theme.Signatories;
        Assert.Equal("Sign-off", s.Title);
        Assert.Equal(new SignatoryGroup("owners", "owner.list", "Owners", "N/A - {reason}", false), Assert.Single(s.Groups));
        Assert.Equal(["Who", "Sign"], s.Columns.Select(c => c.Header));
        Assert.Equal([30, 50], s.Columns.Select(c => c.Weight));
        Assert.Equal(TextAlignment.Center, s.Columns[1].Align);
        Assert.False(s.ColumnHeaders);
        Assert.Equal(40, s.RowHeight);
        Assert.Equal("h2", s.GroupHeadingStyle);
        Assert.Equal(new SignatoryLine(Rgb.FromHex("#112233"), 1, 2, 5), s.Line);
        Assert.False(s.RepeatHeadings);
        Assert.Equal(new AnchorStyle(false, @"\sig-{n}\", null, Rgb.FromHex("#FFFFFF"), 4, 1, -2), s.Anchors);
        Assert.Equal(new SignatureFieldStyle(true, "Sig{n}", 30), s.Fields);
        Assert.Equal("Changes", theme.Revisions.Title);
        Assert.Equal("history", theme.Revisions.Key);
        Assert.Equal(["#", "What"], theme.Revisions.Columns.Select(c => c.Header));
        Assert.True(theme.Revisions.NewestFirst);
        Assert.Equal("Nothing yet.", theme.Revisions.Empty);
        Assert.NotEqual(theme.Signatories, SignatoryStyle.Default);
    }

    /// <summary>
    ///     Proves that wrong values are reported as project file problems and unknown keys as warnings with a suggestion.
    /// </summary>
    [Fact]
    public void SignatoryStyle_BadValues_AreReported()
    {
        // Arrange
        const string yaml = """
            signatories:
              row-height: wide
              colour: red
              groups: [{id: a, key: x}, {id: a, key: y}, {key: z}]
              columns: [{header: No field}]
              line: {color: blue}
              anchors: {size: 0}
            revisions: {newest-first: maybe}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("colour", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("'row-height' must be a number", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("used more than once", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("needs an 'id'", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("needs a 'field'", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("'color' must be a color", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("'size' must be a number", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("newest-first", StringComparison.Ordinal));
        Assert.Equal(SignatoryStyle.Default.RowHeight, theme.Signatories.RowHeight);
        Assert.Equal(RevisionStyle.Default.Columns, theme.Revisions.Columns);
    }

    /// <summary>
    ///     Proves that two styles differ when a column changes, and that a theme with another signatory style is not equal.
    /// </summary>
    [Fact]
    public void SignatoryStyle_Equals_ComparesListsByContent()
    {
        // Arrange
        var first = SignatoryStyle.Default;
        var same = SignatoryStyle.Default with { Columns = [.. SignatoryStyle.Default.Columns] };
        var other = SignatoryStyle.Default with { Columns = [.. SignatoryStyle.Default.Columns.Skip(1)] };
        var theme = BuiltInTheme.Create(PageSize.Letter);

        // Assert
        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, other);
        Assert.NotEqual(theme, theme with { Signatories = other });
        Assert.NotEqual(theme, theme with { Revisions = RevisionStyle.Default with { NewestFirst = true } });
    }
}
