### DocumentMetadata Verification

This document describes the unit-level verification strategy for the `DocumentMetadata` unit.

#### Verification Approach

The unit is verified by unit tests in `Project/DocumentMetadataTests.cs` that build metadata trees from YAML text read
with `YamlReader` (a documented dependency, used for real) or directly from the value types, and assert on what a
consumer can observe: values read by path, the flattened list, the result of layering and of `With`, the diagnostics,
and the PDF information. Nothing is mocked and no file is read.

#### Test Environment

No setup beyond the standard test runner: the tests use only in-memory values.

#### Acceptance Criteria

All scenarios pass on every target framework. A value found at the wrong path, a level that wins wrongly, an original
that changes when a copy is made, or a wrong mapping to the PDF information is a failure.

#### Test Scenarios

- `DocumentMetadata_TryGet_DottedPath_FindsNestedValues`: map keys and list indexes reach nested values, with their
  origin; missing paths are reported and the empty path is the tree itself.
- `DocumentMetadata_TryGet_PathBoundaries_NullThrowsAndOutOfRangeFindsNothing`: a null path raises
  `ArgumentNullException`; the last list index is found and an index past the end, a negative index, a non-numeric
  segment on a list, and an empty trailing segment find nothing.
- `DocumentMetadata_Flatten_Tree_GivesSortedDottedPaths`: every text value by sorted dotted path.
- `DocumentMetadata_Layer_Levels_KeepTheFileAndLineOfEveryKey` (`PrintMark-DocumentMetadata-KeyPlaces`): with two files,
  a key of the lower level that a map merge keeps has the place of the lower file, a replaced key and a merged map have
  the place of the higher file, a path that was set by the command line has the place of that value (`--meta`, no line)
  and the other keys keep their places, and a copy with line breaks keeps every place.
- `MetaMap_With_DottedPath_SetsNestedValueWithoutChangingOriginal`: nested paths create maps, list items are addressed,
  the original is unchanged, and a path with an empty segment is refused.
- `MetaMap_TryWith_IndexWithinList_SetsTheFieldAndKeepsTheOriginal`: an index within a list of three revisions sets one
  field of that item and one item of a list of texts; the other fields, the other items, and the original are unchanged.
- `MetaMap_TryWith_IndexEqualToLength_AppendsAnEntry`: the index equal to the length appends a fourth revision (its
  version, then its date), an item of an empty list, and a third keyword, and the first three revisions stay.
- `MetaMap_TryWith_AbsentKeyIndexZero_CreatesAListWithOneEntry`: index 0 where no key exists creates a list with one
  item, also below keys that do not exist and in a list of lists, and the other keys stay.
- `MetaMap_TryWith_IndexPastEndOfList_IsRefusedWithReasonAndTreeIsUnchanged`: a theory of an index past the end of a
  list, an index past the end of an empty list, and a number too large for an integer; each is refused with the reason
  that names the list and the valid range, and the same tree comes back.
- `MetaMap_TryWith_IndexIntoText_IsRefusedWithReasonAndTreeIsUnchanged`: a theory of an index into a text, the empty
  text that `none` gives, a text below a numeric key, and a text in a list item; each is refused with the reason that
  names the text, and the same tree comes back.
- `MetaMap_TryWith_NumericSegmentOnMapWithoutKey_IsRefusedWithReasonAndTreeIsUnchanged`: a theory of a numeric segment
  on a map that does not have that key, also below a numeric key that the map has, and at the root; each is refused (an
  index never creates a map key) with the reason that names the map, and the same tree comes back.
- `MetaMap_TryWith_NonzeroIndexWhereNothingExists_IsRefusedWithReasonAndTreeIsUnchanged`: a theory of an index above 0
  where no key exists, also below keys that do not exist, below a list item, and below an existing map, which proves
  that nothing is created partly; each is refused with the reason that names the key, and the same tree comes back.
- `MetaMap_TryWith_NonNumberSegmentOnList_IsRefusedWithReasonAndTreeIsUnchanged`: a theory of a word and a negative
  number on a list; each is refused with the reason that names the list, and the same tree comes back.
- `MetaMap_TryWith_NumericKeyOfExistingMap_SetsThatKey`: a numeric segment that names a key the map has is set as that
  map key (also deeper in that entry, as a text value, and at the root), the other keys stay, no list is made, and the
  original is unchanged.
- `MetaMap_TryWith_NonIndexPaths_BehaveAsBefore`: keys are set and created, nested maps are created, a map is extended,
  and a text at a key segment is replaced by a map.
- `MetaMap_With_IndexThatCannotApply_ThrowsArgumentException`: the public method throws with the reason for a refused
  index and applies an index that can be applied.
