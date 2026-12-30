## DocumentModel

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The DocumentModel unit is the format-independent description of a document that every stage after parsing consumes. Its
source files are `DocumentModel.cs` and `LineSpec.cs` (the line ranges of a listing). (The public report types and the
stable diagnostic codes belong to the Compiler unit; see *Compiler Design*.)

### Purpose

The unit exists so that parsing, layout, and rendering never see each other's types: the parser fills the model, layout
reads it, and each stage handles the block and inline kinds it knows, so a stage never needs the kinds that do not
concern it.

### Data Model

All model types are immutable records in the `DemaConsulting.PrintMark` namespace and internal to the assembly.
Collections are exposed as read-only lists, and each type takes its own copy of every collection it is given: in the
constructor and when a variant is derived with `with` (a record's `init` accessor copies the list that is set), and an
attribute bag is copied into a frozen dictionary. This includes the lists that are easy to overlook: the
`Highlight` ranges of `CodeOptions` and the `Blocks` of an `Admonition`, which keep a private backing field that is
filled by `ReadOnlyCopy` in the constructor and in the `init` accessor, exactly as the lists of the other types. A
producer that changes its own list after handing it over therefore cannot change the model, so a model that one stage
hands to the next cannot change underneath it. The copies are made by the internal helper `ReadOnlyCopy` in the same
file.

| Type | Kind | Fields |
| --- | --- | --- |
| `Document` | Root | `SourceNames`, `Blocks` |
| `Block` | Abstract base | `SourceName`, `Line`, `Attributes` |
| `Heading` | Block | `Level`, `Content`, `Id`, `Anchor`, `Destination`, `TitleStyle`, `Classes`, `Numbered`, `Listed` |
| `Paragraph` | Block | `Content` |
| `ListBlock` | Block | `Ordered`, `StartNumber`, `Tight`, `Items`, `Numbering`, `Delimiter` |
| `ListItem` | Block | `Blocks`, `Task` |
| `DefinitionList` | Block | `Items` |
| `DefinitionItem` | Value | `Terms`, `Definitions` |
| `DefinitionTerm` | Value | `Content` |
| `DefinitionBody` | Value | `Blocks` |
| `BlockQuote` | Block | `Blocks` |
| `CodeBlock` | Block | `Text`, `Language`, `Options` |
| `CodeOptions` | Value | `FontSize`, `LineNumbers`, `FirstLine`, `Highlight`, `Wrap`, `Caption` |
| `Admonition` | Block | `Kind`, `Title`, `Blocks` |
| `ThematicBreak` | Block | none |
| `PageBreak` | Block | none |
| `TableBlock` | Block | `Columns`, `Header`, `Body`, `Caption` |
| `FigureBlock` | Block | `Picture`, `Alt`, `Caption`, `Fallback` |
| `IInline` | Interface | `PlainText` |
| `TextRun`, `CodeSpan` | Inline | `Text` |
| `Emphasis`, `Strong`, `Strikethrough` | Inline | `Content` |
| `Superscript`, `Subscript` | Inline | `Content` |
| `FootnoteRef` | Inline | `Label`, `Blocks` |
| `CrossReference` | Inline | `Items` (`ReferenceItem`), `Text` |
| `Span` | Inline | `ClassName`, `Content` |
| `InlineImage` | Inline | `Picture`, `Alt` |
| `InlineMath` | Inline | `Tex`, `Display`, `Source`, `Label`, `Line` |
| `MathBlock` | Block | `Tex`, `Source`, `Label` |
| `Link` | Inline | `Uri`, `Destination`, `Content` |
| `SoftBreak`, `HardBreak` | Inline | none |

What the fields hold:

- `Block.Line` is one-based, and `Attributes` is an optional bag of extension attributes that is empty by default.
- `Heading.Level` is 1 to 6 as written; `Id` is unique and non-empty, made from the text; `Anchor` and `Destination` are
  optional (see *Destinations* below). `Classes` are the classes of the attribute block after the heading (empty by
  default, a read-only copy); `StartsAppendices` is true for a level-1 heading with the class `appendix`. `Numbered` is
  true unless the heading was written with `{-}` or `{.unnumbered}`
  (it then takes no section number and does not advance the numbers), and `Listed` is true unless it was written with
  `{.unlisted}` (the table of contents then leaves it out; the outline and the bookmarks keep it). `TitleStyle` is the
  name of the style that draws the heading in place of the style of its level (`revisions-title` or `signatories-title`
  for the title of a generated part) and is null for every heading of the parser; it changes no level, number, or entry.
- `ListBlock.Numbering` (`Decimal`, `LowerAlpha`, `UpperAlpha`, `LowerRoman`, `UpperRoman`) and `Delimiter` (`Period`,
  `OneParen`, `TwoParens`) say how the markers of a numbered list are written; the defaults, `Decimal` and `Period`,
  are those of an ordinary Markdown list, and `StartNumber` is the value of the first item whatever the numbering.
- `PageBreak` has no content: the block that follows it starts a new page.
- `CodeBlock.Text` has its lines joined by line feeds; `Language` is null when none was written; `Options` (a
  `CodeOptions`) is null when the fence had no attributes that code blocks use. `CodeOptions.Highlight` is a list of
  `LineRange` values (both ends included, counted from 1), and `Wrap` is null for the default.
- `Admonition.Kind` is lower case and `Title` is null for the title of the style.
- `TableBlock.Columns` holds a `TableColumnInfo` (a `ColumnAlign` and an optional relative width) for each column; the
  `Default` alignment says that the source gives the column none, so that the table style decides (`align`, then left);
  `Header` and `Body` are lists of `TableRowData`, each a list of `TableCellData` (inline
  content and a `ColumnSpan` of at least one); `Caption` is a list of inlines, or null.
- `FigureBlock.Picture` is a `PictureRef` (a file `Path` without its fragment, or the inline diagram `Text`; the
  `Extension` that gives the kind; the `Title`; the requested `Width` and `Height`; the `Fragment` after the first `#`
  of the address, as written; the `Options`, the picture parameters written after the image; `DisplayPath`, the address
  for messages); `Caption` is empty for a figure without a caption; `Fallback` is the code block of a diagram that
  cannot be drawn, else null. `PictureRef.ReadSize(text)` reads a width or a height as written (pixels, or a length with
  a unit or a percentage, above zero), for the attributes of an image and for the `width` of a typed figure, and
  `TryReadDpi` reads a resolution from 36 to 1200. A figure that a picture file of a project makes (see *Compiler
  Design*) is a `FigureBlock` of this kind with a `Path` that is the file name and no fallback.
- `Link.Uri` is the normalized absolute address, empty for an internal link; `Destination` names the destination of a
  heading of the document and is null for a link to an address.
- `Span.ClassName` is the class of a character style (a letter followed by letters, digits, underscores, and hyphens);
  the model does not know whether the theme defines it. The `Content` of a span is copied and its `PlainText` is the
  plain text of the content, so the words of a document are the same with and without spans.
- `ListItem.Task` is a `TaskState`: `None` for an ordinary item, `Unchecked` for `- [ ]`, and `Checked` for `- [x]`; a
  task item shows a box in place of its bullet or number, and its blocks are the text after the box.
- `DefinitionList.Items` holds one `DefinitionItem` for each term (or run of terms that share their definitions). An
  item has one `DefinitionTerm` for each line of terms (inline content) and one `DefinitionBody` for each definition (a
  list of blocks, so a definition may hold several paragraphs, lists, and code). The item and its two parts are plain
  values and copy their lists like the blocks do.
- `Superscript` and `Subscript` hold the raised and the lowered inline content; their `PlainText` is the text of the
  content, so the words of a document are the same with and without them.
- `FootnoteRef` is the reference to a footnote with its note: `Label` is what the author wrote (empty for an inline
  note) and `Blocks` the content of the note (a copy, like the lists of the other types). Its `PlainText` is empty,
  because the number is not the author's text and the note is not part of the sentence, so heading identifiers, titles,
  and the entries of the table of contents do not include notes. A definition that is used twice is two references with
  equal content.
- `CrossReference` is a numbered reference such as `@fig:boot` or `[@fig:a; @fig:b]`: `Items` are the references in the
  order written (a copy), each a `ReferenceItem` of a `LabelKind` (`Figure`, `Table`, `Section`, `Equation`, `Listing`),
  the name without its prefix, and the flags of the written form; `Text` is the reference as typed. Its `PlainText` is
  the typed text, because the model does not know the numbers (the layout writes them); the heading identifier is made
  from that text. `TableBlock.Label`, `FigureBlock.Label`, and `CodeOptions.Label` hold the identifier as written
  (`tbl:timing`), or null.
- `InlineImage.Picture` is a `PictureRef` of a local file (its `Width` and `Height` are the size of the attributes
  written after the image, or null) and `Alt` is the alternative text, empty for a decorative picture; its `PlainText`
  is the alternative text, so the words of a sentence are the same whether the picture is drawn or written as text.
- `InlineMath` is TeX math inside running text as the Pandoc rules of `tex_math_dollars` read it: `Tex` is the text
  between the dollar signs (trimmed), `Display` tells whether it was written with two dollar signs on each side, and
  `Source` is the math as typed, with its dollar signs; the `PlainText` is `Source`, so where only plain text is held
  (the bookmarks, the title of the document, the alternative text of an element, the running header and footer, the
  title of a label, an anchor) the text is what the author typed, and the identifier of a heading is made from it; the
  layout draws the math wherever it lays inline content out as text (a heading, a table cell, a caption, a term, a link,
  and the table of contents). `Label` (`eq:energy`, or null) and `Line` (one-based, 0 when unknown) belong to a display
  equation that stays an inline, which is one in a heading, a cell, a caption, a term, a link, or inside emphasis.
  `InlineText.ContainsMath(content)` tells whether content holds math at any depth, so that a place can keep to its
  plain text when it has none.
- `MathBlock` is a display equation on a row of its own (the parser splits the paragraph around it): `Tex`, `Source`
  (the math as typed with its double dollar signs, which stands where the equation cannot be drawn), and `Label`, the
  identifier as written (`eq:energy`) of a numbered equation or null for an equation without a number. Its `SourceName`
  and `Line` are those of every block.
- Destinations: a heading carries the `Anchor` that links use to name it (the GitHub slug, or a custom identifier) and
  the name of its `Destination`; both are null for a heading that was not made by the parser.
The model has no report types of its own; the stages report problems with the `Diagnostic` of the Compiler unit.
Invariants: a block's line is at least one; a heading's level is 1 to 6; a link has either an absolute `http`, `https`,
or `mailto` address in ASCII form or a destination; a table has at least one row; a table cell spans at least one
column.

### Key Methods

#### InlineText.ToPlainText(inlines)

Returns the text a reader would see for a list of inlines, ignoring formatting: the concatenation of the `PlainText` of
each inline in order. Text and code spans return their text, formatting and links return the plain text of their
content, and a soft or hard break returns a single space so that words on either side stay apart. Precondition:
`inlines` is not null. Used for heading identifiers, the title of a document, captions, alternative text, and the text
fallbacks of unsupported constructs.

#### Derivation with `with`

The records are changed only by creating a modified copy (`block with { Level = 2 }`); the original is never altered.
This is the mechanism by which later stages derive variants without affecting data that other stages still hold.

#### LineSpec.TryParse(text, out ranges, out problem) and LineSpec.Select(text, ranges)

`TryParse` reads the `lines` or `highlight` of a listing: a comma-separated list of items, each a one-based line number
or a range `first-last` (decimal digits only, at least 1, `last` not below `first`, white space around an item ignored).
Anything else (an empty item, `0`, a sign, a backwards or open range, three numbers, a word, a number over the integer
range) refuses the whole text with a message that shows the accepted form and the text, and gives no range. `Select`
chooses lines from the text of a file (line feeds only, no trailing line feed): with no range it returns the whole text;
otherwise it marks the chosen lines in an array of the file's line count, so that the lines come in file order once each
however the ranges overlap, cuts a range that runs past the end, ignores one that starts past it, and when no line is
chosen returns the whole text. It returns the chosen text, the number in the file of the first line chosen, and a
message when a range was cut or past the end or when nothing was chosen. Both are pure functions; the callers (the
`ProjectLoader` for the `lines` of a typed file, `MarkdownParser` for the `lines` of an include fence, `FileEntryReader`
for `lines` and `highlight`) decide the severity and the place of the report.

### Error Handling

The model types hold no logic that can fail except `ToPlainText`, which rejects a null argument with
`ArgumentNullException`, and the copying of collections, which rejects a null collection with `ArgumentNullException`.
Invariants such as the range of a heading level are guaranteed by the producer (the parser)
rather than re-checked in every constructor, because the types are internal and only the parser creates them.

### Dependencies

The unit uses the .NET base class library, and the `Length` value of the Theme unit for the requested size of a picture.
(`FrozenDictionary` provides the shared empty attribute bag.)

### Callers

`MarkdownParser` creates the model; `GeneratedParts` of the Compiler unit creates the model of a revision history. Later
stages (layout, rendering, and the compiler) read it.
