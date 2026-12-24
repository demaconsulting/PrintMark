### SignatoryModel Verification

This document describes the unit-level verification strategy for the `SignatoryModel` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/SignatoryModelTests.cs` that build the metadata of a document directly
from `MetaMap`, `MetaList`, and `MetaScalar` values, call `Resolve`, `Select`, and `Expand` with the default signatory
style of the theme, and assert on the groups, the signers (numbers, places, values), and the diagnostics that come back.
The theme types and the metadata types are documented dependencies and are used for real; nothing is mocked. The
drawing of the signers (lines, anchors, fields) is verified by the block layouter tests, and the whole path from a
project file to a PDF file by the system tests of the library (`PrintMarkLibrary_Signatories_*`,
`PrintMarkLibrary_SignatoriesLayer_*`, and `PrintMarkLibrary_SignatureFields_*`).

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A signer that is missing, duplicated, or numbered differently from
the order of the groups of the style, a number that changes when groups are selected, an entry that is dropped without a
warning, a placeholder that is not replaced, or a character of a pattern that is changed is a failure.

#### Test Scenarios

- `SignatoryModel_Resolve_TextAndMapEntries_NumberedOverAllGroupsInStyleOrder`: text and map entries become signers,
  numbered over the groups in the order of the style whatever the order in the metadata, with their place in the group.
- `SignatoryModel_Resolve_SingleEntryAndMissingKey_OneSignerAndEmptyGroup`: a single entry is one signer and a group
  that is not mentioned has none.
- `SignatoryModel_Resolve_EntryThatIsAList_WarnedAndLeftOut`: an unusable entry is left out with a warning that names
  the group and takes no number.
- `SignatoryModel_Resolve_ListValueInMapEntry_IsJoinedWithCommas`: a list value of a map entry is joined with commas.
- `SignatoryModel_Select_GroupIds_KeepsOrderAndNumbers`: selected groups keep their order and numbers, and no selection
  keeps every group with the same signers and numbers (compared by value, not by identity).
- `SignatoryModel_Select_NullGroups_ThrowArgumentNullException`: a null list of groups is rejected, with and without a
  selection.
- `SignatoryModel_Resolve_ResolvedValues_AreIsolatedFromTheirSources`: changing the dictionary or list that a signer or
  a group was made from afterwards does not change it, and neither can be modified through its own interface.
- `SignatoryModel_Expand_Pattern_ReplacesOnlyKnownPlaceholders`: number, group, and place are replaced and everything
  else, such as backslashes and unknown placeholders, stays.
- `SignatoryModel_Resolve_NullArguments_ThrowArgumentNullException`: null arguments are rejected.
- `SignatoryModel_FieldValue_BuiltInsAndOwnKeys_SignerKeyWins` (`PrintMark-SignatoryModel-RowFields`): the group
  heading, the place in the group, and the number over the document are the values of `group`, `index`, and `n`, a key
  of the signer of the same name wins and the others stay built in, any other name the signer lacks has no value, and
  null arguments are rejected.
- `SignatoryModel_FieldValueAndKnownKeys_ZeroOneAndManySigners_Boundaries` (`PrintMark-SignatoryModel-RowFields`): with
  no signer, one signer, and signers whose entries add keys in two groups the known keys are `name`, `role`, `company`,
  and the keys of all the signers; a single signer is place 1 and number 1, a signer made without a heading has an empty
  group, and null arguments are rejected.