- `MetaMap_Entries_KeepFirstAddedOrderThroughMergeAndWith`: with keys that no sort or hash order would give in that
  sequence, the entries stay in the order first added through creation (a repeated key keeps its place and takes the
  last value), `Merge`, and `With`.
- `DocumentMetadata_FromYaml_NoneKeyword_BecomesEmptyText`: the plain word `none` is empty text and an empty file is an
  empty map.
- `DocumentMetadata_FromRoot_ListRoot_ReportsProblem`: a root that is not a map is reported with the given severity.
- `DocumentMetadata_FrontMatterLevels_Blocks_AreReadInOrderWithWarnings`: three front matter blocks (two good ones that
  share a key, one with a list root) give three levels in order, the later block wins when they are layered, and the
  broken block is one warning that names its file.
- `DocumentMetadata_Layer_Levels_MergeMapsAndReplaceScalarsAndLists`: maps merge by key, scalars and lists replace, and
  the later level wins.
- `DocumentMetadata_ToPdfInfo_StructuredMetadata_MapsToInfo`: authors as a list of maps, subject from the description,
  language from `lang`, and keywords as a list.
- `DocumentMetadata_ToPdfInfo_ScalarKeywordsAndNothingElse_MapsKeywordsOnly`: comma-separated keywords and absent
  fields.
- `DocumentMetadata_ToPdfInfo_BlankAndPrecedence_FallBackInOrder`: a blank subject or language falls back to the
  description or `lang`, a blank title and author give nothing, and the preferred key wins when both are set.
- `DocumentMetadata_ToPdfInfo_AuthorShapes_MapToNames`: one text, a list of texts, a list of maps with a name, one map
  with a name, and a mixed list in which blank and nameless entries are skipped each give the joined names.
- `DocumentMetadata_ExpandPdfTitle_NoTemplate_GivesNothing`: metadata without `pdf-title` gives no title and no
  diagnostic, and `ToPdfInfo` still maps `title`.
- `DocumentMetadata_ExpandPdfTitle_Template_ExpandsLikeAHeaderCell`: fields, a conditional group that drops with its
  field, the heading as the fallback `title`, a theme constant, and collapsed white space.
- The edge cases through a project (`PrintMarkCompiler_CompileProject_PdfTitle_EdgeCases_FollowHeaderCellRules` and
  `PrintMarkCompiler_CompileProject_PdfTitle_BadFields_AreReportedAsInHeaderCells` in the Compiler tests): an empty
  result falls back to `title` with a note, a missing field is a note and a strict warning, and a late field is a
  PM0016 error.

The templates of the other PDF properties are in `Project/DocumentMetadataPdfPropertiesTests.cs`
(`PrintMark-DocumentMetadata-PdfProperties`):

- `DocumentMetadata_ExpandPdfProperties_NoTemplates_GiveNothing`: metadata without the three templates gives no value
  and no diagnostic, and `ToPdfInfo` still maps `author`.
- `DocumentMetadata_ExpandPdfProperties_Templates_ExpandLikeAHeaderCell`: `pdf-author` reads `{author.*.name}` and a
  theme constant, `pdf-subject` drops a conditional group and uses a default and collapses white space, and
  `pdf-keywords` splits a list and a literal at the commas, trims, and drops empty keywords.
- `DocumentMetadata_ExpandPdfProperties_BadTemplates_AreReportedAtThePlaceOfTheMetadata`: a template that expands to
  nothing is one PM0015 note that names the property ("the author is used", "the keywords are used"), a keywords text of
  commas only is the same note, a missing field is PM0015, a late field is a PM0016 error, each at the metadata place
  (`printmark.yaml`, line 4; the empty template at the line of its own key), a warning when strict, and the result is
  null.
- `DocumentMetadata_ExpandPdfInformation_SkippedProperties_AreNotExpanded`: a property whose skip flag is set is left as
  it was and reports nothing (a template with a missing field does not report), the others are expanded.

The custom properties are in `Project/DocumentPropertiesTests.cs` (`PrintMark-DocumentMetadata-CustomPropertiesRead`,
`-CustomPropertyNames`, `-CustomPropertyPrecedence`, and `-CustomPropertyOrder`). The tests build the metadata from YAML
text read with `YamlReader`, call `DocumentProperties.Resolve` with a host dictionary where one is needed, and assert on
the facts, the copies, and the diagnostics (code, severity, file, and line):

- `DocumentProperties_Resolve_FrontMatterValues_AreReadWithDefaultNamespaceAndPrefix`: facts of a block, one of them a
  template over `{docnumber}`, come back in ordinal order with the default namespace and prefix, no copy, and no report.
- `DocumentProperties_Resolve_NamespacePrefixAndInfoKeys_OverrideTheDefaults`: a theory of the six YAML 1.2 spellings of
  a boolean; the block sets the namespace, the prefix, and the copy.
