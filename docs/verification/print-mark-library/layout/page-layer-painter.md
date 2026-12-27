### PageLayerPainter Verification

This document describes the unit-level verification strategy for the `PageLayerPainter` unit, including the header and
footer rows that its second source file paints.

#### Verification Approach

The unit is verified by unit tests in `Layout/PageLayerPainterTests.cs`, and by the tests of its signatory layers in
`Layout/SignatoriesLayerTests.cs`, which belong to this review set (and are listed in the SysML model of the unit).
Each test in the first file binds a page template with the layers
or the header it needs from a small YAML theme text, lays out one or two small parts through `Paginator.Paginate` (which
is the only caller of the painter), and asserts on the decoration and the running text of the resulting page: the
shapes, pictures, text blocks, and rules with their bounds, colors, opacity, rotation, and drawing order, the lines of
text with their positions and structure elements, and the diagnostics. `BoxMath`, `LineBreaker`, `FontLibrary`, the
block layouter, the page template and its binder, and the field template are documented dependencies and are used for
real; the picture test uses a real image library with a scratch folder that holds a test PNG, and the signatory layer
tests in `Layout/SignatoriesLayerTests.cs` use the signatory model for real. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner; the picture test writes a small PNG into a scratch folder.

#### Acceptance Criteria

All scenarios below pass on every target framework. A shape in the wrong place, with the wrong color or opacity, a layer
on a page of the wrong side or without its condition, decoration in the wrong order around the content, text that is not
wrapped, aligned, or filled with its fields (the constants of the theme included, also in the source and condition of a
layer), text that overflows its box without a warning, a picture that is not clipped or fitted as asked, a missing
picture that stops the page or is not reported, a watermark that is content, header cells that are not left, centered,
and right inside the content width, a missing rule, a cell block that is not placed at the top, in the middle, or at the
bottom of its row as its alignment says, that falls apart (box, text, and rule moving by different amounts), that
changes the row extent or the roles of the items, or a row without alignment that is not identical to a row aligned at
the top is a failure. A cell or text layer of small capitals that is not made of runs at the small and the full size, a
run that is not as wide as it is drawn, a cell that leaves its place, a cut cell whose ellipsis does not take the style
of the last segment kept, and a layer line that is wider than its box are failures too
(`PrintMark-PageLayerPainter-SmallCaps`).

#### Test Scenarios

- `PageLayerPainter_Paint_RectAndRuleLayers_PlaceShapes`: a rectangle layer gives a shape with its box, color, and
  opacity, and a double rule gives two thin shapes of the box width, one below the other.
- `PageLayerPainter_Paint_OnAndWhen_SelectThePages`: a layer for verso pages appears only on the second page, and a
  layer with a condition appears only when the metadata has a value for it.
- `PageLayerPainter_Paint_UnderAndOver_GoBeforeAndAfterTheContent`: the shape under the content comes before the first
  content line in the item list and the shape over it after.
- `PageLayerPainter_Paint_TextLayer_WrapsAlignsAndFillsFields`: the text is wrapped inside the box, each line is
  centered, the title field is filled in, and every line is content with a paragraph element.
- `PageLayerPainter_Paint_TextTooLongForItsBox_IsClippedAndReported`: lines that begin below the box are left out and
  one warning is reported, and the face of the text is that of the style, not a shrunk one.
- `PageLayerPainter_Paint_ImageLayer_FitsThePictureInItsBox`: a two-to-one picture in a square box covers it (twice as
  wide as the box, shifted left by half the overflow) or is contained in it (half as high as the box, centered).
- `PageLayerPainter_Paint_ImageLayerWithAlphaPng_IsDrawnWithItsTransparency`,
  `PageLayerPainter_Paint_ImageLayerWithInterlacedPng_IsDrawn`, and
  `PageLayerPainter_Paint_ImageLayerWithDamagedPng_ReportsTheReasonOfTheFigurePath`: an image layer with a PNG that
  has an alpha channel is drawn with its transparency, and one with a valid interlaced PNG is drawn as a placed picture
  in its box (no PM0019 for either), while one with a damaged PNG, which neither path
  can decode, gives one warning with the same reason that a figure gives, and no picture.
