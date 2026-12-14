## DocumentModel Verification

This document describes the unit-level verification strategy for the `DocumentModel` unit.

### Verification Approach

The unit is verified by unit tests in `DocumentModelTests.cs`. The model types are plain immutable records, so the tests
construct them directly and assert on what a consumer can observe: the values read back, the plain text of inlines, and
the behavior of a derived copy. Nothing is mocked; the unit has no dependencies other than the .NET base class library.

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory objects.

### Acceptance Criteria

All scenarios below pass on every target framework. Any wrong value read back, or any original changed by a derived
copy, is a failure.

### Test Scenarios

#### Blocks

- `DocumentModel_Document_Construction_ExposesSourceNamesAndBlocksInOrder`: a document returns its source names and
  blocks in the order supplied.
- `DocumentModel_Block_AllKinds_CarrySourceNameAndLine`: every block kind reports its source name and line.
- `DocumentModel_Block_AllKinds_ExposeTheirContent`: heading level, identifier, and content; paragraph inline content;
  list order, start number, looseness, and items; the blocks of a list item and of a quotation; code text and language.
- `DocumentModel_Block_Attributes_DefaultIsEmpty`: a block starts with an empty attribute bag.
- `DocumentModel_Block_WithExpression_LeavesOriginalUnchanged`: a derived copy changes, the original does not.
- `DocumentModel_Collections_AreCopiedWhenCreatedOrDerived`: after the producer adds to or clears its own lists, the
  document, a paragraph, and an emphasis still hold what they were given, a derived copy holds the list that was set
  (also after that list is cleared), and a null list is rejected.
- `DocumentModel_Block_Attributes_AreCopiedWhenSet`: changing the producer's dictionary afterwards does not change the
  block's attributes.

#### Inlines

- `DocumentModel_Inline_TextAndCode_PlainTextIsOwnText`: text and code spans return their text.
- `DocumentModel_Inline_FormattingAndLinks_PlainTextIgnoresFormatting`: nested formatting and a link flatten to words.
- `DocumentModel_Inline_Link_ExposesUriAndContent`: a link exposes its address and its text content.
- `DocumentModel_Inline_Breaks_PlainTextIsSingleSpace`: soft and hard breaks flatten to one space.
- `DocumentModel_InlineText_ToPlainText_Null_ThrowsArgumentNullException`: null content is rejected.