- `DocumentProperties_Resolve_TwoFrontMatterFiles_MergeByNameAndLaterWins`: two layered maps merge by fact name and the
  later file wins.
- `DocumentProperties_Resolve_ValueTemplates_ExpandStaticFieldsAndThemeConstants`: metadata fields, a default, a
  conditional group, a wildcard, a theme constant, and white space that is kept.
- `DocumentProperties_Resolve_TemplateWithMissingField_LeavesTheFactOutWithPM0059`,
  `DocumentProperties_Resolve_TemplateWithLateFieldOrBadSyntax_LeavesTheFactOut`, and
  `DocumentProperties_Resolve_EmptyTemplateResult_IsAnErrorButAnEmptyTextIsAFact`: a fact whose expansion has a problem
  is left out with one error that carries the reason (no PM0015 leaks), and an empty text is a fact.
- `DocumentProperties_Resolve_EscapedBraces_AreLiteral` and
  `DocumentProperties_Resolve_HostValueWithBraces_IsNotExpanded`: the content expands and the host does not.
- `DocumentProperties_Resolve_Values_KeepWhiteSpaceAndCrLfBecomesLf`: exact text, a carriage return becoming a line
  feed.
- `DocumentProperties_Resolve_ControlCharacterOrSurrogatePair_ReportsPM0059` and
  `DocumentProperties_Resolve_LoneSurrogate_ReportsPM0059`: control characters and lone surrogates are refused (the last
  values are made in code, because a test argument cannot carry a lone surrogate), an emoji is accepted.
- `DocumentProperties_Resolve_ValidNames_AreAccepted`,
  `DocumentProperties_Resolve_InvalidNames_ReportPM0059AndAreLeftOut`, and
  `DocumentProperties_Resolve_NameOver127Bytes_ReportsPM0059`: the name rule, from the host and from the content, with
  the limit counted in UTF-8 bytes.
- `DocumentProperties_Resolve_StandardInfoKeys_ReportPM0060AndStayInXmp`,
  `DocumentProperties_Resolve_InfoNotAllowed_ReportsPM0060ForEachFactAndWritesNoInfoEntry`, and
  `DocumentProperties_Resolve_StrictMakesPM0060AnError`: the copy to the information dictionary (nine standard keys, one
  report for each fact for PDF/A-4, an error when strict).
- `DocumentProperties_Resolve_AbsoluteUriOfAnyScheme_IsAValidNamespace`: a `urn:` name (the default ends in a colon), a
  `tag:` name, and `http` and `https` names ending in a slash or a hash are accepted.
- `DocumentProperties_Resolve_InvalidNamespace_ReportsPM0059AndWritesNothing`,
  `DocumentProperties_Resolve_NamespaceThatIsNotText_ReportsPM0059UnlessTheHostGivesOne`, and
  `DocumentProperties_Resolve_InvalidPrefix_ReportsPM0059AndWritesNothing`: fail closed, from the host and from the
  content.
- `DocumentProperties_Resolve_ValueOverLimit_AndMoreThan256Facts_ReportPM0059AndKeepTheFirstInOrder`: a value of 4,096
  characters is written and one of 4,097 is not; of 300 facts the first 256 in ordinal order are kept.
- `DocumentProperties_Resolve_ListOrMapValue_ReportsPM0059`,
  `DocumentProperties_Resolve_UnknownKeyInBlock_ReportsPM0013`,
  `DocumentProperties_Resolve_InfoNotABoolean_ReportsPM0059`, and
  `DocumentProperties_Resolve_NoBlockNoHostValues_GivesEmpty`: the shape of the block.
- `DocumentProperties_Resolve_HostValue_BeatsContentValueOfTheSameName`,
  `DocumentProperties_Resolve_HostNamespacePrefixAndInfo_BeatContent`, and
  `DocumentProperties_Resolve_InvalidHostName_StillReservesTheNameAgainstContent`: the precedence of the host, including
  a name of the host that is not valid.
- `DocumentProperties_Resolve_OrderIsOrdinalAndIndependentOfInputOrder`: the same facts in any input order give the same
  list (upper case before lower case).
- `DocumentProperties_Resolve_Location_NamesTheFileAndLineOfTheKey` and
  `DocumentProperties_Resolve_NameInAMessage_HasNoControlCharacterAndIsCut`: the file and line of a report, no file for
  the host, and a safe name in a message.

The parsing of front matter from a Markdown file is not a scenario of this unit: it is verified by
`MarkdownParser_Parse_FrontMatter_SurfacedWithOffsetAndNotPrinted` in `MarkdownParserTests.cs`, which belongs to the
Markdown parser unit.
