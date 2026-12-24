namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the numbered cross-references of the <see cref="MarkdownParser"/> (the syntax of pandoc-crossref):
///     the forms that make a reference, the text that must stay as it is (addresses, lone at signs, citations, code, links),
///     and the labels that figures, tables, listings, and headings carry.
/// </summary>
public class MarkdownParserCrossReferenceTests
{
    /// <summary>
    ///     Parses one Markdown text as the source <c>t.md</c>.
    /// </summary>
    private static ParseResult Parse(string markdown) => MarkdownParser.Parse([new MarkdownSource("t.md", markdown)]);

    /// <summary>
    ///     Gets the inlines of the first paragraph of a text.
    /// </summary>
    private static IReadOnlyList<IInline> Inlines(string markdown) => Parse(markdown).Document.Blocks.OfType<Paragraph>().First().Content;

    /// <summary>
    ///     Gets the references of the first paragraph of a text, flattened.
    /// </summary>
    private static List<ReferenceItem> Items(string markdown) => [.. Inlines(markdown).OfType<CrossReference>().SelectMany(reference => reference.Items)];

    /// <summary>
    ///     Proves that a bare reference of each of the five prefixes is read, and that the text around it stays text and the
    ///     sentence may end with it.
    /// </summary>
    [Theory]
    [InlineData("fig", "Figure")]
    [InlineData("tbl", "Table")]
    [InlineData("sec", "Section")]
    [InlineData("eq", "Equation")]
    [InlineData("lst", "Listing")]
    public void MarkdownParser_CrossReference_BareForm_ReadsEachPrefix(string prefix, string kindName)
    {
        // Arrange
        var kind = Enum.Parse<LabelKind>(kindName);

        // Act
        var inlines = Inlines($"See @{prefix}:boot-1.");

        // Assert: text, the reference, and the full stop as text
        Assert.Equal(3, inlines.Count);
        Assert.Equal("See ", Assert.IsType<TextRun>(inlines[0]).Text);
        var reference = Assert.IsType<CrossReference>(inlines[1]);
        Assert.Equal(new ReferenceItem(kind, "boot-1", false, false, null, false), Assert.Single(reference.Items));
        Assert.Equal($"@{prefix}:boot-1", reference.Text);
        Assert.Equal(".", Assert.IsType<TextRun>(inlines[2]).Text);
    }

    /// <summary>
    ///     Proves that a capital first letter asks for a capitalized prefix, and that other capital letters do not make a prefix.
    /// </summary>
    [Fact]
    public void MarkdownParser_CrossReference_CapitalizedPrefix_IsFlaggedAndOtherCapitalsAreText()
    {
        // Act
        var capital = Items("@Fig:a and @Tbl:b");
        var shouting = Inlines("@FIG:a");

        // Assert
        Assert.Equal([true, true], capital.Select(item => item.Capitalize));
        Assert.Equal([LabelKind.Figure, LabelKind.Table], capital.Select(item => item.Kind));
        Assert.Equal("@FIG:a", Assert.Single(shouting).PlainText);
        Assert.IsType<TextRun>(shouting[0]);
    }

    /// <summary>
    ///     Proves the bracket group: several references separated by semicolons, the suppressed prefix, a prefix of its own,
    ///     and the page suffix.
    /// </summary>
    [Fact]
    public void MarkdownParser_CrossReference_BracketGroup_ReadsListsSuppressionCustomPrefixAndPage()
    {
        // Act
        var group = Items("[@fig:a; @fig:b;@tbl:c]");
        var suppressed = Items("[-@fig:a]");
        var custom = Items("[Panel @fig:a]");
        var page = Items("[@fig:a, page]");
        var both = Items("[see @sec:x, PAGE; -@fig:y]");

        // Assert
        Assert.Equal(["a", "b", "c"], group.Select(item => item.Name));
        Assert.Equal([LabelKind.Figure, LabelKind.Figure, LabelKind.Table], group.Select(item => item.Kind));
        Assert.True(Assert.Single(suppressed).SuppressPrefix);
        Assert.Equal("Panel", Assert.Single(custom).Prefix);
        Assert.True(Assert.Single(page).Page);
        Assert.Equal("see", both[0].Prefix);
        Assert.True(both[0].Page);
        Assert.True(both[1].SuppressPrefix);
    }

    /// <summary>
    ///     Proves that text that only looks like a reference stays as it was written: addresses, a lone at sign, a name
    ///     without a known prefix, a citation, a prefix without a name, and an escaped at sign.
    /// </summary>
    [Theory]
    [InlineData("Mail a@b.com now")]
    [InlineData("Write user@host.example")]
    [InlineData("Meet @ 5pm")]
    [InlineData("Thanks @smith2020 for it")]
    [InlineData("A citation [@smith2020] here")]
    [InlineData("Not a name @fig: here")]
    [InlineData("Not a name @fig:- here")]
    [InlineData("Escaped \\@fig:a here")]
    [InlineData("A word_@fig:a here")]
    public void MarkdownParser_CrossReference_LookAlikes_StayLiteral(string markdown)
    {
        // Act
        var inlines = Inlines(markdown);

        // Assert: no reference, and the text is the text that was written (without the escape)
        Assert.DoesNotContain(inlines, inline => inline is CrossReference);
        Assert.Equal(markdown.Replace("\\", string.Empty, StringComparison.Ordinal), InlineText.ToPlainText(inlines));
    }

