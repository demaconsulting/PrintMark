namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     How the Markdown constructs that go beyond the basic blocks look: grouped so that a theme gains one property for
///     them instead of one for each construct.
/// </summary>
/// <remarks>
///     The value is immutable and compares by value, so two themes with the same Markdown styles are equal.
/// </remarks>
/// <param name="Definitions">How definition lists look.</param>
internal sealed record MarkdownStyle(DefinitionStyle Definitions)
{
    /// <summary>
    ///     Gets the defaults: the default look of every construct.
    /// </summary>
    public static MarkdownStyle Default { get; } = new(DefinitionStyle.Default);

    /// <summary>
    ///     Gets how footnotes look: their numbers in the text, the notes at the bottom of the page, and the rule above them.
    /// </summary>
    public FootnoteStyle Footnotes { get; init; } = FootnoteStyle.Default;

    /// <summary>
    ///     Gets how numbered cross-references (<c>@fig:boot</c>) are written: the prefixes, the separators, and the look.
    /// </summary>
    public CrossReferenceStyle CrossReferences { get; init; } = CrossReferenceStyle.Default;
}

/// <summary>
///     How a definition list looks (<c>styles.definitions</c>): the term set above its definitions, which are indented.
/// </summary>
/// <param name="Term">
///     The text style of the terms, or <see langword="null"/> for the body text in bold (see
///     <see cref="Theme.GetDefinitionTerm"/>).
/// </param>
/// <param name="Indent">How far the definitions are indented from the left edge of the list, in points.</param>
/// <param name="TermGap">The space in points between a term and its definition, and between two definitions of one term.</param>
/// <param name="ItemSpacing">The space in points between one term with its definitions and the next term.</param>
/// <param name="SpaceBefore">The space in points above an outermost definition list.</param>
/// <param name="SpaceAfter">The space in points below an outermost definition list.</param>
internal sealed record DefinitionStyle(
    TextStyle? Term,
    double Indent,
    double TermGap,
    double ItemSpacing,
    double SpaceBefore,
    double SpaceAfter)
{
    /// <summary>
    ///     Gets the defaults: bold terms, definitions indented 24 points, and the spacing of a paragraph around the list.
    /// </summary>
    public static DefinitionStyle Default { get; } = new(null, 24, 2, 8, 0, 8);
}

/// <summary>
///     Whether the numbers of the footnotes run through the whole document or start again in every part.
/// </summary>
internal enum FootnoteNumbering
{
    /// <summary>One run of numbers for the whole document.</summary>
    Document,

    /// <summary>The numbers start again at 1 in every part of the document.</summary>
    Part
}

/// <summary>
///     How a footnote looks (the <c>footnotes</c> section of a theme): the number in the text, the note at the bottom of
///     the page, the rule above the notes of a page, and how much of a page the notes may take.
/// </summary>
/// <param name="Numbering">Whether the numbers run through the document or restart in every part.</param>
/// <param name="Reference">How the number in the text looks.</param>
/// <param name="Text">
///     The text style of the notes, or <see langword="null"/> for the body text at <see cref="DefaultTextScale"/> of its size
///     (see <see cref="Theme.GetFootnoteText"/>).
/// </param>
/// <param name="Indent">How far the notes are indented from the left edge of the content, in points.</param>
/// <param name="Label">How the number in front of a note looks.</param>
/// <param name="Rule">How the rule between the text and the notes of a page looks.</param>
/// <param name="Gap">The space in points between two notes, and between two paragraphs of one note.</param>
/// <param name="MaxHeight">The most that the notes of a page may take, as a fraction of the height of the content area.</param>
internal sealed record FootnoteStyle(
    FootnoteNumbering Numbering,
    FootnoteReferenceStyle Reference,
    TextStyle? Text,
    double Indent,
    FootnoteLabelStyle Label,
    FootnoteRuleStyle Rule,
    double Gap,
    double MaxHeight)
{
    /// <summary>
    ///     The size of the text of a note as a multiple of the size of the body text when the theme gives no text style.
    /// </summary>
    public const double DefaultTextScale = 0.85;

    /// <summary>
    ///     The most of a page that notes may take when the theme says nothing: two fifths.
    /// </summary>
    public const double DefaultMaxHeight = 0.4;

    /// <summary>
    ///     Gets the defaults: one run of numbers, raised numbers in the link color, notes at 85 percent of the body size
    ///     under a short thin rule, and at most two fifths of a page for notes.
    /// </summary>
    public static FootnoteStyle Default { get; } = new(
        FootnoteNumbering.Document,
        FootnoteReferenceStyle.Default,
        null,
        0,
        FootnoteLabelStyle.Default,
        FootnoteRuleStyle.Default,
        2,
        DefaultMaxHeight);
}

/// <summary>
///     How the number of a footnote looks in the running text (<c>footnotes.reference</c>).
/// </summary>
/// <param name="Scale">The size of the number as a multiple of the size of the text around it.</param>
/// <param name="Rise">How far the number is raised, as a multiple of the size of the text around it.</param>
/// <param name="Color">The color of the number, or <see langword="null"/> for the color of links.</param>
/// <param name="Bold">Whether the number is bold.</param>
/// <param name="Link">Whether the number is a link to its note.</param>
internal sealed record FootnoteReferenceStyle(double Scale, double Rise, Rgb? Color, bool Bold, bool Link)
{
    /// <summary>
    ///     Gets the defaults: a superscript of 70 percent size raised by 35 percent, in the link color, as a link.
    /// </summary>
    public static FootnoteReferenceStyle Default { get; } = new(Typography.DefaultScriptScale, Typography.DefaultSuperscriptRise, null, false, true);
}

