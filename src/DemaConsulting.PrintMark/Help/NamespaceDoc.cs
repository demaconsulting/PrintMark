namespace DemaConsulting.PrintMark.Help;

/// <summary>
///     The help cards of the PrintMark library: Markdown cards, embedded in the assembly, that teach a person or an AI
///     tool how to write a project file, the Markdown of a document, a theme, signatory blocks, revision histories,
///     attachments, and PDF/A output, how to read every diagnostic code, and which limits and file-access rules apply.
/// </summary>
/// <remarks>
///     <para>
///         Start at <c>PrintMarkHelp</c>. Its <c>Source</c> is the <c>HelpSource</c> of the cards: a host adds it to its own
///         <c>HelpCatalog</c> next to the cards of its own (a command-line tool, an editor, or an AI agent), and its
///         <c>Catalog</c> is a ready catalog of the library cards alone. <c>Configure</c> applies the closed tag
///         vocabulary of <c>HelpTags</c> to a builder that the host owns, so that a host can show only the cards about the
///         Markdown, the project, or the theme, or leave out the cards about what the host controls.
///     </para>
///     <para>
///         The cards never contain command-line text, so every kind of host can serve them. The numbers they state are read
///         from the constants of the library, and the complete examples in the cards are compiled by the tests of the
///         library, so what the cards show is what the compiler accepts. This namespace documentation is read by ApiMark
///         when it generates the API reference; there is one <c>NamespaceDoc</c> class per public namespace.
///     </para>
/// </remarks>
/// <example>
///     Read one card and compose the cards of the library with the cards of a host.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.HelpCards.Loading;
/// using DemaConsulting.PrintMark.Help;
///
/// // The cards of the library alone
/// Console.WriteLine(PrintMarkHelp.Catalog.Render(PrintMarkHelp.Catalog.Find("errors/codes")!));
///
/// // The cards of the library next to the cards of a host, with the library vocabulary of tags
/// HelpSource hostSource = HelpSource.FromAssembly(typeof(Program).Assembly).Imports(PrintMarkHelp.Source);
/// var catalog = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(hostSource));
/// Console.WriteLine(catalog.Cards.Count);
/// </code>
/// </example>
internal static class NamespaceDoc
{
}
