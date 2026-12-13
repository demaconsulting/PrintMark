## MarkdownParser

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The MarkdownParser unit turns Markdown source text into the document model. Its source file is `MarkdownParser.cs` (the
parser and the `ParseResult` it returns). The public input type `MarkdownSource` belongs to the Compiler unit.

### Purpose

The unit is the only place that knows Markdown syntax and the only user of Markdig. It converts Markdig's syntax tree at
once into the document model, so no Markdig type leaves the unit and later stages stay independent of the parser
library. It also decides what to do with everything that cannot be rendered: the construct is replaced by readable
text and reported as a diagnostic, so the output is complete and the author is told what differs.

### Data Model

`MarkdownSource` (public, immutable, owned by the Compiler unit) holds a `Name` (non-empty, used in diagnostics and as
the fallback title) and the Markdown `Text`. `ParseResult` (internal record) holds the `Document` and the list of
`Diagnostic` values in discovery order.

The static class holds one shared `MarkdownPipeline`: CommonMark plus strikethrough, bare-URL links, pipe tables,
footnotes, and YAML front matter. The pipeline is immutable once built, so the class is stateless and thread-safe. A
private converter object holds the state of one call: the diagnostics list, the heading identifiers already used (so
identifiers are unique across all sources), and the source and line being converted (so that diagnostics found in
inline content can name a line). Document-model collections are copied by the model types themselves, so the converter's
working lists are never shared.

Constructs and their treatment:

| Markdown construct | Result in the model | Diagnostic |
| --- | --- | --- |
| Headings (number signs or underlines) | `Heading` with level, content, and unique identifier | none |
| Paragraphs, emphasis, strong, strikethrough, code spans, breaks | `Paragraph` with inlines | none |
| Lists, items, nested lists | `ListBlock` and `ListItem` | none |
| Block quotations, fenced and indented code, rules | `BlockQuote`, `CodeBlock`, `ThematicBreak` | none |
| Link with absolute `http`, `https`, or `mailto` target | `Link` with normalized address | none |
| Any other link target | its text (the target when there is no text) | `PM0006` |
| Front matter, link reference definitions, HTML comments (block and inline) | dropped | none |
| Table | one `Paragraph` per row (cells joined by a vertical bar, header in bold) | `PM0001` |
| Image | its alternative text, or `[image]` | `PM0002` |
| HTML block | a paragraph with the text content | `PM0003` |
| Inline HTML tag | tag dropped, text kept | `PM0004` |
| Footnote reference and definition | label in brackets, definition as paragraph | `PM0005` |
| Unknown construct, or nesting beyond the limit | its text, or dropped | `PM0007` |

### Key Methods

#### MarkdownParser.Parse(sources)

Parses a list of sources into one `ParseResult`. For each source, in order, it records the name, parses the text with
the shared pipeline, and converts the resulting tree; the blocks of all sources are concatenated. Preconditions:
`sources` is not null and contains no null (otherwise `ArgumentNullException` or `ArgumentException`); it may be empty.
Postcondition: a document is always returned, whatever the text.

#### Converter (private)

Converts blocks recursively and inlines by a flat switch on the Markdig type. Notable rules:

- Line numbers: Markdig lines are zero-based and are converted to one-based. A block records the line where it starts;
  a diagnostic found in inline content (an image, inline HTML, a footnote reference, a link target) records the line of
  the inline construct itself, taken from the position that Markdig records for the inline, so a long paragraph points
  at the right line. A table row uses the line of the row.
- Text runs: adjacent text is merged, so layout sees whole runs and an escape or entity does not split a word.
- Heading identifiers: lower-case letters, digits, and underscores are kept, runs of whitespace and hyphens become one
  hyphen, other punctuation is dropped, and a repeated identifier gets the first free numeric suffix (`intro`,
  `intro-1`, `intro-2`); a heading without letters or digits (for example `# !!!`) gets the base identifier `heading`
  (then `heading-1`, and so on), so every identifier is non-empty and unique across all sources.
- Links: the address must parse as an absolute URI with scheme `http`, `https`, or `mailto`; the normalized form
  (`Uri.AbsoluteUri`, ASCII) is stored. A link without text shows its address. A link with any other target is replaced
  by its text, or by the target as written when it has no text, so that nothing disappears.
- Code: line endings are normalized to line feeds and trailing blank lines at the end of the block are removed; every
  other character, space, and blank line is kept as written, because the layout wraps long lines but never reflows
  them (see *Layout Design*). The language is the first word of the info string; any further words (attributes such as a
  title) are ignored.
- Comments: an HTML comment is dropped silently, both as a block and inside a line of text, because it is invisible by
  definition; every other HTML construct is reported.
- Emphasis: one delimiter is emphasis, two are strong, more are strong around emphasis, and a tilde is strikethrough.
- Nesting limit: blocks nested deeper than 64 levels are cut off with a diagnostic so that hostile input cannot exhaust
  the stack.

### Error Handling

Markdown has no syntax errors, so the parser reports only argument misuse by exceptions. Markdig itself refuses text
that nests beyond its own limit with an `ArgumentException`; the parser catches exactly that, keeps the whole source as
one code block, and reports it (`PM0007`), so one pathological file never stops a document. Every other problem is a
diagnostic with severity `Warning` that carries the source name and the one-based line; nothing is logged or printed by
the unit.

### Dependencies

- **Markdig** (runtime OTS): syntax tree for the source text; see *Markdig Integration Design*.
- **DocumentModel**: the model types the parser produces.
- **Compiler**: the `MarkdownSource` input type and the `Diagnostic` type with its codes.

### Callers

The Compiler unit calls `MarkdownParser.Parse` with the sources of a compilation.
