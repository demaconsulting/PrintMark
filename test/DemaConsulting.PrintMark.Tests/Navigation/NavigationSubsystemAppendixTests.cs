namespace DemaConsulting.PrintMark.Tests.Navigation;

/// <summary>
///     Subsystem-level tests of the Navigation subsystem for the attribute block of a heading: the anchors and the links
///     that go to a heading that has a class.
/// </summary>
public class NavigationSubsystemAppendixTests
{
    /// <summary>
    ///     Proves that a heading with a class has the anchor of its title, so that a link written for it goes to its
    ///     destination, that a custom identifier next to the class names the heading, and that the anchors of the other
    ///     headings are unchanged.
    /// </summary>
    [Fact]
    public void NavigationSubsystem_Appendices_HeadingClass_KeepsAnchorsAndLinkTargets()
    {
        // Arrange
        const string Markdown = "# Intro\n\nSee [limits](#limits) and [tools](#sec:tools) and [again](#intro).\n\n# Limits {.appendix}\n\n# Tools {#sec:tools .appendix}\n";

        // Act
        var result = MarkdownParser.Parse([new MarkdownSource("a.md", Markdown)], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var headings = result.Document.Blocks.OfType<Heading>().ToList();
        Assert.Equal(["intro", "limits", "sec:tools"], headings.Select(h => h.Anchor));
        Assert.Equal(["s1#intro", "s1#limits", "s1#sec:tools"], headings.Select(h => h.Destination));
        var links = result.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Content).OfType<Link>().ToList();
        Assert.Equal(3, links.Count);
        Assert.Equal(["s1#limits", "s1#sec:tools", "s1#intro"], links.Select(l => l.Destination));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.LinkTargetNotFound);
    }
}
