### Paginator Verification

This document describes the unit-level verification strategy for the `Paginator` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/PaginatorTests.cs` that lay out small documents with the built-in theme or
a variant with a short page (so that a few paragraphs provoke page breaks at known positions) and assert on the items of
the resulting pages: positions, texts, roles, rectangles, page numbers, and diagnostics, and by unit tests in
`Layout/PaginatorFlowTests.cs` that lay out parts with page templates made from small YAML themes and assert on the
identity, geometry, and furniture of the pages (blank pages, runs and labels, templates, the mirrored frame, fields by
side, and vertical alignment). The settling of the page numbers of generated parts and the destinations and outline are
verified by tests of the navigation feature in `Navigation/` that call the paginator directly and are named in the
scenarios. `BlockLayouter`, `LineBreaker`, `FontLibrary`, `PageLayerPainter`, `PageNumbering`, the theme and its binder,
and the document model are documented dependencies and are used for real. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. Content outside the content area, a lost or reordered row, a page
that is not filled before it breaks, a heading at the end of a page, a widow or orphan where the rules allow avoiding
it, a panel or bar with a gap, a missing link rectangle, wrong running text, a layout that differs between two runs, a
loop or exception on oversized content, a blank page that is missing, superfluous, or numbered against the policy, a
page with the geometry or margins of the wrong template, a wrong label, or an unreported template problem is a failure.

#### Test Scenarios

- `Paginator_Paginate_EmptyDocument_HasOnePageWithOnlyHeaderAndFooter`: one page with only header and footer.
- `Paginator_Paginate_PageSizes_UseThemeGeometryAndKeepContentInsideMargins`: for both paper sizes the setup is the
  theme's and all content lies inside the margins.
- `Paginator_Paginate_LongText_ContinuesOnNumberedPagesWithoutLosingLines`: pages are numbered, all words are kept in
  order, every page starts at the top of the content area, and lines do not overlap.
- `Paginator_Paginate_Rows_FillPageBeforeBreaking`: the space left at the bottom of a page is smaller than the next row
  with its spacing.
- `Paginator_Paginate_HeadingAtPageEnd_MovesToNextPageWithFollowingText`: a heading that fits at the bottom moves to the
  next page with its text.
- `Paginator_Paginate_ParagraphSplit_LeavesAtLeastTwoLinesOnEachPage`: room for three of four lines gives two and two.
- `Paginator_Paginate_RoomForOneLine_MovesWholeParagraphToNextPage`: room for one line moves the paragraph.
- `Paginator_Paginate_ThreeLineParagraph_IsNeverSplit`: a three-line paragraph moves as a whole although two lines fit.
- `Paginator_Paginate_RowsTallerThanPage_AreAllPlacedOnePerPage`: rows taller than the content area are all placed, each
  alone at the top of its page and extending beyond the content area.
- `Paginator_Paginate_NoAllowedBreakOnPage_BreaksWhereContentStopsFitting`: a chain of headings with no allowed break is
  placed completely.
- `Paginator_Paginate_CodeBlockAcrossPages_PanelContinuesOnEachPage`: the panel is connected on each page and starts at
  the top of the content area on later pages.
- `Paginator_Paginate_BlockQuote_BarCoversSpaceBetweenParagraphsAndIsDrawnBeforeText`: bars join over the space between
  paragraphs and precede the text.
- `Paginator_Paginate_ThematicBreak_PlacesRuleOfContentWidth`: the rule has the content width, thickness, and color and
  lies between the paragraphs.
- `Paginator_Paginate_JustifiedParagraph_RunsSpanContentWidthWithRecordedExtraSpace`: runs are contiguous, span the
  width, and the extra space is recorded.
- `Paginator_Paginate_Links_GetOneRectanglePerLineWithSameElement`: one rectangle per line of a wrapped link and an
  exact rectangle for a link inside a line.
- `Paginator_Paginate_RunningText_FillsFieldsOnEveryPageAndPlacesThem`: title, page, and page count are filled in and
  positioned on every page.
- `Paginator_Paginate_RunningTextAlignmentAndAbsence_FollowsTheme`: right alignment ends at the margin and a theme
  without header and footer has none.
- `Paginator_Paginate_TitleTooWideOrEmpty_IsShortenedOrOmitted`: a long title is shortened with an ellipsis; an empty
  title has no header.
- `Paginator_Paginate_FurnitureReachingIntoMargin_ReservesItsSpace`: content starts below a header that reaches into the
  margin.
- `Paginator_Paginate_FooterReachingIntoMargin_ReservesItsSpace`: no content reaches into a footer that lies above the
  bottom margin, and fewer rows fit on the page than without the raised footer.
- `Paginator_Paginate_FirstRowOfPage_DropsSpaceAbove`: with large spacing around paragraphs every page still starts at
  the top of the content area.
- `Paginator_Paginate_Rows_AreStackedWithSpacing`: rows follow each other with the larger of the two adjacent spaces.
- `Paginator_Paginate_CodeBlock_PanelIsDrawnBeforeItsText`: each panel row precedes the text on it in the drawing order.
- `Paginator_Paginate_UnshowableCharacterInTitleAndText_IsReplacedAndReportedOnce`: a character in the title and text is
  replaced and reported once.
- `Paginator_Paginate_SameInputTwice_GivesSameLayout`: two runs give the same items.
- `Paginator_Paginate_NullArguments_ThrowArgumentNullException`: null arguments are rejected.
- `Paginator_Paginate_PartStartRecto_InsertsBlankPageWithoutFurniture`: a part that must start on a right-hand page
  after a part that ends on one gets a blank left-hand page that has no header, takes a number, and is followed by the
  part on page 3.
- `Paginator_Paginate_PartStartAndFirstPageSide_DecideBlankPages`: no blank page when the part already starts on the
  required side, and one blank page when the first physical page is declared to be a left-hand page.
- `Paginator_Paginate_BlankPolicy_DecidesWhetherBlankPagesAreNumbered`: by default the blank page counts (1, 2, 3); in a
  run that skips blanks it has no label and the next page is 2.
- `Paginator_Paginate_PageRuns_NumberPagesAndGiveLabelRanges`: a roman front run, an arabic body that restarts, and an
  appendix run with a prefix give the labels i, 1, and A-A, the header shows them, and the label ranges (start page,
  style, prefix) are given only when the options ask for labels.
- `Paginator_Paginate_PartTemplates_GiveTheirGeometryAndFirstPageTemplate`: a landscape template gives a landscape page,
  and the first page of a part uses the larger top margin of its opener template.
- `Paginator_Paginate_TemplateProblems_AreReportedAndLayoutContinues`: an undefined template and a first-page template
  of another width are errors, and all text is still laid out.
- `Paginator_Paginate_MirroredGutter_MovesContentFrameBySide`: the content starts at 90 points on a right-hand page and
  at 72 on a left-hand page with a gutter of 18.
- `Paginator_Paginate_SlotsAndFields_FillPerSideAndPage`: the first-page, left-hand, and right-hand rows are used where
  they belong with the part, the title, the section, and the page and page count filled in.
- `Paginator_Paginate_ContentValign_MovesContentToTheMiddle`: a template with centered content places a single line far
  below the top.
- `NavigationSubsystem_Layout_Headings_DefineOneDestinationEach`,
  `NavigationSubsystem_Layout_HeadingWithoutAnchor_GetsGeneratedDestination`,
  `NavigationSubsystem_Layout_NumberedHeadings_OutlineHasNumberAndText`,
  `NavigationSubsystem_Layout_UnnumberedHeadings_OutlineHasTextOnly`,
  `NavigationSubsystem_Layout_BookmarkDepthAndSwitch_LimitTheOutline`, and
  `NavigationSubsystem_Layout_LinkToDestination_HasNodeWithDestination` (in `Navigation/NavigationLayoutTests.cs`):
  destinations, outline entries, bookmark depth, and links to destinations.
- `NavigationSubsystem_TocSettling_MultiPageToc_PrintsRealLabels`,
  `NavigationSubsystem_TocSettling_RomanFrontRun_ShowsArabicLabelsOfContent`,
  `NavigationSubsystem_TocSettling_TooFewPasses_ReportsUnstableAndStillLaysOut`, and
  `NavigationSubsystem_TocSettling_SameInput_SameLayout` (in `Navigation/TocSettlingTests.cs`, which call the paginator
  directly): the labels that a table of contents prints are the real labels of the pages, also in a roman front run, an
  unsettled table is a warning that still gives a complete layout, and the layout is repeatable.