    /// <summary>
    ///     Proves that code, links, footnote references, and autolinks are not disturbed: a reference in a code span is code,
    ///     a link whose text holds a reference stays a link, an address with an at sign inside a link stays one link, and a
    ///     footnote still works beside a reference.
    /// </summary>
    [Fact]
    public void MarkdownParser_CrossReference_OtherConstructs_AreNotDisturbed()
    {
        // Act
        var code = Inlines("Use `@fig:a` here");
        var link = Inlines("[the @fig:a text](http://example.com/x)");
        var reference = Inlines("[@fig:a][ref]\n\n[ref]: http://example.com/\n");
        var address = Inlines("See https://example.com/@fig:a and <https://example.com/@fig:b> end");
        var footnote = Inlines("Note[^1] and @fig:a.\n\n[^1]: The note.\n");

        // Assert
        Assert.Contains(code, inline => inline is CodeSpan { Text: "@fig:a" });
        Assert.DoesNotContain(code, inline => inline is CrossReference);
        var linked = Assert.IsType<Link>(Assert.Single(link));
        Assert.DoesNotContain(linked.Content, inline => inline is CrossReference);
        Assert.Equal("the @fig:a text", linked.PlainText);
        Assert.IsType<Link>(Assert.Single(reference));
        Assert.Equal(2, address.OfType<Link>().Count());
        Assert.DoesNotContain(address, inline => inline is CrossReference);
        Assert.Contains(footnote, inline => inline is FootnoteRef);
        Assert.Single(footnote.OfType<CrossReference>());
    }

    /// <summary>
    ///     Proves that the name of a reference may hold hyphens, underscores, dots, colons, and slashes inside it, and that
    ///     punctuation at its end is not part of it.
    /// </summary>
    [Fact]
    public void MarkdownParser_CrossReference_Name_TakesInnerPunctuationButNotTheEnd()
    {
        // Act
        var names = Items("@fig:a_b-c.d:e/f, @sec:x-, @eq:y: and @lst:z!").Select(item => item.Name).ToList();

        // Assert
        Assert.Equal(["a_b-c.d:e/f", "x", "y", "z"], names);
    }

    /// <summary>
    ///     Proves that a reference in a heading, a table cell, a list item, and an emphasis is read, so that it works in the
    ///     places where inline text is.
    /// </summary>
    [Fact]
    public void MarkdownParser_CrossReference_InBlocks_IsFoundEverywhere()
    {
        // Act
        var document = Parse("# Title @sec:a\n\n- item @fig:b and *@tbl:c*\n\n| h |\n|---|\n| @lst:d |\n").Document;

        // Assert
        var heading = Assert.Single(document.Blocks.OfType<Heading>());
        Assert.Single(heading.Content.OfType<CrossReference>());
        var item = Assert.Single(document.Blocks.OfType<ListBlock>().Single().Items);
        var paragraph = Assert.IsType<Paragraph>(item.Blocks[0]);
        Assert.Single(paragraph.Content.OfType<CrossReference>());
        Assert.Single(paragraph.Content.OfType<Emphasis>().Single().Content.OfType<CrossReference>());
        var cell = document.Blocks.OfType<TableBlock>().Single().Body[0].Cells[0];
        Assert.Single(cell.Content.OfType<CrossReference>());
    }

    /// <summary>
    ///     Proves the labels of the targets: the identifier at the end of a table caption (before or after the table), in the
    ///     attributes of an image and of a diagram, and in the attributes of a code fence.
    /// </summary>
    [Fact]
    public void MarkdownParser_CrossReference_Labels_AreCapturedFromCaptionsAttributesAndFences()
    {
        // Act
        var document = Parse(
            "Table: Before {#tbl:one}\n\n| a |\n|---|\n| 1 |\n\n"
            + "| b |\n|---|\n| 2 |\n\nTable: After {#tbl:two}\n\n"
            + "![Cap](a.png){#fig:img width=50%}\n\n"
            + "```mermaid {#fig:diagram caption=\"Flow\"}\ngraph TD; A-->B\n```\n\n"
            + "```csharp {#lst:code caption=\"Code\"}\nvar x = 1;\n```\n\n"
            + "```csharp {caption=\"None\"}\nvar y = 2;\n```\n\n"
            + "# Heading {#sec:head}\n").Document;

        // Assert
        var tables = document.Blocks.OfType<TableBlock>().ToList();
        Assert.Equal(["tbl:one", "tbl:two"], tables.Select(table => table.Label));
        Assert.Equal(["Before", "After"], tables.Select(table => InlineText.ToPlainText(table.Caption!)));
        Assert.Equal(["fig:img", "fig:diagram"], document.Blocks.OfType<FigureBlock>().Select(figure => figure.Label));
        var codes = document.Blocks.OfType<CodeBlock>().ToList();
        Assert.Equal("lst:code", codes[0].Options!.Label);
        Assert.Equal("Code", codes[0].Options!.Caption);
        Assert.Null(codes[1].Options!.Label);
        Assert.Equal("sec:head", document.Blocks.OfType<Heading>().Single().Anchor);
    }

    /// <summary>
    ///     Proves that a model that was built by hand copies its references (the model is immutable) and compares by value.
    /// </summary>
    [Fact]
    public void CrossReference_Items_AreCopiedAndCompareByValue()
    {
        // Arrange
        var items = new List<ReferenceItem> { new(LabelKind.Figure, "a", false, false, null, false) };

        // Act
        var reference = new CrossReference(items, "@fig:a");
        items.Add(new ReferenceItem(LabelKind.Table, "b", false, false, null, false));

        // Assert
        Assert.Single(reference.Items);
        Assert.Equal("@fig:a", reference.PlainText);
        Assert.Equal(new ReferenceItem(LabelKind.Figure, "a", false, false, null, false), reference.Items[0]);
    }
}
