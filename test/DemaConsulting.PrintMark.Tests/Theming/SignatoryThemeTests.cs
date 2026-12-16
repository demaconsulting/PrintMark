using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Tests of the ThemeBinder unit for the <c>signatories</c> and <c>revisions</c> sections of a theme: the defaults a
///     theme without the sections gets, a full custom section, and the problems the binder reports.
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
    public void ThemeBinder_Bind_NoSignatoriesOrRevisions_GivesDefaultStyles()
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
    public void ThemeBinder_Bind_SignatoriesAndRevisionsSections_BindsAllKeys()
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
    public void ThemeBinder_Bind_BadSignatoryAndRevisionValues_AreReportedAndDefaultsKept()
    {
        // Arrange
        const string yaml = """
            signatories:
              row-height: wide
              colors: red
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
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("colors", StringComparison.Ordinal));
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
    ///     Proves that the stacked keys bind: the layout, the row templates, the row style, the signer gap, the line style,
    ///     length, and drop in any absolute unit, and the placement of the empty text, and that restating the defaults gives
    ///     the style of a theme that says nothing.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_StackedSignatories_ReadsLayoutRowsLineAndEmptyText()
    {
        // Arrange
        const string yaml = """
            styles:
              spans:
                label: {bold: true}
            signatories:
              layout: stacked
              rows:
                - "[Name]{.label} {name}"
                - "{signature-line:44ch} {date-line:2cm}"
              row-style: h3
              signer-gap: 0.5in
              line: {style: underscore, length: 5cm, drop: 2mm}
              empty-text: {align: right, inset: 8, columns: [name, role]}

            """;
        const string restated = """
            signatories:
              layout: table
              rows: ["{signature-line} {date-line}", "{name}", "{role}", "{company}"]
              row-style: body
              signer-gap: 14
              line: {style: rule, length: 160, drop: 1.5}
              empty-text: {inset: 0}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);
        var same = new List<Diagnostic>();
        var plain = Bind(restated, same);

        // Assert
        Assert.Empty(diagnostics);
        var s = theme.Signatories;
        Assert.Equal(SignatoryLayout.Stacked, s.Layout);
        Assert.Equal(["[Name]{.label} {name}", "{signature-line:44ch} {date-line:2cm}"], s.Rows);
        Assert.Equal(("h3", 36d), (s.RowStyle, s.SignerGap));
        Assert.Equal(SignatoryLineStyle.Underscore, s.Line.Style);
        Assert.Equal(5 * 72 / 2.54, s.Line.Length, 6);
        Assert.Equal(2 * 72 / 25.4, s.Line.Drop, 6);
        Assert.Equal(new SignatoryEmptyText(TextAlignment.Right, 8, 8, ["name", "role"]), s.EmptyText);
        Assert.Empty(same);
        Assert.Equal(SignatoryStyle.Default, plain.Signatories);
    }

    /// <summary>
    ///     Proves that every wrong value of the stacked keys is an error (PM0012) with the file and line of the value, an
    ///     unknown key under <c>line</c> or <c>empty-text</c> is a warning, and the value that was there stays.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_StackedSignatories_InvalidValues_ReportPm0012WithFileAndLine()
    {
        // Arrange
        const string yaml = """
            signatories:
              layout: columns
              rows: []
              row-style: [a]
              signer-gap: 12em
              line: {style: dashed, length: 50%, drop: 30, weight: 3}
              empty-text: {align: middle, inset: -4, columns: [name], gap: 2}

            """;
        const string badRows = """
            signatories:
              rows:
                - "{name}"
                - ""
                - "{signature-line:0ch}"
                - "{date-line:wide}"

            """;
        const string tooMany = "signatories:\n  rows: [a, b, c, d, e, f, g, h, i]\n";

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);
        var rowProblems = new List<Diagnostic>();
        var rowTheme = Bind(badRows, rowProblems);
        var manyProblems = new List<Diagnostic>();
        _ = Bind(tooMany, manyProblems);

        // Assert: each wrong value is an error at its line (the file has the version line first)
        var errors = diagnostics.Where(d => d.Code == DiagnosticCodes.ProjectFileProblem).ToList();
        Assert.Equal(
            [3, 4, 5, 6, 7, 7, 7, 8, 8, 8],
            errors.Select(d => d.Line ?? 0).Order().ToList());
        Assert.All(errors, d => Assert.Equal("test.yaml", d.Source));
        Assert.Contains(errors, d => d.Message.Contains("must be table or stacked", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("one to 8 row templates", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'signer-gap' must be an absolute length", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("rule or underscore", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'length' of 'signatories.line' must be an absolute length", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'drop' of 'signatories.line'", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'align' of 'empty-text' must be left, center, or right", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("'inset' of 'signatories.empty-text'", StringComparison.Ordinal));
        Assert.Contains(errors, d => d.Message.Contains("first and the last column", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("weight", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnknownKey && d.Message.Contains("gap", StringComparison.Ordinal));
        Assert.Equal(SignatoryStyle.Default, theme.Signatories with { Line = SignatoryLine.Default });

        // Assert: a row that is empty, and a line token with a wrong length, are errors at their lines
        var rowErrors = rowProblems.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Equal([5, 6, 7], rowErrors.Select(d => d.Line ?? 0).Order().ToList());
        Assert.Contains(rowErrors, d => d.Message.Contains("Every row", StringComparison.Ordinal));
        Assert.Contains(rowErrors, d => d.Message.Contains("'0ch'", StringComparison.Ordinal));
        Assert.Contains(rowErrors, d => d.Message.Contains("'wide'", StringComparison.Ordinal));
        Assert.Equal(SignatoryStyle.Default.Rows, rowTheme.Signatories.Rows);
        Assert.Contains(manyProblems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 3 && d.Message.Contains("one to 8", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a span class that a row template of the theme names is checked against the classes of the theme, with
    ///     the file and line of the row, wherever in the file the classes are written.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_StackedSignatories_RowSpanClassNotDefined_IsAnError()
    {
        // Arrange
        const string yaml = """
            signatories:
              rows:
                - "[Name]{.label} {name}"
                - "[Role]{.ghost} {role}"
            styles:
              spans:
                label: {bold: true}

            """;

        // Act
        var diagnostics = new List<Diagnostic>();
        _ = Bind(yaml, diagnostics);

        // Assert
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal((DiagnosticCodes.ProjectFileProblem, 5, "test.yaml"), (error.Code, error.Line ?? 0, error.Source));
        Assert.Contains("ghost", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a <c>signatories</c> layer reads its own layout and rows (checked against the classes of its
    ///     template), and that its wrong values are errors with file and line.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoriesLayer_LayoutAndRows_AreReadAndInvalidOnesReported()
    {
        // Arrange
        const string good = """
            page-templates:
              cover:
                layers:
                  - id: sign
                    kind: signatories
                    layout: stacked
                    rows: ["[Signed]{.label} {signature-line:30ch}", "{name}"]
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
                    layout: rows
                    rows: ["[Signed]{.ghost} {signature-line:0ch}", ""]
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
        Assert.Equal((SignatoryLayout.Stacked, 2), (layers[0].Layout!.Value, layers[0].Rows!.Count));
        Assert.Equal("[Signed]{.label} {signature-line:30ch}", layers[0].Rows![0]);
        Assert.Null(layers[1].Layout);
        Assert.Null(layers[1].Rows);
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 6 && d.Message.Contains("must be table or stacked", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 7 && d.Message.Contains("'0ch'", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 7 && d.Message.Contains("ghost", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 7 && d.Message.Contains("Every row", StringComparison.Ordinal));
    }
}
