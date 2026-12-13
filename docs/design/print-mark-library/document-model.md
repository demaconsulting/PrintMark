## DocumentModel

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The DocumentModel unit is the format-independent description of a document that every stage after parsing consumes,
together with the diagnostic type that every stage uses to report problems. Its source files are `DocumentModel.cs`
(the model), `Diagnostic.cs`, `DiagnosticSeverity.cs`, and `DiagnosticCodes.cs` (the report types).

### Purpose

The unit exists so that parsing, layout, and rendering never see each other's types: the parser fills the model, layout
reads it, and later steps (tables, images, a table of contents, code highlighting) add new kinds without touching the
stages that do not need them. The report types sit here because they are the shared vocabulary of all stages: a
diagnostic is created by the parser today and by layout and rendering later.

### Data Model

All model types are immutable records in the `DemaConsulting.PrintMark` namespace and internal to the assembly.
Collections are read-only lists; a producer must not change a list after handing it over.

| Type | Kind | Fields |
| --- | --- | --- |
| `Document` | Root | `SourceNames` (in order), `Blocks` (all top-level blocks, in reading order) |
| `Block` | Abstract base | `SourceName`, `Line` (one-based), `Attributes` (reserved for later steps, empty) |
| `Heading` | Block | `Level` (1 to 6, as written), `Content` (inlines), `Id` (unique, derived from the text) |
| `Paragraph` | Block | `Content` (inlines) |
| `ListBlock` | Block | `Ordered`, `StartNumber`, `Tight`, `Items` |
| `ListItem` | Block | `Blocks` (so items can hold paragraphs, nested lists, and code) |
| `BlockQuote` | Block | `Blocks` |
| `CodeBlock` | Block | `Text` (lines joined by line feeds), `Language` (or null) |
| `ThematicBreak` | Block | none |
| `IInline` | Interface | `PlainText` |
| `TextRun`, `CodeSpan` | Inline | `Text` |
| `Emphasis`, `Strong`, `Strikethrough` | Inline | `Content` (inlines) |
| `Link` | Inline | `Uri` (normalized absolute address), `Content` |
| `SoftBreak`, `HardBreak` | Inline | none |

The report types are public: `Diagnostic` (`Severity`, `Code`, `Message`, `Source`, `Line`), `DiagnosticSeverity`
(`Info`, `Warning`, `Error`, ordered by seriousness), and the internal `DiagnosticCodes` (the stable code constants,
`PM0001` to `PM0007` for the parser and `PM0008` for layout). Invariants: a block's line is at least one; a heading's
level is 1 to 6; a link's address is an absolute `http`, `https`, or `mailto` address in ASCII form; diagnostic codes
have the shape `PM` followed by four digits and are never reused for another kind of problem.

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
`ArgumentNullException`. Invariants such as the range of a heading level are guaranteed by the producer (the parser)
rather than re-checked in every constructor, because the types are internal and only the parser creates them.

### Dependencies

N/A - the unit uses only the .NET base class library. (`FrozenDictionary` provides the shared empty attribute bag.)

### Callers

`MarkdownParser` creates the model and the parser diagnostics. Later stages (layout, rendering, and the compiler) read
the model and create or collect diagnostics. The public report types are also consumed by library users and by the
command-line tool.