- `PageLayerPainter_Paint_MissingImage_IsWarningAndLayerIsLeftOut`: a picture that is not there gives one warning that
  names the layer, no picture, and the other layer is still drawn.
- `PageLayerPainter_Paint_TextInZeroAreaBox_IsReportedAsOverflow`: text in a box without width, and in a box without
  height, gives one `PM0022` warning naming the layer and draws nothing, instead of vanishing silently.
- `PageLayerPainter_Paint_UnshowableCharactersInTextLayer_AreReported` and
  `PageLayerPainter_Paint_UnshowableCharactersInHeaderAndFooter_AreReported`: a character that no face has in a text
  layer, the header, or the footer is replaced by a question mark and reported once as a warning (`PM0035`).
- `PageLayerPainter_Paint_EmLengthInBox_IsOfTheBodyTextSize`: a box of 2 em from the left and 3 em wide is 22 and 33
  points at the default body size of 11 and 40 and 60 at a body size of 20.
- `PageLayerPainter_Paint_WatermarkLayer_IsRotatedDecorationText`: the watermark text block is rotated, translucent,
  marked as a watermark, and its line has the role decoration and no structure element.
- `PageLayerPainter_Paint_HeaderRow_PlacesCellsAndRule`: the left cell starts at the left margin, the center cell is
  centered, the right cell ends at the right margin, all as header text without a structure element, and the single rule
  has the content width and lies below the text.
- `PageLayerPainter_Paint_OverfullHeaderRow_CellsStayInsideFrameWithGaps`: a left and a right cell of 80 characters
  around a short center cell are together wider than the frame; the cells stay inside the frame, a gap of at least 12
  points separates neighbors (the center cell moves clear of the right cell), and the long texts end in an ellipsis.
- `LayerPainters_AllocateWidths_FitsShrinksWidestFirstAndHonorsMinimums`: cells that fit keep their widths, otherwise
  the widest give way first and the widths add up to the budget, a minimum width is kept while the budget allows, and
  minimums that do not fit share the budget in proportion (no budget gives no width).
- `PageLayerPainter_Paint_HeaderFirstNone_FirstPageHasNoTextAndNoRule` and
  `PageLayerPainter_Paint_FooterFirstNone_FirstPageHasNoRule`: with `first: none` the first page of the part has neither
  the header text nor its rule (nor the footer and its rule), the second page has both, and the content starts at the
  same height on both pages.
- `PageLayerPainter_Paint_FooterCellsOfDifferentHeight_AlignTopMiddleBottom`: in a footer whose left cell has three
  lines, whose middle cell has one, and whose right cell has two, the cell aligned at the top (the default) stands at
  the top of the row, the one in the middle half of the free height lower, and the one at the bottom on the last line
  of the footer, which ends at the footer distance from the bottom edge.
- `PageLayerPainter_Paint_BottomAlignedCellWithBoxAndRule_MovesAsOneBlock`: a bottom-aligned cell with a box and a cell
  rule shifts its background, text, and rule by the same distance compared with the same cell at the top, and its rule
  ends the row.
- `PageLayerPainter_Paint_CellValign_KeepsHeaderFooterRoleAndRowExtent`: aligned cells keep the header or footer role of
  their text with no structure element, the footer rule and the lines of the tallest cell stay where they were without
  the alignment, a short cell moves to the last line, and the cell of a header row is placed in the middle.
- `PageLayerPainter_Paint_NoValign_IsIdenticalToTopAlignment`: a row without any alignment and the same row with top on
  every cell give identical items (positions included), the output that the layout had before the feature.
- `PageLayerPainter_Paint_RuleOffset_MovesRuleAndReservedHeight`: a header whose rule has no offset stands 3 points
  under its row, one with `offset: 10pt` 10 points and one with `offset: 0` against the row, and the content starts as
  much lower or higher as the rule moved (the header stands far enough from the edge to reserve more than the margin);
  the rule of a footer stands the offset above its row, 3 points without one.
