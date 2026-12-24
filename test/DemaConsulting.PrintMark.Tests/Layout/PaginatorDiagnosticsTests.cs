using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Tests of the diagnostics that <see cref="Paginator"/> returns: a diagnostic that is the same in severity, code, message,
///     source, and line is reported once (the furniture of every page reports the same problem on every page), and one that
///     differs in its place is not merged with another (three figures that fail in the same way are three diagnostics).
/// </summary>
public class PaginatorDiagnosticsTests
{
    private static PageLayout Paginate(IReadOnlyList<MarkdownSource> sources, Theme? theme = null)
    {
        var parsed = MarkdownParser.Parse(sources);
        return Paginator.Paginate(
            [new PartInput("body", 0, null, false, parsed.Document)],
            theme ?? DefaultTheme(),
            FontLibrary.Default,
            MetaMap.Empty.With("title", new MetaScalar("Test")),
            false,
            LayoutOptions.Default with { Images = ImageLibrary.None });
    }

    /// <summary>
    ///     Proves that three figures that fail with the same message in two files are three diagnostics with three places, in
    ///     the order of the document: the paginator removes only the diagnostics that are the same in everything, place
    ///     included.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SameMessageInThreePlaces_KeepsEveryDiagnostic()
    {
        // Act
        var layout = Paginate(
        [
            new MarkdownSource("a.md", "![One](gone.png)\n\nText.\n\n![Two](gone.png)\n"),
            new MarkdownSource("b.md", "![Three](gone.png)\n")
        ]);

        // Assert
        var missing = layout.Diagnostics.Where(d => d.Code == DiagnosticCodes.ImageNotFound).ToList();
        Assert.Equal(3, missing.Count);
        Assert.Equal([("a.md", 1), ("a.md", 5), ("b.md", 1)], missing.Select(d => (d.Source!, d.Line!.Value)).ToArray());
        Assert.Single(missing.Select(d => d.Message).Distinct(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a diagnostic that is the same in everything is still reported once: the same problem at the same place
    ///     (two pictures in one paragraph that fail in the same way).
    /// </summary>
    [Fact]
    public void Paginator_Paginate_SameMessageAtTheSamePlace_IsReportedOnce()
    {
        // Act
        var layout = Paginate([new MarkdownSource("a.md", "Two ![x](gone.png) pictures ![x](gone.png) in a paragraph.\n")]);

        // Assert
        Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageNotFound);
    }

    /// <summary>
    ///     Proves that the diagnostics of the furniture, which have no source and no line and are made again for every page,
    ///     are still reported once: a missing image of a layer and a text that does not fit its box, on three pages.
    /// </summary>
    [Fact]
    public void Paginator_Paginate_FurnitureProblemsOnEveryPage_AreReportedOnce()
    {
        // Arrange
        const string Layers = """
                  - {id: logo, kind: image, src: missing.png, box: {left: 72, width: 50, top: 10, height: 50}}
                  - {id: note, kind: text, text: "A text that is much too long for this very small box", box: {left: 72, width: 20, top: 70, height: 8}}
            """;
        var diagnostics = new List<Diagnostic>();
        var yaml = $"printmark-theme: 1\npage-templates:\n  default:\n    size: letter\n    margins: {{top: 72, bottom: 72, left: 72, right: 72}}\n    layers:\n{Layers}";
        var tree = ThemeLayers.FromText(yaml, "test.yaml", diagnostics) ?? throw new InvalidOperationException(string.Join("; ", diagnostics.Select(d => d.Message)));
        var theme = ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var parts = new List<PartInput> { new("a", 0, null, false, Doc(Para("Body text."))) };
        for (var i = 1; i < 3; i++)
        {
            parts.Add(new PartInput("p" + i, i, null, false, Doc(Para("More text."))) { Start = PartStart.Next });
        }

        // Act
        var layout = Paginator.Paginate(parts, theme, FontLibrary.Default, MetaMap.Empty.With("title", new MetaScalar("Layers")));

        // Assert
        Assert.Equal(3, layout.Pages.Count);
        var missing = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.ImageProblem);
        Assert.Equal((null, null), (missing.Source, missing.Line));
        var overflow = Assert.Single(layout.Diagnostics, d => d.Code == DiagnosticCodes.TextOverflow);
        Assert.Equal((null, null), (overflow.Source, overflow.Line));
    }
}
