## MarkdownParser

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The MarkdownParser unit turns Markdown source text into the document model. Its source files are `MarkdownParser.cs`
(the parser, the `ParseResult` it returns, and the `FrontMatter` record), `MarkdownParser.Pandoc.cs` (the Pandoc
constructs that Markdown lacks, see *Pandoc constructs* below), `PandocSyntax.cs` (the Markdig extension that lets
Pandoc table captions and definition lists live together), and `TexMathSyntax.cs` (the rules and the inline parser of
TeX math, see *TeX math* below). The public input type `MarkdownSource` belongs to the Compiler unit.

### Purpose

The unit is the only place that knows Markdown syntax and the only user of Markdig. It converts Markdig's syntax tree at
once into the document model, so no Markdig type leaves the unit and later stages stay independent of the parser
library. It decides what a construct means for the document (a lone image is a figure, a fenced code block of a diagram
language is a figure, a fenced div is an admonition, a paragraph that starts with `Table:` is the caption of the table
beside it), resolves the links between the files of a document, and decides what to do with everything that cannot be
rendered: the construct is replaced by readable text and reported as a diagnostic, so the output is complete and the
author is told what differs.

### Data Model

`MarkdownSource` (public, immutable, owned by the Compiler unit) holds a `Name` (not empty or white space, used in
diagnostics, as the folder that relative links and pictures start from, and as the fallback title) and the Markdown
`Text`. `ParseResult` (internal record) holds the `Document`, the list of `Diagnostic` values in discovery order, and
the `FrontMatter` blocks (source name, YAML text, and the number of lines to add to a line of the text to get the line
of the source).

The static class holds one shared `MarkdownPipeline` (and a second one without TeX math, for a document that switched
math off): CommonMark plus strikethrough, superscript and subscript, bare-URL
links, pipe tables, grid tables, footnotes, definition lists (with the caption-aware parser of `PandocSyntax.cs`), task
lists, custom containers (fenced divs), and YAML front matter. The pipeline is immutable once built, so the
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
| Trailing `{.appendix}` of a heading | the classes of the heading (all) | `PM0042` below level 1 |
| Trailing `{-}` or `{.unnumbered}` of a heading | `Heading` with `Numbered` false, not in the text | none |
| Trailing `{.unlisted}` of a heading | `Heading` with `Listed` false, not in the text | none |
| Other class or `key=value` after a heading | dropped, not in the text | `PM0051` (Info), once for each name |
| Paragraph and inline formatting | `Paragraph` with inlines | none |
| `[text]{.class}` | `Span` with the class and the content | none (`PM0036` at layout if undefined) |
| `[text]{.class key=value}` | `Span` of the first class, or plain content | `PM0051` (Info) for what is dropped |
| Lists, items, nested lists | `ListBlock` and `ListItem` | none |
| Task item (`- [ ]`, `- [x]`) | `ListItem` with its `Task` state; the box is not text | none |
| Term lines and colon lines | `DefinitionList` of `DefinitionItem` values | none |
| `^text^` and `~text~` | `Superscript` and `Subscript` (the markers as typed when the run holds a blank) | none |
| `~~text~~` | `Strikethrough` | none |
| `(a)`, `a)`, `iv.`, `(1)`, `#.` lists | `ListBlock` with numbering, delimiter, and start | none |
| Paragraph of `\newpage`, `\pagebreak`, `\clearpage`, `<pagebreak/>` | `PageBreak` | none |
| Paragraph that starts with `\| ` | `Paragraph` with the lines joined by `HardBreak` | none |
| Quotation, indented code, rule | `BlockQuote`, `CodeBlock`, `ThematicBreak` | none |
| Fenced code, with attributes | `CodeBlock` with language and `CodeOptions` | none |
| Fence of a diagram language | `FigureBlock` plus fallback code | none |
| Fenced div | `Admonition` | none |
| Pipe table, grid table | `TableBlock` | `PM0001` (Info), row span or block in a cell |
| Pandoc simple, headerless, or multiline table | `TableBlock` with Markdown cells | none |
| Table-like text that is no Pandoc table | the text as Markdown | `PM0050` (Error if strict) |
| `Table:` or `:` paragraph by a table | the caption of the table | none |
| Image alone in a paragraph | `FigureBlock` of a file | `PM0002` if remote (text) |
| Local image inside the text of a paragraph | `InlineImage` (alt text, size from attributes) | none |
| Image in a cell, heading, caption, or link; empty or remote address | its alt text, or `[image]` | `PM0002` |
| Absolute web or mail link | `Link` with normalized address | none |
| Link to a heading or file inside | `Link` with the heading destination | `PM0028` if not found (error if strict) |
| Link to a file outside | `Link` with an address under the base | `PM0006` with no base or address (error if strict) |
| Any other link target | its text (the target if no text) | `PM0006` (error if strict) |
| Front matter, definitions, comments | dropped (front matter goes to the caller) | none |
| HTML block | a paragraph with the text content | `PM0003` |
| Inline HTML tag | `<wbr>`: hint; drawn pairs (below); known element: dropped; other: text | `PM0004` (not hint) |
| Footnote reference (`[^label]`) | `FootnoteRef` with the blocks of the definition, one for each reference | none |
| Inline note `^[text]` | `FootnoteRef` with one paragraph | none |
| `@fig:id`, `[@tbl:a; @tbl:b]` | `CrossReference` (typed text inside a link) | `PM0039` to `PM0041` in layout |
| `{#tbl:id}`, `{#fig:id}` | `Label` of the table, figure, or code block | none |
| `$x^2$` (the rules of Pandoc, below) | `InlineMath` with the TeX | none (`PM0045` at layout if it cannot be drawn) |
| `$$...$$`, with an optional `{#eq:name}` | `MathBlock`; the paragraph is split around it | none (`PM0045` at layout) |
| `$` that opens no math (`costs $5 and $6`) | its text | none |
| Footnote that cannot be placed | see *Footnotes* below | `PM0005` |
| Bracket that starts no link | a literal `[` or `![` and the text after it | none |
| Unknown construct, nesting too deep | its text, or dropped | `PM0007` |