- `PageLayerPainter_Paint_CellRuleOffset_ReplacesTheGapUnderTheCell`: the rule of a cell stands 2 points under the cell
  without an offset and 6 points with `offset: 6pt`, and the row (so the content) grows by the difference.
- `PageLayerPainter_Paint_RowInset_NarrowsAndWidensRowAndRule`: an inset of 12 points narrows the left cell, the right
  cell, and the rule on both sides; a map of 10 and 20 points narrows them by those amounts and keeps the center cell
  centered in what is left; negative values of -6 and -9 points widen the row and rule beyond the frame; the footer
  takes only its own inset (a header without one is untouched) and the content does not move.
- `PageLayerPainter_Paint_CellAlign_LeftCenterRightInsideCell_AndBoxed`: the short second line of a two-line cell lines
  up with the left edge, the middle, or the right edge of the first, longer line as the alignment says, the default is
  the left edge; a right cell aligned left starts at the left edge of its own width; a boxed cell of 120 points is
  centered inside its padding by default and aligns to the padding on the left or right.
- `PageLayerPainter_Paint_NoNewKeys_IsIdenticalToDefaults`: a header that writes the default of every new key (an offset
  of 3 and of 2 points, an inset of zero, and the alignment that each position has anyway) gives the identical items,
  positions included, as the same header that writes none of them.
- `PageLayerPainter_Paint_HeaderGeometry_KeepsHeaderRoleAndNoStructureNode`: with an offset, an inset, and an alignment
  the cells keep the header role and no structure element, and the rule of the header and the rule of the cell are
  both drawn.
- `PageLayerPainter_Paint_TransformedFurnitureText_KeepsHeaderFooterRole`: with an uppercase furniture style the header
  cells `Orchard {title}` and `Page {page}` are drawn "ORCHARD LAYERS" and "PAGE 1", the footer cell "FRUIT 1", and a
  text layer "QUIET LANE" (the fields are expanded first), all with the header or footer role and no structure element,
  while the same theme without the transform draws "Orchard Layers" and "Page 1".
- `PageLayerPainter_Paint_RuleContentGap_MovesTheBodyAndKeepsTheRule` (`PrintMark-PageLayerPainter-ContentGap`): a
  header rule with a content gap of 0 and of 12 points keeps the rule where it was and puts the body 3 points nearer and
  9 points farther than the default, and a footer rule with the default and with 20 points keeps its rectangle while
  every body line of every page stops above it by the gap.
- `PageLayerPainter_Paint_FurnitureLetterSpacing_WidensCellsAndFitsThem`
  (`PrintMark-PageLayerPainter-LetterSpacingFurniture`): with a furniture spacing of 1 point the runs of a header carry
  it, the line "Orchard" is 7 points wider than without and exactly as wide as its run, the right cell still ends at the
  right edge of the frame, and a cell that is too long is shortened with an ellipsis between its neighbors by the spaced
  width.
- `PageLayerPainter_Paint_TextLayerLetterSpacing_WrapsBySpacedWidth`: a text layer entry with a spacing of 1.5 points
  wraps to more lines than the same entry without, none wider than the box, every run carries the spacing and is as wide
  as its line, and the words are the same.
- `PageLayerPainter_Paint_LetterSpacingAndContentGapDefaults_AreIdenticalToNoKeys`
  (`PrintMark-PageLayerPainter-LetterSpacingContentGapDefaults`): a header that writes a content gap of 3 points gives
  the identical items, positions included, as the same header without it, and every run has no spacing.
- `PageLayerPainter_Paint_UnusedSpans_PlaceTheHeaderAsBefore`
  (`PrintMark-PageLayerPainter-LetterSpacingContentGapDefaults`): a header with brackets, doubled braces, and fields but
  no span is placed with the same items, bounds, and texts, and one run for each line, whether the theme defines a
  character style or not, with no report.
