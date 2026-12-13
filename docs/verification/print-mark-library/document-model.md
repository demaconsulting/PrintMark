## DocumentModel Verification

This document describes the unit-level verification strategy for the `DocumentModel` unit.

### Verification Approach

The unit is verified by unit tests in `DocumentModelTests.cs`. The model types are plain immutable records, so the tests
construct them directly and assert on what a consumer can observe: the values read back, the plain text of inlines,
value equality of diagnostics, and the behavior of a derived copy. Nothing is mocked; the unit has no dependencies other
than the .NET base class library.

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory objects.

### Acceptance Criteria

All scenarios below pass on every target framework. Any wrong value read back, any original changed by a derived copy,
or any malformed or duplicate diagnostic code is a failure.

### Test Scenarios

#### Blocks

- `DocumentModel_Document_Construction_ExposesSourceNamesAndBlocksInOrder`: a document returns its source names and
  blocks in the order supplied.
- `DocumentModel_Block_AllKinds_CarrySourceNameAndLine`: every block kind reports its source name and line.
- `DocumentModel_Block_AllKinds_ExposeTheirContent`: heading level, identifier, and content; list order, start number,
  looseness, and items; code text and language.
- `DocumentModel_Block_Attributes_DefaultIsEmpty`: a block starts with an empty attribute bag.
- `DocumentModel_Block_WithExpression_LeavesOriginalUnchanged`: a derived copy changes, the original does not.

#### Inlines

- `DocumentModel_Inline_TextAndCode_PlainTextIsOwnText`: text and code spans return their text.
- `DocumentModel_Inline_FormattingAndLinks_PlainTextIgnoresFormatting`: nested formatting and a link flatten to words.
- `DocumentModel_Inline_Breaks_PlainTextIsSingleSpace`: soft and hard breaks flatten to one space.
- `DocumentModel_InlineText_ToPlainText_Null_ThrowsArgumentNullException`: null content is rejected.

#### Diagnostics

- `DocumentModel_Diagnostic_Construction_CarriesFieldsAndHasValueEquality`: fields are readable; equal values are equal
  and a different line is not.
- `DocumentModel_DiagnosticCodes_AllCodes_AreWellFormedAndUnique`: every code constant has the shape `PM` and four
  digits and no two kinds share a code (found by reflection, so a code added later is checked automatically).