The severity of a diagnostic is a warning unless stated: `PM0001` and `PM0051` are Info. Strict mode (the `Strict` flag
of the `LinkTargets` that the caller passes) makes every unresolved link an error, without exception: `PM0006` (a target
that cannot be linked: an unsafe scheme, an absolute or invalid path, or a file outside the document without a base
address) as well as `PM0028` (a heading or file of the document that is not found), also for plain Markdown files that
have no project; it makes `PM0050` (text that looks like a Pandoc table and is none) and `PM0002` (an image that is lost
and written as its alternative text) errors as well. The links that
resolve report nothing in either mode. The parser changes only these diagnostics;
the other strict rules (unknown and ignored project keys) belong to the project loader, and warnings found later, at
layout time, stay warnings.

### Key Methods

#### MarkdownParser.Parse(sources, links, math, includes)

Parses a list of sources into one `ParseResult`. `links` says which files make up the document and how to link to the
others (`LinkTargets`); without it the names of the sources are compared only. `math` (true by default) says whether
`$...$` and `$$...$$` are read as TeX math (see *TeX math*); with false the dollar signs are plain text, and
`ParseResult.HasMath` tells the caller whether any math was read, so that the Compiler parses a second time with math
off only when the document has math and its metadata switches it off. `includes` is the `IncludeReader` that reads the
files of fenced `include=` blocks (see *Included files*); without it every include is reported as a file that cannot be
read, which is what the loader, which only needs the front matter of the sources, gets (it ignores those reports). The
work has three passes: every source
is parsed first with the shared pipeline (a source with `Content`, a code, text, or picture file of a project, is not
parsed at all: it has no syntax tree, so no front matter and no heading); then the headings of every source are
registered (each source gets a table of
anchors named by its position, `s1`, `s2`, and so on); then each tree is converted and the blocks of all sources are
concatenated (a source with `Content` makes the one block that `ISourceContent.ToBlock` gives: a `CodeBlock` for a
listing, whose line is the first line that was chosen, and a `FigureBlock` for a picture, with no fallback code block).
Preconditions: `sources` is not null and contains no null (otherwise `ArgumentNullException` or
`ArgumentException`); it may be empty. Postcondition: a document is always returned, whatever the text.

#### Converter (private)

Converts blocks recursively and inlines by a flat switch on the Markdig type. Notable rules:

- Line numbers: Markdig lines are zero-based and are converted to one-based. A block records the line where it starts;
  a diagnostic found in inline content (an image, inline HTML, a footnote reference, a link target) records the line of
  the inline construct itself, taken from the position that Markdig records for the inline, so a long paragraph points
  at the right line. A table row uses the line of the row.
- Task lists: Markdig reports the box of a task as an inline at the start of the first paragraph of a list item, and
  also (as an inline of the same kind) where `[ ]` or `[x]` appears in the middle of a list item. The converter reads
  the state of an item from the box at the start of its first paragraph, remembers that box, drops it from the text (and
  the space after it), and writes any other box as the text `[ ]` or `[x]`, so the words of the item are never lost.
- Definition lists: Markdig makes one item for each colon line, with the term lines as the leading children of the first
  item of a term and none in the items of a further definition of that term. The converter groups the items into one
  `DefinitionItem` for each run of terms, with a `DefinitionBody` for each colon line, and converts the blocks after
  the terms with the ordinary block conversion (`ConvertChildren` takes the index of the first child to convert).
- Superscript and subscript: Markdig reports `^x^` and `~x~` as emphasis runs of one delimiter. The converter makes a
  `Superscript` of a caret run and a `Subscript` of a one-tilde run (a two-tilde run stays `Strikethrough`, so
  strikethrough is unchanged and a single tilde, which was never specified, changes meaning as in Pandoc). Pandoc allows
  no white space in the run unless it is escaped by a backslash: a backslash and a blank become a no-break space, and a
  run that still holds a blank, a soft break, or a hard break is written as the text it was typed as (the markers, then
  the content), so no word is lost.
- Table captions and definitions: see *Caption-aware definition lists* below.
- Text runs: adjacent text is merged, so layout sees whole runs and an escape or entity does not split a word.
- Brackets that start no link: when a real link follows in the same paragraph, Markdig keeps an earlier `[` (or `![`)
  that opened nothing as a `LinkDelimiterInline` that holds everything after it. CommonMark and Pandoc read it as an
  ordinary character, so the converter writes its literal (`ToLiteral()`) and then converts the inlines inside it into
  the same list (so an HTML tag marker inside still pairs with its partner), with no diagnostic; the plain text used for
  heading anchors does the same. The generic report of `PM0007` for an unknown inline container remains for a construct
  that is really dropped, and its message says what is true: the text inside was kept and the construct itself was not.
