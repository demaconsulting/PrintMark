namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The default theme: the appearance PrintMark uses when nothing else is configured.
/// </summary>
/// <remarks>
///     <para>
///         The default is a plain, readable document: Liberation Sans for text and headings, Liberation Mono for
///         code (the faces PrintMark bundles, so the output never depends on installed fonts), one-inch margins,
///         a footer reading "Page N of M", and the document title as running header. Text colors keep a contrast of
///         at least 4.5 to 1 against white paper, so the output stays readable for low-vision readers.
///     </para>
///     <para>
///         Everything is a pure function of the page size, so the result is the same on every machine and run.
///     </para>
/// </remarks>
internal static class BuiltInTheme
{
    /// <summary>
    ///     The name of the bundled sans-serif family used for text and headings.
    /// </summary>
    public const string SansFamily = "Liberation Sans";

    /// <summary>
    ///     The name of the bundled serif family, available to themes that prefer it.
    /// </summary>
    public const string SerifFamily = "Liberation Serif";

    /// <summary>
    ///     The name of the bundled fixed-pitch family used for code.
    /// </summary>
    public const string MonoFamily = "Liberation Mono";

    /// <summary>
    ///     Page margin on every side in points (one inch).
    /// </summary>
    private const double Margin = 72;

    /// <summary>
    ///     Distance of the running header and footer from the page edge in points (half an inch).
    /// </summary>
    private const double FurnitureDistance = 36;

    /// <summary>
    ///     Creates the default theme for a paper size.
    /// </summary>
    /// <param name="pageSize">The paper size to lay out for.</param>
    /// <returns>The complete default theme for <paramref name="pageSize"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="pageSize"/> is not a defined value.</exception>
    public static Theme Create(PageSize pageSize)
    {
        // Page dimensions in points: US Letter is 8.5 x 11 in; A4 is 210 x 297 mm
        var (width, height) = pageSize switch
        {
            PageSize.Letter => (612.0, 792.0),
            PageSize.A4 => (595.28, 841.89),
            _ => throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Unknown page size.")
        };

        // Colors: near-black text on white, a link blue, and quiet grays for decoration; all text colors clear 4.5:1
        var ink = Rgb.FromHex("#1F2328");
        var muted = Rgb.FromHex("#3F4752");
        var running = Rgb.FromHex("#4B5563");

        var body = new TextStyle(SansFamily, 11, FontWeight.Regular, false, ink, 1.45);

        // Heading sizes fall from 26 to 11 points; all are bold, with more space above than below so a heading
        // visibly belongs to the text that follows it
        BlockStyle[] headings =
        [
            HeadingStyle(ink, 26, 24, 10),
            HeadingStyle(ink, 21, 20, 8),
            HeadingStyle(ink, 17, 16, 6),
            HeadingStyle(ink, 14, 14, 6),
            HeadingStyle(ink, 12, 12, 4),
            HeadingStyle(ink, 11, 12, 4)
        ];

        return new Theme(
            Page: new PageSetup(width, height, new Insets(Margin, Margin, Margin, Margin)),
            Body: new BlockStyle(body, 0, 8, TextAlignment.Left),
            Headings: headings,
            Code: new CodeStyle(new TextStyle(MonoFamily, 10, FontWeight.Regular, false, ink, 1.35), Rgb.FromHex("#F3F4F6"), 6, 0, 10),
            InlineCode: new InlineCodeStyle(MonoFamily, 0.9, null),
            Link: new LinkStyle(Rgb.FromHex("#0B57D0"), true),
            Quote: new QuoteStyle(muted, Rgb.FromHex("#9CA3AF"), 3, 18, 0, 8),
            List: new ListStyle(20, ["\u2022", "\u25E6", "\u25AA"], 2, 8, 0, 8),
            Rule: new RuleStyle(Rgb.FromHex("#C9CED6"), 0.75, 10, 14),
            Furniture: new PageFurniture(
                new RunningText("{title}", TextAlignment.Left),
                new RunningText("Page {page} of {pages}", TextAlignment.Center),
                new TextStyle(SansFamily, 9, FontWeight.Regular, false, running, 1.2),
                FurnitureDistance,
                FurnitureDistance),
            NumberHeadings: false);
    }

    /// <summary>
    ///     Builds one bold, left-aligned heading style.
    /// </summary>
    /// <param name="color">Heading text color.</param>
    /// <param name="size">Font size in points.</param>
    /// <param name="before">Space above the heading in points.</param>
    /// <param name="after">Space below the heading in points.</param>
    /// <returns>The heading style.</returns>
    private static BlockStyle HeadingStyle(Rgb color, double size, double before, double after) =>
        new(new TextStyle(SansFamily, size, FontWeight.Bold, false, color, 1.25), before, after, TextAlignment.Left);
}