- `PageLayerPainter_Paint_CellSpans_MixStylesInOneLine` (`PrintMark-PageLayerPainter-StyledCellText`): a header with
  `[Document: ]{.label}{docnumber}`, `a [note]{.caps} b`, and `[Page ]{.label}[{page}]{.ph}` is placed as three lines of
  two, three, and two runs: the label bold and the value regular, the capitals at 80 percent of the size with a tenth of
  that size as spacing and the line centered, and the number italic and blue on a panel with the right edge at 540; the
  runs follow each other without a gap, each line is as wide as its runs, and the lines share a baseline.
- `PageLayerPainter_Paint_CellSpans_FoldWhiteSpaceAcrossPieces` (`PrintMark-PageLayerPainter-StyledCellText`): the cell
  line `  [A ]{.label}  [ B]{.ph}   ` is the text "A B" in the two runs "A " (bold) and "B" (italic), the white space
  being one space that stays with the piece where it began.
- `PageLayerPainter_Paint_CellSpans_EllipsisKeepsTheStyleOfTheLastKeptSegment`
  (`PrintMark-PageLayerPainter-StyledCellText`): a label followed by a very long tinted text is cut inside the tinted
  run, which ends with an ellipsis in its color, and the cell stays between its neighbors; a very long bold text
  followed by a short tinted tail loses the tail and ends with a bold ellipsis in one run.
- `PageLayerPainter_Paint_TextLayerSpans_WrapMixedRuns` (`PrintMark-PageLayerPainter-StyledTextLayers`): a layer entry
  with `[beta gamma delta]{.ph}` in a box of 150 points wraps as one paragraph, no line is wider than the box, every
  line is as wide as its runs, the tinted runs (over whichever lines the span was wrapped) carry the panel color, the
  color, and the italic face and spell "beta gamma delta", and a second entry `Page [{page}]{.label} of {pages}` is its
  own line of three runs with the number bold.
- `PageLayerPainter_Paint_SpanClassNotDefined_IsReportedAndDrawnPlain`
  (`PrintMark-PageLayerPainter-SpanClassUnknown`): a theme that lost its classes after binding gives one warning
  (`PM0036`) for each class used in the header, whatever the number of pages, and the text is drawn in the style of its
  cell.
- `PageLayerPainter_Paint_TextLayerUndefinedClass_IsReportedOnceAndDrawnPlain`
  (`PrintMark-PageLayerPainter-SpanClassUnknown`): a text layer with the class `ghost` in two entries, bound with the
  class and then without it, gives one warning (`PM0036`) naming the class and draws the words of both entries plain.
- `PageLayerPainter_Paint_SpanClassNotDefined_IsReportedOncePerClassAndLayout`
  (`PrintMark-PageLayerPainter-SpanClassUnknown`): the same undefined class asked for twice on each of three pages gives
  one warning (`PM0036`) in the diagnostics of the painter, a class that the layouter reported for the body text is not
  reported again, another class is reported on its own, every result is the style of the surrounding text, and after a
  reset of the layouter the class is reported again.
- `PageLayerPainter_Paint_ScopedTemplateStyles_DecideHeaderFooterCellsAndReservedHeight`
  (`PrintMark-PageLayerPainter-ScopedTemplateStyles`): a template with a cell style of 50 points and 2 points of spacing
  and its own color for a class gives header and footer cells of that size, spacing, and color with no report, the same
  template without its own styles gives the style and color of the theme, and the larger header height pushes the first
  body line lower.
- `PageLayerPainter_Paint_ThemeConstants_ExpandInImageSourceConditionAndText`: a theme with constants lays out a page
  whose image layer reads its source as `{theme.logo}.png` (the constant names the tall picture, which is drawn 50 by
  100 points contained in a square box), whose layer with the condition `{theme.show}` is drawn, whose layer with the
  condition `{theme.absent|}` (a constant that is not defined, with an empty default) is not, and whose text
  `{theme.label} on` is filled with the constant, with no diagnostic above information.