- Inline HTML: Markdig reports every tag of the inline syntax (`<b>`, `</b>`, `<file>`, `<br/>`, a tag with attributes)
  as an HTML inline that holds the tag as typed. The converter splits them by the name of the element, and `PM0004`
  names each tag (the line is that of the tag).
  - **`wbr`** is a **break hint**, not an unsupported construct: `<wbr>`, `<wbr/>`, `<wbr />` in any letter case becomes
    the text U+200B (merged into the surrounding text run, so layout sees one word with a hint inside) and is not
    reported. It works in every context that converts inlines (a paragraph, a heading, a pipe-table or grid-table cell,
    a Pandoc table cell, emphasis, link text), and inside the element form `<code>` (and `kbd`, `samp`, `tt`), whose
    content becomes the code text with the hint in it. In a backtick code span CommonMark makes `<wbr>` and `&shy;`
    literal text, so they stay as typed there (decision D4: it keeps a way to document the tags); U+200B and U+00AD
    typed in a backtick span work, and a fenced code block does not interpret hints. A closing tag `</wbr>` is no hint:
    it is reported and dropped like any other tag without a meaning. `&shy;` (and `&#173;`) arrives as U+00AD from
    Markdig (`HtmlEntityInline`); the layout turns it into the optional hyphen. The names of things (a document title
    taken from the first heading, an image's alternative text) are made with `InlineText.ToTitleText`, which removes
    both characters.
  - A **known element** (`KnownHtmlElements`: the formatting, grouping, list, table, heading, and sectioning elements of
    HTML, with the obsolete formatting ones such as `font`, `center`, and `tt`) keeps the behavior of 0.1.0: the tag is
    dropped and the content kept. `br` becomes a `HardBreak`, the model's own hard break, so it also works in a table
    cell. The tags of bold (`b`, `strong`), italic (`i`, `em`, `cite`, `dfn`, `var`), strikethrough (`s`, `strike`,
    `del`), superscript (`sup`), subscript (`sub`), and code (`code`, `kbd`, `samp`, `tt`) are kept as markers while the
    inlines of a container are converted, and `ResolveHtmlTags` pairs each opening tag with its closing tag among the
    siblings (nested pairs of the same element are counted) and wraps the content in `Strong`, `Emphasis`,
    `Strikethrough`, `Superscript`, `Subscript`, or `CodeSpan` (the plain text of the content). The content of a `sup`
    or `sub` is kept as it is, nested inline content included; unlike the caret and tilde forms, white space inside it
    does not turn the tags back into text, because the tags leave no doubt about where the script ends. A tag without
    its partner is dropped. The pairing is per container, so a pair cannot reach across a Markdown emphasis or a link
    boundary; such a pair loses only its tags.
  - **Any other name** (`<file>`, `<name>`, `<path>`, `<my-element/>`, a declaration or CDATA) is written as literal
    text, as typed, merged with its neighbors. It is almost always a placeholder that the author meant to show, and
    dropping it silently changed the sentence while the PDF file looked complete (the defect of 0.1.0). The list of
    known elements deliberately leaves out HTML elements that are everyday placeholder words (`input`, `output`,
    `source`, `title`, `data`, `label`, `link`, `form`, `option`, `select`): they show as typed, like `<file>`, and a
    document that really means the HTML element writes it in Markdown instead.
  - The elements that are drawn (`DrawnHtmlElements`: `sup`, `sub`, `del`, `s`, `strike`) are not reported when their
    tags pair, because nothing is lost; the marker carries its tag and line, and `ResolveHtmlTags` reports a tag of them
    that it drops (no partner) with `PM0004` and a message that says which partner is missing. Every other known element
    keeps its report as released, also `b`, `i`, `code`, and `br`, which are drawn too (a deliberately narrow change).
  - The severity stays Warning for both, as released: strict mode escalates only the findings of loading, the unresolved
    links, and the image problems, so a Warning here does not fail a strict build, and an Info would hide the report
    from the tools that list warnings. Dropping the tag of a known element loses no text of the author (its markup is
    not part of the sentence), so the common `<br>` in table cells and generated reports renders as before or better,
    never as visible tag text.
  - A comment (`<!-- ... -->`) is invisible by definition and is dropped without a report. An HTML block is different:
    its text content is kept without its tags and reported with `PM0003`, because block HTML (`<div>`, `<details>`) is
    markup around text, and the tags of a block are never part of the sentence.
- Heading identifiers: the base identifier is the GitHub slug of `AnchorSlug.Slug` applied to the plain text of the
  heading, the same algorithm that makes the anchors that links use, so that the identifier and the anchor cannot
  disagree: the text is trimmed and made lower case, letters, digits, marks, underscores, and hyphens are kept, spaces
  and tabs become hyphens, and other punctuation is dropped. Runs of hyphens are preserved, not merged (`A  --  B` gives
  `a------b`). A repeated identifier gets the first free numeric suffix (`intro`, `intro-1`, `intro-2`); a heading
  without anything to keep gets the base identifier `heading`, so every identifier is non-empty and unique across all
  sources. The anchor and destination come from the anchor table of the source (`AnchorSlug`): the GitHub slug made
  unique within its file, or the identifier written as `{#id}`. The same table reads the whole attribute block
  (`{#id .class}`): the parser removes the block from the last text of the heading when it was found
  (`SplitAttributes`), stores the classes in `Heading.Classes`, and reports `PM0042` for the class `appendix` on a
  heading that is not level 1 (the heading keeps the class but `Heading.StartsAppendices` is false).
- Links: an address that parses as an absolute URI with scheme `http`, `https`, or `mailto` is stored in its normalized
  form (`Uri.AbsoluteUri`, ASCII). Any other target is resolved against the folder of the file that holds the link
  (`ResolveRelative`): a path is made absolute with the rules of the project paths and looked up among the sources
  (`LinkTargets.TryFindSource`); a file of the document gives its destination (the first heading when there is no
  fragment, else the heading that the fragment names, tried case-insensitively and percent-decoded); a file outside the
  document gives `LinkTargets.MakeUrl`, which resolves the path against the base address as an RFC 3986 relative
  reference, so a path that leaves the project folder steps up from the base (null without a base address, or when no
  address exists under it; the report asks to set `link-base-url` only when none is set); anything else (a scheme, a
  rooted path, a drive letter, tested on the target as written and again on its percent-decoded path so that an escape
  such as `%2F` or `%3A` cannot hide one) is unsupported. A link without text shows its address. A link that cannot be
  followed is replaced by its text, or by the target as written when it has no text, so that nothing disappears. In
  strict mode the diagnostic of every such link, an unsupported target as well as a file outside the document without
  an address, has the severity Error; the severity is chosen once, from the `Strict` flag, before any target is
  examined.
- Code: line endings are normalized to line feeds (CRLF and a lone CR both become LF, also for the text of a source that
  is nested too deeply to parse) and trailing blank lines at the end of the block are removed; every
  other character, space, and blank line is kept as written. The language is the first word of the info string, or the
  first class of an attribute block (`{.cs font-size=8pt}`); the remaining words are attributes (`ParseAttributes`:
  `key=value` pairs whose value may be quoted, and bare words as switches) that `ReadCodeOptions` turns into
  `CodeOptions` (font size 3 to 72 points; line numbers, also by `.numberlines` and a start line; highlighted line
  ranges; wrap or `nowrap`; caption). Unknown attributes are ignored.
- Figures: an image that is the only content of a paragraph, followed at most by an attribute block, becomes a figure;
  the alternative text is the caption, else the image title, else the picture is decorative; width and height accept
  percentages, lengths, and pixels (0.75 points). The address is split at its first `#` (`SplitAddress`) into the path,
  which is percent-decoded and gives the kind (`ExtensionOf`), and the fragment (`report.pdf#page=2`), which is kept as
  written for CanvasNet; the picture parameters among the attributes after the image (`page`, `slide`, `view`,
  `azimuth`, `elevation`, `projection`, `theme`, `display`, `scale`, `size`, `background`, `dpi`, `define-NAME`,
  `param-NAME`; `IsPictureOption`) are kept in `PictureRef.Options` in the order and case written (`ScanAttributes`
  keeps the case that `ParseAttributes` folds), for a figure, an image in a line of text, and a diagram fence; a `dpi`
  is kept only for a PDF page, a slide, or a Visio page and only as a number from 36 to 1200, and `ReportBadDpi` reports
  another one as `PM0044` (not a number in range, or not used by that kind of picture, and that the dpi of the figure
  style is used). `ReportUnknownPictureAttributes` reports the other attributes (the bare words included) once for the
  picture as `PM0044`, a warning and an error when the targets are strict, naming them in the order and case written and
  listing what a picture takes; the ones that are PrintMark's (`width`, `height`, `alt`, `caption`, `#id`, a class, and
  `draw` on a fence) are not reported, an image that is written as text is not looked at, and the fragment of the
  address is left to CanvasNet, which reports a parameter that the kind does not use when the picture is drawn. An
  address with a scheme (two or more letters before the colon) is a remote image and is never fetched. A fenced block
  whose first word is a diagram language becomes a figure whose picture is the diagram text; the rest of the info string
  is read as attributes, and the code block (without options) is kept as the fallback.
