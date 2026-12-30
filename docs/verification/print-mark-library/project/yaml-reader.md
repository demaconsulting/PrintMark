### YamlReader Verification

This document describes the unit-level verification strategy for the `YamlReader` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/YamlReaderTests.cs` that call `YamlReader.Read` with YAML text and assert
on the tree (kinds, text, plainness, positions) and on the diagnostics (code, severity, file, line), and that call the
`YamlBinder` accessors and `CheckKeys` on a tree that the reader built. Nothing is mocked: the serializer and the event
parser of the YAML library (the runtime OTS item that the reader uses) are exercised for real, because the behavior
under test is what the reader makes of the model and the events. SharpYaml itself is verified separately in
`OtsSoftwareTests`.

#### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

#### Acceptance Criteria

All scenarios pass on every target framework. An accepted construct that must be rejected, a rejected construct that is
valid, a limit that is off by one, a line that is wrong, or an exception that leaves the reader is a failure.

#### Test Scenarios

- `YamlReader_Read_SimpleMap_GivesScalarsWithPositions`: a map of plain and quoted scalars with their lines and columns.
- `YamlReader_Read_NoneKeyword_PreservedOnlyWhenPlain` and `YamlReader_Read_QuotedNull_IsText`: the plain word `none` is
  recognized; the same word, and a null word, in quotes is ordinary text.
- `YamlReader_Read_EmptyText_GivesNoNodeAndNoProblem`: empty text gives no node and no diagnostic.
- `YamlReader_Read_MarkerBlock_ReadsFirstDocumentOnly` and `YamlReader_Read_SecondDocument_IsRefusedOnlyWithContent`: a
  block between two markers is read, an empty second document is no problem, and a second document with content is an
  error at its first line, also after a document end marker.
- `YamlReader_Read_Yaml11Values_AreKeptAsWrittenText`: `yes`, `No`, `on`, `OFF`, `0777`, `0o17`, `1:30`, `0x1F`, `012`,
  and `y` are plain text, written as they are.
- `YamlReader_Read_MergeKey_IsNeverMerged`: a quoted `<<` is an ordinary key, an unquoted one is refused, and nothing is
  merged.
- `YamlReader_Read_AnchorAndAlias_RepeatTheAnchoredNode`: an alias repeats a scalar or a list, and the repeat has the
  position of the anchor.
- `YamlReader_Read_AliasBomb_IsRejectedByTheNodeLimit`: nested aliases that expand to more than 50,000 nodes are one
  error and no tree.
- `YamlReader_Read_NullValue_IsRejectedWithAdvice`: every spelling of null is rejected with the advice to write `none`.
- `YamlReader_Read_NullKey_IsRejected` and `YamlReader_Read_QuotedNullKey_IsText`: the plain spellings `~`, `null`,
  `Null`, and `NULL` are rejected as a map key at the line of the key, and the same words in quotes are text keys.
- `YamlReader_Read_ForbiddenConstruct_IsRejected`: a tag, a merge key, an alias of an unknown anchor, and an alias of a
  node that contains it are rejected at their lines.
- `YamlReader_Read_DuplicateKey_IsRejectedAtSecondKey` and
  `YamlReader_Read_DuplicateKeyThroughAlias_IsRejectedAtTheSecondKey`: the second occurrence is reported at its own
  line, whether it is plain, quoted, in a flow map, or an alias (in either order, with the text of the anchored key, at
  the alias and not at the anchor).
- `YamlReader_Read_EmptyItemOrValue_IsRejectedAtItsOwnLine`: an empty item of a list and an empty value of a key are
  reported as a null at their own line, and not at the opening of the list or the map.
- `YamlReader_Read_VeryDeepNesting_IsRejectedByDepthCap`, `YamlReader_Read_DepthAtLimit_AcceptedAndOneMoreRejected`,
  `YamlReader_Read_TooManyNodes_IsRejected`, and `YamlReader_Read_TextOverSizeCap_IsRejected`: the three limits, at the
  boundary and beyond.
- `YamlReader_Read_LimitsAreInclusive_ExactlyTheLimitIsAccepted`: text of exactly 1,048,576 characters, exactly 50,000
  nodes, and exactly 32 levels are accepted without a diagnostic, and the constants have the documented values.
- `YamlReader_Read_EveryRejectionClass_ReportsPM0012WithALine`: one hostile text per class (tag, unknown alias, null
  value, null key, merge key, duplicate key, second document, text over the cap, nodes over the cap, nesting over the
  cap) gives no tree and exactly one `PM0012` error with a line.
- `YamlReader_Read_MalformedFlowCollection_IsReportedNotThrown` and `YamlReader_Read_SyntaxError_IsReportedAtItsLine`:
  malformed input is a diagnostic with the reason of the parser and the line, and never an exception.
- `YamlReader_Read_Positions_AreOneBasedLinesAndColumns`: the nodes of a CRLF text have one-based lines and columns.
- `YamlReader_Read_WithOffsetAndWarningSeverity_ShiftsLinesAndSeverity`: the line offset and the severity apply to the
  nodes and to the diagnostics.
- `YamlBinder_TypedAccess_WrongShapes_AreReportedAtThePlace`: each accessor returns the value of the right shape; a
  value of the wrong shape is an error with the line and the name of the setting; one text is a list of one.
- `YamlBinder_AsInt_QuotedNumber_IsRefusedAndPlainNumberAccepted`: a plain number is accepted at both ends of the range
  and a number in double or single quotes is refused with an error.
- `YamlBinder_AsBool_CoreSchemaSpellings_AreAcceptedAndYaml11Refused`: `true`, `True`, `TRUE`, `false`, `False`, and
  `FALSE` are booleans; `yes`, `No`, `on`, `off`, `y`, `n`, `tRue`, `1`, and the quoted `"true"` are refused with an
  error.
- `YamlBinder_AsInt_CoreDecimalIntegers_AreAcceptedAndOtherFormsRefused`: `3`, `+3`, `-3`, and `007` are integers where
  the range allows them; `0o14`, `0x1F`, `1.0`, `1e1`, `+`, `--3`, the quoted `"3"`, `12` (beyond the range of the
  test), and `99999999999` (beyond the range of an integer) are refused.
- `YamlScalar_TypedValues_FollowTheCoreSchemaInProjectThemeAndFrontMatter`: `strict: TRUE` in a project file, a theme
  setting `justify: True` and a `weight: +400`, and a front matter `title` are read through the loaders with the Core
  forms.
- `YamlBinder_CheckKeys_UnknownKey_WarnsWithSuggestionAndSkipsFreeForm`: a typo gets a suggestion, a far-off key none,
  and an `x-` key no report.
- `YamlBinder_CheckKeys_MergedMapOfTwoFiles_NamesTheFileOfEachKey`: in a map that carries the name of the second of two
  files, a typo that was written in the first file is reported with the first file and its line, and one of the second
  file with the second.
