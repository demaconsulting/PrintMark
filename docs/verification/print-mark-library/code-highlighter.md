## CodeHighlighter Verification

This document describes the unit-level verification strategy for the `CodeHighlighter` unit.

### Verification Approach

The unit is verified by unit tests in `Highlighting/CodeHighlighterTests.cs` (the first five languages, and the tables),
`Highlighting/CodeHighlighterLanguageTests.cs` (the other languages), and `Highlighting/CodeHighlighterSystemsTests.cs`
(C, C++, and VHDL) that call `Canonical`, `IsKnown`, and `Tokenize`
directly and inspect the tokens that come back. The unit has no dependencies, so nothing is mocked, and the tests do not
use the layout stage, the theme, or any file. Most tests check that the expected pieces of a short sample of each
language have the expected kinds; two tests check for every language, including unfinished and unusual input (unclosed
strings, here-documents, fences, and comments, lone escapes, and brackets that are never closed), that the tokens of
each line joined together are exactly that line, and that the same code gives the same tokens every time.

### Test Environment

No setup beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A language name that does not map to its language or that maps an
unknown name to one, a piece of code with the wrong kind, a result without one list of tokens per line, a construct that
spans lines and does not color each line, a token that holds a line feed, any change to the text of a line, a failure on
unfinished input, or a missing text that is accepted is a failure.

### Test Scenarios

#### Languages

- `CodeHighlighter_Canonical_MapsAliases`: every documented name and alias of the first five languages (including `ps`,
  `props`, `targets`, `xaml`, `html`, `xhtml`, `svg`, `slnx`, and `jsonc`), in any case, with a leading dot or white
  space around them, maps to the language, and unknown, empty, and missing names map to none.
- `CodeHighlighter_Canonical_MapsNewAliases`: every documented name and alias of shell (`bash`, `sh`, `zsh`, `shell`,
  `ksh`, `shellscript`), TOML, INI, Markdown, Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, and
  JSON Lines (which maps to JSON), in any case, with a leading dot or white space around them, maps to its language.
- `CodeHighlighter_Canonical_PlainNames_ReturnNull`: `console`, `shell-session`, `terminal`, `text`, `txt`,
  `plain`, `output`, `log`, and an unknown name map to none and give no tokens, so a console session stays plain.
- `CodeHighlighter_Tokenize_UnknownLanguage_ReturnsNull`: an unknown language gives no tokens, so the code stays plain.

#### Kinds of text

- `CodeHighlighter_Tokenize_CSharp_FindsLexicalClasses`: directives, attributes, keywords, types, comments, numbers,
  interpolated strings, and verbatim strings with a doubled quote.
- `CodeHighlighter_Tokenize_PowerShell_FindsLexicalClasses`: commands, parameters, variables, operators, strings,
  comments, and type brackets.
- `CodeHighlighter_Tokenize_Json_SeparatesPropertiesFromValues`: property names differ from string values, and a number
  with an exponent and the constants `true` and `null` are found.
- `CodeHighlighter_Tokenize_Yaml_FindsKeysValuesAndBlocks`: comments, keys, quoted strings, numbers, constants, anchors,
  and the lines of a block scalar, which end at the next key.
- `CodeHighlighter_Tokenize_YamlFlowCollections_ClassifiesNestedValues`: in a flow sequence and a flow mapping the
  constants, numbers, quoted strings, keys (also quoted ones), and the brackets, braces, and commas get their own kinds.
- `CodeHighlighter_Tokenize_YamlMultilineFlowSequence_ClassifiesEveryLine`: a flow sequence over three lines is scanned
  on each line, and the line after it is an ordinary key line.
- `CodeHighlighter_Tokenize_YamlPlainScalarWithBracket_IsNotSplit`: a plain scalar with a bracket outside a flow
  collection stays one value.
- `CodeHighlighter_Tokenize_Xml_FindsMarkup`: a declaration, a comment, element and attribute names, an attribute
  value, and a CDATA section.
- `CodeHighlighter_Tokenize_Bash_FindsLexicalClasses`: the shebang, a comment, `set -e`, a string with a variable in it,
  `if`, `then`, and `fi`, an assigned variable, `$(date)`, `${VAR:-x}`, a single-quoted string, a here-document with its
  body and terminator, options on a continuation line, a pipeline, and a hash inside a word and a keyword in an argument
  that are not colored as a comment and a keyword.
- `CodeHighlighter_Tokenize_Bash_HereDocumentBodyEndsAtItsTerminator`: a `<<-'END'` body with a tab-indented terminator
  is a string on every line, and the line after it is shell again.
- `CodeHighlighter_Tokenize_Toml_FindsLexicalClasses`: a comment, a table and an array of tables, bare, quoted, and
  dotted keys, basic, literal, and multi-line strings (each line of the last one), a date and time, a hexadecimal, a
  float with an exponent, an integer with underscores, constants, an array, an inline table, and a trailing comment.
- `CodeHighlighter_Tokenize_Ini_FindsLexicalClasses`: both kinds of comment, a section, keys with an equal sign and with
  a colon, a quoted value with a trailing comment, a number, a constant, and a hash inside a value that is not a
  comment.
- `CodeHighlighter_Tokenize_Markdown_FindsLexicalClasses`: front matter, ATX and setext headings, emphasis, strong, a
  code span, a link and an image, list markers, a quotation, a table, an HTML comment and tag, a fence in C# (colored as
  C#), a fence in an unknown language (a string), a fence in Markdown that holds a fence in shell, and a reference
  definition.
