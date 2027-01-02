## PrintMarkHelp

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The PrintMarkHelp unit is the help of the library: Markdown help cards, embedded in the library assembly, that teach a
person or an AI tool how to write a project file, the Markdown of a document, a theme, signatory blocks, revision
histories, attachments, and PDF/A output, how to read every diagnostic code, and which limits and file-access rules
apply. Its source files are `Help/PrintMarkHelp.cs` (the source, the catalog, and the tokens), `Help/HelpTags.cs` (the
closed vocabulary of tags), `Help/NamespaceDoc.cs` (the landing text of the namespace in the API reference), and the
cards themselves below `Help/Cards/` (`_source.md` and one Markdown file for each card). The agent skill
`.github/skills/printmark/SKILL.md` routes an agent to these cards through the help of the tool; it is not code of the
unit, but it makes statements about the cards (that they list every key, and how their examples are checked), so it is
reviewed with this unit.

### Purpose

The unit lets a host (the command-line tool, an editor, or an AI agent) explain PrintMark without a second copy of the
text. The cards are authored once, next to the code, they never contain command-line text, and the host adds what is its
own: the tool adds the command line to the cards that it controls with overlay cards and has topics of its own (see
*HelpCommand Design*). The unit uses the HelpCards package for everything about cards (loading, links, validation, and
rendering) and adds only the content, the closed set of tags, the tokens, and the rules that keep the content true. The
unit does not compile anything and takes no part in the pipeline.

**Hosting documentation.** How a host serves the cards is documented in code, in the XML documentation that ApiMark
turns into the API reference: `Help/NamespaceDoc.cs` is the guide (what `Source`, `Catalog`, and `Configure` are and
which to use; listing, finding, searching, rendering as text, Markdown, or JSON, and filtering by tag; merging with the
cards of a host that imports the library; the card map as the authoritative reference for theme keys (every key, each
with a working example: a compiled one, or a snippet that the key check binds when it needs files that a card cannot
carry), Markdown
extensions, the project schema, metadata, and the PM codes; and the `printmark help` commands of the tool), and the
members of `PrintMarkHelp` and `HelpTags` carry their own examples. The examples are compiled by `ApiExampleTests`, and
the operations they show are executed by `PrintMarkHelp_Catalog_ListSearchAndRender_WorkAsDocumented`, so the guide
cannot describe a call that does not work. The card `project/api` is the short form of the loading and compiling
overview for the same readers and has to follow the public API of the compiler in the same change.

### Data Model

All types are in the `DemaConsulting.PrintMark.Help` namespace and public, except the tokens.

| Member | Meaning |
| --- | --- |
| `PrintMarkHelp.SourceName` | the name of the source, `printmark-library`, which links from other sources use |
| `PrintMarkHelp.RootIds` | the ids of the root cards, in the order in which a host lists them |
| `PrintMarkHelp.Tokens` | (internal) the values of the `{{token}}` names of the cards, from the code constants |
| `PrintMarkHelp.Source` | the `HelpSource` of the embedded cards, with the tokens |
| `PrintMarkHelp.Catalog` | the catalog of the cards of the library alone, built on first use and shared |
| `HelpTags` | the constants and lists of the closed tag vocabulary |