- `PageLayerPainter_SignatoriesLayer_Box_DrawsBlocksWithBorderAndTagsThem`,
  `PageLayerPainter_SignatoriesLayer_BoxTooSmall_ContinuesTheRestOnTheNextPage`, and the other tests of
  `Layout/SignatoriesLayerTests.cs` (renamed from `PrintMarkLibrary_SignatoriesLayer_*` because they verify this unit;
  they drive the layer through the project loader and the compiler and read the PDF file back, so they need the real
  file scope and renderer): the signatory blocks of a layer are drawn in the box with the border and tagged as content,
  the groups and columns are selected with the signer numbers kept, anchors and the title are honored, a box that is
  too small keeps the rows that fit and continues every other signer once, in order, on the next page under a continued
  heading, without a report, and a layer and a part number the signers alike.
- `PageLayerPainter_SignatoriesLayer_StackedOverride_LaysOutRowsWhilePartStaysATable`
  (`PrintMark-PageLayerPainter-StackedSignatoryLayer`): a layer that asks for the stacked layout with two rows of its
  own shows the names under their group headings without a column header, with two rules of 20 underscore widths and the
  signature anchors of the signers numbered over the document (no date anchor, since its rows have no date line), no
  table cell for the layer, while the signatories part of the same document is the table with its header and the same
  number for the approver, with no diagnostic and no accessibility finding.
- `PageLayerPainter_SignatoriesLayer_StackedBoxTooShort_ContinuesWholeSignerBlocksOnTheNextPage`
  (`PrintMark-PageLayerPainter-StackedSignatoryLayerOverflow`): of three stacked signers a box that holds the names and
  roles of two but not the line of the second draws the heading and the first signer (name and role) and nothing of the
  second (not its name or role); the page after it holds "Signers (continued)" and the second and third signers whole;
  nothing is reported; the same layer without a height draws all three on one page.
- `PageLayerPainter_SignatoriesLayer_StackedBoxTooShortForOneBlock_ContinuesEverythingWithoutAMarker`
  (`PrintMark-PageLayerPainter-StackedSignatoryLayerOverflow`): a box that holds only the heading and the name of the
  first signer draws nothing of the layer (the body text of the page is untouched), the page after it holds the heading
  without a marker and all three signers, and nothing is reported.
- `PageLayerPainter_SignatoriesLayer_BoxWithoutHeightNearThePageBottom_RollsOverInsteadOfRunningOff`
  (`PrintMark-PageLayerPainter-SignatoryBoxWithoutHeight`): a box with no height whose top is near the bottom of the
  content frame keeps the signers that fit below its top, and the sixth of six signers is on the next page, each name
  once, and nothing is reported.
- `PageLayerPainter_SignatoriesLayer_CoverBox220_FiveSigners_AllAppearInOrderAcrossCoverAndContinuationPage`
  (`PrintMark-PageLayerPainter-SignatoryRollover`): a cover with a box of 220 points and one author and four approvers
  shows all five names once and in order over the cover and one continuation page, the continuation page starts with
  "Approvals (continued)" and "Approvers (continued)" and the column header, the pages are 1, 2, and 3 with the footers
  "Page 2 of 3" and "Page 3 of 3" (the cover has none), and nothing is reported.
- `PageLayerPainter_SignatoriesLayer_NothingFitsOrHidden_EverythingMovesOrNoPageIsAdded`
  (`PrintMark-PageLayerPainter-SignatoryRollover`): a box of 20 points leaves the cover without signers and puts all of
  them on the continuation page under the title and the headings without a marker, and a layer whose `when` is empty
  adds no page and no signer.
- `PageLayerPainter_SignatoriesLayer_TitlesWithGroupsAndSpans_AreExpanded` (`PrintMark-PageLayerPainter-Signatories`):
  the title of a layer and the continuation titles (`Approvals{? Rev [{docrev}]{.ph}}`, and a `continuation-title` of
  its own) read "Approvals Rev B" and "More for B" with `docrev: B` and "Approvals" and "More" without it, with the
  character styles applied, and no brace, bracket, or class name is printed.
