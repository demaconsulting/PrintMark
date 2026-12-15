## MarkdownParser

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The MarkdownParser unit turns Markdown source text into the document model. Its source file is `MarkdownParser.cs` (the
parser, the `ParseResult` it returns, and the `FrontMatter` record). The public input type `MarkdownSource` belongs to
the Compiler unit.

### Purpose

The unit is the only place that knows Markdown syntax and the only user of Markdig. It converts Markdig's syntax tree at
once into the document model, so no Markdig type leaves the unit and later stages stay independent of the parser
library. It decides what a construct means for the document (a lone image is a figure, a fenced code block of a diagram
language is a figure, a fenced div is an admonition, a paragraph that starts with `Table:` is the caption of the table
beside it), resolves the links between the files of a document, and decides what to do with everything that cannot be
rendered: the construct is replaced by readable text and reported as a diagnostic, so the output is complete and the
author is told what differs.

### Data Model

`MarkdownSource` (public, immutable, owned by the Compiler unit) holds a `Name` (non-empty, used in diagnostics, as the
folder that relative links and pictures start from, and as the fallback title) and the Markdown `Text`. `ParseResult`
(internal record) holds the `Document`, the list of `Diagnostic` values in discovery order, and the `FrontMatter`
blocks (source name, YAML text, and the number of lines to add to a line of the text to get the line of the source).

The static class holds one shared `MarkdownPipeline`: CommonMark plus strikethrough, bare-URL links, pipe tables, grid
tables, footnotes, custom containers (fenced divs), and YAML front matter. The pipeline is immutable once built, so the
class is stateless and thread-safe. A private converter object holds the state of one call: the diagnostics list, the
heading identifiers already used (so identifiers are unique across all sources), the anchors of the headings of every
source (a table per source, found before any link is converted so that links may point forward), the front matter
blocks, the caption that was read ahead for the next table, and the source, text, and line being converted (so that
diagnostics found in inline content can name a line). Document-model collections are copied by the model types
themselves, so the converter's working lists are never shared.

Constructs and their treatment:

| Markdown construct | Result in the model | Diagnostic |
| --- | --- | --- |
| Heading (number signs or underlines) | `Heading` with identifier, anchor, destination | none |
| Trailing `{#id}` of a heading | the anchor of the heading, not its text | none |
| Paragraph and inline formatting | `Paragraph` with inlines | none |
| Lists, items, nested lists | `ListBlock` and `ListItem` | none |
| Quotation, indented code, rule | `BlockQuote`, `CodeBlock`, `ThematicBreak` | none |
| Fenced code, with attributes | `CodeBlock` with language and `CodeOptions` | none |
| Fence of a diagram language | `FigureBlock` plus fallback code | none |
| Fenced div | `Admonition` | none |
| Pipe table, grid table | `TableBlock` | `PM0001` (Info), block in a cell |
| `Table:` or `:` paragraph by a table | the caption of the table | none |
| Image alone in a paragraph | `FigureBlock` of a file | `PM0002` if remote (text) |
| Image inside text | its alternative text, or `[image]` | `PM0002` |
| Absolute web or mail link | `Link` with normalized address | none |
| Link to a heading or file inside | `Link` with the heading destination | `PM0028` if not found |
| Link to a file outside | `Link` with an address under the base | `PM0006` without a base |
| Any other link target | its text (the target if no text) | `PM0006` |
| Front matter, definitions, comments | dropped (front matter goes to the caller) | none |
| HTML block | a paragraph with the text content | `PM0003` |
| Inline HTML tag | tag dropped, text kept | `PM0004` |
| Footnote reference and definition | label in brackets, paragraph | `PM0005` |
| Unknown construct, nesting too deep | its text, or dropped | `PM0007` |

The severity of a diagnostic is a warning unless stated: `PM0001` is an Info, and `PM0028` is an error in strict mode.

### Key Methods

#### MarkdownParser.Parse(sources, links)

Parses a list of sources into one `ParseResult`. `links` says which files make up the document and how to link to the
others (`LinkTargets`); without it the names of the sources are compared only. The work has three passes: every source
is parsed first with the shared pipeline; then the headings of every source are registered (each source gets a table of
anchors named by its position, `s1`, `s2`, and so on); then each tree is converted and the blocks of all sources are
concatenated. Preconditions: `sources` is not null and contains no null (otherwise `ArgumentNullException` or
`ArgumentException`); it may be empty. Postcondition: a document is always returned, whatever the text.

#### Converter (private)

Converts blocks recursively and inlines by a flat switch on the Markdig type. Notable rules:

- Line numbers: Markdig lines are zero-based and are converted to one-based. A block records the line where it starts;
  a diagnostic found in inline content (an image, inline HTML, a footnote reference, a link target) records the line of
  the inline construct itself, taken from the position that Markdig records for the inline, so a long paragraph points
  at the right line. A table row uses the line of the row.
