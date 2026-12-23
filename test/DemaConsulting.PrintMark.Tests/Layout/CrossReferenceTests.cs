using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the numbered cross-references of the layout: the registry of labels, the formatter that writes the
///     references as text, and the <see cref="BlockLayouter"/> that registers the labels where the numbers are made and
///     resolves the references (also the ones that look ahead, the appendices, and the equations that register through the
///     public seam).
/// </summary>
public class CrossReferenceTests
{
    /// <summary>
    ///     The theme with heading numbers on.
    /// </summary>
    private static Theme Numbered() => LayoutTestSupport.DefaultTheme() with { NumberHeadings = true };

    /// <summary>
    ///     Makes the label of a numbered target.
    /// </summary>
    private static LabelEntry Entry(LabelKind kind, string name, string number, string? destination = "pm:x", string title = "", bool appendix = false, int depth = 0) =>
        new(kind, name, number, destination, title, appendix, depth, "t.md", 1);

    /// <summary>
    ///     Makes a reference of a kind.
    /// </summary>
    private static ReferenceItem Item(LabelKind kind, string name, bool capitalize = false, bool suppress = false, string? prefix = null, bool page = false) =>
        new(kind, name, capitalize, suppress, prefix, page);

    /// <summary>
    ///     Makes a reference with its target.
    /// </summary>
    private static ReferenceTarget T(ReferenceItem item, LabelEntry? entry) => new(item, entry);

    /// <summary>
    ///     Writes references with the default style and no pages.
    /// </summary>
    private static string Write(params ReferenceTarget[] targets) =>
        CrossReferenceFormatter.ToText(CrossReferenceFormatter.Format(targets, CrossReferenceStyle.Default, _ => null));

    /// <summary>
    ///     Lays out one Markdown text as a part of a layouter.
    /// </summary>
    private static List<FlowRow> Part(BlockLayouter layouter, string markdown) =>
        [.. layouter.Continue(TableTestSupport.Parse(markdown).Document, 400)];

    /// <summary>
    ///     Gets the text of the lines of the rows.
    /// </summary>
    private static List<string> Lines(IEnumerable<FlowRow> rows) =>
        [.. rows.SelectMany(row => row.Items).OfType<RowText>().Select(text => text.Line.Text)];

    /// <summary>
    ///     Gets the names of the destinations that the segments of the lines link to.
    /// </summary>
    private static List<string> Links(IEnumerable<FlowRow> rows) =>
        [.. rows.SelectMany(row => row.Items).OfType<RowText>().SelectMany(text => text.Line.Segments).Select(segment => segment.Style.Link?.Dest).OfType<string>()];

    /// <summary>
    ///     Proves that the registry keeps a label once, finds it by kind and name, and refuses a second one of the same kind
    ///     and name while accepting the same name for another kind.
    /// </summary>
    [Fact]
    public void LabelRegistry_Register_KeepsTheFirstAndSeparatesKinds()
    {
        // Arrange
        var registry = new LabelRegistry();
        var first = Entry(LabelKind.Figure, "a", "1");

        // Act
        var added = registry.Register(first, out var none);
        var again = registry.Register(Entry(LabelKind.Figure, "a", "2"), out var existing);
        var other = registry.Register(Entry(LabelKind.Table, "a", "1"), out _);

        // Assert
        Assert.True(added);
        Assert.Null(none);
        Assert.False(again);
        Assert.Same(first, existing);
        Assert.True(other);
        Assert.Equal(2, registry.Count);
        Assert.True(registry.TryResolve(LabelKind.Figure, "a", out var found));
        Assert.Equal("1", found.Number);
        Assert.False(registry.TryResolve(LabelKind.Equation, "a", out _));
        Assert.Equal("fig", found.Prefix);
    }

    /// <summary>
    ///     Proves that the labels of the run before answer a lookup in the next run (for the references that look ahead) but
    ///     are not registered in it, so the label can be registered again without being a duplicate; and that a run that keeps
    ///     nothing forgets them.
    /// </summary>
    [Fact]
    public void LabelRegistry_BeginRun_KeepsEarlierLabelsForLookupOnly()
    {
        // Arrange
        var registry = new LabelRegistry();
        registry.Register(Entry(LabelKind.Table, "t", "3"), out _);

        // Act
        registry.BeginRun(keepEarlier: true);
        var visible = registry.TryResolve(LabelKind.Table, "t", out var earlier);
        var current = registry.IsCurrent(LabelKind.Table, "t");
        var again = registry.Register(Entry(LabelKind.Table, "t", "3"), out _);
        registry.BeginRun(keepEarlier: false);

        // Assert
        Assert.True(visible);
        Assert.Equal("3", earlier.Number);
        Assert.False(current);
        Assert.True(again);
        Assert.False(registry.TryResolve(LabelKind.Table, "t", out _));
        Assert.Equal(0, registry.Count);
    }

