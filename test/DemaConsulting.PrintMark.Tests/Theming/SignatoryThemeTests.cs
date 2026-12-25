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

    /// <summary>
    ///     Proves that a <c>signatories</c> layer reads its continuation template and title, that a layer that says nothing
    ///     has none (the theme applies), that a value that is not text is an error with file and line, and that a class
    ///     the title of the continuation names must be defined like for the title.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoriesLayer_ContinuationKeys_AreReadAndInvalidOnesReported()
    {
        // Arrange
        const string good = """
            page-templates:
              cover:
                layers:
                  - id: sign
                    kind: signatories
                    continuation-template: extra
                    continuation-title: "[Approvals]{.label} (page 2)"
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
                    continuation-template: [a]
                    continuation-title: "[Approvals]{.ghost}"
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
        Assert.Equal(("extra", "[Approvals]{.label} (page 2)"), (layers[0].ContinuationTemplate, layers[0].ContinuationTitle));
        Assert.Equal((null, null), (layers[1].ContinuationTemplate, layers[1].ContinuationTitle));
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 6 && d.Message.Contains("'continuation-template'", StringComparison.Ordinal));
        Assert.Contains(problems, d => d.Severity == DiagnosticSeverity.Error && d.Line == 7 && d.Message.Contains("ghost", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves the <c>continued-marker</c> option of the signatories: <c>(continued)</c> is the default, a text is read, an
    ///     empty text and the keyword none turn the marker off, a higher layer wins, and a value that is not text is one
    ///     error (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryContinuedMarker_TextOrOff_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  continued-marker: {VALUE}\n",
            theme => theme.Signatories.ContinuedMarker,
            "(continued)",
            [("\"(cont.)\"", "(cont.)"), ("\"\"", string.Empty), ("none", string.Empty)],
            ["[a]", "{a: b}"]);
    }

    /// <summary>
    ///     Proves the <c>group-headings</c> option of the signatories: printing the headings is the default, a boolean is read,
    ///     a higher layer wins, and a value that is not a boolean is one error (PM0012) with its file and line after which the
    ///     default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryGroupHeadings_BooleanDefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  group-headings: {VALUE}\n",
            theme => theme.Signatories.GroupHeadings,
            true,
            [("false", false), ("true", true)],
            ["[a]", "{a: b}", "maybe", "5"]);
    }

    /// <summary>
    ///     Proves the <c>show-heading</c> key of a group: a group that says nothing follows the theme (no choice), a boolean is
    ///     read, a higher layer wins, and a value that is not a boolean is one error (PM0012) with its file and line after
    ///     which the group follows the theme again.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryGroupShowHeading_BooleanDefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  groups: [{id: g, key: g, show-heading: {VALUE}}]\n",
            theme => theme.Signatories.Groups.FirstOrDefault(group => group.Id == "g")?.ShowHeading is { } choice ? choice : "follows the theme",
            "follows the theme",
            [("false", false), ("true", true)],
            ["[a]", "{a: b}", "maybe", "5"]);
    }

    /// <summary>
    ///     Proves the <c>continuation-template</c> option of the signatories: no template is the default (the content
    ///     template of the theme applies), a name is read, a higher layer wins, and a value that is not text is one error
    ///     (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryContinuationTemplate_Name_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  continuation-template: {VALUE}\n",
            theme => theme.Signatories.ContinuationTemplate,
            null,
            [("extra", "extra"), ("body", "body")],
            ["[a]", "{a: b}"]);
    }

    /// <summary>
    ///     Proves the <c>layout</c> option of the signatories: <c>table</c> is the default, <c>stacked</c> is read, a higher
    ///     layer wins, and any other value is one error (PM0012) with its file and line after which the table layout applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryLayout_TableOrStacked_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  layout: {VALUE}\n",
            theme => theme.Signatories.Layout,
            SignatoryLayout.Table,
            [("stacked", SignatoryLayout.Stacked), ("table", SignatoryLayout.Table)],
            ["columns", "stack", "5", "[table]"]);
    }

    /// <summary>
    ///     Proves the <c>rows</c> option of the signatories: the default rows, one to eight texts, line tokens with a length
    ///     in characters (1 to 200) or in an absolute unit (1 to 2000 points), a higher layer that wins, and every wrong
    ///     list, row, or token length as one error (PM0012) with its file and line after which the default rows apply.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryRows_TemplatesAndTokens_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  rows: {VALUE}\n",
            theme => theme.Signatories.Rows,
            new[] { "{signature-line} {date-line}", "{name}", "{role}", "{company}" },
            [
                ("[\"{name}\"]", new[] { "{name}" }),
                ("[\"{signature-line:44ch} {date-line:2cm}\", \"{name}\", \"{role}\"]", new[] { "{signature-line:44ch} {date-line:2cm}", "{name}", "{role}" }),
                ("[\"{signature-line:1ch}\", \"{date-line:200ch}\"]", new[] { "{signature-line:1ch}", "{date-line:200ch}" }),
                ("[\"{signature-line:1pt}\", \"{date-line:2000pt}\", \"{date-line:30mm}\", \"{date-line:1in}\", \"{date-line:90}\"]", new[] { "{signature-line:1pt}", "{date-line:2000pt}", "{date-line:30mm}", "{date-line:1in}", "{date-line:90}" }),
                ("[a, b, c, d, e, f, g, h]", new[] { "a", "b", "c", "d", "e", "f", "g", "h" })
            ],
            [
                "[]", "[a, b, c, d, e, f, g, h, i]", "[\"\"]", "[\"{name}\", \"\"]", "[none]", "name",
                "[\"{signature-line:0ch}\"]", "[\"{signature-line:201ch}\"]", "[\"{signature-line:1.5ch}\"]",
                "[\"{date-line:0pt}\"]", "[\"{date-line:2001pt}\"]", "[\"{date-line:50%}\"]", "[\"{date-line:2em}\"]", "[\"{date-line:wide}\"]"
            ]);
    }

    /// <summary>
    ///     Proves that a line token with a wrong length inside a conditional group of a row template is reported like one
    ///     outside a group, and that a valid token in a group is accepted.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryRowsWithConditionalGroup_ChecksTheLineTokensInsideTheGroup()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  rows: {VALUE}\n",
            theme => theme.Signatories.Rows,
            new[] { "{signature-line} {date-line}", "{name}", "{role}", "{company}" },
            [
                ("[\"{name}{?, {role}}\", \"{? {signature-line:30ch}}\"]", new[] { "{name}{?, {role}}", "{? {signature-line:30ch}}" }),
                ("[\"{?{date-line:2cm} {name}}\"]", new[] { "{?{date-line:2cm} {name}}" })
            ],
            ["[\"{? {signature-line:0ch}}\"]", "[\"{name}{?, {date-line:wide}}\"]"]);
    }

    /// <summary>
    ///     Proves the <c>row-style</c> option of the signatories: <c>body</c> is the default, the name of a style is read
    ///     (the binder does not look for the style), a higher layer wins, and a value that is not a name is one error
    ///     (PM0012) with its file and line after which the body style applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryRowStyle_StyleName_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  row-style: {VALUE}\n",
            theme => theme.Signatories.RowStyle,
            "body",
            [("h3", "h3"), ("furn", "furn"), ("custom-label", "custom-label")],
            ["[a]", "{a: b}"]);
    }

    /// <summary>
    ///     Proves the <c>signer-gap</c> option of the signatories: 14 points is the default, an absolute length from 0 to 200
    ///     points is read in every unit, a higher layer wins, and a relative unit, a value out of range, or text is one
    ///     error (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignerGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  signer-gap: {VALUE}\n",
            theme => theme.Signatories.SignerGap,
            14d,
            [("10", 10d), ("0.5in", 36d), ("0", 0d), ("200", 200d), ("1cm", 72 / 2.54), ("5mm", 5 * 72 / 25.4)],
            ["-1", "201", "12em", "\"5%\"", "wide", "[1]"]);
    }

    /// <summary>
    ///     Proves the <c>row-gap</c> option of the signatories: no gap is the default, an absolute length from 0 to 200
    ///     points is read in every unit, a higher layer wins, and a relative unit, a value out of range, or text is one
    ///     error (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryRowGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  row-gap: {VALUE}\n",
            theme => theme.Signatories.RowGap,
            0d,
            [("6", 6d), ("0.5in", 36d), ("0", 0d), ("200", 200d), ("1cm", 72 / 2.54), ("5mm", 5 * 72 / 25.4), ("12pt", 12d)],
            ["-1", "200.5", "12em", "\"5%\"", "wide", "[1]"]);
    }

    /// <summary>
    ///     Proves the <c>style</c> of the lines of the signatories: <c>rule</c> is the default, <c>underscore</c> is read, a
    ///     higher layer wins, and any other value is one error (PM0012) with its file and line after which the rule applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryLineStyle_RuleOrUnderscore_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  line: {style: {VALUE}}\n",
            theme => theme.Signatories.Line.Style,
            SignatoryLineStyle.Rule,
            [("underscore", SignatoryLineStyle.Underscore), ("rule", SignatoryLineStyle.Rule)],
            ["dashed", "5", "[rule]"]);
    }

    /// <summary>
    ///     Proves the <c>length</c> of the lines of the signatories: 160 points is the default, an absolute length from 1 to
    ///     2000 points is read in every unit, a higher layer wins, and a relative unit, a value out of range, or text is one
    ///     error (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryLineLength_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  line: {length: {VALUE}}\n",
            theme => theme.Signatories.Line.Length,
            160d,
            [("120", 120d), ("5cm", 5 * 72 / 2.54), ("1pt", 1d), ("2000pt", 2000d), ("2in", 144d), ("30mm", 30 * 72 / 25.4)],
            ["0", "0.5pt", "2001pt", "\"50%\"", "2em", "long", "[1]"]);
    }

    /// <summary>
    ///     Proves the <c>drop</c> of the lines of the signatories: 1.5 points is the default, an absolute length from 0 to 20
    ///     points is read in every unit, a higher layer wins, and a relative unit, a value out of range, or text is one
    ///     error (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryLineDrop_AbsoluteLengthWithRange_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  line: {drop: {VALUE}}\n",
            theme => theme.Signatories.Line.Drop,
            1.5,
            [("2mm", 2 * 72 / 25.4), ("0", 0d), ("20", 20d), ("0.1in", 7.2)],
            ["-1", "21", "\"50%\"", "1em", "far", "[1]"]);
    }

    /// <summary>
    ///     Proves the <c>align</c> of the empty text of the signatories: none is the default (the alignment of the empty
    ///     style), <c>left</c>, <c>center</c>, and <c>right</c> are read, a higher layer wins, and any other value is one
    ///     error (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryEmptyTextAlign_LeftCenterRight_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  empty-text: {align: {VALUE}}\n",
            theme => theme.Signatories.EmptyText.Align,
            null,
            [("center", TextAlignment.Center), ("right", TextAlignment.Right), ("left", TextAlignment.Left)],
            ["middle", "justify", "5", "[left]"]);
    }

    /// <summary>
    ///     Proves the <c>inset</c> of the empty text of the signatories: zero on both sides is the default, one absolute
    ///     length from 0 to 400 points is both sides, a map gives a side (a side that is not written is zero), a higher
    ///     layer wins, and a relative unit, a value out of range, or text is one error (PM0012) with its file and line
    ///     after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryEmptyTextInset_OneLengthOrBothSides_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  empty-text: {inset: {VALUE}}\n",
            theme => (theme.Signatories.EmptyText.InsetLeft, theme.Signatories.EmptyText.InsetRight),
            (0d, 0d),
            [("8", (8d, 8d)), ("{left: 4, right: 2}", (4d, 2d)), ("{left: 4}", (4d, 0d)), ("{right: 6}", (0d, 6d)), ("400", (400d, 400d)), ("0.5in", (36d, 36d)), ("{left: 1cm, right: 2mm}", (72 / 2.54, 2 * 72 / 25.4))],
            ["-4", "401", "\"5%\"", "2em", "wide", "{left: \"5%\"}", "{right: 401}", "[1]"]);
    }

    /// <summary>
    ///     Proves the <c>columns</c> of the empty text of the signatories: none is the default (the whole width), two field
    ///     names are the first and the last column of the area, a higher layer wins, and any other list is one error
    ///     (PM0012) with its file and line after which the default applies.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryEmptyTextColumns_FirstAndLastColumn_DefaultLayersAndInvalid()
    {
        // Act / Assert
        SignatoryOptionChecks.Check(
            "signatories:\n  empty-text: {columns: {VALUE}}\n",
            theme => theme.Signatories.EmptyText.Columns,
            null,
            [("[name, role]", new[] { "name", "role" }), ("[role, company]", new[] { "role", "company" })],
            ["[name]", "[a, b, c]", "[]", "[a, \"\"]"]);
    }

    /// <summary>
    ///     Proves that a key that the <c>line</c> or the <c>empty-text</c> of the signatories does not know is a warning
    ///     (PM0013) with its file and line, that the known values next to it are still read, and that the key is not an error.
    /// </summary>
    [Fact]
    public void ThemeBinder_Bind_SignatoryLineAndEmptyText_UnknownKey_IsWarningPm0013WithFileAndLine()
    {
        // Arrange
        const string yaml = "signatories:\n  line: {length: 100, weight: 3}\n  empty-text: {align: right, gap: 2}\n";

        // Act
        var diagnostics = new List<Diagnostic>();
        var theme = Bind(yaml, diagnostics);

        // Assert
        Assert.Equal([3, 4], diagnostics.Select(d => d.Line ?? 0).Order());
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, "test.yaml"), (d.Severity, d.Code, d.Source)));
        Assert.Contains(diagnostics, d => d.Message.Contains("'weight'", StringComparison.Ordinal));
        Assert.Contains(diagnostics, d => d.Message.Contains("'gap'", StringComparison.Ordinal));
        Assert.Equal((100d, TextAlignment.Right), (theme.Signatories.Line.Length, theme.Signatories.EmptyText.Align));
    }
}
