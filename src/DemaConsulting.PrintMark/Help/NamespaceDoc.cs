namespace DemaConsulting.PrintMark.Help;

/// <summary>
///     The help cards of the PrintMark library: Markdown cards, embedded in the assembly, that teach a person or an AI
///     tool how to write a project file, the Markdown of a document, a theme, signatory blocks, revision histories,
///     attachments, and PDF/A output, how to read every diagnostic code, and which limits and file-access rules apply.
/// </summary>
/// <remarks>
///     <para>
///         The help cards are how a downstream program, a person, or an AI tool learns what this API reference leaves out.
///         They are the authoritative reference for the theme keys, the Markdown extensions, the project schema, the
///         metadata keys, and every PM diagnostic code, and a host of the library serves them in code with
///         <c>PrintMarkHelp</c>: <c>PrintMarkHelp.Source</c> to merge them into its own help catalog,
///         <c>PrintMarkHelp.Catalog</c> for a ready catalog, and <c>PrintMarkHelp.Configure(builder)</c> to add them to a
///         catalog builder. The <c>printmark</c> command-line tool exposes the same cards as <c>printmark help</c>. The
///         cards hold no command-line text, so a command-line tool, an editor, an agent host, or a web service can serve
///         them unchanged. The numbers they state (the limits, the nesting depth, the pixel limits) are read from the
///         constants of the library, and the complete examples in the cards are compiled by the tests of the library, so
///         what a card shows is what the compiler accepts.
///     </para>
///     <para>
///         How a host gets the cards. There are three members to know. <c>PrintMarkHelp.Source</c> is the cards as a
///         <c>HelpSource</c> named <c>printmark-library</c> (<c>PrintMarkHelp.SourceName</c>), with the values of their
///         tokens applied; creating it reads nothing, and the cards are read when a catalog is built. Use it when the host
///         has cards of its own: add it to the catalog of the host. <c>PrintMarkHelp.Catalog</c> is a ready, shared,
///         immutable <c>HelpCatalog</c> of the library cards alone, built on first use, with the expected roots checked
///         (<c>PrintMarkHelp.RootIds</c>, the twelve root cards in the order a host lists them). Use it when the host has
///         nothing to add. <c>PrintMarkHelp.Configure(builder)</c> adds the source to a catalog builder that the host
///         owns and closes the tag vocabulary of the catalog to <c>HelpTags</c>, so that views by tag work; it returns the
///         same builder, so the host goes on adding its own sources and settings. A host that needs tags of its own
///         builds the catalog without <c>Configure</c> and adds <c>PrintMarkHelp.Source</c> itself.
///     </para>
///     <para>
///         Reading cards in code. A <c>HelpCatalog</c> lists its cards (<c>Roots</c>, <c>Cards</c>), finds one by id
///         (<c>Find("project")</c>, <c>Find("errors/codes")</c>, which returns <c>null</c> for an unknown id), searches by
///         words (<c>Search(words, new HelpSearchOptions { MaxResults = 5 })</c>, whose results carry the <c>Id</c>,
///         <c>Title</c>, <c>Summary</c>, and <c>Score</c> of a card), and renders a card (<c>Render(card)</c> as text, or
///         with a <c>HelpRenderOptions</c> as Markdown or JSON). <c>Filter(includeTags, excludeTags)</c> returns a view
///         of the catalog with only the cards that a tool needs: for example the cards about authoring Markdown without the
///         cards about what the host controls. A card of a view never links to a card that the view hides.
///     </para>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.PrintMark.Help;
///
/// HelpCatalog catalog = PrintMarkHelp.Catalog;
///
/// // List the root cards, in the order of PrintMarkHelp.RootIds
/// foreach (HelpCard root in catalog.Roots)
/// {
///     Console.WriteLine($"{root.Id}: {root.Summary}");
/// }
///
/// // Find a card by its id (a nested id such as errors/codes works too) and render it as text
/// HelpCard? codes = catalog.Find("errors/codes");
/// if (codes is not null)
/// {
///     Console.WriteLine(catalog.Render(codes));
/// }
///
/// // Search the cards by words and print the best matches
/// foreach (HelpSearchResult hit in catalog.Search("signature block", new HelpSearchOptions { MaxResults = 5 }))
/// {
///     Console.WriteLine($"{hit.Id} (score {hit.Score}): {hit.Summary}");
/// }
/// </code>
///     <para>
///         Merging the cards into the catalog of a host. A host source that imports <c>PrintMarkHelp.Source</c> can link
///         to the library cards (<c>[[project]]</c>, or <c>[[printmark-library:project]]</c> from a source that does not
///         import it) and extend a library card with an overlay card whose front matter says <c>extends: project</c>,
///         which adds examples and text to the card without copying it. The cards of the host need the front matter
///         that HelpCards asks for (a title, a summary, and tags). With <c>Configure</c> the tags of every card are
///         checked against the vocabulary of <c>HelpTags</c>, so each host card needs at least one of the scope tags
///         (<c>HelpTags.ScopeTags</c>); the library roots then come first in the root list, followed by the roots of the
///         host. A problem in a host card (a broken link, an unknown tag) fails the creation of the catalog with a
///         <c>HelpCatalogException</c> that names the file and the line.
///     </para>
///     <para>
///         Where the cards of the host live. A host that keeps its cards as Markdown files in the <c>Help</c> folder of its
///         own project loads them with <c>HelpSource.FromAssembly</c>, and two conditions must hold or it gets an empty or
///         invalid source instead of a merged catalog. First, the host project must reference the
///         <c>DemaConsulting.HelpCards</c> package directly (its own <c>PackageReference</c>): the MSBuild targets of that
///         package embed the <c>Help</c> folder of a project that has the direct reference, and the reference that the
///         host reaches transitively through <c>DemaConsulting.PrintMark</c> embeds nothing, so the host assembly would hold
///         no cards. Second, the source needs a name: the <c>Help</c> folder must contain a <c>_source.md</c> file with a
///         <c>name:</c> line (<c>name: my-host</c>), or the source must be named in code with <c>WithName</c>; a source
///         without a name makes the creation of the catalog fail. A host that has no folder of files (cards held in memory,
///         or generated) uses <c>HelpSource.FromFiles</c> instead, as in the second example below, which needs no package
///         reference of the host to embed anything.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.Reflection;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.HelpCards.Loading;
/// using DemaConsulting.PrintMark.Help;
///
/// // The cards of the host project (its Help folder, embedded because the host references DemaConsulting.HelpCards
/// // itself). The name is given in code here; the Help folder may instead hold a _source.md file with "name: my-host".
/// HelpSource mine = HelpSource.FromAssembly(Assembly.GetExecutingAssembly()).WithName("my-host").Imports(PrintMarkHelp.Source);
/// HelpCatalog catalog = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(mine));
/// Console.WriteLine($"{catalog.Cards.Count} cards");
/// </code>
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using System.Linq;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.HelpCards.Loading;
/// using DemaConsulting.PrintMark.Help;
///
/// // One card of the host, which links to the library cards, held in memory: _source.md names the source, and no
/// // embedded resource is needed. A host with its cards as files uses HelpSource.FromAssembly (previous example).
/// HelpSource hostSource = HelpSource.FromFiles(
///     new Dictionary&lt;string, string&gt;
///     {
///         ["_source.md"] = "---\nname: my-host\nschema: 2\n---\n",
///         ["publishing.md"] = "---\ntitle: Publishing\nsummary: How this host publishes documents.\n"
///             + "tags:\n  - hosting\n---\nThe host compiles a project, see [[project]] and [[errors/codes]].\n"
///     },
///     "my-host").Imports(PrintMarkHelp.Source);
///
/// // The cards of the library next to the cards of the host, with the tag vocabulary of the library
/// HelpCatalog catalog = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(hostSource));
/// Console.WriteLine($"{catalog.Cards.Count} cards, roots: {string.Join(", ", catalog.Roots.Select(root => root.Id))}");
///
/// HelpCard? publishing = catalog.Find("publishing");
/// if (publishing is not null)
/// {
///     Console.WriteLine(catalog.Render(publishing));
/// }
/// </code>
///     <para>
///         Views and formats. The tags of <c>HelpTags</c> say which of the three authored formats a card is about
///         (<c>Markdown</c>, <c>Project</c>, <c>Theme</c>) and what kind of information it gives (<c>Authoring</c>,
///         <c>Design</c>, <c>Diagnostics</c>, <c>Limits</c>, <c>Hosting</c>, <c>FileAccess</c>). A host that serves an editor
///         for Markdown can offer only the cards tagged <c>Markdown</c> and leave out those tagged <c>Hosting</c>. An agent
///         host often wants Markdown or JSON instead of plain text, which a <c>HelpRenderOptions</c> selects.
///     </para>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.HelpCards.Catalog;
/// using DemaConsulting.HelpCards.Presentation;
/// using DemaConsulting.PrintMark.Help;
///
/// // Only the cards about the Markdown of a document, without the cards about what a host controls
/// HelpCatalog markdown = PrintMarkHelp.Catalog.Filter(includeTags: [HelpTags.Markdown], excludeTags: [HelpTags.Hosting]);
/// foreach (HelpCard card in markdown.Cards)
/// {
///     Console.WriteLine(card.Id);
/// }
///
/// // One card as Markdown for a model, and as JSON for a program
/// HelpCard? tables = markdown.Find("markdown/tables");
/// if (tables is not null)
/// {
///     Console.WriteLine(markdown.Render(tables, new HelpRenderOptions { Format = HelpFormat.Markdown }));
///     Console.WriteLine(markdown.Render(tables, new HelpRenderOptions { Format = HelpFormat.Json }));
/// }
/// </code>
///     <para>
///         What the cards cover. The API reference describes the code a host calls and deliberately does not repeat the
///         cards. The theme keys and styles are in the card <c>theme</c> and its children (<c>theme/page-templates</c>,
///         <c>theme/header-footer</c>, <c>theme/layers</c>, <c>theme/backgrounds</c>, <c>theme/typography</c>,
///         <c>theme/fonts</c>,
///         <c>theme/headings</c>, <c>theme/inline</c>, <c>theme/blocks</c>, <c>theme/code</c>, <c>theme/figures</c>,
///         <c>theme/tables</c>, <c>theme/toc</c>, <c>theme/signatories</c>, <c>theme/signatories-details</c>); every key
///         that a theme accepts is shown at its
///         place by an example theme of a card and explained there. The Markdown extensions and what is rendered or
///         replaced are in <c>markdown</c>
///         (<c>markdown/spans</c>, <c>markdown/code</c>, <c>markdown/figures</c>, <c>markdown/links</c>,
///         <c>markdown/tables</c>) and <c>navigation</c> (contents, lists of figures and tables, bookmarks, heading
///         numbers, page numbers). The project schema is in <c>project</c> (<c>project/schema</c>, <c>project/parts</c>,
///         <c>project/pandoc</c>, and <c>project/api</c>, which is the short form of the loading and compiling
///         overview of the library). The metadata keys, the fields of headers and footers, and the constants of a theme
///         are in <c>metadata</c> (<c>metadata/fields</c>, <c>metadata/constants</c>). Signatory blocks, revision
///         histories, embedded files, and PDF/A are in <c>signatures</c>, <c>revisions</c>, <c>attachments</c>, and
///         <c>pdfa</c>. Every diagnostic code with its severity, cause, and fix is in <c>errors/codes</c>, how strict mode
///         changes them is in <c>errors/strict</c>, and the hard limits are in <c>limits</c>. Which files are read and
///         written, and where paths start, is in <c>files</c>.
///     </para>
///     <para>
///         The command line. The <c>printmark</c> tool is one host of these cards. It composes the cards of the library
///         with its own cards, which add the command line to the library cards (overlay cards that extend a library card)
///         and add topics that exist only for the tool, and it exposes all of them as <c>printmark help</c> (the topics),
///         <c>printmark help topic</c> (a card by its id, for example <c>printmark help errors/codes</c> or
///         <c>printmark help project/schema</c>), and <c>printmark help --search words</c>. A person or an AI tool that has
///         the tool but no source code can therefore read the same reference that a host reads through <c>PrintMarkHelp</c>.
///         This namespace documentation is read by ApiMark when it generates the API reference; there is one
///         <c>NamespaceDoc</c> class per public namespace.
///     </para>
/// </remarks>
internal static class NamespaceDoc
{
}