The embedded resources are named `DemaConsulting.PrintMark.Help/{path of the card file}`. The package build files of
HelpCards embed the folder that the project property `HelpCardsDirectory` names (`Help\Cards`, because `Help` also holds
C#); only a project with its own direct package reference embeds cards, so the library references HelpCards itself and
exposes `HelpSource` and `HelpCatalog` in its public API.

**Tags.** The vocabulary is closed (`Configure` gives it to the catalog builder) and has two groups. The area tags say
which authored format a card is about; the scope tags say what kind of information it gives, and every card needs at
least one of them.

| Tag | Group | Meaning |
| --- | --- | --- |
| `markdown` | area | the Markdown of a document |
| `project` | area | the project file and its parts, metadata, and options |
| `theme` | area | themes: page templates, styles, fonts, everything about the look |
| `authoring` | scope | what to write in a file: keys, syntax, defaults |
| `design` | scope | how the document looks, which a theme decides |
| `diagnostics` | scope | what the compiler reports, and strict mode |
| `limits` | scope | hard limits |
| `hosting` | scope | what the host controls (options, strict mode, loading from code) |
| `file-access` | scope | which files are read or written, and how links are treated |

Every card of a tree carries the area tag of its root (`markdown/*` carry `markdown`, `project/*` carry `project`, and
`theme/*` carry `theme`); the other roots carry the areas in which they are configured. A host that wants a view with
only the cards about themes, or without the cards about hosting, filters on these tags.

**Cards.** The roots, in the order of `RootIds` and of the `children` of `_source.md`, and their children:

| Card | Tags (besides the area tag) | Content |
| --- | --- | --- |
| `project` | authoring | what a project is, detection by the `printmark` key, where the details are |
| `project/schema` | authoring | every top-level key, paths, output template, page runs, strict, the YAML subset |
| `project/parts` | authoring | the kinds of parts and the keys of each |
| `project/pandoc` | authoring | the keys of a Pandoc defaults file that are read or ignored |
| `project/api` | hosting | loading and compiling from code, the overrides, what throws |
| `metadata` | authoring | the levels of metadata, the PDF information, dates |
| `metadata/fields` | authoring, design | the syntax of `{field}` and the fields that exist |
| `metadata/constants` | authoring, design | the theme constants read as `{theme.name}` |
| `metadata/properties` | authoring, project, hosting | the custom properties: named facts in XMP and Info |
| `markdown` | authoring | what is supported, admonitions, what is reported |
| `markdown/tables`, `figures`, `code`, `spans`, `links` | authoring | one construct each, with its diagnostics |
| `navigation` | authoring, design | contents, lists, bookmarks, heading numbers, page runs and labels |
| `theme` | design | the structure of a theme file, layering, `extends`, palette, constants, defaults |
| `theme/page-templates`, `header-footer` | design | page templates, running headers and footers |
| `theme/layers`, `backgrounds` | design | layers on the page, backgrounds, pictures |
| `theme/typography`, `headings`, `inline`, `blocks` | design | text styles, headings, spans, quotes, lists |
| `theme/code`, `figures`, `tables`, `toc` | design | code, figures, tables, contents |
| `theme/signatories` | design | the style of the signatory part and layer: groups, rows, and the page layer |
| `theme/signatories-details` | design | the columns, the empty text, and the signing line of the signatories |
| `theme/signatories-empty` | design | the rows of an empty group |
| `signatures` | authoring, design | signatory parts, anchors for signing services, signature fields |
| `revisions` | authoring, design | revision history parts and their theme keys |
| `attachments` | authoring | files embedded in the PDF file |
| `pdfa` | authoring, hosting | PDF/A levels, dates, and the checks |
| `errors` | diagnostics, hosting | how problems are reported, severities, what throws |
| `errors/codes` | diagnostics | every diagnostic code with severity and fix |
| `errors/strict` | diagnostics, hosting | what strict mode changes |
| `errors/severity` | diagnostics, hosting | per-code severity overrides and how they combine with strict mode |
| `limits` | limits | the hard limits and what happens at them |
| `files` | authoring, file-access, hosting | file scope, link modes, where paths start, where files are found |

**Conventions of a card.** The file name is the last segment of the id (lower-case letters, digits, single hyphens). The
front matter has `title`, a `summary` (at most 100 characters, 80 for a root), `tags`, `see-also` (every id exists),
`examples`, and for a root with children `children`. The body has no level-one heading, gives every fenced block a
language, keeps lines to 120 columns (printed, so after links expand), and stays below 6000 characters (3500 for a root
that has children, because it is an index page). Sections run in the order purpose, keys or syntax, defaults,
diagnostics, and links to other cards (`see-also`). Every number that comes from the code is a token. The spelling is US
English.

**Examples.** A card that shows a file has examples of the kind `source`, with inline `content` and a `save-as` name:
the smallest complete files (a project, the Markdown files and themes that it names, and a picture) that compile in
strict mode without any diagnostic above information; a fragment that is not complete is a `snippet`. The files of one
card form one project: `printmark.yaml` (or a Pandoc `definition.yaml`) is the project, and a card without a project
file is compiled as a list of its Markdown files. HelpCards does not allow a file name that ends in `.md` for a saved
example, so the Markdown files of the examples end in `.markdown`, which PrintMark reads as it reads any other
extension. The cards of the library have no example of the kind `command`: the overlays of the tool hold every command
and the results that it must give.

**Theme examples.** A theme card shows its keys in example themes, and a theme that cannot be compiled with the card is
a `snippet` that starts with `printmark-theme`: the `fonts` of `theme/typography` (a font file is loaded when the
project is compiled, and a card cannot carry a binary file), the `image` of a background and of an image layer in
`theme/backgrounds` (a picture of a layer must be PNG or JPEG, which a text card cannot carry either), and the connector
of the contents page with `style: line` in `theme/toc` (a line connector excludes a glyph connector, so it cannot share
the compiled theme). A snippet is not compiled, but the theme-key check binds it, like every other example theme.

### Theme Key Coverage

Every key that a theme file accepts is documented, and a test proves it. The set of keys is not written a second time:
the check reads `ThemeKeys.All`, the table of the keys that `ThemeBinder` checks at each place of a theme (see
*ThemeBinder Design*), and derives from it one requirement for each key and place (and, in a page layer, for each kind
of layer: the keys that every kind has are required once, and a watermark takes the keys of the image and text layers).
A key is *shown* when an example theme (source or snippet) of a card has it at a place that the set matches, which the
check decides from the path of the key in the YAML tree (`styles.table.border-color`,
`page-templates.cover.layers[].box.of`), so a key under the wrong style does not count; it is *explained* when the card
that shows it names the key in an inline code span of its text (`` `key` ``, `` `key: value` ``, or the member of a map
such as `` `{x, y}` ``), so a word in another card does not count either. A key that the binder accepts only to report
that it belongs to a later release (`content.columns`) cannot be in an example theme that loads without a problem, so it
is exempt from the example check, and it must be named in an inline code span of the text of the `theme` card or one
of its child cards (`theme/...`; a card of another subject that uses the same word does not count): the text
is its only documentation. The check reports the two problems apart (`CheckShown` for the example, `CheckExplained`
for the text), so that each requirement of the unit has its own tests.

The test code is `Help/ThemeKeyCoverage.cs` (the check, on plain data: the example themes and the text of each card),
`Help/PrintMarkHelpThemeKeyTests.cs`, and `Help/PrintMarkHelpThemeFactTests.cs`. The tests prove the check with negative
controls: a key that is added to a set but shown nowhere, a key that sits at the wrong place, a key whose backticks are
removed from the card, a later-feature key that no theme card names, including one that only a card of another
subject names (and the same key unmarked, which then needs an
example), and a set with a misspelled key or place are each reported. A second test binds every example theme on its
own, on top of the built-in theme (as the loader does), and accepts nothing above information, so that the snippets
that are not compiled are still working themes. The coverage check proves that a key is present and placed, not that
what a card says about it is true, so the fact tests check the high-risk statements of the cards (ranges, defaults,
and which setting controls what) against the behavior of the real binder and the built-in theme: each fact test reads
the number or word from the text of the card and then binds a theme with a value at, just inside, and just outside the
documented range, or reads the default from the built-in theme, so a card that states a false range or default fails.
A developer who adds a key adds it to `ThemeKeys` and then to a card, and the check names the
place and the key until both are done.

### Key Methods

#### PrintMarkHelp.Configure(builder)

Precondition: the builder is not null (otherwise `ArgumentNullException`). Adds `Source` to the builder and closes the
tag vocabulary to `HelpTags.All`, requiring one of `HelpTags.ScopeTags` on every card. Returns the same builder so that
the host can add its own source and settings, such as the tool name and the expected roots.

#### PrintMarkHelp.Catalog

Builds the catalog of the library alone on first use with `Configure` and the expected roots `RootIds`, and keeps the
one instance (`Lazy` with execution and publication locking, so several threads share it and the catalog is built once).
It throws `HelpCatalogException` only when an embedded card is defective, which the tests exclude before release.

#### Tokens

`Tokens` maps each token name to the text of a constant: `yamlMaxChars`, `yamlMaxDepth`, `yamlMaxNodes` (the YAML
reader), `maxExtendsDepth` (the theme), `nestingDepth` (the Markdown parser), `codeMinSize` (the block layouter),
`maxRasterPixels` and `maxVectorPixels` (the image library: the limits of a picture drawn as pixels),
`maxVectorOperations` (the image library: the most drawing operations of a vector picture, beyond which it is drawn as
pixels), `maxRoman` (page numbering), `maxSignatoryRows` (the theme binder), and `maxTocPasses` (the default of the
layout options). Numbers use the invariant culture and no thousands separators. The constants that were private are
internal now (visibility only); no behavior changed.

### Error Handling

The unit throws `ArgumentNullException` for a null builder and nothing else. A defective card is a defect of the product
and is caught by the tests (`HelpCatalogException`, with the file and line of the problem), never at run time of a host.
The cards themselves report nothing; they describe diagnostics that the compiler raises.

### Dependencies

The unit uses the HelpCards package (OTS item `HelpCards`) and reads constants of the `YamlReader`, `ThemeLayers`,
`MarkdownParser`, `BlockLayouter`, `ImageLibrary`, `PageNumbering`, `ThemeBinder`, and `LayoutOptions` code for its
tokens. Its tests read the key table of `ThemeBinder` (`ThemeKeys`) and bind the example themes with `ThemeBinder`.

### Callers

The `HelpCommand` of the tool imports `PrintMarkHelp.Source` into its own source and adds its roots after the library
roots (see *HelpCommand Design*). A library user composes `PrintMarkHelp.Source` or `PrintMarkHelp.Catalog` into the
help of an editor or an AI agent. The tests of the library validate the cards, compile the examples, and compare the
codes in the cards with the codes of the compiler.