- Inline images: `ConvertBlock` sets the flag `_inlineImages` only while it converts the text of a paragraph (a list
  item and a quotation hold paragraphs), and `ConvertImage` turns a local image under that flag into an `InlineImage`
  with the picture reference (path, kind, title) and the alternative text (the plain text of the alt, else the title,
  else none: a decorative picture). The attributes in braces after the image are read by `ConvertInlines`
  (`ApplyImageAttributes`: `width`, `height`, `alt`, the same `ReadSize` as for a figure, and the options of the
  picture, with the attributes that nothing reads reported as for a figure). A link sets the flag off while its content
  is converted, because a picture inside a link would need a clickable area of its own. In a table cell, a heading, a
  caption, a line block, a link, or with an empty or remote address the alternative text (or `[image]`) is written and
  `PM0002` is reported at the line of the image, a warning, or an error when the project is strict, so that a lost
  picture fails a strict build. The attributes after an image in a paragraph that also holds a span (the span pass) are
  still dropped.
- Tables: Markdig's pipe and grid tables become `TableBlock`: header rows are the rows Markdig marks as header, column
  alignment comes from the separator row, a cell keeps the inlines of its paragraphs (separated by hard breaks), the
  column span is kept, and block content in a cell is written as plain text once per table with `PM0001`. A row span
  is not supported (only column spans are promised): the cell stays in its own row and the fallback is reported once per
  table with `PM0001` (Info), naming the source and the line of the table. Relative
  column widths come from the separator row only when the longest line of the table is longer than 72 characters (the
  Pandoc rule: Pandoc sizes a pipe table whose lines fit the column width of 72 characters to its content and ignores
  its dashes, so a short table with distinct dashes also follows its content) and the dashes carry a ratio: Markdig
  turns every separator, `| --- | --- |` included, into percentages,
  so `SeparatorDashCounts` reads the dashes of every cell from the second line of the table in the source text (after a
  block quote or list indent, ignoring escaped pipes; a grid table, whose line starts with `+`, and a separator that has
  not one cell for every column give no counts and keep the percentages of Markdig). `SeparatorCarriesRatio` is false,
  and every column gets no relative width so that the content decides, when all counts are equal or all are at most
  three (`MaxNeutralDashes`); distinct counts (`|----|------------|`) are the explicit ratios.
  A paragraph that starts with `Table:` or `: ` directly before or after a table (and the table has no caption yet)
  is that table's caption, without the prefix and without a trailing `{#label}`.
- Admonitions: the text after the opening colons of a fenced div gives the kind (the first word, the `custom-style`, or
  the first class; lower case, spaces as hyphens) and an optional `title`.
- Comments: an HTML comment is dropped silently, both as a block and inside a line of text, because it is invisible by
  definition; every other HTML construct is reported. The visible text of an HTML block is what remains after the tags
  are removed (`StripTags`, each tag replaced by a space); the scan is aware of quotes, so a `>` inside a quoted
  attribute value (`title="a > b"`) does not end the tag, while a `>` in the text between tags is kept.