/// <summary>
///     How the number in front of a note looks (<c>footnotes.label</c>).
/// </summary>
/// <param name="Format">The text of the label with <c>{n}</c> for the number (<c>{n}</c>, <c>{n}.</c>, <c>[{n}]</c>).</param>
/// <param name="Scale">The size of the label as a multiple of the size of the note text.</param>
/// <param name="Rise">How far the label is raised, as a multiple of the size of the note text.</param>
/// <param name="Gap">The space in points between the label and the text of the note.</param>
internal sealed record FootnoteLabelStyle(string Format, double Scale, double Rise, double Gap)
{
    /// <summary>
    ///     Gets the defaults: the number alone, raised like the number in the text, with a gap of two points.
    /// </summary>
    public static FootnoteLabelStyle Default { get; } = new("{n}", Typography.DefaultScriptScale, Typography.DefaultSuperscriptRise, 2);
}

/// <summary>
///     How the rule above the notes of a page looks (<c>footnotes.rule</c>).
/// </summary>
/// <param name="Color">The color of the rule.</param>
/// <param name="Width">The thickness of the rule in points; 0 draws no rule.</param>
/// <param name="Length">The length of the rule; a percentage is of the width of the content.</param>
/// <param name="SpaceBefore">The space in points between the text and the rule.</param>
/// <param name="SpaceAfter">The space in points between the rule and the first note.</param>
internal sealed record FootnoteRuleStyle(Rgb Color, double Width, Length Length, double SpaceBefore, double SpaceAfter)
{
    /// <summary>
    ///     Gets the defaults: a gray rule of half a point over a third of the width, with six points above and four below.
    /// </summary>
    public static FootnoteRuleStyle Default { get; } = new(Rgb.FromHex("#9CA3AF"), 0.5, new Length(33, LengthUnit.Percent), 6, 4);
}

/// <summary>
///     The words that stand before the number of a cross-reference to one kind of target.
/// </summary>
/// <param name="Singular">The prefix of one reference (<c>Figure</c>).</param>
/// <param name="Plural">The prefix of several references of one kind written together (<c>Figures</c>).</param>
internal sealed record ReferencePrefix(string Singular, string Plural);

/// <summary>
///     How numbered cross-references are written (the <c>cross-references</c> section of a theme).
/// </summary>
/// <param name="Figure">The prefix of a figure.</param>
/// <param name="Table">The prefix of a table.</param>
/// <param name="Section">The prefix of a section.</param>
/// <param name="Equation">The prefix of an equation.</param>
/// <param name="Listing">The prefix of a code listing.</param>
/// <param name="Appendix">The prefix of an appendix (a level-1 heading of the appendices).</param>
/// <param name="Link">Whether the reference is a link to its target.</param>
/// <param name="Ranges">Whether three or more consecutive numbers of a group are written as a range (<c>1-3</c>).</param>
/// <param name="Delimiter">The text between two references of a group (<c>, </c>).</param>
/// <param name="RangeDelimiter">The text between the ends of a range.</param>
/// <param name="Page">The template of a reference that asks for the page, with <c>{reference}</c> and <c>{page}</c>.</param>
/// <param name="Color">The color of the reference, or <see langword="null"/> for the color of links.</param>
/// <param name="Underline">Whether the reference is underlined, or <see langword="null"/> for what links do.</param>
internal sealed record CrossReferenceStyle(
    ReferencePrefix Figure,
    ReferencePrefix Table,
    ReferencePrefix Section,
    ReferencePrefix Equation,
    ReferencePrefix Listing,
    ReferencePrefix Appendix,
    bool Link,
    bool Ranges,
    string Delimiter,
    string RangeDelimiter,
    string Page,
    Rgb? Color,
    bool? Underline)
{
    /// <summary>
    ///     Gets the defaults: English prefixes, linked references in the style of links, ranges collapsed, and
    ///     "Figure 3 on page 7" for a reference that asks for the page.
    /// </summary>
    public static CrossReferenceStyle Default { get; } = new(
        new ReferencePrefix("Figure", "Figures"),
        new ReferencePrefix("Table", "Tables"),
        new ReferencePrefix("Section", "Sections"),
        new ReferencePrefix("Equation", "Equations"),
        new ReferencePrefix("Listing", "Listings"),
        new ReferencePrefix("Appendix", "Appendices"),
        true,
        true,
        ", ",
        "\u2013",
        "{reference} on page {page}",
        null,
        null);

    /// <summary>
    ///     Gets the prefix words of a kind of target.
    /// </summary>
    /// <param name="kind">The kind of the label.</param>
    /// <param name="appendix">Whether the target is an appendix, which has the prefix of appendices instead of the one of sections.</param>
    /// <returns>The prefix.</returns>
    public ReferencePrefix PrefixOf(LabelKind kind, bool appendix = false) => kind switch
    {
        LabelKind.Figure => Figure,
        LabelKind.Table => Table,
        LabelKind.Equation => Equation,
        LabelKind.Listing => Listing,
        _ => appendix ? Appendix : Section
    };
}