- `PageLayerPainter_Paint_HeaderCellsWithSmallCaps_PlaceSeveralRunsAtTheirOwnSizes`
  (`PrintMark-PageLayerPainter-SmallCaps`): with small capitals for the furniture style (10 points) the header cell
  "Harbor Row hl-100" is the runs "H", "ARBOR", " R", "OW", " ", "HL", and "-100" at 10 and 8 points, each as wide as
  its text at its size and following the run before it without a gap, the center cell with a bold label, plain text, and
  a span that resets the variant reads "TAG NOTE Fine END" in the runs "T", "AG", " ", "NOTE", " ", "Fine", " ", and
  "END" at 10, 8, 10, 8, 10, 10, 10, and 8 points with only the first three bold, and is centered, the right cell "P",
  ". 1" ends at the right edge, and nothing is reported.
- `PageLayerPainter_Paint_FooterCellWithSmallCaps_SplitsAndPlainFooterStaysOneRun`
  (`PrintMark-PageLayerPainter-SmallCaps`): a footer cell with a size of 70% is the runs "P", "EAR", " ", "TREE", and "
  1" at 10 and 7 points and is centered, and the same cell without the variant is one run "Pear tree 1".
- `PageLayerPainter_Paint_HeaderCellWithSmallCapsTooLong_IsCutAcrossItsSegmentsWithAnEllipsis`
  (`PrintMark-PageLayerPainter-SmallCaps`): a cell of a capital and 120 lower case letters is the runs "A" (10 points)
  and the capitals (8 points); it is cut from the end across the two segments to end with an ellipsis in the style of
  the second, keeps the capital, is as wide as its runs, and stays between its neighbors.
- `PageLayerPainter_Paint_TextLayerWithSmallCaps_WrapsByTheWidthOfThePieces` (`PrintMark-PageLayerPainter-SmallCaps`): a
  text layer of 150 points whose style has small capitals at 60% wraps its eleven words into lines that read as the
  words in capitals, each no wider than 150 points and as wide as its runs, with runs of 10 and 6 points whose widths
  are those of their text, and takes no more lines than the same text without the variant, which has runs of 10 points
  only.
- `Render_ConditionalGroupInHeaderAndFooter_FollowsTheField` (`PrintMark-PageLayerPainter-ConditionalGroups`): a
  header cell and a footer cell `{title}{? Rev {subtitle}}` read "Guide Rev Sub" when the field is set, and a cell with
  a field that is not set reads "Guide" with no "Rev", with no missing-field report in either case.
- `Render_ConditionalGroupInTextLayerWhenAndCover_ExpandsEverywhere` (`PrintMark-PageLayerPainter-ConditionalGroups`):
  on a cover, a text layer with a group that holds a styled span and a field that is not set leaves the group and its
  span out, a group with a field that is set is written, a layer whose `when` is a group of an unset field is not drawn,
  and a `when` group with a set field draws it.
- `Render_NestedConditionalGroupInHeader_IsReportedAsBadField` (`PrintMark-PageLayerPainter-ConditionalGroups`): a
  header cell with a group inside a group is reported as a bad-field error.
- `PageLayerPainter_SignatoriesLayerBox_MinHeight_RaisesTheBoxButNotBeyondTheLimit`,
  `PageLayerPainter_SignatoriesLayerBox_HeightAutoWithBothEdges_FitsAtTheBottomEdge`,
  `PageLayerPainter_SignatoriesLayerBox_BothEdgesWithoutAuto_IsAFixedBox`, and
  `PageLayerPainter_SignatoriesLayerBox_HiddenTarget_IsAZeroHeightBoxAtItsAnchor`
  (`PrintMark-PageLayerPainter-SignatoryBoxAfterTheCut`, in `Layout/SignatoriesLayerBoxTests.cs`, which compiles whole
  projects): a box with `bottom: 66` and `min-height: 200` is 200 points high and ends at y 726 (the line is drawn
  inside the box, so the stroked rectangle is 0.75 points shorter), and with a `min-height` of 900 it is as high as the
  content area allows (654 points); `height: auto` with a top of 200 and a bottom of 66 and one signer is as tall as the
  signer and ends at y 726, while the same two edges without `auto` are the fixed box from 200 to 726; a layer whose
  `when` is empty adds no signer and no page, and a layer placed above it stands 6 points above y 726.