- Text runs: adjacent text is merged, so layout sees whole runs and an escape or entity does not split a word.
- Heading identifiers: lower-case letters, digits, and underscores are kept, runs of whitespace and hyphens become one
  hyphen, other punctuation is dropped, and a repeated identifier gets the first free numeric suffix (`intro`,
  `intro-1`, `intro-2`); a heading without letters or digits gets the base identifier `heading`, so every identifier is
  non-empty and unique across all sources. The anchor and destination come from the anchor table of the source
  (`AnchorSlug`): the GitHub slug made unique within its file, or the identifier written as `{#id}`.
- Links: an address that parses as an absolute URI with scheme `http`, `https`, or `mailto` is stored in its normalized
  form (`Uri.AbsoluteUri`, ASCII). Any other target is resolved against the folder of the file that holds the link
  (`ResolveRelative`): a path is made absolute with the rules of the project paths and looked up among the sources
  (`LinkTargets.TryFindSource`); a file of the document gives its destination (the first heading when there is no
  fragment, else the heading that the fragment names, tried case-insensitively and percent-decoded); a file outside the
  document gives `LinkTargets.MakeUrl` (null without a base address); anything else (a scheme, a rooted path, a drive
  letter) is unsupported. A link without text shows its address. A link that cannot be followed is replaced by its
  text, or by the target as written when it has no text, so that nothing disappears.
- Code: line endings are normalized to line feeds and trailing blank lines at the end of the block are removed; every
  other character, space, and blank line is kept as written. The language is the first word of the info string, or the
  first class of an attribute block (`{.cs font-size=8pt}`); the remaining words are attributes (`ParseAttributes`:
  `key=value` pairs whose value may be quoted, and bare words as switches) that `ReadCodeOptions` turns into
  `CodeOptions` (font size 3 to 72 points; line numbers, also by `.numberlines` and a start line; highlighted line
  ranges; wrap or `nowrap`; caption). Unknown attributes are ignored.
- Figures: an image that is the only content of a paragraph, followed at most by an attribute block, becomes a figure;
  the alternative text is the caption, else the image title, else the picture is decorative; width and height accept
  percentages, lengths, and pixels (0.75 points). An address with a scheme (two or more letters before the colon) is a
  remote image and is never fetched. A fenced block whose first word is a diagram language becomes a figure whose
  picture is the diagram text; the rest of the info string is read as attributes, and the code block (without options)
  is kept as the fallback.
- Tables: Markdig's pipe and grid tables become `TableBlock`: header rows are the rows Markdig marks as header, column
  alignment comes from the separator row, a cell keeps the inlines of its paragraphs (separated by hard breaks), the
  column span is kept, and block content in a cell is written as plain text once per table with `PM0001`. Relative
  column widths are used only when the longest line of the table is longer than 72 characters (the Pandoc rule).
  A paragraph that starts with `Table:` or `: ` directly before or after a table (and the table has no caption yet)
  is that table's caption, without the prefix and without a trailing `{#label}`.
- Admonitions: the text after the opening colons of a fenced div gives the kind (the first word, the `custom-style`, or
  the first class; lower case, spaces as hyphens) and an optional `title`.
- Comments: an HTML comment is dropped silently, both as a block and inside a line of text, because it is invisible by
  definition; every other HTML construct is reported.
- Emphasis: one delimiter is emphasis, two are strong, more are strong around emphasis, and a tilde is strikethrough.
- Nesting limit: blocks nested deeper than 64 levels are cut off with a diagnostic so that hostile input cannot exhaust
  the stack.

### Error Handling

Markdown has no syntax errors, so the parser reports only argument misuse by exceptions. Markdig itself refuses text
that nests beyond its own limit with an `ArgumentException`; the parser catches exactly that, keeps the whole source as
one code block, and reports it (`PM0007`), so one pathological file never stops a document. Every other problem is a
diagnostic with the severity given in the table above (`Warning` unless stated; `Info` for table content; `Error` for a
link target that is not found in strict mode) that carries the source name and the one-based line; nothing is logged or
printed by the unit.

### Dependencies

- **Markdig** (runtime OTS): syntax tree for the source text; see *Markdig Integration Design*.
- **DocumentModel**: the model types the parser produces.
- **Compiler**: the `MarkdownSource` input type and the `Diagnostic` type with its codes.
- **AnchorSlug** and **LinkTargets** (Navigation subsystem): the anchors of headings and the lookup of link targets.
- **Theme** (`Theming.Length`): the type of a requested picture size.
- **ProjectFile** (`ProjectPaths`): resolving the path of a link against the folder of the file that holds it.

### Callers

The Compiler unit calls `MarkdownParser.Parse` with the sources of a compilation, and the ProjectLoader unit calls it to
obtain the front matter of the sources.
