### StructureTagger Verification

This document describes the unit-level verification strategy for the `StructureTagger` unit.

#### Verification Approach

The unit is verified by unit tests in `Rendering/StructureTaggerTests.cs` that create a real PDF document with PdfKit,
create structure nodes by hand, and assert on the elements that the tagger returns (their standard type, parent, and
whether they are open), on the number of open elements, on the annotations of a page, and, for the details of tables and
figures, on the saved file read back. Nothing is mocked; the
structure builder of PdfKit is a documented dependency.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong type, a heading that follows the level as written instead of
the outline, an element that is created twice (including a second cell for a cell that continues on the next
page), ended too early, or left open, a table whose rows differ that is not listed (or one whose rows agree that is), or
a link area added to an element that is not open is a failure.

#### Test Scenarios

- `StructureTagger_TypeOf_EveryKind_MapsToStandardType`: each kind of node (paragraph, list kinds, quotation, code,
  division, link, the table kinds, caption, figure, formula, table of contents, and table of contents item) maps to its
  standard type.
- `StructureTagger_TypeOf_Heading_UsesOutlineDepthNotWrittenLevel`: a heading is tagged by its outline depth, falls back
  to the written level without a depth, and never exceeds level 6.
- `StructureTagger_Arguments_UnknownKindAndNull_AreRejected`: an unknown kind and null arguments are rejected.
- `StructureTagger_Enter_NestedNode_OpensPathOutermostFirst`: three nested nodes give three open elements, each the
  child of the one before, below the document element.
- `StructureTagger_Enter_SameNodeAgain_ReusesOpenElement`: entering a node twice gives one element.
- `StructureTagger_Enter_SiblingAndChild_EndsOnlyWhatIsLeft`: moving to a sibling ends the first item but keeps the
  list; a child is entered below its open parent; going back to the parent ends only the child.
- `StructureTagger_Enter_CellEnteredAgainInOpenRow_IsTheSameCell` (`PrintMark-StructureTagger-Continuity`): a row of
  three cells whose second cell continues after the third was drawn is one row of exactly three `TD` elements in the
  saved file, in column order, the second holding both pieces of text; the element returned for the second entry is the
  same object; the accessibility checker finds no table finding and the audit is empty.
- `StructureTagger_Enter_LeftCells_EndWithTheirRowAndInFinish` (`PrintMark-StructureTagger-Continuity`): the cells that
  were left stay open while the row is open (six open elements with two cells in the row), end when the next row is
  entered (five), and the cell left in the last row ends in `Finish` (nothing open, the document can be saved).
- `StructureTagger_InconsistentTables_RowsThatDiffer_AreListedWithTheirSource` (`PrintMark-StructureTagger-TableAudit`):
  a table with a row of a spanning cell and one cell and a row of three cells is not listed (a spanning cell counts as
  the columns it spans); a table of rows with two and then three cells is listed with its file name and line; the first
  table is not.
- `StructureTagger_AddLinkArea_OpenAndClosedElement_AddsOnlyWhenOpen`: the area is added while the element is open and
  refused after it has ended; null arguments are rejected.
- `StructureTagger_Finish_OpenElements_AreEndedAndDocumentCanBeSaved`: after finishing nothing is open and the document
  can be saved.
- `StructureTagger_Enter_TableAndFigureNodes_CarryScopeSpanAndAlternativeText`: in the saved file a header cell has the
  column scope, a cell that spans two columns has a column span of 2, and a figure has its alternative text.
- `StructureTagger_AddDestinationArea_OpenAndClosedElement_AddsOnlyWhenOpen`: the area of a link inside the document is
  added while the element is open and refused before it is entered; null arguments are rejected.
- `StructureTagger_TypeOf_EveryKind_MapsToStandardType` (also `PrintMark-StructureTagger-NoteElements`): the kind of a
  footnote is the standard type `Note` and the kind of its reference is `Reference`.
- `StructureTagger_Enter_NoteNode_GetsAUniqueIdentifierEachTimeItIsBegun` (`PrintMark-StructureTagger-NoteElements`): a
  note node with an identifier gives its element that identifier, an element that is begun again for the same node
  (after another element took its place) gets the identifier with a counter, another note keeps its own, and an element
  without an identifier gets none.
- `StructureTagger_Enter_FormulaNode_CarriesTheTexAsAlternativeAndReplacementText` (`PrintMark-StructureTagger-Formula`,
  with the formula row of `StructureTagger_TypeOf_EveryKind_MapsToStandardType`): a formula node of a paragraph with the
  text `E = mc^2` gives an element whose alternate description and replacement text are that text, and in the saved
  PDF/UA file the element is a `Formula` with that alternative text and the file holds `/ActualText (E = mc^2)`.
- `StructureTagger_Enter_FormulaInsideALink_IsAChildOfTheLinkElement` (`PrintMark-StructureTagger-Formula`): with link
  text, an equation in the link, and link text again, the formula element is a child of the element of the link (the
  parent is the same element that the link text got), the link element is still open when its clickable area is added
  after the equation, the second entry of the link gives the same element, and two elements are open (the paragraph and
  the link); the formula keeps its alternate description and replacement text.
