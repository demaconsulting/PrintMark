## CodeHighlighter

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The CodeHighlighter unit colors code by cutting it into tokens: a small tokenizer, with no dependency on a package, for
C#, PowerShell, JSON (and JSON Lines), YAML, XML, shell, TOML, INI, Markdown, Python, JavaScript, TypeScript, SQL,
Dockerfile, diff, Groovy, nginx, C, C++, and VHDL. It is deliberately approximate, never fails, and never changes the
text. Its source
files are `Highlighting/CodeHighlighter.cs` (the entry points and the cutting into lines), `CodeToken.cs` (the kinds
and the token), `GenericScanner.cs` and `GenericScanner.Dialects.cs` (the scanner that C#, PowerShell, JSON, SQL,
Python, JavaScript, TypeScript, Groovy, shell, Dockerfile, nginx, C, C++, and VHDL share, and the few rules of the
dialects that no table can express), `Languages.cs`, `Languages.Scripting.cs`, and `Languages.Systems.cs` (the tables
that define the languages),
`ConfigScanner.cs` (INI and TOML), `MarkdownScanner.cs`, `DiffScanner.cs`, `YamlScanner.cs`, and `XmlScanner.cs`.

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
| `Dialect` | the small differences that no table can express (listed under *Scanners*) |
| `StringRule` | how a string literal opens, closes, escapes, doubles its closing quote, and spans lines |

The kinds are `Plain` (text with no special meaning), `Keyword`, `Type` (a type name or a command), `String`,
`Comment`, `Number`, `Preprocessor` (a directive, an attribute, or an anchor), `Property` (a key of JSON, YAML, TOML, or
INI, an attribute name of XML, an option of a command), `Tag` (an element name of XML), `Variable` (PowerShell and
shell), and `Punctuation`. There is no kind for a language of its own: every language uses these eleven kinds, so the
ten colors of the theme (`code.tokens`) color all of them and no theme key was added.

The language names that the unit knows are `csharp`, `powershell`, `json`, `yaml`, `xml`, `shell`, `toml`, `ini`,
`markdown`, `python`, `javascript`, `typescript`, `sql`, `dockerfile`, `diff`, `groovy`, `nginx`, `c`, `cpp`, and
`vhdl`. The unit has no
state
beyond these constant tables, which are immutable (the keyword, type, operator, and verb tables are frozen sets, and the
comment and string tables of a `LanguageDefinition` are immutable arrays, so nothing can change them through the shared
instances); all methods are pure functions and safe for concurrent use.

### Key Methods

#### CodeHighlighter.Canonical(language)

Maps the language written after a code fence to one of the names above, or to null when it is not known. Case is
ignored, white space around the name and a leading dot are removed, and the aliases are:

| Language | Names |
| --- | --- |
| C# | `csharp`, `cs`, `c#` |
| PowerShell | `powershell`, `ps1`, `pwsh`, `ps` |
| JSON | `json`, `jsonc`, and the JSON Lines names `jsonl`, `ndjson`, `jsonlines` |
| YAML | `yaml`, `yml` |
| XML | `xml`, `csproj`, `props`, `targets`, `xaml`, `html`, `xhtml`, `svg`, `slnx` |
| shell | `bash`, `sh`, `zsh`, `shell`, `ksh`, `shellscript` |
| TOML | `toml` |
| INI | `ini`, `cfg`, `properties`, `editorconfig` |
| Markdown | `markdown`, `md`, `mdown`, `commonmark`, `gfm` |
| Python | `python`, `py`, `python3`, `py3` |
| JavaScript | `javascript`, `js`, `jsx`, `mjs`, `cjs`, `node` |
| TypeScript | `typescript`, `ts`, `tsx`, `mts`, `cts` |
| SQL | `sql`, `tsql`, `mysql`, `pgsql`, `postgresql`, `plsql`, `sqlite` |
| Dockerfile | `dockerfile`, `docker`, `containerfile` |
| diff | `diff`, `patch`, `udiff` |
| Groovy | `groovy`, `gradle`, `jenkinsfile` |
| nginx | `nginx`, `nginxconf` |
| C | `c`, `h` |
| C++ | `cpp`, `c++`, `cc`, `cxx`, `hpp`, `hh`, `hxx`, `cplusplus` |
| VHDL | `vhdl`, `vhd` |