- `PageLayerPainter_Paint_LayerRelativeEdges_FollowTheActualEdgeOfTheOtherLayer`,
  `PageLayerPainter_Paint_LayerRelativeEdges_HiddenTargetIsAZeroHeightBoxAtItsAnchor`, and
  `PageLayerPainter_Paint_HandBuiltBadReferences_AreReportedAndIgnored`
  (`PrintMark-PageLayerPainter-LayerRelativeEdges`): a rectangle written before the layers it is placed against is
  placed 10 points below a text layer (as tall as its text, from y 100) and a rectangle 4 points above that one, in the
  order of the layers; a text layer that is restricted to the other side counts as a box without height at its top (y
  100), for a box of the page and of the content alike; layers of a hand-built template that are placed against each
  other in a circle, against themselves, and against an unknown id give errors that name `a -> b -> a`,
  `against itself`, and `'ghost'`, and every layer is still painted.
- `PageLayerPainter_SignatoriesLayerBox_NoRoomForASigner_IsAnErrorInEveryMode` and
  `PageLayerPainter_SignatoriesLayerBox_LowerThanOneSigner_ContinuesEverySignerOnce`
  (`PrintMark-PageLayerPainter-SignatoriesNoRoom`, in `Layout/SignatoriesLayerBoxTests.cs`): a box with `left: 100%`
  and `right: 0`, one with a `width` of 0, and one whose padding is wider than the box (400 points, and exactly the
  432 points of the box) each give one `PM0032` error that names the layer `approvals` and the template `cover`, in a
  strict and in a normal project, fail the result, and print no signer, while the same box without signers reports
  nothing; a `max-height` of 20 or a `height` of 10, for the stacked layout and the table, keeps no signer on the cover
  and shows the eight signers once and in order on the continuation pages, with nothing reported in a strict build.
- `PageLayerPainter_SignatoriesLayerBox_RelativeLayerOnAContinuationPage_FallsBackAndReportsNothing` and
  `PageLayerPainter_SignatoriesLayerBox_UnknownIdOnACoverWithContinuation_IsStillRefused`
  (`PrintMark-PageLayerPainter-ContinuationEdges`): with `continuation-template: cover`, a Date layer placed `above` or
  `below` the approvals layer compiles in a strict project with no report on the continuation pages, which are made from
  the cover, shows all twelve approvers once and in order, and has the Date text on the cover and on a continuation
  page; a layer placed above an id that does not exist is still the `PM0012` error that names `'ghost'`.
- `PageLayerPainter_ContinuationBox_ResolvesTheBoxOnTheSideOfThePage`
  (`PrintMark-PageLayerPainter-ContinuationBox`, in `Layout/PaginatorSignatoryContinuationBoxTests.cs`): the box of a
  layer 30 points in from the left and 50 from the right of the content frame is, on a recto and on a verso page of a
  mirrored template, at the left edge and with the width of the content frame of that side less those distances, the two
  left edges differ, and a box in the page is in the page whatever the margins are.
- `PageLayerPainter_ContinuationBorderOf_OwnElseTheBorderOfTheLayer_NoneForNoColorOrWidth`
  (`PrintMark-PageLayerPainter-ContinuationBox`): the border of the continuation pages is the border of the layer, its
  own `continuation-border` when it has one, and none for a color that is not set, a width of zero, or a layer with
  neither border.
- `Paginator_Paginate_LayerEmptyRows_LineUpOnThePageOfTheLayer` (`PrintMark-PageLayerPainter-SignatoryEmptyRows`, in
  `Layout/PaginatorSignatoryEmptyRowsTests.cs`): the `empty-rows` of a layer reach the block layouter, so that on the
  page of the layer the label of the group without signers ends at the label column and its text stands at the column of
  the names, and without the key the text is one paragraph at the left edge of the padded box.
