## CodeHighlighter

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The CodeHighlighter unit colors code by cutting it into tokens: a small tokenizer, with no dependency on a package, for
C#, PowerShell, JSON, YAML, and XML. It is deliberately approximate, never fails, and never changes the text. Its source
files are `Highlighting/CodeHighlighter.cs` (the entry points and the cutting into lines), `CodeToken.cs` (the kinds
and the token), `GenericScanner.cs` and `Languages.cs` (the scanner that C#, PowerShell, and JSON share, and the tables
that define them), `YamlScanner.cs`, and `XmlScanner.cs`.

### Purpose

The unit lets code blocks in a document show keywords, strings, comments, and so on in different colors, without a
syntax highlighting package: the languages that technical documents show are few, a reader needs only the lexical
classes of the text, and a package would add a dependency (and its licenses, updates, and risk) for a small gain. The
unit only classifies text; it does not know colors (the theme maps a kind to a color, see *Theme Design*) or layout (see
*BlockLayouter Design*).

### Data Model

All types are in the `DemaConsulting.PrintMark.Highlighting` namespace, internal to the assembly, and immutable.

| Type | Meaning |
| --- | --- |
| `TokenKind` | the kind of a piece of code; the values are listed below |
| `CodeToken` | the `Text` of a piece of one line (never contains a line feed) and its `Kind` |
| `TokenSpan` | an offset, a length, and a kind: a stretch of the whole text that a scanner found |
| `LanguageDefinition` | for the generic scanner: dialect, keywords, types, case, comments, strings, directives |
| `StringRule` | how a string literal opens, closes, escapes, doubles its closing quote, and spans lines |

The kinds are `Plain` (text with no special meaning), `Keyword`, `Type` (a type name or a command), `String`,
`Comment`, `Number`, `Preprocessor` (a directive, an attribute, or an anchor), `Property` (a key of JSON or YAML, an
attribute name of XML), `Tag` (an element name of XML), `Variable` (PowerShell), and `Punctuation`.

The language names that the unit knows are `csharp`, `powershell`, `json`, `yaml`, and `xml`. The unit has no state
beyond these constant tables, which are immutable (the keyword, type, operator, and verb tables are frozen sets, and the
comment and string tables of a `LanguageDefinition` are immutable arrays, so nothing can change them through the shared
instances); all methods are pure functions and safe for concurrent use.

### Key Methods

#### CodeHighlighter.Canonical(language)

Maps the language written after a code fence to one of the five names, or to null when it is not known. Case is ignored,
white space around the name and a leading dot are removed, and the aliases are: `csharp`, `cs`, `c#`; `powershell`,
`ps1`, `pwsh`, `ps`; `json`, `jsonc`; `yaml`, `yml`; and for XML `xml`, `csproj`, `props`, `targets`, `xaml`, `html`,
`xhtml`, `svg`, and `slnx`. A null, empty, or white space language is null.

#### CodeHighlighter.Tokenize(language, text)

Precondition: the text is not null (otherwise `ArgumentNullException`). Returns null when the language is not known,
which means that the code stays plain. Otherwise it chooses the scanner of the language, which produces spans over the
whole text (not line by line, so that block comments, verbatim strings, and block scalars can span lines), and cuts the
text into lines at the line feeds: the gaps between spans become plain tokens, a span that crosses a line feed is split
so that each line carries a token of the span's kind, and adjacent tokens of one kind on a line are merged. The result
has one list of tokens for each line of the text (an empty list for an empty line, and one empty list for empty text).
The tokens of a line joined together are exactly that line.

#### Scanners

`GenericScanner.Scan` reads C#, PowerShell, and JSON from a `LanguageDefinition`. At each position it tries, in order, a
directive (a line that starts with `#` in C#) or an attribute (a line that starts with a bracket in C#), a comment, a
string literal by the rules of the language (in JSON a string that is followed by a colon is a property name), a number
(with a fraction and exponent), the tokens that only PowerShell has (variables, dashed operators and parameters, type
brackets), a word, and punctuation. A word is a keyword when the table says so, a type when the table says so or (in C#)
when it is a capitalized name that follows a keyword that introduces a type or that declares something, and plain
otherwise. In PowerShell a `Verb-Noun` name with a known verb is a command, which has the kind `Type`. Whatever the
scanner does not recognize is skipped and stays plain.

`YamlScanner.Scan` works line by line: comments, document markers, sequence dashes, keys (the text before a colon that
is followed by a space or the end of the line), anchors, aliases and tags, quoted strings, plain scalars (constants such
as `true` and `null`, and numbers), and block scalars: the lines that are indented deeper than the line that started a
block scalar are strings until a line that is not. Flow collections (a sequence in brackets and a mapping in braces) are
scanned element by element, across lines: the nesting depth is carried from line to line, brackets, braces, commas, and
colons are punctuation, a quoted string or a plain scalar that a colon follows is a key, and a plain scalar inside a
flow collection ends at a comma, a bracket, a brace, a colon that separates a key from its value, or a comment; a
bracket inside a plain scalar outside a flow collection does not start one.

`XmlScanner.Scan` finds comments, CDATA sections, processing instructions, declarations, and element tags with their
names, attribute names, `=`, and quoted values; text between tags is plain.

### Error Handling

The unit does not fail on any text. Unterminated strings, comments, tags, and block scalars extend to the end of the
line or the text, unknown characters stay plain, and a scanner that finds nothing yields only plain tokens. The only
exception is `ArgumentNullException` for a null text, which is a programming error of the caller. Nothing is logged and
no diagnostic is reported, because imperfect coloring of unusual code is expected and harmless.

### Dependencies

N/A - the unit uses only the .NET base class library.

### Callers

`BlockLayouter` tokenizes the language and text of each code block with `Tokenize`, and draws the tokens in the colors
that the `Theme` maps the token kinds to (the theme reads the kinds of `TokenKind` to choose a color).