A null, empty, or white space language is null. The names for plain text (`console`, `shell-session`, `terminal`,
`text`, `txt`, `plain`, `output`, and `log`) are not in the table on purpose: they are null like any unknown name, so a
console session or a log stays plain and is not reported, and a test keeps it that way.

#### CodeHighlighter.IsKnown(language)

Tells whether a name is one that the highlighter knows: `Canonical` gives a language, or the name (after the same
trimming) is one of the names for plain text above, `plaintext`, or `none`. A typed file (`language` of an entry) and a
fence with `include=` use it to report a language that the highlighter does not know (the lines are then plain text)
without reporting the plain-text names; a fence without `include=` is never checked, as it never was.

#### CodeHighlighter.Tokenize(language, text)

Precondition: the text is not null (otherwise `ArgumentNullException`). Returns null when the language is not known,
which means that the code stays plain. Otherwise it chooses the scanner of the language (the internal `Scan` method,
which the Markdown scanner also calls for the content of a fence), which produces spans over the
whole text (not line by line, so that block comments, verbatim strings, and block scalars can span lines), and cuts the
text into lines at the line feeds: the gaps between spans become plain tokens, a span that crosses a line feed is split
so that each line carries a token of the span's kind, and adjacent tokens of one kind on a line are merged. The result
has one list of tokens for each line of the text (an empty list for an empty line, and one empty list for empty text).
The tokens of a line joined together are exactly that line.

#### Scanners

