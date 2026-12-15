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

- `DocumentMetadata_TryGet_DottedPath_FindsNestedValues`: map keys and list indexes reach nested values; missing paths
  are reported.
- `DocumentMetadata_Flatten_Tree_GivesSortedDottedPaths`: every text value by sorted dotted path.
- `MetaMap_With_DottedPath_SetsNestedValueWithoutChangingOriginal`: nested paths create maps, list items are addressed,
  and the original is unchanged.
- `DocumentMetadata_FromYaml_NoneKeyword_BecomesEmptyText`: the plain word `none` is empty text and an empty file is an
  empty map.
- `DocumentMetadata_FromRoot_ListRoot_ReportsProblem`: a root that is not a map is reported with the given severity.
- `DocumentMetadata_Layer_Levels_MergeMapsAndReplaceScalarsAndLists`: maps merge by key, scalars and lists replace, and
  the later level wins.
- `DocumentMetadata_ToPdfInfo_StructuredMetadata_MapsToInfo`: authors as a list of maps, subject from the description,
  language from `lang`, and keywords as a list.
- `DocumentMetadata_ToPdfInfo_ScalarKeywordsAndNothingElse_MapsKeywordsOnly`: comma-separated keywords and absent
  fields.