    /// <summary>
    ///     Proves that a label with a whole number reports it as an ordinal for ranges, and a section never does.
    /// </summary>
    [Fact]
    public void LabelEntry_Ordinal_IsTheWholeNumberOfCountedTargetsOnly()
    {
        // Assert
        Assert.Equal(4, Entry(LabelKind.Figure, "a", "4").Ordinal);
        Assert.Null(Entry(LabelKind.Section, "a", "4").Ordinal);
        Assert.Null(Entry(LabelKind.Table, "a", "A").Ordinal);
        Assert.False(Entry(LabelKind.Table, "a", string.Empty).HasNumber);
    }

    /// <summary>
    ///     Proves the singular and plural forms, the capitalization, the suppressed and the custom prefix, and the delimiter
    ///     between groups.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Format_SingularPluralCapitalizedSuppressedAndCustom()
    {
        // Arrange
        var a = Entry(LabelKind.Figure, "a", "1");
        var b = Entry(LabelKind.Figure, "b", "5");
        var t = Entry(LabelKind.Table, "t", "2");

        // Act and assert
        Assert.Equal("Figure 1", Write(T(Item(LabelKind.Figure, "a"), a)));
        Assert.Equal("Figures 1, 5", Write(T(Item(LabelKind.Figure, "a"), a), T(Item(LabelKind.Figure, "b"), b)));
        Assert.Equal("Figure 1, Table 2", Write(T(Item(LabelKind.Figure, "a"), a), T(Item(LabelKind.Table, "t"), t)));
        Assert.Equal("1", Write(T(Item(LabelKind.Figure, "a", suppress: true), a)));
        Assert.Equal("Panel 1", Write(T(Item(LabelKind.Figure, "a", prefix: "Panel"), a)));
        Assert.Equal("Figure 1", Write(T(Item(LabelKind.Figure, "a", capitalize: true), a)));
    }

    /// <summary>
    ///     Proves that a capitalized prefix capitalizes every word of a prefix that the theme writes in lower case.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Capitalize_CapitalizesTheFirstLetterOfEachWord()
    {
        // Arrange
        var style = CrossReferenceStyle.Default with { Figure = new ReferencePrefix("see figure", "see figures") };
        var a = Entry(LabelKind.Figure, "a", "1");

        // Act
        var plain = CrossReferenceFormatter.ToText(CrossReferenceFormatter.Format([new(Item(LabelKind.Figure, "a"), a)], style, _ => null));
        var capital = CrossReferenceFormatter.ToText(CrossReferenceFormatter.Format([new(Item(LabelKind.Figure, "a", capitalize: true), a)], style, _ => null));

        // Assert
        Assert.Equal("see figure 1", plain);
        Assert.Equal("See Figure 1", capital);
        Assert.Equal("Ab Cd", CrossReferenceFormatter.Capitalize("ab cd"));
        Assert.Throws<ArgumentNullException>(() => CrossReferenceFormatter.Capitalize(null!));
    }