- Emphasis: one delimiter is emphasis, two are strong, more are strong around emphasis, and a tilde is strikethrough.
- Spans: `[text]{.class}` is a `Span` with the class and the converted content. Markdig's generic attributes cannot be
  used (they would read `{title}` in running text as an attribute and drop it, and do not attach to bracketed text), so
  the converter reads the notation itself. `ConvertInlines` first asks `MayHoldSpan` whether the literal text of a
  container, including the text that follows a bracket that Markdig left open (a `LinkDelimiterInline`), contains `]{`;
  a container that does not (nearly all of them) is converted by the plain path and the output of a document without
  spans is unchanged. Otherwise `TryConvertSpans` turns the container into atoms (each character of a literal, marked
  inert when Markdig says it was escaped, and every other inline as one atom; an open bracket is written back as its
  characters, so the text inside takes part and the bracket is kept), `FindSpans` matches each `]` followed by a valid
  attribute list `{...}` (see *Pandoc constructs*) with the closest open `[` (an empty span and a bracket without a
  partner stay text, and spans may nest; the `]` and every character of the list, the braces and the attributes, must be
  written without an escape, so `[x]\{.c}`, `[x]{\.c}`, and `[x]{.c\}` are text, which the reader sees as `[x]{.c}`),
  and `BuildSpans` converts the atoms, converting each other inline once and merging text as everywhere else. When no
  span is found nothing has been converted and the plain path runs. The pass works on the siblings of one container, so
  a span does not reach across the boundary of emphasis or a link, and the attributes after an image are still dropped.
  The anchor of a heading is made from the words without the markers (`AppendPlainText` skips them), so links to
  `#heading-text` keep working. No diagnostic is made here for a class that the theme does not define: it is found where
  the theme is known (layout, `PM0036`).
- Nesting limit: blocks nested deeper than 64 levels are cut off with a diagnostic so that hostile input cannot exhaust
  the stack.

#### Caption-aware definition lists (`PandocSyntax.cs`)

Pandoc writes the caption of a table as a paragraph that starts with a colon (`: Caption {#tbl:id}`), before or after
the table, and a definition as a colon line under its term. Markdig's definition list parser takes every colon line that
follows a paragraph, so with definition lists on, a caption after a pipe table swallowed the table as the term of a
definition, and a caption above a table that followed a paragraph became a definition of that paragraph. The extension
`PandocSyntaxExtension` replaces the parser (at its place in the pipeline) by `CaptionAwareDefinitionListParser`, a
subclass that declines a colon line when it is the caption of a table, so that the paragraph parser reads it, as it did
before definition lists were enabled, and `TryReadCaption` of the converter is unchanged. The line is a caption when:

- the paragraph before it is a pipe table (its second line is a pipe delimiter row and its first line has a pipe), with
  or without a blank line between them (with none, the colon line stays part of that paragraph, as it always did); or
- it is separated from the paragraph above it by a blank line (or follows no paragraph, in which case Markdig would not
  open a definition anyway) and a table follows it: the caption paragraph is read to its blank line, the blank lines are
  skipped, and the next line is a grid table border (`+-` or `+=`) or a row with a pipe that is followed by a pipe
  delimiter row. The lines are read from the text of the current line, which is the whole text of the document, because
  Markdig opens blocks one line at a time; inside a quotation the lines carry their prefix and a caption there is not
  recognized.

Every other colon line is a definition, so a glossary entry that has its definition directly under its term is never
taken for a caption, even with a table below it. A grid table is a block of its own before the colon line is seen, so a
caption after a grid table needs no rule. `Table:` captions never start with a colon and are unaffected.

#### Footnotes (`MarkdownParser.cs` and `PandocSyntax.cs`)

Markdig resolves `[^label]` through the link reference definitions of the document, so a reference becomes a
`FootnoteLink` that points to a `Footnote` block (the definition, a container of blocks that ends with an arrow back to
the reference). Markdig collects the referenced definitions in a group at the end of the document and leaves out those
that nothing refers to. The converter does not write the group. For each `FootnoteLink` it converts the blocks of the
definition again (so every reference is a note of its own, as in Pandoc when a label is used twice) into a `FootnoteRef`
with the label and the blocks, drops the empty paragraph that holds only the arrow, and keeps the blocks that a note can
hold (paragraphs, lists, quotations, code); a heading, table, figure, or box is written as a paragraph of its text and
reported (`PM0005`). While the blocks of a note are converted, a reference inside them is not made a note but written as
its label in brackets and reported. A definition belongs to the source that holds it, as the sources are parsed one by
one; the definitions that no reference uses are found after the conversion of the source among the link reference
definitions of its syntax tree (the footnote definitions are in them with no link) and each is reported on its line
(`PM0005`).

Two extensions of `PandocSyntaxExtension` complete the syntax:

- `InlineNoteParser` (an inline parser for the caret, placed before the emphasis parser so that it sees the caret first)
  reads `^[` and the text to the bracket that closes it (brackets nest, a backslash hides the next character, and a code
  span is skipped whole) as an `InlineNote` leaf with the raw text; a caret that is not followed by `[`, and a note
  that is never closed, are declined and read as before. The converter parses the text again with the same pipeline and,
  when the result is one paragraph, makes a `FootnoteRef` of its inlines (a note inside it is reported as above); any
  other result (a list, several paragraphs) is kept as the text of one paragraph, because the Pandoc note is inline
  content. The line of a diagnostic found in the note is that of the note.
- `AdjacentFootnoteParser` (an inline parser for the closing bracket, placed before the link parser) handles two
  references side by side. CommonMark reads `[a][b]` as a reference link with the label `b`, so Markdig made `[^a][^b]`
  one reference to `b` and lost the first note. When a closing bracket ends `[^label]` for a defined footnote and `[^`
  follows, the parser gives the bracket to the link parser of the pipeline with the text cut off after it, which closes
  it as the shortcut reference that it is; any other bracket is left alone, so `[text][label]` and undefined labels keep
  their meaning.

