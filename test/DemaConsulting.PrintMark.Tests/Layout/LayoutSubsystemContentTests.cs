using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;
using static DemaConsulting.PrintMark.Tests.Layout.LayoutTestSupport;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Subsystem tests for the content of the Layout subsystem that goes beyond text: code blocks with the options of their
///     fence, admonitions, and the signatory part of a document, laid out on pages by the paginator with the block layouter
///     below it.
/// </summary>
public class LayoutSubsystemContentTests
{
    private static readonly Theme Default = DefaultTheme();

    private static PageLayout Layout(string markdown) =>
        Paginator.Paginate(MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]).Document, Default, FontLibrary.Default, "Test");

    private static IEnumerable<T> Items<T>(PageLayout layout) where T : PlacedItem => layout.Pages.SelectMany(page => page.Items).OfType<T>();

    /// <summary>
    ///     Proves that the options of a code fence reach the page: the line numbers are decoration that counts from the first
    ///     line given, the highlighted line is on the highlight fill, and the code text itself is content.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CodeBlock_FenceOptions_ReachThePage()
    {
        // Arrange
        const string markdown = "```{.cs line-numbers first-line=5 highlight=6}\nvar a = 1;\nreturn a;\n```\n";

        // Act
        var layout = Layout(markdown);

        // Assert
        var texts = Items<PlacedText>(layout).ToList();
        Assert.Equal(["var a = 1;", "return a;"], texts.Where(text => text.Role == ItemRole.Content).Select(text => text.Text));
        Assert.Equal(["5", "6"], texts.Where(text => text.Role == ItemRole.Decoration).Select(text => text.Text));
        var fills = Items<PlacedFill>(layout).Select(fill => fill.Color).ToList();
        Assert.Contains(Default.Code.EffectiveHighlight, fills);
        Assert.Contains(Default.Code.Background, fills);
    }

    /// <summary>
    ///     Proves that a code line that is wider than the panel never leaves the content area, and that code in a known
    ///     language is drawn in more than one color.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CodeBlock_LongHighlightedLine_StaysInContentArea()
    {
        // Arrange
        var markdown = "```cs\nvar text = \"" + string.Join(' ', Enumerable.Repeat("alpha", 80)) + "\";\n```\n";

        // Act
        var layout = Layout(markdown);

        // Assert
        var lines = Items<PlacedText>(layout).Where(text => text.Role == ItemRole.Content).ToList();
        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.InRange(line.Bounds.Right, Default.Page.Margins.Left - 0.001, Default.Page.Width - Default.Page.Margins.Right + 0.001));
        Assert.True(lines.SelectMany(line => line.Runs).Select(run => run.Color).Distinct().Count() > 1);
    }

    /// <summary>
    ///     Proves that the font size, the caption, and the wrapping option of a code fence reach the page: the text is
    ///     drawn at the size asked for, the numbered caption stands above the code, a line that must not wrap is kept
    ///     whole by shrinking it, and the same line wraps over several lines without the option.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_CodeBlock_FontSizeCaptionAndWrapOption_ReachThePage()
    {
        // Arrange
        var longLine = string.Join(' ', Enumerable.Repeat("alpha", 15));
        var sized = "```{.cs font-size=7 caption=\"Demo listing\"}\nvar a = 1;\n```\n";
        var wrapped = $"```{{.cs font-size=10}}\n{longLine}\n```\n";
        var whole = $"```{{.cs font-size=10 wrap=false}}\n{longLine}\n```\n";

        // Act
        var sizedLayout = Layout(sized);
        var wrappedLayout = Layout(wrapped);
        var wholeLayout = Layout(whole);

        // Assert: the code is set at 7 points and the caption is numbered and above it
        var code = Items<PlacedText>(sizedLayout).Single(text => text.Text == "var a = 1;");
        Assert.All(code.Runs, run => Assert.Equal(7, run.Size));
        var caption = Items<PlacedText>(sizedLayout).Single(text => text.Role == ItemRole.Content && text.Text == "Listing 1: Demo listing");
        Assert.True(caption.Bounds.Bottom <= code.Bounds.Y + 0.001, "the caption stands above the code");

        // Assert: without the option the line wraps at 10 points; with wrap=false it is one line, shrunk to fit the panel
        var wrappedLines = Items<PlacedText>(wrappedLayout).Where(text => text.Role == ItemRole.Content).ToList();
        var wholeLines = Items<PlacedText>(wholeLayout).Where(text => text.Role == ItemRole.Content).ToList();
        Assert.True(wrappedLines.Count > 1);
        Assert.All(wrappedLines.SelectMany(line => line.Runs), run => Assert.Equal(10, run.Size));
        var single = Assert.Single(wholeLines);
        Assert.All(single.Runs, run => Assert.True(run.Size < 10, "the whole line is shrunk to fit"));
        Assert.True(single.Bounds.Right <= Default.Page.Width - Default.Page.Margins.Right + 0.001);
    }

    /// <summary>
    ///     Proves that an admonition is one box on the page: its title and content are content text, and the bar, fill, and
    ///     border of its style are drawn behind them.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_Admonition_BoxWithTitleContentAndStyleFills()
    {
        // Arrange
        const string markdown = "::: warning\nMind the gap.\n:::\n";

        // Act
        var layout = Layout(markdown);

        // Assert
        Assert.Equal(["Warning", "Mind the gap."], Items<PlacedText>(layout).Where(text => text.Role == ItemRole.Content).Select(text => text.Text));
        var fills = Items<PlacedFill>(layout).Select(fill => fill.Color).ToList();
        var style = Default.Admonitions["warning"];
        Assert.Contains(style.Bar, fills);
        Assert.Contains(style.Fill, fills);
        Assert.Contains(style.Border, fills);
    }

    /// <summary>
    ///     Proves that a signatory part with many signers rolls over to further pages, each of which carries the group
    ///     heading again as page decoration, marked as continued, while every signer is content exactly once.
    /// </summary>
    [Fact]
    public void LayoutSubsystem_SignatoryPart_ManySigners_RollOverWithRepeatedHeading()
    {
        // Arrange
        var names = Enumerable.Range(1, 40).Select(i => (MetaValue)new MetaScalar($"Pat {i}")).ToList();
        var metadata = MetaMap.Empty.With("title", new MetaScalar("Test")).With("approver", new MetaList(names));
        var part = new PartInput("sign", 0, null, false, Doc(Head(1, "Signatures"))) { Kind = PartKind.Signatories };

        // Act
        var layout = Paginator.Paginate([part], Default, FontLibrary.Default, metadata);

        // Assert
        Assert.True(layout.Pages.Count >= 3);
        var content = layout.Pages.SelectMany(ContentOf).Select(text => text.Text).ToList();
        Assert.Equal(40, content.Count(text => text.StartsWith("Pat ", StringComparison.Ordinal)));
        var later = layout.Pages.Skip(1).Where(page => ContentOf(page).Any(text => text.Text.StartsWith("Pat ", StringComparison.Ordinal)));
        Assert.All(later, page => Assert.Contains(page.Items.OfType<PlacedText>(), text => text.Role == ItemRole.Decoration && text.Text == "Approvers (continued)"));
    }
}