- `CodeHighlighter_Tokenize_Markdown_MultilineCommentAndTrailingText`: an HTML comment over two lines, emphasis after
  it, and an asterisk with a space after it that is not emphasis.
- `CodeHighlighter_Tokenize_Python_FindsLexicalClasses`: a decorator, a class name, keywords, a triple-quoted string
  over two lines (twice), an f-string, a raw byte string, a comment, and numbers with an underscore and an exponent.
- `CodeHighlighter_Tokenize_JavaScript_FindsLexicalClasses`: keywords, an arrow function, a template literal over two
  lines, comments, class names, and the number forms (hexadecimal, with underscores and a suffix).
- `CodeHighlighter_Tokenize_TypeScript_FindsLexicalClasses`: an interface, a type alias, an enum, generics, primitive
  types, a decorator, and modifiers.
- `CodeHighlighter_Tokenize_Sql_FindsLexicalClasses`: keywords in upper and lower case, a function, a string with a
  doubled quote, quoted identifiers, both kinds of comment, types, and numbers.
- `CodeHighlighter_Tokenize_Dockerfile_FindsLexicalClasses`: a parser directive and a comment, instructions, `AS`,
  variables, strings, flags, the JSON form, a number, and a hash inside a line and an instruction word on a continuation
  line that are not colored as a comment and an instruction.
- `CodeHighlighter_Tokenize_Dockerfile_KeywordInTheMiddleOfALine_StaysPlain`: `FROM` in the middle of a `RUN` line stays
  plain.
- `CodeHighlighter_Tokenize_Diff_FindsLexicalClasses`: a git diff header, `---` and `+++` lines, a hunk header, a
  context line, a removed line that starts with two dashes, an added line, the note about a missing final line feed,
  and the added and removed lines of a snippet without a hunk header.
- `CodeHighlighter_Tokenize_Groovy_FindsLexicalClasses`: an annotation, the words of a Jenkins pipeline, strings, a
  GString, a triple-quoted string over two lines, comments, and a class with the type names after `class` and
  `implements`.
- `CodeHighlighter_Tokenize_Nginx_FindsLexicalClasses`: a comment, blocks, directives, a number, a size, a variable,
  `on`, and braces and semicolons, with a word inside a statement that is not a directive.
- `CodeHighlighter_Tokenize_JsonLines_SeparatesPropertiesFromValuesOnEveryLine`: three lines give three lists, with the
  property names, strings, numbers, and constants of each line.
- `CodeHighlighter_Canonical_CCppVhdlNames_MapToTheirLanguage` (`Highlighting/CodeHighlighterSystemsTests.cs`): every
  name and extension of C (`c`, `h`), C++ (`cpp`, `c++`, `cc`, `cxx`, `hpp`, `hh`, `hxx`, `cplusplus`), and VHDL
  (`vhdl`, `vhd`), in any case, with a leading dot or white space around it, maps to its language.
- `CodeHighlighter_IsKnown_Names_AreKnownOrNot`: the names of the languages (in any case, with a dot) and the names for
  plain text (`text`, `txt`, `console`, `shell-session`, `log`, `none`, and the others) are known; `klingon`, `rust`, an
  empty name, and a missing name are not.
- `CodeHighlighter_Tokenize_C_FindsLexicalClasses`: a preprocessor line, block and line comments, keywords, types
  (including `NULL`), a hexadecimal number, a character literal, and a string with an escaped quote.
- `CodeHighlighter_Tokenize_Cpp_FindsLexicalClasses`: a pragma, `template`, `typename`, `class`, `final`, `public`,
  `virtual`, `noexcept`, and `override` as keywords, `std` and `vector` as types, and a raw string over two lines.
- `CodeHighlighter_Tokenize_Vhdl_FindsLexicalClassesAndSeparatesTicksFromCharacters`: reserved words and predefined
  types in upper and lower case, a `--` comment, `downto`, a number, the character literals `'1'` and `'0'`, a string
  with a doubled quote, and the tick of `clk'event` and `std_logic'(...)`, which is not a character literal.

#### Definitions

- `CodeHighlighter_Languages_Definitions_AreImmutable`: the keyword and type tables of every language, the PowerShell
  operator and verb tables, and the type-introducer table are frozen sets, the comment and string tables are immutable
  arrays, and the punctuation table is an immutable dictionary.

#### Lines and text

- `CodeHighlighter_Tokenize_MultilineConstructs_ColorEachLine`: a block comment and a verbatim string that span lines
  color every line they cover.
- `CodeHighlighter_Tokenize_Lines_OneListPerLineAndNoLineFeedInTokens`: four lines give four lists, an empty line gives
  an empty list, and no token contains a line feed.
- `CodeHighlighter_Tokenize_AnyInput_ReproducesEveryLine`: for each of the first five languages, input with
  unterminated strings, unclosed comments, unbalanced markup, and an empty text gives lines whose tokens joined are
  exactly the text of the line.
- `CodeHighlighter_Tokenize_EveryLanguage_ReproducesEveryLineOfOddInput`: for each of the 21 names (every language), 18
  kinds of odd input (empty text, unterminated strings, a here-document that never ends, an open fence, brackets that
  are never closed, lone escapes and dollar signs, open comments and tags, carriage returns, and an open front matter)
  give one list for each line, whose tokens joined are exactly the text of the line.
- `CodeHighlighter_Tokenize_SameInput_SameTokens`: for each of the 21 names, the same code gives equal tokens twice.
- `CodeHighlighter_Tokenize_NullText_ThrowsArgumentNullException`: a null text is rejected and an empty text is one
  empty line.
