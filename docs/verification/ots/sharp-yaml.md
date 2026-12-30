## SharpYaml Verification

This document provides the verification evidence for the SharpYaml runtime OTS software item. Requirements for this OTS
item are defined in the SharpYaml OTS Software Requirements document (`docs/reqstream/ots/sharp-yaml.yaml`).

### Verification Approach

SharpYaml is verified by integration tests in `test/OtsSoftwareTests/SharpYamlTests.cs` that call SharpYaml directly,
not through the library, with the serializer (`YamlSerializer.Deserialize<YamlElement>` with the Core schema and
explicit limits) and the event parser (`Parser.CreateParser`) that the `YamlReader` unit uses. Each test reads a small
YAML text and asserts on the model or on the events: their shapes, the values and styles of the scalars, the positions,
the aliases and tags, the limits, the documents, and the exceptions. The tests identify the item by the assembly and the
types that PrintMark uses and by what they do, and never by a version. Vendor evidence is not used because the
properties under test are the ones that this repository relies on.

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory strings and run on every target framework.

### Acceptance Criteria

All scenarios below pass on every target framework. A model of another shape, a scalar with another value or style, a
missing or shifted position, an alias that is not resolved or a tag that is not visible, a limit that is not applied, a
repeated key or a second document that the serializer refuses where the reader relies on it not to (or the other way
round), or a malformed text that is accepted is a failure.

### Test Scenarios

- `SharpYaml_Identity_IsTheSharpYamlAssemblyWithTheSerializerModelAndParser` (`PrintMark-OTS-SharpYaml-Identity`): the
  serializer, the model, the parser, and the exception are types of the assembly named `SharpYaml`, in the namespaces
  that the reader uses.
- `SharpYaml_Deserialize_BlockAndFlowCollections_ProduceTheSameModel` (`PrintMark-OTS-SharpYaml-Model`): the same data
  written in block style and in flow style gives the same model of mappings, sequences, and scalars.
- `SharpYaml_Deserialize_CoreSchemaScalars_KeepTheWrittenTextAndStyle` (`PrintMark-OTS-SharpYaml-CoreSchema`): a number,
  a boolean, `yes`, `0777`, an empty value, and the word `null` stay text in the plain style; the quoted `"null"` has
  the double quoted style; escapes are decoded; a literal block keeps its line breaks, and a folded block joins its
  lines.
- `SharpYaml_Deserialize_Nodes_CarryTheLineAndColumnWhereTheyStart` (`PrintMark-OTS-SharpYaml-SourceMarks`): the exact
  zero-based line and column of a block mapping, a block sequence, a flow mapping, a flow sequence, and scalars.
- `SharpYaml_Deserialize_AnchorsAliasesTagsAndMergeKeys_AreVisibleInTheModel` (`PrintMark-OTS-SharpYaml-Aliases`): the
  alias is resolved to the anchored mapping, the full Core tag of a scalar is visible, the anchor name is kept, and the
  plain `<<` key is an ordinary key whose value is the aliased mapping, not merged.
- `SharpYaml_Deserialize_UnknownAndRecursiveAliases_AreRefusedWithAPosition` (`PrintMark-OTS-SharpYaml-Aliases`): an
  alias of an unknown anchor and an alias of a node that contains it are refused with a reason and a position.
- `SharpYaml_Deserialize_NestingAndAliasExpansionBeyondTheLimits_AreRefused` (`PrintMark-OTS-SharpYaml-Limits`): 33 and
  100,000 nested lists, with the limit of 32, and an alias bomb, with a limit of 1,000 nodes, raise a `YamlException`
  that names the limit and the test process survives; exactly 32 nested lists are accepted.
- `SharpYaml_Deserialize_RepeatedKeyAndSecondDocument_AreNotRefusedButTheEventsShowThem`
  (`PrintMark-OTS-SharpYaml-Documents`): a repeated key is in the model twice, only the first document is read, and the
  events of a stream of two documents give two document starts and two document ends.
- `SharpYaml_Deserialize_EmptyTextAndMarker_GiveNoNodeAndAnEmptyScalar` (`PrintMark-OTS-SharpYaml-Documents`): an empty
  text and a text of only a comment give no node, and a marker alone gives an empty plain scalar.
- `SharpYaml_Deserialize_EmptyItemAndValue_AreEmptyPlainScalarsAtTheirOwnPlace` (`PrintMark-OTS-SharpYaml-Documents`):
  an empty item of a sequence and the empty value of a key are empty plain scalars at the line where they are written.
- `SharpYaml_Deserialize_MalformedText_ThrowsExceptionWithPositionAndReason` (`PrintMark-OTS-SharpYaml-SyntaxErrors`):
  an unclosed quote, a tab used for indentation, an inconsistent indentation, and an unclosed flow sequence each raise a
  `YamlException` (or a subclass) with the zero-based line of the problem and a reason that has no position of its own,
  in the serializer and in the event parser.