    /// <summary>
    ///     Proves that three or more consecutive whole numbers collapse to a range, that two do not, that the theme can switch
    ///     it off, and that sections never collapse.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Format_Ranges_CollapseThreeOrMoreConsecutiveNumbers()
    {
        // Arrange
        static ReferenceTarget Figure(int n) => new(Item(LabelKind.Figure, "f" + n), Entry(LabelKind.Figure, "f" + n, n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var off = CrossReferenceStyle.Default with { Ranges = false };
        var sections = new[] { 1, 2, 3 }.Select(n => new ReferenceTarget(Item(LabelKind.Section, "s" + n), Entry(LabelKind.Section, "s" + n, "2." + n)));

        // Act and assert
        Assert.Equal("Figures 1\u20133", Write(Figure(1), Figure(2), Figure(3)));
        Assert.Equal("Figures 1, 2", Write(Figure(1), Figure(2)));
        Assert.Equal("Figures 1\u20133, 5, 7\u20139", Write(Figure(1), Figure(2), Figure(3), Figure(5), Figure(7), Figure(8), Figure(9)));
        Assert.Equal("Figures 1, 2, 3", CrossReferenceFormatter.ToText(CrossReferenceFormatter.Format([Figure(1), Figure(2), Figure(3)], off, _ => null)));
        Assert.Equal("Sections 2.1, 2.2, 2.3", Write([.. sections]));
    }

    /// <summary>
    ///     Proves what a single reference links to (the whole reference) and what a group links to (each number, not the
    ///     prefix), and that the pieces that are not links are merged.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Format_LinksTheWholeSingleReferenceAndEachNumberOfAGroup()
    {
        // Arrange
        var a = Entry(LabelKind.Figure, "a", "1", "pm:a");
        var b = Entry(LabelKind.Figure, "b", "4", "pm:b");

        // Act
        var single = CrossReferenceFormatter.Format([new(Item(LabelKind.Figure, "a"), a)], CrossReferenceStyle.Default, _ => null);
        var group = CrossReferenceFormatter.Format([new(Item(LabelKind.Figure, "a"), a), new(Item(LabelKind.Figure, "b"), b)], CrossReferenceStyle.Default, _ => null);

        // Assert
        Assert.Equal([new ReferencePiece("Figure 1", "pm:a")], single);
        Assert.Equal(
            [new ReferencePiece("Figures ", null), new ReferencePiece("1", "pm:a"), new ReferencePiece(", ", null), new ReferencePiece("4", "pm:b")],
            group);
    }

    /// <summary>
    ///     Proves what a reference that cannot be resolved or has no number is written as: the question marks for an unknown
    ///     label, and the title of a target that has no number.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Format_UnknownAndUnnumberedTargets()
    {
        // Arrange
        var unnumbered = Entry(LabelKind.Section, "s", string.Empty, "pm:s", "Limits");
        var untitled = Entry(LabelKind.Figure, "f", string.Empty, null);

        // Act and assert
        Assert.Equal("Figure ??", Write(T(Item(LabelKind.Figure, "a"), null)));
        Assert.Equal("Figures ??, ??", Write(T(Item(LabelKind.Figure, "a"), null), T(Item(LabelKind.Figure, "b"), null)));
        Assert.Equal("Limits", Write(T(Item(LabelKind.Section, "s"), unnumbered)));
        Assert.Equal("??", Write(T(Item(LabelKind.Figure, "f"), untitled)));
    }

    /// <summary>
    ///     Proves that an appendix is written with the prefix of appendices at its top level and as a section below, and that
    ///     the theme words are used.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Format_AppendixUsesTheAppendixPrefixAtLevelOne()
    {
        // Arrange
        var top = Entry(LabelKind.Section, "a", "A", "pm:a", "Annex", appendix: true, depth: 1);
        var sub = Entry(LabelKind.Section, "b", "A.1", "pm:b", "Part", appendix: true, depth: 2);
        var other = Entry(LabelKind.Section, "c", "B", "pm:c", "Annex", appendix: true, depth: 1);
        var german = CrossReferenceStyle.Default with { Appendix = new ReferencePrefix("Annex", "Annexes") };

        // Act and assert
        Assert.Equal("Appendix A", Write(T(Item(LabelKind.Section, "a"), top)));
        Assert.Equal("Section A.1", Write(T(Item(LabelKind.Section, "b"), sub)));
        Assert.Equal("Appendices A, B", Write(T(Item(LabelKind.Section, "a"), top), T(Item(LabelKind.Section, "c"), other)));
        Assert.Equal("Annex A", CrossReferenceFormatter.ToText(CrossReferenceFormatter.Format([new(Item(LabelKind.Section, "a"), top)], german, _ => null)));
    }

    /// <summary>
    ///     Proves the page form: the template of the theme with the reference and the page label, a question mark when the
    ///     page is not known, and that a reference that asks for the page is a group of its own.
    /// </summary>
    [Fact]
    public void CrossReferenceFormatter_Format_PageForm_UsesTheTemplateAndStandsAlone()
    {
        // Arrange
        var a = Entry(LabelKind.Figure, "a", "1", "pm:a");
        var b = Entry(LabelKind.Figure, "b", "2", "pm:b");
        var german = CrossReferenceStyle.Default with { Page = "{reference}, sheet {page}" };

        // Act
        static string Text(CrossReferenceStyle style, Func<string?, string?> pageOf, params ReferenceTarget[] targets) =>
            CrossReferenceFormatter.ToText(CrossReferenceFormatter.Format(targets, style, pageOf));

        // Assert
        Assert.Equal("Figure 1 on page 7", Text(CrossReferenceStyle.Default, _ => "7", T(Item(LabelKind.Figure, "a", page: true), a)));
        Assert.Equal("Figure 1 on page ?", Text(CrossReferenceStyle.Default, _ => null, T(Item(LabelKind.Figure, "a", page: true), a)));
        Assert.Equal("Figure 1, sheet iv", Text(german, _ => "iv", T(Item(LabelKind.Figure, "a", page: true), a)));
        Assert.Equal("Figure 1 on page 7, Figure 2", Text(CrossReferenceStyle.Default, _ => "7", T(Item(LabelKind.Figure, "a", page: true), a), T(Item(LabelKind.Figure, "b"), b)));
    }

    /// <summary>
    ///     Proves that the layouter registers a table, a listing, and a heading where their numbers are made and writes the
    ///     references with those numbers and as links to the destinations of the targets.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_TablesListingsAndSections_UseThePrintedNumbers()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var markdown = "# One\n\n## Limits {#sec:limits}\n\n"
            + "Table: First\n\n| a |\n|---|\n| 1 |\n\nTable: Second {#tbl:second}\n\n| a |\n|---|\n| 1 |\n\n"
            + "```csharp {#lst:main caption=\"Main\"}\nvar x = 1;\n```\n\n"
            + "See @tbl:second, @lst:main, @sec:limits and @Sec:limits.\n";

        // Act
        var rows = Part(layouter, markdown);
        layouter.FinishReferences();

        // Assert
        Assert.Contains("See Table 2, Listing 1, Section 1.1 and Section 1.1.", Lines(rows));
        Assert.Equal(4, Links(rows).Count);
        Assert.Equal("pm:table-2", Links(rows)[0]);
        Assert.Equal("pm:listing-1", Links(rows)[1]);
        Assert.Equal("s1#sec:limits", Links(rows)[2]);
        Assert.Empty(layouter.Diagnostics);
        Assert.False(layouter.NeedsAnotherRun);
        Assert.True(layouter.Labels.TryResolve(LabelKind.Table, "second", out var table));
        Assert.Equal("2", table.Number);
        Assert.Equal("Second", table.Title);
    }

    /// <summary>
    ///     Proves that a figure registers where its caption takes its number, also when its picture is missing.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_Figure_UsesTheNumberOfItsCaption()
    {
        // Arrange
        using var workspace = new FigureWorkspace();
        workspace.Write("a.png", TestImages.Png(40, 20));
        workspace.Write("b.png", TestImages.Png(40, 20));
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default, workspace.Library);

        // Act
        var rows = Part(layouter, "![First](a.png){#fig:a}\n\n![Second](b.png){#fig:b}\n\nSee [@fig:b; @fig:a].\n");
        layouter.FinishReferences();

        // Assert
        Assert.Contains("See Figures 2, 1.", Lines(rows));
        Assert.Equal(["pm:figure-2", "pm:figure-1"], Links(rows));
    }

