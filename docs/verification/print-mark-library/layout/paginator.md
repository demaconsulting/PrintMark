### Paginator Verification

This document describes the unit-level verification strategy for the `Paginator` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/PaginatorTests.cs` that lay out small documents with the built-in theme or
a variant with a short page (so that a few paragraphs provoke page breaks at known positions) and assert on the items of
the resulting pages: positions, texts, roles, rectangles, page numbers, and diagnostics, and by unit tests in
`Layout/PaginatorFlowTests.cs` that lay out parts with page templates made from small YAML themes and assert on the
identity, geometry, and furniture of the pages (part starts and blank pages, runs and labels, templates, the mirrored
frame, fields by side, and vertical alignment). The destinations, outline, link targets, and the settling of the page
numbers of generated parts are verified by the `Paginator_Paginate_*` tests of `Layout/PaginatorTests.cs` that call the
paginator directly (they are unit tests of this unit: the tests of the navigation feature in `Navigation/` verify the
Navigation subsystem). `BlockLayouter`, `LineBreaker`, `FontLibrary`, `PageLayerPainter`, `PageNumbering`, the theme and
its binder, and the document model are documented dependencies and are used for real. Nothing is mocked. The diagnostics
that the paginator returns (what is the same and is reported once, what differs in its place and is kept) are verified
in `Layout/PaginatorDiagnosticsTests.cs`.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. Content outside the content area, a lost or reordered row, a page
that is not filled before it breaks, a heading at the end of a page, a widow or orphan where the rules allow avoiding
it, a panel or bar with a gap, a missing link rectangle, wrong running text, a layout that differs between two runs, a
loop or exception on oversized content, a blank page that is missing, superfluous, or numbered against the policy, a
page with the geometry or margins of the wrong template, a wrong label, an unreported template problem, or a theme
constant that does not reach the text of the furniture, a layer, a watermark, or an empty signatory group is a failure.
A hairline of a contents connector that does not start at its x, that does not bridge the space above its row (other
than at the top of a page, where it must not), a row with top space that is not placed that far below the top of the
page or that takes the space on a row other than the first, a page that is filled without the top space of its first
row, and content aligned without it are failures too (`PrintMark-Paginator-RowStem` and `-TopSpace`).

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
- `Paginator_Paginate_StackedSignerBlock_MovesWholeToTheNextPageWhenItDoesNotFit`: eight stacked signers on pages of 192
  points of content have every name with its role and its signature line on one page, none is lost, the headings of the
  part and the group stand with the first block, and nothing is reported.
- `Paginator_Paginate_ParagraphSplit_LeavesAtLeastTwoLinesOnEachPage`: room for three of four lines gives two and two.
- `Paginator_Paginate_RoomForOneLine_MovesWholeParagraphToNextPage`: room for one line moves the paragraph.
- `Paginator_Paginate_ThreeLineParagraph_IsNeverSplit`: a three-line paragraph moves as a whole although two lines fit.
- `Paginator_Paginate_RowsTallerThanPage_AreAllPlacedOnePerPage`: rows taller than the content area are all placed, each
  alone at the top of its page and extending beyond the content area.
- `Paginator_Paginate_NoAllowedBreakOnPage_BreaksWhereContentStopsFitting`: a chain of headings with no allowed break is
  placed completely.
- `Paginator_Paginate_StackedSignerBlockTallerThanThePage_SplitsAtTheFitPointWithoutLosingRows`: with 40 points of
  content, a part of two stacked signers has its headings, names, roles, and both lines placed in order over more than
  two pages, no page without content, and nothing is reported.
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
- `Paginator_Paginate_PartStartRules_NextAnyAndVerso`: a part with no start rule continues on the page of the part
  before it, a part that asks for the next page starts one, and a part that asks for a left-hand page needs no blank
  page after a part that ends on a right-hand page and gets one after a part that ends on a left-hand page.
- `Paginator_Paginate_PartWithOtherTemplate_StartsANewPage`: a part with another template starts a new page, in its
  landscape geometry, while a part with the same template continues on the page.
- `Paginator_Paginate_CoverPart_StandsAloneOnItsPage`: the part after a cover starts a new page and the cover page has
  no content.
- `Paginator_Paginate_HeadingStyleStart_StartsPageAndSharesTheBlankPageWithThePartStart`: a part and its first heading
  that both ask for a right-hand page cause one blank page, and a later heading with the same rule starts a page of its
  own on a right-hand page (with a blank page in front where needed).
- `Paginator_Paginate_PartStartRecto_InsertsBlankPageWithoutFurniture`: a part that must start on a right-hand page
  after a part that ends on one gets a blank left-hand page that has no header, takes a number, and is followed by the
  part on page 3.
- `Paginator_Paginate_NoBlankTemplate_InsertedPageIsEmpty` and
  `Paginator_Paginate_ConfiguredBlankTemplate_CarriesItsOwnFooterOnly`: without a blank template the inserted page has
  no text at all; with `defaults.blank-template` it has exactly the footer of that template, no header, and no content.
- `Paginator_Paginate_EmptyPartWithFirstTemplate_PageUsesTheFirstPageTemplate`: the one page of an empty part that names
  a first-page template has the header of that template, and the role of a first page.
- `Paginator_Paginate_ContinuedSignerRowAfterRepeatedHeading_FitsTheContentArea`: for page heights from 200 to 330
  points no content line of a signatory table that rolls over lies below the bottom margin. This guards the fit budget
  of a page that continues a table (the repeated heading and the space above the row that continues it); the situation
  in which the space above the continued row is not zero cannot be reached through the document model today (a row that
  continues a table has no space above it), so the test is a guard and not a reproduction.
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
- `Paginator_Paginate_Headings_DefineOneDestinationEach`,
  `Paginator_Paginate_HeadingWithoutAnchor_GetsGeneratedDestination`,
  `Paginator_Paginate_NumberedHeadings_OutlineHasNumberAndText`,
  `Paginator_Paginate_UnnumberedHeadings_OutlineHasTextOnly`,
  `Paginator_Paginate_BookmarkDepthAndSwitch_LimitTheOutline`, and
  `Paginator_Paginate_LinkToDestination_HasNodeWithDestination` (in `Layout/PaginatorTests.cs`): destinations at the
  height of their headings, generated destinations, outline entries with numbers and depth, the bookmark depth and
  switch, and links that name a destination instead of an address.
- `Paginator_Paginate_MultiPageToc_PrintsRealLabels`, `Paginator_Paginate_RomanFrontRun_TocShowsArabicLabelsOfContent`,
  `Paginator_Paginate_TooFewTocPasses_ReportsUnstableAndStillLaysOut`, and
  `Paginator_Paginate_GeneratedPartsOrNone_SameInputSameLayout` (in `Layout/PaginatorTests.cs`): the labels that a
  table of contents prints are the real labels of the pages, also in a roman front run, an unsettled table is a warning
  that still gives a complete layout, a document without a generated part is laid out once (no warning even with a
  single pass), and the layout is repeatable.
- `Paginator_Paginate_ThemeConstants_ReachFurnitureLayersWatermarkAndSignatoryEmpty` (in `Layout/PaginatorTests.cs`): a
  theme with constants shows `{theme.name}` in a header cell, a footer cell, a text layer, a watermark, and the
  empty-group text of a signatories part, with no diagnostic above information.
- `Paginator_Paginate_ThemeConstants_ReachImageSourceAndLayerCondition` (in `Layout/PaginatorTests.cs`): a theme whose
  image layer reads its source as `{theme.logo}.png` draws the picture that the constant names (read from a scratch
  folder), a layer with the condition `{theme.show}` is drawn, and a layer with the condition `{theme.off|}` (a constant
  that is not defined, with an empty default) is not, with no diagnostic above information.
- `Paginator_Paginate_PartNotInToc_DropsHeadingMarksOnly` (in `Layout/PaginatorTests.cs`): with a contents, a list of
  tables, a listed part, and a part that is not in the contents, the contents list the heading of the first part and not
  that of the second, the list of tables still lists the caption of the second, the second part is laid out with its
  heading and keeps its entry of the outline, with no diagnostic above information.
- `BlockLayouter_Layout_UnlistedHeading_NotInContentsStillInBookmarks` (in `Layout/BlockLayouterPandocTests.cs`,
  `PrintMark-Paginator-UnlistedHeadings`): a contents part over a body whose middle heading is unlisted lists the first
  and the last heading only, while the outline of the document keeps all three.
- `Paginator_Paginate_LetterSpacing_CarriesTheSpacingIntoRunsAndTheirWidths` (`PrintMark-Paginator-RunLetterSpacing`):
  in justified text with 0.5 points of spacing every run carries it, is as wide as its text in the face plus the spacing
  of each character plus the extra space of its spaces, follows the run before it without a gap, every line but the last
  ends at the content width, and the same text without spacing has runs with none.
- `Paginator_PlaceRows_TopSpace_IsTheSpaceAboveTheFirstRowOnly` (`PrintMark-Paginator-TopSpace`): two rows of 10 and 12
  points with gaps of 5 and 7 placed from y 100 stand at 120 and 137 when the first has 20 points of top space (and the
  second 50, which is ignored) and at 100 and 117 without it.
- `Paginator_PlaceRows_RowStem_BridgesTheGapAboveExceptAtTheTopOfAPage` (`PrintMark-Paginator-RowStem`): of three rows
  with stems the first starts at its row (y 100, 6 points high) and the second, which joins the row above, starts at the
  bottom of the first row (110) and ends at its own stem bottom (125), the third, which does not join, starts at its
  row (135), all at x 75 and 0.5 points wide, and a first row with 20 points of top space starts its stem at its row
  (120) without bridging the space.
- `Paginator_Paginate_KeepSpaceAtTop_CountsTheKeptSpaceWhenFillingAPage` (`PrintMark-Paginator-TopSpace`): on a page
  that holds three one-line paragraphs of a style with a space before of 30 points when that space is dropped at the top
  and only two when it is kept, six paragraphs fill three pages of two lines (each starting 30 points below the margin)
  with the key and two pages of three without it (starting at the margin).
- `Paginator_Paginate_KeepSpaceAtTop_ContinuationOfAParagraphStartsAtTheTop` (`PrintMark-Paginator-TopSpace`): a
  paragraph of six lines on a page that holds the kept space and three lines starts 30 points below the margin and
  continues on the next page with three lines at the margin.
- `Paginator_Paginate_ContentValign_CountsTheKeptSpaceAtTop` (`PrintMark-Paginator-TopSpace`, in
  `Layout/PaginatorFlowTests.cs`): a line whose style keeps 40 points of space at the top is 40 points lower at the top
  of a page, 20 points lower in the middle, and where it was at the bottom than the same line without the key.
- `Paginator_Paginate_SignatoriesLayerWithRest_InsertsContinuationPagesInTheRunOfThePage`
  (`PrintMark-Paginator-SignatoryContinuationPages`, in `Layout/PaginatorTests.cs`): a cover in a lower Roman run with a
  signatories layer of 120 points and five signers is followed by continuation pages of the part of the cover and its
  run (the role body, the first starting with "Approvals (continued)"), the names are content once and in order over all
  pages, the labels of the cover and its continuation pages are one range of lower Roman numerals from the first page
  and the body starts at 1 again as a new range, and nothing is reported.
- `PageLayerPainter_SignatoriesLayer_LateFieldWhen_PlansWhatItPaintsAndNeverDropsASigner`
  (`PrintMark-Paginator-SignatoryNoDrop`, in `Layout/SignatoriesLayerTests.cs`): three signers in a box of 100 points
  with a layer shown only by `{page}`, `{pages}`, `{physical-page}`, `{section}`, or `{? {pages}}` are all there, once
  and in order, on a continuation page, and nothing is reported.
- `PageLayerPainter_SignatoriesLayer_LateFieldInTitle_IsTheFinalValueAndNothingIsDropped`
  (`PrintMark-Paginator-SignatoryNoDrop`): a title "Approvals p{page}/{pages}" reads "p1/2" on the page of the layer
  (the page count includes the continuation page that the layer adds), and six signers are all there, in the table and
  the stacked layout.
- `PageLayerPainter_SignatoriesLayer_LateFieldWhenEmpty_HidesTheLayerAndAddsNoPage`
  (`PrintMark-Paginator-SignatoryNoDrop`): a condition that is empty on every page hides the layer and adds no page.
- `PageLayerPainter_SignatoriesLayer_ZeroSigners_ShowsTheEmptyGroupsOnceAndDropsNothing`
  (`PrintMark-Paginator-SignatoryNoDrop`): without signers the empty groups print once, on one page in a tall box and
  continued (still once each) in a box of 60 points, with no signature column, and a hidden layer adds nothing.
- `PageLayerPainter_SignatoriesLayer_ExactFitAtTheBoxBoundary_NeverDropsASigner`
  (`PrintMark-Paginator-SignatoryNoDrop`): at the smallest box height (found by halving to 0.01 point) at which three
  signers fit they are on one page, and at the height just below it they are on two, each once and in order, in the
  table and the stacked layout.
- `PageLayerPainter_SignatoriesLayer_MixedRoleGroups_EverySignerOnceAtEveryCut`
  (`PrintMark-Paginator-SignatoryNoDrop`): authors, reviewers, and approvers in boxes of 24 to 360 points in steps of 8
  (a cut at each kind of row) show every signer once and in order, in both layouts, with no error.
- `PageLayerPainter_SignatoriesLayer_OnAnUnplannedPage_FailsClosedWithAnError`
  (`PrintMark-Paginator-SignatoryNoDrop`): a signatories layer on the template of an inserted blank page, which is not
  planned, is reported as the error `PM0032` ("did not settle") and the result is not successful.
- `PageLayerPainter_SignatoriesLayer_OnTheLastPartOfTheDocument_AppendsTheContinuationPagesAtTheEnd`
  (`PrintMark-Paginator-SignatoryContinuationPages`): a signatories part at the end whose template has a rolling layer
  is followed by the pages of the rest, the last page of the file, whose footer reads "Page N of N", each signer once.
- `PageLayerPainter_SignatoriesLayer_ContinuationPages_ShiftTocBookmarksLinksAndPageCounts`
  (`PrintMark-Paginator-SignatoryContinuationPages`): with a cover that continues on a second page, the outline entries,
  the page number in the contents, the target of a link from one file to a heading of another file, and the page count
  of the footers are each one page later than for the same document whose signers fit the cover.
- `Paginator_Paginate_SignatoriesLayerContinuationTemplate_LayerThemeDefaultAndUnknown`
  (`PrintMark-Paginator-SignatoryContinuationTemplate`, in `Layout/PaginatorTests.cs`): the content of the continuation
  page starts at 300 points when the theme names a template with that top margin, at 200 points when the layer names
  another one over it, at the top margin of the content template when neither does, and a name that the theme does not
  define is an error that names it (`PM0023`) after which the content template is used.
- `Paginator_Paginate_SignatoriesLayerRollover_RepeatsTitleOnEveryContinuationPage`
  (`PrintMark-Paginator-SignatoryContinuationTitle`, in `Layout/PaginatorSignatoryTitleTests.cs`): a cover whose layer
  has a box of 120 points and sixty signers needs at least three pages that continue the layer; the cover starts with
  "Approvals", every continuation page starts with "Approvals (continued)" once, the body page has no title, every
  signer is on exactly one page in order, and nothing is reported.
- `Paginator_Paginate_SignatoriesLayerRollover_HeadingsShownOrHidden_TitleOnEveryContinuationPage`
  (`PrintMark-Paginator-SignatoryContinuationTitle`): with the headings shown the first two texts of every continuation
  page are the title and "Signers (continued)"; with `repeat-headings: false` the title is still on every page and the
  heading only on the first; with `group-headings: false` (also with `repeat-headings: true`) every page has the title,
  then the first signer, no group heading, and no other "continued" text.
- `Paginator_Paginate_SignatoriesLayerRollover_ContinuationTitleMarkerAndNoTitle_DecideTheRepeatedText`
  (`PrintMark-Paginator-SignatoryContinuationTitle`): the `continuation-title` of the layer, the `continued-marker` of
  the theme, an empty marker (the plain title), and a layer with no title (nothing repeated, the heading first) give the
  first text of every continuation page.
- `Paginator_Paginate_SignatoriesLayerRollover_NothingPlacedOnLayerPage_FirstPagePlainThenContinuedTitle`
  (`PrintMark-Paginator-SignatoryContinuationTitle`): with a box of 20 points the cover has no signer, the first
  continuation page starts with the plain title, and every page after it with the title marked as continued.
- `Paginator_Paginate_SignatoriesLayerRollover_OneContinuationPage_HasTheContinuedTitleOnce`
  (`PrintMark-Paginator-SignatoryContinuationTitle`): five signers continue on one page, which has the continued title
  as tagged content, once.
- `Paginator_Paginate_SignatoriesLayerRollover_RepeatedTitle_IsAnArtifactAndTakesItsRoom`
  (`PrintMark-Paginator-SignatoryContinuationTitle`): the title of the first continuation page is content and the title
  of each later page is decoration (one content title in all), nothing is drawn below the content area (72 points from
  the edge), the first row under the title starts at or below its bottom, and the sixty signers are all there.
- `Paginator_Paginate_SignatoriesLayerRollover_RepeatedTitle_IsDeterministicAndAtTheSamePlaceOnEveryPage`
  (`PrintMark-Paginator-SignatoryContinuationTitle`): two layouts have the same texts and positions, and the title is
  at the same distance from the top on every continuation page.

The scenarios of the box of a continued layer are in `Layout/PaginatorSignatoryContinuationBoxTests.cs`; each is a cover
whose layer has a box 30 points in from the left and 50 from the right of the content frame (a bottom-anchored box with
`height: auto`), a padding of 16 points, a border of 2 points, and sixty signers, so that it continues on more than one
page:

- `Paginator_Paginate_StackedLayerContinuation_SignersStandAtTheSameXOnEveryPage`
  (`PrintMark-Paginator-SignatoryContinuationBox`): the names of the signers stand at 118 points (72 + 30 + 16) on the
  cover and on every continuation page, the lines to sign on start at the same places on all of them, and each of the
  sixty signers is there once.
- `Paginator_Paginate_TableLayerContinuation_ColumnsHaveTheSameXAndWidthsOnEveryPage`
  (`PrintMark-Paginator-SignatoryContinuationBox`): with the table layout the headers of the columns stand at the same x
  on the cover and every continuation page, the lines to sign on are as wide, and nothing is wider than the inner width
  of the box.
- `Paginator_Paginate_LayerContinuation_VerticalPaddingReducesTheRoomOfThePage`
  (`PrintMark-Paginator-SignatoryContinuationBox`): with a padding of 60 points a full continuation page carries fewer
  signers than without padding, there are more pages, everything with its padding stays in the content area (72 to 720
  points), and no signer is lost.
- `Paginator_Paginate_LayerContinuation_NoPaddingNoBorderBoxIsTheFrame_IsUnchanged`
  (`PrintMark-Paginator-SignatoryContinuationBox`): a layer with no padding and no border whose box is the content frame
  has its signers at 72 points on every page, no border, and the first row at the top of the content area, as before.
- `Paginator_Paginate_LayerContinuation_VersoPageUsesTheVersoFrame`
  (`PrintMark-Paginator-SignatoryContinuationBox`): with mirrored margins the signers and the border of a verso page
  follow the verso frame and those of a recto page the recto frame.
- `Paginator_Paginate_LayerContinuation_BoxWithoutRoomOnTheContinuationTemplate_ReportsAndFallsBack`
  (`PrintMark-Paginator-SignatoryContinuationBox`): a continuation template whose content frame is 112 points wide gives
  the box no room for a signer inside its padding; the error `PM0032` ("has no room") is reported, all sixty signers are
  there, and the continuation pages have no border.
- `Paginator_Paginate_LayerContinuation_IsDeterministic` (`PrintMark-Paginator-SignatoryContinuationBox`): two layouts
  have the same pages and the same bounds of every item.
- `Paginator_Paginate_BorderedLayerContinuation_DrawsTheBorderAroundTheRowsOfEachPage`
  (`PrintMark-Paginator-SignatoryContinuationBorder`): one border on the cover and on each continuation page, none on
  the body page, at x 102 and 388 points wide in the color and width of the layer, from the top of the content area,
  with the rows and the padding inside it, as high as the rows and not as the page, and lower on the last page than on
  the first.
- `Paginator_Paginate_ContinuationBorder_InheritsNoneOrOwnColorAndWidth`
  (`PrintMark-Paginator-SignatoryContinuationBorder`): without `continuation-border` the continuation pages have the
  color and width of the layer; with `none` they have no border and the cover keeps its own; with a map they have its
  color and width (0.75 points when no width is given) and the cover is unchanged; a layer without a border has none
  anywhere, and one that has only a `continuation-border` has it on the continuation pages only.
- `Paginator_Paginate_ContinuationBorder_FollowsTheLayerPositionAndOpacity`
  (`PrintMark-Paginator-SignatoryContinuationBorder`): the border is under the content with opacity 1 for a layer under
  the content, and over it with the opacity of the layer (0.5) for a layer that is over.
- `Paginator_Paginate_ContinuationTitlePosition_InsideOrAboveTheBox`
  (`PrintMark-Paginator-SignatoryContinuationTitlePosition`): by default (and with `inside`) the title is the first row
  of the box, at the padded edge and below the top padding; with `above` it stands at the left edge of the box and ends
  at or above the top of the border, the signers stay at the padded edge below the top padding, the title is drawn once
  on each page, and no signer is lost.
- `Paginator_Paginate_ContinuationTitlePositionAbove_WithoutTitle_StartsTheBoxAtTheTop`
  (`PrintMark-Paginator-SignatoryContinuationTitlePosition`): a layer with no title and an empty `continuation-title`
  starts its border at the top of the content area on every continuation page.

The scenarios of the gap under the repeated title are in `Layout/PaginatorSignatoryTitleGapTests.cs`; each is a cover
whose layer is boxed, padded by 16 points, and bordered, titled "Approvals" in a style with a `space-after` of 0, 6, or
20 points, with a `signer-gap` of 14 and sixty signers, so that it continues on at least three pages:

- `Paginator_Paginate_TitleAboveTheBox_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage`
  (`PrintMark-Paginator-SignatoryContinuationTitleGap`): with `continuation-title-position: above` and hidden group
  headings, the border starts 0, 6, or 20 points below the title on the first, the second, and the third (and every
  later) continuation page (before the fix 0, 6, and 20 on the first page and 14, 14, and 20 on the later ones).
- `Paginator_Paginate_TitleAboveTheBoxWithHeadings_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage`
  (`PrintMark-Paginator-SignatoryContinuationTitleGap`): the same with the group headings shown, where the first
  continuation page used to leave the larger of the `space-after` and the 16 points above the heading.
- `Paginator_Paginate_TitleInsideTheBox_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage`
  (`PrintMark-Paginator-SignatoryContinuationTitleGap`): with the title inside the box and hidden group headings, the
  first signer starts 0, 6, or 20 points below the bottom of the title on the second, third, and fourth (and every
  later) page of the layer, whatever the `signer-gap` of 14.
- `Paginator_Paginate_TitleInsideTheBoxWithHeadings_LeavesTheSpaceAfterOfTheTitleOnEveryContinuationPage`
  (`PrintMark-Paginator-SignatoryContinuationTitleGap`): the same with the group headings shown, where the heading
  under the title on the second page used to be 16 points below it (the larger of the `space-after` and the
  `space-before` of the heading style) for a `space-after` of 0 and 6, and now is 0, 6, or 20 points below it on every
  continuation page.
- `Paginator_Paginate_TitleGap_KeepsTheSignerGapBetweenSignersAndAllSigners`
  (`PrintMark-Paginator-SignatoryContinuationTitleGap`): the distance between two signers is the same one on every
  continuation page and every signer is drawn once.
- `Paginator_Paginate_TitleGap_IsDeterministic` (`PrintMark-Paginator-SignatoryContinuationTitleGap`): two layouts have
  the same texts and positions.

The scenarios of the empty rows of a layer are in `Layout/PaginatorSignatoryEmptyRowsTests.cs`; each is a cover whose
layer is boxed, padded by 16 points, and bordered, with a group of signers (the label right-aligned in 99 points, a gap
of 20 points, and the name) and a group without signers whose text is "N/A: reason":

- `Paginator_Paginate_LayerEmptyRows_LineUpOnThePageOfTheLayer` (`PrintMark-Paginator-SignatoryContinuationEmptyRows`):
  with `empty-rows` on the layer, "Approver:" ends at 217 points (72 + 30 + 16 + 99) on the page of the layer, and "N/A:
  reason" stands on the same line at the x of the name of the signer.
- `Paginator_Paginate_NoLayerEmptyRows_EmptyTextIsOneParagraph` (`PrintMark-Paginator-SignatoryContinuationEmptyRows`):
  without the key there is no label and the text stands at the padded left edge (118 points).
- `Paginator_Paginate_EmptyGroupAtTheCut_MovesWholeToTheContinuationPageInTheBox`
  (`PrintMark-Paginator-SignatoryContinuationEmptyRows`): with the number of signers at which the group is the first
  thing that no longer fits the box, its label and its text are together on a continuation page, on the same line, with
  the label ending at 217 points and the text at the x of the names, inside the border of the page.
- `Paginator_Paginate_EmptyGroupWithoutRows_AddsNoPageWithOnlyTheTitle`
  (`PrintMark-Paginator-SignatoryContinuationEmptyRows`): with two signers that fit the box and a group without signers
  whose empty text is blank and whose heading is hidden, with and without `empty-rows` on the layer, the document is the
  cover and the body only: no page holds "Approvals (continued)" with nothing under it (0.1.8 added that page when the
  layer had no `empty-rows`).

The scenarios of footnotes are in `Layout/PaginatorFootnoteTests.cs`:

- `Paginator_Footnotes_NotesStandAtTheBottomUnderARule`, `Paginator_Footnotes_NoNotes_NoRuleAndSamePlacement`, and
  `Paginator_Footnotes_NoteThatDoesNotFit_MovesTheRowWithItsReference` (`PrintMark-Paginator-Footnotes`): two notes
  stand below the text and above the footer under a rule a third of the content wide, in order and with their labels; a
  page without notes has no rule and its text is where it was; and when the paragraph that is the last to fit on a page
  gets a note of six lines, it moves to the next page with its reference and the first page has the other paragraphs and
  no note.
- `Paginator_Footnotes_InTableListAndAdmonition_NotesStandOnThePageOfTheReference`,
  `Paginator_Footnotes_PartNumbering_RestartsInEveryPart`, `Paginator_Footnotes_RuleStyle_ChangesTheRuleAndTheGap`, and
  `Paginator_Footnotes_ZeroWidthRule_DrawsNoRule` (`PrintMark-Paginator-Footnotes`): a long table with a note in its
  header and in every tenth row, a list item, and an admonition have each note on the page of its reference with the
  links in both directions, and the header repeated on the next pages without repeating its note; two parts are numbered
  1 each when the theme says so; the rule takes the width, length, color, and spaces of the style, and the gap between
  notes; and a rule of width 0 is not drawn.
- `Paginator_Footnotes_NoteTooLongForThePage_SplitsAndCarriesTheRest`,
  `Paginator_Footnotes_MaxHeight_CapsTheNotesOfEveryPage`, `Paginator_Footnotes_Split_KeepsOrphanAndWidowLines`, and
  `Paginator_Footnotes_CarriedNote_StandsBeforeTheNotesOfTheNextPage` (`PrintMark-Paginator-FootnoteContinuation`): the
  note of the first row that is longer than the share of a page is split with its label and first lines on the first
  page and the rest, without a label, at the top of the notes of the second page, every word once and in order; with a
  cap of 0.4, 0.25, and 0.1 no page has notes taller than the cap and a note of 1800 words ends on pages that hold only
  notes; a sweep over the length of a note finds at least the orphan lines on the first page and the widow lines on the
  second; and a note that carried over comes before the note of the first row of the next page.

The repeated runs for cross-references are in `Layout/PaginatorCrossReferenceTests.cs`:

- `Paginator_CrossReferences_ForwardReference_ResolvesWithoutReport` (`PrintMark-Paginator-CrossReferenceRuns`): a
  reference before its table is "Table 1" in the result, as it is for a table before the reference, with no report.
- `Paginator_CrossReferences_PageForm_WritesThePageOfTheTarget` and
  `Paginator_CrossReferences_PageForm_UsesTheLabelOfThePageRun` (`PrintMark-Paginator-CrossReferenceRuns`): a document
  of three pages names the page of a table that the text before it pushed down ("on page 3") and of a heading on the
  first page, with no "?" and no `PM0029`; a part in a run of lower-case Roman numerals is named "on page i".
- `Paginator_Paginate_SameMessageInThreePlaces_KeepsEveryDiagnostic` (`PrintMark-Paginator-DiagnosticsPerPlace`, in
  `Layout/PaginatorDiagnosticsTests.cs`): three pictures that are not found, two in the first Markdown source and one in
  the second, are three diagnostics with the same message and the places `a.md` 1, `a.md` 5, and `b.md` 1, in that
  order.
- `Paginator_Paginate_SameMessageAtTheSamePlace_IsReportedOnce`: two pictures of one paragraph that are not found are
  one diagnostic, because it is the same in everything.
- `Paginator_Paginate_FurnitureProblemsOnEveryPage_AreReportedOnce`: a theme whose page template has an image layer that
  is not found and a text layer that does not fit its box, on three pages, gives one diagnostic of each, with no source
  and no line.
- `BlockLayouter_Paginate_MathInATableRow_IsPlacedCellByCellInReadingOrder` and
  `BlockLayouter_Paginate_RepeatedTableHeaderMath_IsDecorationInTheCopy` (`PrintMark-Paginator-MathInTableRows`, in
  `Layout/BlockLayouterMathContextTests.cs`): in a table row of two cells with an equation in each the placed items come
  as the text and the equation of the first cell, then those of the second (four runs of items of the cells, each cell
  once), and a table with a repeated header whose header has an equation has the picture of the header in the structure
  on the first page and, on every page that continues the table, a copy that is decoration (no element), one picture on
  each page, with nothing reported.

#### Cancellation and progress (`Layout/PaginatorCancellationTests.cs`)

The tests lay out parts of several pages with a `CompileControl` whose sink records the reports and cancels the token at
a chosen one (`RecordingProgress`): the paginator reports synchronously, so the cancel happens at a known report.

- `Paginator_Paginate_LiveControl_ReportsEveryPartAndPageAndChangesNothing` (`PrintMark-Paginator-Progress-Parts`,
  `-Pages`, `-NoEffect`): a layout with a control that is never cancelled has the page count of a layout without one,
  reports each part once and each page once in order with the part of the page (`part0` first, `part1` last), and has
  `PartCount` 2. The repeat of the reports when the layout runs again is observed through the whole pipeline (the
  Compiler scenario `PrintMarkCompiler_Compile_Progress_ForwardReference_RepeatsLayoutAndPaginationButNotRendering`).
- `Paginator_Paginate_CancelledAtTheFirstPart_Throws` (`PrintMark-Paginator-Cancellation-AtParts`): the cancel at the
  `Layout` report of part 1 ends the layout, and part 2 is never announced.
- `Paginator_Paginate_CancelledAtTheFirstPage_Throws` (`PrintMark-Paginator-Cancellation-AtPages`): the cancel at the
  `Pagination` report of page 1 ends the second pass; every part was announced and no second page.
- `Paginator_Paginate_CancelledBeforeTheFirstRun_ThrowsWithoutAReport` (`PrintMark-Paginator-Cancellation-BeforeRun`): a
  token that is cancelled before the layout ends it before the first run with no report.
