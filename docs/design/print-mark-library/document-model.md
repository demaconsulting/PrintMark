## DocumentModel

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The DocumentModel unit is the format-independent description of a document that every stage after parsing consumes. Its
source file is `DocumentModel.cs`. (The public report types and the stable diagnostic codes belong to the Compiler unit;
see *Compiler Design*.)

### Purpose

The unit exists so that parsing, layout, and rendering never see each other's types: the parser fills the model, layout
reads it, and each stage handles the block and inline kinds it knows, so a stage never needs the kinds that do not
concern it.

### Data Model

All model types are immutable records in the `DemaConsulting.PrintMark` namespace and internal to the assembly.
Collections are exposed as read-only lists, and each type takes its own copy of every collection it is given: in the
constructor and when a variant is derived with `with` (a record's `init` accessor copies the list that is set), and an
attribute bag is copied into a frozen dictionary. A producer that changes its own list after handing it over therefore
cannot change the model, so a model that one stage hands to the next cannot change underneath it. The copies are made by
the internal helper `ReadOnlyCopy` in the same file.

| Type | Kind | Fields |
| --- | --- | --- |
| `Document` | Root | `SourceNames` (in order), `Blocks` (all top-level blocks, in reading order) |
| `Block` | Abstract base | `SourceName`, `Line` (one-based), `Attributes` (optional extension attributes, empty) |
| `Heading` | Block | `Level` (1 to 6, as written), `Content` (inlines), `Id` (unique, non-empty, from the text) |
| `Paragraph` | Block | `Content` (inlines) |
| `ListBlock` | Block | `Ordered`, `StartNumber`, `Tight`, `Items` |
| `ListItem` | Block | `Blocks` (so items can hold paragraphs, nested lists, and code) |
| `BlockQuote` | Block | `Blocks` |
| `CodeBlock` | Block | `Text` (lines joined by line feeds), `Language` (first word of the info string, or null) |
| `ThematicBreak` | Block | none |
| `IInline` | Interface | `PlainText` |
| `TextRun`, `CodeSpan` | Inline | `Text` |
| `Emphasis`, `Strong`, `Strikethrough` | Inline | `Content` (inlines) |
| `Link` | Inline | `Uri` (normalized absolute address), `Content` |
| `SoftBreak`, `HardBreak` | Inline | none |

The model has no report types of its own; the stages report problems with the `Diagnostic` of the Compiler unit.
Invariants: a block's line is at least one; a heading's level is 1 to 6; a link's address is an absolute `http`,
`https`, or `mailto` address in ASCII form.

### Key Methods

#### InlineText.ToPlainText(inlines)

Returns the text a reader would see for a list of inlines, ignoring formatting: the concatenation of the `PlainText` of
each inline in order. Text and code spans return their text, formatting and links return the plain text of their
content, and a soft or hard break returns a single space so that words on either side stay apart. Precondition:
`inlines` is not null. Used for heading identifiers, the title of a document, and the text fallbacks of unsupported
constructs.

#### Derivation with `with`

The records are changed only by creating a modified copy (`block with { Level = 2 }`); the original is never altered.
This is the mechanism by which later stages derive variants without affecting data that other stages still hold.

### Error Handling

The model types hold no logic that can fail except `ToPlainText`, which rejects a null argument with
`ArgumentNullException`, and the copying of collections, which rejects a null collection with `ArgumentNullException`.
Invariants such as the range of a heading level are guaranteed by the producer (the parser)
rather than re-checked in every constructor, because the types are internal and only the parser creates them.

### Dependencies

N/A - the unit uses only the .NET base class library. (`FrozenDictionary` provides the shared empty attribute bag.)

### Callers

`MarkdownParser` creates the model. Later stages (layout, rendering, and the compiler) read it.