    /// <summary>
    ///     Proves that a reference to a target further down is written as a placeholder in the first run, which asks for
    ///     another run, and that the second run, which keeps the labels, resolves it with no report.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_ForwardReference_ResolvesInTheSecondRun()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var markdown = "See @tbl:later.\n\nTable: Later {#tbl:later}\n\n| a |\n|---|\n| 1 |\n";

        // Act
        var first = Part(layouter, markdown);
        layouter.FinishReferences();
        var firstNeeds = layouter.NeedsAnotherRun;
        layouter.Reset(keepLabels: true);
        var second = Part(layouter, markdown);
        layouter.FinishReferences();

        // Assert
        Assert.Contains("See Table ??.", Lines(first));
        Assert.True(firstNeeds);
        Assert.Contains("See Table 1.", Lines(second));
        Assert.False(layouter.NeedsAnotherRun);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that an unknown label is reported once with the place of its first use and written with question marks, and
    ///     that it asks for no further run.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_UnknownLabel_IsReportedOnceAndWrittenWithQuestionMarks()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);

        // Act
        var rows = Part(layouter, "# One\n\nSee @fig:nope and again @fig:nope, and @eq:none.\n");
        layouter.FinishReferences();

        // Assert
        Assert.Contains("See Figure ?? and again Figure ??, and Equation ??.", Lines(rows));
        var reports = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.UnknownReference).ToList();
        Assert.Equal(2, reports.Count);
        Assert.All(reports, report => Assert.Equal(DiagnosticSeverity.Warning, report.Severity));
        Assert.Equal(3, reports[0].Line);
        Assert.Contains("@fig:nope", reports[0].Message, StringComparison.Ordinal);
        Assert.Contains("@eq:none", reports[1].Message, StringComparison.Ordinal);
        Assert.False(layouter.NeedsAnotherRun);
    }

    /// <summary>
    ///     Proves that a second label of the same kind and name is reported (PM0040) at its own place, that the references go
    ///     to the first, and that the same name of another kind is not a duplicate.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_DuplicateLabel_IsReportedAndTheFirstWins()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var markdown = "Table: One {#tbl:x}\n\n| a |\n|---|\n| 1 |\n\nTable: Two {#tbl:x}\n\n| a |\n|---|\n| 1 |\n\n![Fig](a.png){#fig:x}\n\nSee @tbl:x.\n";

        // Act
        var rows = Part(layouter, markdown);
        layouter.FinishReferences();

        // Assert
        var duplicate = Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.DuplicateLabel);
        Assert.Equal(DiagnosticSeverity.Warning, duplicate.Severity);
        Assert.Equal(9, duplicate.Line);
        Assert.Contains("tbl:x", duplicate.Message, StringComparison.Ordinal);
        Assert.Contains("t.md:3", duplicate.Message, StringComparison.Ordinal);
        Assert.Contains("See Table 1.", Lines(rows));
    }

    /// <summary>
    ///     Proves that a reference to a heading without a number (numbering off) is reported once (PM0041) and written as the
    ///     title of the heading, linked, and the same for a figure without a caption.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_TargetWithoutNumber_IsReportedAndWrittenAsItsTitle()
    {
        // Arrange: heading numbers are off in the default theme
        using var workspace = new FigureWorkspace();
        workspace.Write("a.png", TestImages.Png(40, 20));
        var layouter = new BlockLayouter(LayoutTestSupport.DefaultTheme(), FontLibrary.Default, workspace.Library);

        // Act
        var rows = Part(layouter, "# Limits {#sec:limits}\n\n![](a.png){#fig:bare}\n\nSee @sec:limits and @sec:limits, and @fig:bare.\n");
        layouter.FinishReferences();

        // Assert
        Assert.Contains("See Limits and Limits, and ??.", Lines(rows));
        Assert.Equal(["s1#sec:limits", "s1#sec:limits"], Links(rows));
        var reports = layouter.Diagnostics.Where(d => d.Code == DiagnosticCodes.LabelWithoutNumber).ToList();
        Assert.Equal(2, reports.Count);
        Assert.Equal(DiagnosticSeverity.Warning, reports[0].Severity);
    }

    /// <summary>
    ///     Proves that references to appendices use the numbers of the appendix headings ("Appendix A", "Section A.1"), also
    ///     for an appendix part, and that body sections keep their numbers.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_Appendices_UseTheLettersOfTheHeadings()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var markdown = "# Body {#sec:body}\n\n# Annex {#sec:annex .appendix}\n\n## Part {#sec:part}\n\n# More {#sec:more}\n\n"
            + "See @sec:body, @sec:annex, @sec:part and [@sec:annex; @sec:more].\n";

        // Act
        var rows = Part(layouter, markdown);
        layouter.FinishReferences();

        // Assert
        Assert.Contains("See Section 1, Appendix A, Section A.1 and Appendices A, B.", Lines(rows));
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves the registration seam for a later feature (equations): a label registered through the public call resolves
    ///     like any other, links to the destination that was given, and a second registration is refused with a report.
    /// </summary>
    [Fact]
    public void BlockLayouter_RegisterLabel_SyntheticEquation_ResolvesAndLinks()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        layouter.Reset();

        // Act
        var registered = layouter.RegisterLabel(LabelKind.Equation, "energy", "5", "pm:eq-5", "E = mc^2", "t.md", 4);
        var again = layouter.RegisterLabel(LabelKind.Equation, "energy", "6", "pm:eq-6", source: "t.md", line: 9);
        var rows = Part(layouter, "See @eq:energy, @Eq:energy and [-@eq:energy] and [@eq:energy, page].\n");
        layouter.FinishReferences();

        // Assert
        Assert.True(registered);
        Assert.False(again);
        Assert.Contains("See Equation 5, Equation 5 and 5 and Equation 5 on page ?.", Lines(rows));
        Assert.All(Links(rows), link => Assert.Equal("pm:eq-5", link));
        Assert.Single(layouter.Diagnostics, d => d.Code == DiagnosticCodes.DuplicateLabel && d.Line == 9);
        Assert.Throws<ArgumentException>(() => layouter.RegisterLabel(LabelKind.Equation, string.Empty, "1", null));
    }

    /// <summary>
    ///     Proves the page form of the layouter: a page reference asks for the page labels, writes a question mark until it
    ///     has them, asks for another run when they differ from the ones used, and settles when they are the same.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_PageReference_SettlesWithThePageLabels()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var markdown = "See [@tbl:t, page].\n\nTable: T {#tbl:t}\n\n| a |\n|---|\n| 1 |\n";
        var labels = new Dictionary<string, string> { ["pm:table-1"] = "7" };

        // Act
        var first = Part(layouter, markdown);
        layouter.FinishReferences();
        layouter.SetPageLabels(new Dictionary<string, string>());
        var firstNeeds = layouter.NeedsAnotherRun;
        layouter.Reset(keepLabels: true);
        var second = Part(layouter, markdown);
        layouter.FinishReferences();
        layouter.SetPageLabels(labels);
        var secondNeeds = layouter.NeedsAnotherRun;
        layouter.Reset(keepLabels: true);
        var third = Part(layouter, markdown);
        layouter.FinishReferences();
        layouter.SetPageLabels(labels);

        // Assert: the first run needs another for the forward reference; the second wrote "?" and the labels changed;
        // the third used them and the labels are the same
        Assert.Contains("See Table ?? on page ?.", Lines(first));
        Assert.True(layouter.UsesPageReferences);
        Assert.True(firstNeeds);
        Assert.Contains("See Table 1 on page ?.", Lines(second));
        Assert.True(secondNeeds);
        Assert.Contains("See Table 1 on page 7.", Lines(third));
        Assert.False(layouter.NeedsAnotherRun);
        Assert.Throws<ArgumentNullException>(() => layouter.SetPageLabels(null!));
    }

    /// <summary>
    ///     Proves that the text of a heading and of a caption that holds a reference reaches the navigation marks (the
    ///     contents, the lists, the bookmarks) as the text that is printed, not as the text that was typed.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_InHeadingAndCaption_NavigationTextIsTheResolvedText()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var markdown = "Table: Base {#tbl:base}\n\n| a |\n|---|\n| 1 |\n\n# About @tbl:base\n\nTable: Like @tbl:base\n\n| a |\n|---|\n| 1 |\n";

        // Act
        var rows = Part(layouter, markdown);
        layouter.FinishReferences();
        var marks = rows.Select(row => row.Nav).OfType<NavMark>().ToList();

        // Assert
        Assert.Equal("About Table 1", marks.Single(mark => mark.Kind == NavKind.Heading).Text);
        Assert.Equal("Like Table 1", marks.Last(mark => mark.Kind == NavKind.Table).Text);
    }

    /// <summary>
    ///     Proves that a reset that keeps no labels forgets the labels, the pending references, and the page labels.
    /// </summary>
    [Fact]
    public void BlockLayouter_Reset_ForgetsLabelsAndPendingReferences()
    {
        // Arrange
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        Part(layouter, "Table: T {#tbl:t}\n\n| a |\n|---|\n| 1 |\n\nSee [@tbl:t, page] and @fig:none.\n");

        // Act
        layouter.Reset();
        layouter.FinishReferences();

        // Assert
        Assert.Equal(0, layouter.Labels.Count);
        Assert.False(layouter.UsesPageReferences);
        Assert.False(layouter.NeedsAnotherRun);
        Assert.Empty(layouter.Diagnostics);
    }

    /// <summary>
    ///     Proves that the layouter does not write a link inside a link: a reference whose style already has a link is text.
    /// </summary>
    [Fact]
    public void BlockLayouter_CrossReferences_InsideALinkOfTheModel_IsText()
    {
        // Arrange: a model that a parser would not make (a link that holds a reference)
        var layouter = new BlockLayouter(Numbered(), FontLibrary.Default);
        var reference = new CrossReference([Item(LabelKind.Table, "t")], "@tbl:t");
        var document = TableTestSupport.Parse("Table: T {#tbl:t}\n\n| a |\n|---|\n| 1 |\n").Document;
        var linked = new Paragraph([new Link("https://example.com/", [reference])], "t.md", 9);
        var model = new Document(document.SourceNames, [.. document.Blocks, linked]);

        // Act
        var rows = layouter.Layout(model);
        layouter.FinishReferences();

        // Assert: one link, to the address; none to the table
        Assert.Contains("Table 1", Lines(rows));
        Assert.Empty(Links(rows));
    }
}