`GenericScanner.Scan` reads C#, PowerShell, JSON, and the scripting languages (shell, Python, JavaScript, TypeScript,
Groovy, SQL, Dockerfile, and nginx), and C, C++, and VHDL, from a `LanguageDefinition`. At each position it first asks
the dialect (see below), then tries, in order, a directive (a line that starts with `#` in C#) or an attribute (a line
that starts with a bracket in C#), a comment, a string literal by the rules of the language (in JSON a string that is
followed by a colon is a property name), a number (with a fraction and exponent), the tokens that only PowerShell has
(variables, dashed operators and parameters, type brackets), a word, and punctuation (the characters of the default set,
or of the set of the dialect). A word is a keyword when the table says so, a type when the table says so or (in C#) when
it is a capitalized name that follows a keyword that introduces a type or that declares something, and plain otherwise.
In PowerShell a `Verb-Noun` name with a known verb is a command, which has the kind `Type`. Whatever the scanner does
not recognize is skipped and stays plain.

JavaScript, TypeScript, Groovy, and SQL are table entries and need almost nothing else: SQL ignores case, doubles a
quote inside a string, and has `--` and `/* */` comments; JavaScript and TypeScript have template literals that span
lines; Groovy has `'''` and `"""` strings and the words of a Jenkins pipeline as types. Because a type name cannot be
told from a plain name by a table, the name that stands directly after `class`, `interface`, `enum`, `trait`, `extends`,
`implements`, `new`, `type`, `namespace`, or `instanceof` is a type in Python and in the languages of the JavaScript
family (`GenericScanner.Dialects.cs`, the table `Languages.TypeIntroducers`).

The dialects (`CSharp`, `PowerShell`, `Json`, `Generic` for SQL, C, and C++, `Python`, `Decorated` for JavaScript,
TypeScript, and Groovy, `Shell`, `Dockerfile`, `Nginx`, and `Vhdl`) are the rules that no table can express; those of
the scripting languages are in `GenericScanner.Dialects.cs`:

- `Vhdl`: a character literal (`'0'`, `'Z'`) is a string, but a tick that follows a letter, a digit, an underscore, or a
  closing parenthesis with no space between (`clk'event`, `std_logic'('1')`) is an attribute or a qualification and is
  left plain. VHDL ignores case, has `--` line comments, `/* */` block comments, and strings that double the quote.
- C and C++ are table entries (`Languages.Systems.cs`) with the `#` directive (a whole line is `Preprocessor`), `//` and
  `/* */` comments, strings and character literals with a backslash escape, and for C++ a raw string `R"(...)"` that
  spans lines (without a delimiter between the quote and the parenthesis).

- `Python` and `Decorated` (JavaScript, TypeScript, Groovy): `@name` after white space or an opening bracket is an
  attribute (kind `Preprocessor`), and in Python a string may have a prefix of one or two of `r`, `u`, `b`, `f` in any
  case (the prefix is part of the string).
- `Shell`: a `#!` on the first line is a directive; a `#` starts a comment only where a word could start; `$name`,
  `${...}`, `$1`, and `$@` are variables and the dollar sign of `$(` is one (the text inside `$(...)` is scanned as
  shell); `-x` and `--long-name` are options (kind `Property`); a word before an equal sign is a variable that is
  assigned; a keyword or a command name (kind `Type`) counts only where a command starts: first on a line that does not
  continue the line before, after `;`, `|`, `&`, `(`, `{`, a backtick, `!`, or after a word such as `then`, `do`,
  `else`, `sudo`, `time`, or `xargs`. A here-document (`<<EOF`, `<<-EOF`, `<<'EOF'`, written without a space after the
  marker) is remembered when it starts; when the line ends the body is a string up to the terminator line, the marker
  and the terminator line are directives, and an unterminated body runs to the end of the text. Punctuation is only
  `;|&()<>{}[]!=\`, so that paths and URLs stay plain.
- `Dockerfile`: the keywords are the instructions, which count only as the first word of a line that does not continue
  the line before (a trailing backslash), or after `ONBUILD`; `AS` counts in a `FROM` line; a hash starts a comment only
  at the start of a line (and `syntax=`, `escape=`, and `check=` comments are directives); `$VAR`, `${VAR}`, and
  assigned names are variables; `-x` and `--flag` are options; the JSON form `["a", "b"]` needs no rule.
- `Nginx`: the first word of a statement (after `;`, `{`, `}`, or at the start, comments aside) is a directive (kind
  `Keyword`), or a block name (kind `Type`) when the table says so; `$name` is a variable; a number may carry a size
  suffix (`10m`, `64k`); `on` and `off` are keywords; punctuation is `{`, `}`, and `;`.

`ConfigScanner` reads INI and TOML line by line. Both: a comment (`;` or `#` for INI, `#` for TOML), `[section]` and
TOML `[[array]]` headers as directives, a key as a property name, the delimiter as punctuation, quoted strings, numbers
and dates, and constants as keywords (`true` and `false` for TOML; also `yes`, `no`, `on`, `off` for INI). In INI the
key is the text before the first `=` or `:`, and a `;` or `#` after white space inside a value starts a comment, but a
hash inside a word does not. In TOML the state carried from line to line is the open multi-line string (`"""` or
`'''`, which closes at its three quotes) and the stack of open arrays and inline tables, so that the values of a
multi-line array are scanned without keys, and the keys inside an inline table are property names.

`MarkdownScanner` looks at one line at a time, with one line of look-ahead for setext headings and tables, and carries
the state of a table. It starts with YAML front matter (colored by the YAML scanner) when the text begins with a line
`---`. The mapping onto the kinds is:

| Markdown | Kind |
| --- | --- |
| heading (ATX or setext, with its underline) | `Keyword` |
| fence line (opening and closing) | `Preprocessor` |
| content of a fence | the language of the fence (also `{.cs ...}`); `String` for an unknown one |
| code span | `String` |
| emphasis, strong, strikethrough | `Type` |
| link or image text, footnote reference, definition label | `Property` |
| link address or reference, autolink, definition address | `String` |
| list marker, task box, quotation marker, table bars, thematic break | `Punctuation` |
| HTML comment (also over several lines) | `Comment` |
| HTML tag | `Tag` |

The content of a fence is scanned as one string when its language is not known, and also when fences are nested more
than four deep. A line that is indented four or more characters is not a heading or a thematic break, but fences and
list markers are recognized at any indentation because documents put them inside list items.

`DiffScanner` reads unified diffs line by line. A hunk header `@@ -a,b +c,d @@` gives the number of old and new lines
that belong to the hunk, and inside a hunk a line is classified by its first character, so that a removed line whose
text starts with two dashes is not taken for a file header. The mapping is:

| Line | Kind |
| --- | --- |
| `diff`, `index`, `---`, `+++`, mode, rename, and `Binary files` lines | `Preprocessor` |
| hunk header `@@ ... @@` | `Property` |
| added line (`+`) | `Tag` (green in the default palette) |
| removed line (`-`) | `Keyword` (red in the default palette) |
| `\ No newline at end of file` | `Comment` |
| context line | plain |

Without a usable hunk header (a snippet) a line that starts with a plus or a minus is an added or a removed line.

JSON Lines needs no scanner: the names `jsonl`, `ndjson`, and `jsonlines` are aliases of the JSON scanner, which reads a
sequence of values as well as one.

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
