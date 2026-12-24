### PageLayout Verification

This document describes the unit-level verification strategy for the data types of the `PageLayout` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/PageLayoutTests.cs` that construct the types directly and assert on their
values and derived properties (edges of a box, the path and depth of a structure element, the text and space count of
placed text, the page count). `FontLibrary` provides a real face for the runs of the placed text and is a documented
dependency. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong edge, a path that is not outermost first, a wrong depth,
text or space count that does not follow from the runs, lost values, or a layout value that changes when the collection
it was built from changes is a failure.

#### Test Scenarios

- `PageLayout_Area_Edges_AreOriginPlusSize`: right and bottom edges are origin plus size and areas compare by value.
- `PageLayout_StructureNode_Properties_ReportKindParentAndDetails`: kind, parent, heading level, outline level, and
  address are reported, with 0 and none as defaults.
- `PageLayout_StructureNode_PathFromRoot_ListsOutermostFirst`: the path lists the ancestors outermost first and the
  depth counts them.
- `PageLayout_PlacedText_TextAndSpaceCount_ComeFromRuns`: text joins the runs, spaces are counted, each run keeps its
  position, width, face, size, and color, the extra space is recorded, and header and footer text carry no structure
  element.
- `PageLayout_Collections_AreSnapshotsOfTheirSources`: changing the lists passed to a placed text, a page, and a layout
  afterwards does not change them, and they are read-only.
- `PageLayout_TextBlockLabelsAndOutline_AreSnapshotsOfTheirSources`: the same for the lines of a decoration text block
  and the page labels and outline of a layout (assigned after construction), a layout without labels keeps none, and a
  line list cannot be modified.
- `PageLayout_Collections_Null_ThrowsArgumentNullException`: a null collection is rejected.
- `PageLayout_PlacedLink_Target_IsTheUriOfItsElement`: a link rectangle gives its address through its element.
- `PageLayout_PageLayout_PagesAndSetup_AreKept`: the layout keeps its setup, pages, and diagnostics and reports the
  count.
- `PageLayout_StructureNode_TableFigureAndDestinationDetails_AreKept`: a table cell reports the columns it spans (1 by
  default), a figure its alternative text, and a link inside the document its destination and no address.
- `PageLayout_PageIdentityLabelsAndOutline_DefaultToNoneAndAreKeptWhenGiven`: a page has no identity and no size of its
  own and a layout has no labels and an empty outline unless given, and they are kept (identity, size, label ranges, and
  outline entries with their depth, destination, and open state) when given.
- `PageLayout_PlacedDecoration_Records_KeepDrawingOrderOpacityAndRotation`: a shape, a text block (marked as a
  watermark), and a destination keep their drawing position, opacity, rotation, lines, name, and area.
- `PageLayout_PlacedRun_LetterSpacing_DefaultsToZeroAndIsKept` (`PrintMark-PageLayout-RunLetterSpacing`): a run has no
  letter spacing unless given, keeps the one it is given, and is equal to a run of the same values only when the spacing
  is equal.
- `PageLayout_PlacedRun_Rise_DefaultsToZeroAndTheLayoutCarriesTheRise` (`PrintMark-PageLayout-RunRise`): a run has no
  rise unless given, keeps the one it is given, differs from a run without it, and the runs of a paginated paragraph
  with a superscript and a subscript carry a positive and a negative rise while the text around them has none.
