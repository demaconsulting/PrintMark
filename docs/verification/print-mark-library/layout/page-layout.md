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

- `PageLayout_Box_Edges_AreOriginPlusSize`: right and bottom edges are origin plus size and boxes compare by value.
- `PageLayout_StructureNode_Properties_ReportKindParentAndDetails`: kind, parent, heading level, outline level, and
  address are reported, with 0 and none as defaults.
- `PageLayout_StructureNode_PathFromRoot_ListsOutermostFirst`: the path lists the ancestors outermost first and the
  depth counts them.
- `PageLayout_PlacedText_TextAndSpaceCount_ComeFromRuns`: text joins the runs, spaces are counted, each run keeps its
  position, width, face, size, and color, the extra space is recorded, and header and footer text carry no structure
  element.
- `PageLayout_Collections_AreSnapshotsOfTheirSources`: changing the lists passed to a placed text, a page, and a layout
  afterwards does not change them, and they are read-only.
- `PageLayout_Collections_Null_ThrowsArgumentNullException`: a null collection is rejected.
- `PageLayout_PlacedLink_Target_IsTheUriOfItsElement`: a link rectangle gives its address through its element.
- `PageLayout_PageLayout_PagesAndSetup_AreKept`: the layout keeps its setup, pages, and diagnostics and reports the
  count.