#### Numbered cross-references (`PandocSyntax.cs`)

`CrossReferenceParser` (an inline parser for `@` and `[`, placed first in the pipeline) reads the syntax of
pandoc-crossref. A bare reference is `@` and one of the prefixes `fig`, `tbl`, `sec`, `eq`, or `lst` (the first letter
may be a capital, which sets `Capitalize`), a colon, and a name of letters, digits, and underscores that may hold `-`,
`:`, `.`, `+`, and `/` inside it; punctuation at the end is not part of the name, so a sentence can end with a
reference. An at sign after a letter, a digit, or an underscore is part of an address and is declined. A bracket group
is read up to the closing bracket when no other bracket is inside and no `(`, `[`, or `{` follows it (a link, a
reference link, or a span stays as it is); its text is split at semicolons and each part must be an optional prefix text
(`Panel`), an optional minus sign (`SuppressPrefix`), the reference, and an optional suffix `, page` (`Page`), or the
whole group is declined. `CrossReferenceNode` carries the `ReferenceItem`s and the text as written; the converter makes
a `CrossReference` of it, except in the text of a link, where it becomes the typed text because a link cannot hold a
link. Any other `@word`, a citation such as `[@smith2020]`, a prefix without a name, and an escaped at sign are left to
Markdig and stay text. The labels are read where the construct has them: the trailing `{#id}` of a table caption
(`TryReadCaption`, before or after the table), the identifier among the attributes of an image or a diagram
(`ParseAttributes` keeps it under the key `#`), and the identifier of a code fence (`CodeOptions.Label`); a heading's
identifier is its anchor. The parser does not check that a label exists: that is the work of the layout.

#### TeX math (`TexMathSyntax.cs`)

`TexMathParser` (an inline parser that reacts to the dollar sign, placed before the emphasis parser by
`PandocSyntaxExtension`, so the underscores and stars of an equation are never emphasis) calls
`TexMathSyntax.TryRead`, which implements the `tex_math_dollars` rules of Pandoc, and makes a `TexMathNode` (the TeX
trimmed, whether it is display math, the math as typed, and the label). The built-in mathematics extension of Markdig is
not used, because its rules differ (it accepts a space after the opening sign and ignores a digit after the closing
one). The rules:

- Inline math is `$...$`. The opening sign must have a character that is not white space directly to its right. The
  first dollar sign after it that is not escaped decides: it must have a character that is not white space directly to
  its left and must not be followed by a digit, and when it does not qualify there is no math at all (nothing further
  on is looked for), so `costs $5 and $6` and `$20,000 and $30,000` stay text. A backslash inside the math escapes the
  next character, so `\$` belongs to the equation; outside math Markdown has already read `\$` as a plain dollar sign.
- Display math is `$$...$$`, with no rule about white space, and may span the soft line breaks of its paragraph; its
  text must not be empty. After blanks it may be followed by an attribute block that holds only an identifier with the
  prefix `eq:` (`{#eq:energy}`, with the letters, digits, and marks that a cross-reference accepts in a name), which is
  the label of the numbered equation; any other attribute block stays text after the equation.
- A dollar sign that opens no math is text; inside a code span or a code block nothing is looked at, because the code
  parser takes the span first. The search for the closing sign is bounded, so a hostile text of many dollar signs and
  escapes is read in linear time.

The converter makes an `InlineMath` of each node (the TeX, the display flag, the source as typed, the label, and the
line) and records that the sources hold math (`ParseResult.HasMath`). `AddParagraph` splits a paragraph that holds a
display equation at the top level of its inlines into the text before it, a `MathBlock`, and the text after it; the
breaks and blanks around the equation belong to neither part, and an equation that stands alone in its paragraph is
only the block. A labeled equation keeps its label in the block, and the source of a `MathBlock` is the math as typed
without the attribute block, because the layout writes the number. A display equation in a heading, a table cell, a
caption, a term, link text, or inside emphasis stays an inline (there is no block to split), and the layout sets it as
inline math. The text of the inline is its source as typed (`InlineMath.PlainText`), which is what the places that only
hold plain text read, and the anchor of a heading is made from that text, so the anchor and the text agree. The layout
draws the math wherever it lays text out.

With `math` false the pipeline has no `TexMathParser` (a second shared pipeline), also for the text that is parsed
again (a footnote, a table cell), so the dollar signs are text, emphasis inside them is read as emphasis, and nothing is
reported.

#### Diagram fences in the Pandoc brace form (`TryConvertDiagram`)

A fence whose info string starts with `{` is read as an attribute block (`ParseAttributes` over the info and the
arguments, whose braces are removed): its classes are the keys that start with a dot, and the first class that names a
diagram language (`DiagramKind`: `mermaid`, `plantuml`, `puml`, `vega-lite`, `vegalite`, `vl`, `mathml`, `mml`,
`openscad`, `scad`, in any case; a model only with the class or the word `draw`, otherwise the block stays code) makes
the block the same `FigureBlock` that the plain form gives, with the caption, the size, the alternative text, and the
label (`#`) from the braces and the code block as the fallback. A brace fence with no such class stays code (its
language is the first class, as before). The keys other than the classes, the label, `draw`, the picture options, and
`caption`, `alt`, `width`, and `height`: `imageClass` and `format` are the attributes that only a Pandoc filter reads,
and they are reported once for the block as `Info` with `PM0014` (they never fail a strict build); any other key is an
attribute that nothing reads and is `PM0044`, as for an image (`ReportUnknownPictureAttributes`). The `background` of
the Pandoc filter is an option of the picture that is applied, not an ignored attribute. A diagram in a footnote is
replaced there by its text (`KeepNoteBlocks`), and that is also reported as `PM0026`, a warning, and an error when the
targets are strict.

