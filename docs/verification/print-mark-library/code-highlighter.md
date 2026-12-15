## CodeHighlighter Verification

This document describes the unit-level verification strategy for the `CodeHighlighter` unit.

### Verification Approach

The unit is verified by unit tests in `Highlighting/CodeHighlighterTests.cs` that call `Canonical` and `Tokenize`
directly and inspect the tokens that come back. The unit has no dependencies, so nothing is mocked, and the tests do not
use the layout stage, the theme, or any file. Most tests check that the expected pieces of a short sample of each
language have the expected kinds; one test checks for every language, including unfinished and unusual input, that the
tokens of each line joined together are exactly that line.

### Test Environment

No setup beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A language name that does not map to its language or that maps an
unknown name to one, a piece of code with the wrong kind, a result without one list of tokens per line, a construct that
spans lines and does not color each line, a token that holds a line feed, any change to the text of a line, a failure on
unfinished input, or a missing text that is accepted is a failure.

### Test Scenarios

#### Languages

- `CodeHighlighter_Canonical_MapsAliases`: every documented name and alias of the five languages (including `ps`,
  `props`, `targets`, `xaml`, `html`, `xhtml`, `svg`, `slnx`, and `jsonc`), in any case, with a leading dot or white
  space around them, maps to the language, and unknown, empty, and missing names map to none.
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

#### Definitions

- `CodeHighlighter_Languages_Definitions_AreImmutable`: the keyword and type tables and the PowerShell operator and verb
  tables are frozen sets, and the comment and string tables are immutable arrays.

#### Lines and text

- `CodeHighlighter_Tokenize_MultilineConstructs_ColorEachLine`: a block comment and a verbatim string that span lines
  color every line they cover.
- `CodeHighlighter_Tokenize_Lines_OneListPerLineAndNoLineFeedInTokens`: four lines give four lists, an empty line gives
  an empty list, and no token contains a line feed.
- `CodeHighlighter_Tokenize_AnyInput_ReproducesEveryLine`: for each language, input with unterminated strings,
  unclosed comments, unbalanced markup, and an empty text gives lines whose tokens joined are exactly the text of the
  line.
- `CodeHighlighter_Tokenize_NullText_ThrowsArgumentNullException`: a null text is rejected and an empty text is one
  empty line.
