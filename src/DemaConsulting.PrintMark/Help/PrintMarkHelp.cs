using System.Globalization;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Composition;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Help;

/// <summary>
///     The help cards of the PrintMark library: Markdown cards, embedded in this assembly, that teach a person or an AI
///     tool how to write a project file, the Markdown of a document, a theme, signatory blocks, revision histories,
///     attachments, and PDF/A output, how to read every diagnostic code, and which limits apply.
/// </summary>
/// <remarks>
///     <para>
///         The cards say nothing about a command line, so any host can serve them: a command-line tool, an editor, or an
///         AI agent. A host takes <see cref="Source"/> and composes it with the cards of its own, or takes
///         <see cref="Catalog"/> when it has nothing to add. <see cref="Configure"/> applies what the cards need of a
///         catalog (the closed tag vocabulary of <see cref="HelpTags"/>) to a builder that the host owns.
///     </para>
///     <para>
///         The numbers that the cards state (the YAML limits, the nesting depth, the pixel limits, and so on) are read
///         from the constants of the code through the tokens of the source, so a card cannot state a limit that the code
///         no longer has. Cards link to each other by local id, so a host may mount <see cref="Source"/> below a root of
///         its own without editing a card.
///     </para>
/// </remarks>
/// <example>
///     Print one card, and list the cards that a view without the cards about hosting would offer.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.PrintMark.Help;
///
/// var catalog = PrintMarkHelp.Catalog;
/// Console.WriteLine(catalog.Render(catalog.Find("project")!));
///
/// // Cards about authoring Markdown only, without the cards that a host controls
/// var markdown = catalog.Filter(includeTags: [HelpTags.Markdown], excludeTags: [HelpTags.Hosting]);
/// foreach (var card in markdown.Cards)
/// {
///     Console.WriteLine(card.Id);
/// }
/// </code>
/// </example>
public static class PrintMarkHelp
{
    /// <summary>
    ///     The name of the help source of the library: the text before the colon in a link from another source, such as
    ///     <c>[[printmark-library:project|the project card]]</c>.
    /// </summary>
    public const string SourceName = "printmark-library";

    /// <summary>
    ///     Gets the ids of the root cards, in the order in which a host lists them. A host that adds this source to a
    ///     catalog may require exactly these roots (with its own roots) through <c>ExpectedRoots</c>.
    /// </summary>
    public static IReadOnlyList<string> RootIds { get; } = Array.AsReadOnly(
    [
        "project",
        "metadata",
        "markdown",
        "navigation",
        "theme",
        "signatures",
        "revisions",
        "attachments",
        "pdfa",
        "errors",
        "limits",
        "files"
    ]);

    /// <summary>
    ///     Gets the values of the <c>{{token}}</c> names that the cards use, read from the constants of the code; the
    ///     values use the invariant culture and no thousands separators. Declared before <see cref="Source"/>, which
    ///     reads it.
    /// </summary>
    internal static IReadOnlyDictionary<string, string> Tokens { get; } = new Dictionary<string, string>
    {
        ["yamlMaxChars"] = Format(YamlReader.MaxTextLength),
        ["yamlMaxDepth"] = Format(YamlReader.MaxDepth),
        ["yamlMaxNodes"] = Format(YamlReader.MaxNodes),
        ["maxExtendsDepth"] = Format(ThemeLayers.MaxExtendsDepth),
        ["nestingDepth"] = Format(MarkdownParser.MaxNestingDepth),
        ["codeMinSize"] = Format(BlockLayouter.SmallestShrunkSize),
        ["maxRasterPixels"] = Format(ImageLibrary.MaxDecodedPixels),
        ["maxVectorPixels"] = Format(ImageLibrary.MaxVectorPixels),
        ["maxRoman"] = Format(PageNumbering.MaximumRoman),
        ["maxSignatoryRows"] = Format(ThemeBinder.MaxSignatoryRows),
        ["maxTocPasses"] = Format(LayoutOptions.Default.MaxTocPasses)
    };

    /// <summary>
    ///     Gets the help source of the library: the embedded cards with the values of their tokens. Creating the source
    ///     reads nothing; the cards are read when a catalog is built.
    /// </summary>
    public static HelpSource Source { get; } =
        HelpSource.FromAssembly(typeof(PrintMarkHelp).Assembly).WithTokens(Tokens);

    /// <summary>
    ///     Gets the catalog of the cards of the library alone, built on first use (the tag vocabulary and the expected
    ///     roots of the library applied). It is immutable and safe to use from several threads. A host that has cards of
    ///     its own builds its own catalog with <see cref="Configure"/> instead.
    /// </summary>
    public static HelpCatalog Catalog => LazyCatalog.Value;

    /// <summary>
    ///     The lazily built catalog; declared after <see cref="Source"/> and <see cref="RootIds"/>, which it reads.
    /// </summary>
    private static readonly Lazy<HelpCatalog> LazyCatalog = new(
        () => HelpCatalog.Create(builder => Configure(builder).ExpectedRoots(RootIds)),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    ///     Adds the source of the library to a catalog builder and closes the tag vocabulary of the catalog to the tags of
    ///     <see cref="HelpTags"/>, where every card needs at least one of the scope tags.
    /// </summary>
    /// <param name="builder">The builder of the host. Must not be <see langword="null"/>.</param>
    /// <returns>The same builder, so that the host can add its own sources and settings.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    ///     A host that adds cards of its own and uses the vocabulary gives them tags of <see cref="HelpTags.All"/>. A host
    ///     that needs more tags builds its catalog without this method and adds <see cref="Source"/> itself.
    /// </remarks>
    public static HelpCatalogBuilder Configure(HelpCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddSource(Source).TagVocabulary(HelpTags.All, HelpTags.ScopeTags);
    }

    /// <summary>
    ///     Formats a number with the invariant culture and no thousands separator.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The text of the number.</returns>
    private static string Format(IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);
}
