namespace DemaConsulting.PrintMark.Help;

/// <summary>
///     The closed vocabulary of the tags of the PrintMark help cards: the area tags say which of the three authored
///     formats a card is about, and the scope tags say what kind of information the card gives.
/// </summary>
/// <remarks>
///     <para>
///         Every card of the library carries at least one scope tag, and every card of a tree carries the area tag of its
///         tree, so a host can offer a view of the cards that fits its purpose: a tool that writes themes keeps the cards
///         tagged <see cref="Theme"/>, and a tool that never runs a command leaves out the cards tagged
///         <see cref="Hosting"/>. A host that adds cards of its own either uses these tags or extends the vocabulary
///         (<see cref="All"/> is a plain list, so the host can add its own tags to a copy of it).
///     </para>
///     <para>
///         The values are lower-case words that HelpCards accepts as tags (letters, digits, and single hyphens). A host
///         writes them in the front matter of its own cards (<c>tags:</c> followed by a list), and uses them to
///         <c>Filter</c> a <c>HelpCatalog</c>; <see cref="PrintMarkHelp.Configure"/> closes the vocabulary of a catalog to
///         this list.
///     </para>
/// </remarks>
/// <example>
///     List the cards of a view chosen by tags, with the tags that each card carries.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.PrintMark.Help;
///
/// var designs = PrintMarkHelp.Catalog.Filter(includeTags: [HelpTags.Theme, HelpTags.Design], excludeTags: []);
/// foreach (var card in designs.Cards)
/// {
///     Console.WriteLine($"{card.Id}: {string.Join(", ", card.Tags)}");
/// }
/// </code>
/// </example>
public static class HelpTags
{
    /// <summary>
    ///     The area tag of the cards about the Markdown of a document: what is supported, what is not, and how the
    ///     supported constructs are written.
    /// </summary>
    public const string Markdown = "markdown";

    /// <summary>
    ///     The area tag of the cards about the project file: its keys, parts, metadata, and options.
    /// </summary>
    public const string Project = "project";

    /// <summary>
    ///     The area tag of the cards about themes: page templates, styles, fonts, and everything else that decides how a
    ///     document looks.
    /// </summary>
    public const string Theme = "theme";

    /// <summary>
    ///     The scope tag of the cards that say what to write in a file: the keys, the syntax, and the defaults.
    /// </summary>
    public const string Authoring = "authoring";

    /// <summary>
    ///     The scope tag of the cards that say how the document looks, which is decided by a theme.
    /// </summary>
    public const string Design = "design";

    /// <summary>
    ///     The scope tag of the cards that say what the compiler reports: the diagnostic codes and strict mode.
    /// </summary>
    public const string Diagnostics = "diagnostics";

    /// <summary>
    ///     The scope tag of the cards that state a hard limit, such as the largest YAML file or the deepest nesting.
    /// </summary>
    public const string Limits = "limits";

    /// <summary>
    ///     The scope tag of the cards that say what the host of the library controls (the options of the compiler,
    ///     strict mode, and the output), as opposed to what an author writes in a file.
    /// </summary>
    public const string Hosting = "hosting";

    /// <summary>
    ///     The scope tag of the cards about which files are read and written and how links are treated.
    /// </summary>
    public const string FileAccess = "file-access";

    /// <summary>
    ///     Gets the area tags: <see cref="Markdown"/>, <see cref="Project"/>, and <see cref="Theme"/>.
    /// </summary>
    public static IReadOnlyList<string> AreaTags { get; } = Array.AsReadOnly([Markdown, Project, Theme]);

    /// <summary>
    ///     Gets the scope tags: <see cref="Authoring"/>, <see cref="Design"/>, <see cref="Diagnostics"/>,
    ///     <see cref="Limits"/>, <see cref="Hosting"/>, and <see cref="FileAccess"/>. Every card of the library has at
    ///     least one of them.
    /// </summary>
    public static IReadOnlyList<string> ScopeTags { get; } =
        Array.AsReadOnly([Authoring, Design, Diagnostics, Limits, Hosting, FileAccess]);

    /// <summary>
    ///     Gets every tag of the vocabulary: the area tags followed by the scope tags.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly([.. AreaTags, .. ScopeTags]);
}