A `mathml` (or `mml`) fence is the same `FigureBlock` with the extension `.mml`: the MathML text is the picture, so
CanvasNet draws it exactly as it draws an `.mml` file, with the picture options (`display`, `width`, `alt`, `caption`).
The default alternative text is "MathML equation" and an unknown attribute is reported against "a MathML equation".
MathML that CanvasNet cannot draw (a syntax error, or an empty fence) is `PM0026` and shows the code block, and the
layouter names the figure "The equation (.mml)" in its messages (`BlockLayouter.Describe`).

#### Included files (`MarkdownParser.Include.cs` and `IncludeReader.cs`)

A fenced code block whose attributes have `include="path"` (`TryConvertInclude`, tried before `TryConvertDiagram`, so a
fence that names a diagram language is still a listing) is a listing of that file. The attributes are read as for any
fence (`ReadFenceAttributes`: the first word is the language, or the first class of a Pandoc brace form), so the options
are those of `ReadCodeOptions` (`caption`, `#lst:id`, `line-numbers`, `start`, `highlight`, `font-size`, `wrap`), and
the language is the fence's, else the one of the extension of the file (`FileKinds.LanguageOf`). `IncludeReader.TryRead`
resolves the path against the folder of the including source (`ProjectPaths.TryResolve`, as an image is) and opens it
through the resolver of the content with the limits of the options (`TryOpen`, with no base location, so that the
resolver alone decides: the roots, the link mode, and the limits), and decoding the bytes with `TextDecoder` (UTF-8 with
a byte order mark honored; UTF-16 and UTF-32 with a mark converted; see *Text inputs* of the Compiler design). No
decision looks at the text of the path. The file is never parsed and never searched for includes, so there is no
recursion, and the line endings are made line feeds and the trailing blank lines are dropped, as for any code block.
When the decoding found that the file is not clean text, `TryConvertInclude` reports `PM0055` at the file and the line
of the fence with the included file named and the line and byte offset in it (a warning, an error when the targets are
strict), or the note `PM0056` for a converted file; the text is still shown, with U+FFFD for each invalid byte.

Everything that goes wrong is `PM0053` at the line of the fence, a warning (an error when the targets are strict, like
`PM0002`): an empty `include`, or a file that is missing, refused, or has no resolver (the block is left out); a body of
the fence (ignored); a language that `CodeHighlighter.IsKnown` refuses (plain text); a `lines` that is not a list of
ranges (`LineSpec.TryParse` refuses it; the whole file is shown); a range past the end of the file, or a choice of no
line (`LineSpec.Select`, which cuts the range, or shows the whole file). A fence with no `include` is converted as it
always was, and a language it names is never checked.

`LineSpec` (of the DocumentModel unit, which also reads the ranges of a typed file) reads the ranges of `lines` and
`highlight`: a comma-separated list of one-based numbers and `from-to` ranges (decimal digits only, `to` not below
`from`, white space around an item ignored). `Select` marks the chosen lines in a bit array of the file's line count, so
the lines are in file order once each however the ranges overlap, and it reports a range that is cut or that starts past
the end. The lines of `highlight` and the numbers of `start` always count the lines that are shown, from the first
number of the listing, as on any fence; they do not count the lines of the file.

#### Anchors of other files (`ResolveRelative`)

Every source is registered before any is converted, so the anchors of all files are known when a link is
converted. The parser keeps the names of the sources in document order (`_anchorOrder`, filled as the sources are
registered), so the order never depends on a dictionary. A link that has no path (`#anchor`) and is not found in the
table of its own file is looked up in the tables of the other files, in that order, when `LinkTargets.DocumentWide` is
set: one table that has the anchor
(`AnchorTable.TryFind`, so by exact anchor, the automatic anchor of a heading with a custom identifier, then ignoring
case) gives its destination (the destination names carry the position of the file, so they are unique in the document).
Two or more tables give, when `LinkTargets.FirstAnchorWins` is set, the destination in the first of them (what Pandoc
does) with no diagnostic; otherwise no destination, `PM0043` with the names of the files and the sentence "Pandoc would
link to the one in" the first of them (with the two remedies, `file.md#anchor` and `x-printmark: {anchors: first}`), and
the `PM0028` that was always reported.
A link that names a file is never looked up in other files.

#### Pandoc constructs

The constructs that Markdig does not know are read by the Pandoc part of the converter (`MarkdownParser.Pandoc.cs`); the
main file only calls it where a construct can occur, so a document without them is converted exactly as before.

- Fancy lists: before Markdig sees a source, `PandocPreprocessor.Run` rewrites the Pandoc list markers to ordinary ones
  of the same width and returns the style of each list by the line of its first item. `ConvertList` reads the style by
  the line of the Markdig list (`ApplyListStyle`) and sets the numbering, delimiter, and start value of the `ListBlock`;
  an ordinary list is not in the table and keeps the decimal numbering with a period. Because no line or column moves,
  `_text`, the line numbers of diagnostics, and the nested blocks of the items are those of the source. A paragraph that
  starts with a marker that could start a sentence (`(a) is a sentence.`) is not rewritten unless a second item follows,
  so it reaches Markdig, and the document, as the paragraph it is.
- Heading attributes: `AnchorTable.Add` splits the trailing attribute block from the plain text of the heading when the
  anchors are registered (`AnchorSlug.SplitAttributes`: `#id`, `.class`, `key=value` with an optionally quoted value,
  and a lone `-` as the class `unnumbered`; anything else, such as `{Placeholder}`, makes the braces text) and keeps the
  attributes with the anchor. `ConvertBlock` removes the same block from the last text of the heading and
  `ApplyHeadingAttributes` sets `Numbered` (false for `unnumbered`), `Listed` (false for `unlisted`), and `Classes` (all
  the classes, so the layout can read `appendix`; the class `appendix` below level 1 is reported as `PM0042`). A class
  that is none of these, and every `key=value` pair, is dropped and reported once for each name in a source as `PM0051`
  with the severity Info (never an error, also in strict mode, because the printed text does not change).
