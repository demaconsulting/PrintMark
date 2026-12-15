## YamlDotNet Verification

This document provides the verification evidence for the YamlDotNet runtime OTS software item. Requirements for this OTS
item are defined in the YamlDotNet OTS Software Requirements document (`docs/reqstream/ots/yaml-dot-net.yaml`).

### Verification Approach

YamlDotNet is verified by integration tests in `test/OtsSoftwareTests/YamlDotNetTests.cs` that call YamlDotNet directly,
not through the library, with the parser that the `YamlReader` unit uses (`Parser` over a `StringReader`). Each test
parses a small YAML text and asserts on the events: their kinds and order, the values and styles of the scalars, the
positions, the decorations, the documents, and the exceptions. Vendor evidence is not used because the properties under
test are the ones that this repository relies on.

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory strings and run on every target framework.

### Acceptance Criteria

All scenarios below pass on every target framework. An event that is of another kind or in another order, a scalar with
another value or style, a missing position, a construct that is not visible in the events, or a malformed text that is
accepted is a failure.

### Test Scenarios

- `YamlDotNet_Parse_BlockAndFlowCollections_ProduceNestedEvents` (`PrintMark-OTS-YamlDotNet-EventParser`): the same data
  written in block style and in flow style gives the same sequence of mapping, sequence, and scalar events.
- `YamlDotNet_Parse_Scalars_ArriveAsTextWithTheirStyle` (`PrintMark-OTS-YamlDotNet-ScalarStyles`): a number, a boolean,
  an empty value, and the word `null` stay text in the plain style; the quoted `"null"` has the double quoted style;
  escapes are decoded; a literal block keeps its line breaks, and a folded block joins its lines.
- `YamlDotNet_Parse_Events_CarryTheLineAndColumnWhereTheyStart` (`PrintMark-OTS-YamlDotNet-SourceMarks`): the exact
  one-based line and column of every event of a text with a block mapping, a block sequence, a flow mapping, and a flow
  sequence: the stream, document, mapping, sequence, and scalar events.
- `YamlDotNet_Parse_AnchorsAliasesTagsAndMergeKeys_AreVisibleInTheEvents` (`PrintMark-OTS-YamlDotNet-Decorations`): the
  anchor of a mapping, the alias event, the tag of a scalar, and the plain `<<` key are all visible.
- `YamlDotNet_Parse_SeveralDocuments_ProduceOneDocumentStartEach` (`PrintMark-OTS-YamlDotNet-Documents`): a stream of
  two documents gives two document starts and two document ends.
- `YamlDotNet_Parse_MalformedText_ThrowsExceptionWithPosition` (`PrintMark-OTS-YamlDotNet-SyntaxErrors`): an unclosed
  quote (line 2, column 4), a tab used for indentation (line 1, column 4), and an inconsistent indentation (line 3,
  column 2) each raise a `YamlException` (or a subclass) with that exact start position; an unclosed flow sequence
  raises an `InvalidOperationException` that carries no position, so the reader reports it without a line.