- Page breaks: a paragraph whose first inline is a backslash text or an HTML tag, or an HTML block, is read as raw text
  (`RawText`: the literals and the tags only); when its lower-case text without white space is one of `\newpage`,
  `\pagebreak`, `\clearpage`, `<pagebreak/>`, or `<pagebreak></pagebreak>` the block is a `PageBreak`. A marker with
  other text around it is not, so no text is dropped.
- Line blocks: a paragraph whose first text is `|` followed by a space (or `|` alone on its line, which Markdig may
  split into two literals) is converted as usual; the converted inlines are cut at the soft and hard breaks, every part
  that starts with a bar starts a line (the bar and one space are removed, further leading spaces become no-break
  spaces, which the line breaker does not drop), any other part continues the line before it, and the lines are joined
  by `HardBreak`, the same structure that `<br>` makes. A break inside emphasis is not cut (a documented limit).
- Span attribute lists: `TryReadMarker` reads the characters between `{` and `}` as an attribute list with the parser of
  the heading attributes (a lone `-` is not an attribute here). The first class is the class of the span; an identifier,
  a `key=value` pair, and further classes are dropped and reported as `PM0051` (Info) once for each name in a source; a
  list without a class makes the brackets and the list markup only, and the content is written as plain inlines. Braces
  that hold no attribute (`{field}`) are not a marker.
- Simple, headerless, and multiline tables: `PandocPreprocessor.Run` replaces the lines of such a table by one
  placeholder line and returns the cells, alignment, and widths by the number in the placeholder. A paragraph whose only
  inline is a literal that reads as a placeholder of this source (`FindTable`) is converted by `TryConvertTable`, which
  is called from `TryConvertPandocParagraph`, to a `TableBlock`: the columns take the alignment, and the relative widths
  of the dashes only for a multiline table and for a table whose longest line is more than 72 characters (the rule of
  pipe tables); the header row is empty for a headerless table. Every cell goes through `ConvertFragment`, which parses
  the text of the cell with the shared pipeline and converts the inlines of its paragraph with the usual inline code, so
  emphasis, links, code, spans, and `<br>` work in a cell; a cell that Markdig reads as another block (a number sign, a
  bullet, a quotation mark at its start) is kept as text, and a reference-style link in a cell finds no definition,
  because the cell is parsed on its own. The fragment is converted with a line base (`_lineBase`), so that a diagnostic
  names the line of the row in the source. A caption paragraph beside the placeholder is attached by the existing
  caption code, which treats the placeholder paragraph like a Markdig table (`IsTable`).
- Text that looks like a table and is none: each `PandocTableProblem` that the preprocessor returned is reported by
  `ReportUnrecognizedTables` as `PM0050` at its line, as a warning, and as an error when the `Strict` flag of the link
  targets is set (like an unresolved link). The text stays in the blocks as the Markdown parser read it.

#### Cancellation

`Parse` takes an optional `CancellationToken` (the token of the compilation, `CompileControl.Token`). It checks the
token before it parses each source, before it registers the headings of each source, and before it converts each source
(the conversion reads the files that fenced `include=` blocks name), so a document of many sources stops at the next
source with an `OperationCanceledException` and no result. Nothing in the parser catches it. The check before the parse
of each source is one of the five checkpoints with a name: `Parse` has an optional `Action<string>? checkpoint`
(internal, `null` in every real call, given by `CompileCore` from `CompileControl.Checkpoint`) that is called with
`CompileControl.Checkpoints.ParseSource` just before that check, so a test can cancel exactly there.

### Error Handling

Markdown has no syntax errors, so the parser reports only argument misuse by exceptions. Markdig itself refuses text
that nests beyond its own limit with an `ArgumentException`; the parser catches exactly that, keeps the whole source as
one code block, and reports it (`PM0007`), so one pathological file never stops a document. Every other problem is a
diagnostic with the severity given in the table above (`Warning` unless stated; `Info` for table content; `Error` for a
link target that cannot be resolved in strict mode, `PM0006`, `PM0028`, and `PM0043`) that carries the source name and
the one-based line; nothing is logged or printed by the unit. TeX math never causes a diagnostic here: a dollar sign
that does not follow the rules is text, and math that cannot be drawn is reported by the layout (`PM0045`). The file
of an `include=` fence is read through the resolver, so a refusal of the file scope is a diagnostic (`PM0053`), never an
exception: `IncludeReader` catches a `PathException`, an `IOException`, and an `UnauthorizedAccessException`.

### Dependencies

- **Markdig** (runtime OTS): syntax tree for the source text; see *Markdig Integration Design*.
- **DocumentModel**: the model types the parser produces, and `LineSpec` for the ranges of `lines`.
- **PandocPreprocessor**: the rewritten text, the styles of the fancy lists, the Pandoc tables, and the table problems.
- **Compiler**: the `MarkdownSource` input type and the `Diagnostic` type with its codes.
- **AnchorSlug** and **LinkTargets** (Navigation subsystem): the anchors of headings and the lookup of link targets.
- **Theme** (`Theming.Length`): the type of a requested picture size.
- **ProjectFile** (`ProjectPaths`, `FileKinds`): resolving the path of a link or of an included file against the folder
  of the file that holds it, and the language of the extension of an included file.
- **CodeHighlighter**: `CodeHighlighter.IsKnown`, for the language of an included file.
- **FileScope** (Shared Package): `IncludeReader` opens the file of an include through the resolver of the content.

### Callers

The Compiler unit calls `MarkdownParser.Parse` with the sources of a compilation (and the `IncludeReader` of the content
resolver), and the ProjectLoader unit calls it to obtain the front matter of the sources.
