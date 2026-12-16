### BlockLayouter Verification

This document describes the unit-level verification strategy for the `BlockLayouter` unit.

#### Verification Approach

The unit is verified by unit tests that lay out small documents, built directly from the document model (using the
helpers of `Layout/LayoutTestSupport.cs`) or parsed from short Markdown text, with the built-in theme or a variant of
it, and assert on the rows: positions inside the content area, line texts, styles, spacing, group information for page
breaks, structure elements, and diagnostics. The tests are in `Layout/BlockLayouterTests.cs` (text, headings, lists,
quotations, rules, spacing, characters that cannot be shown), `CodeBlockTests.cs` (code options, wrapping, highlighting,
captions, and admonitions; the same file also holds tests of the parser, the theme binder, and the compiler, which are
verified as their own units), `Layout/TableLayoutTests.cs` (tables), `Layout/BlockLayouterFigureTests.cs` (figures; the
files and diagrams come from a scratch folder through `Layout/FigureTestSupport.cs`), and
`Layout/BlockLayouterSignatoryTests.cs` (signatory blocks, with signers resolved by `SignatoryModel`).
`LineBreaker`, `FontLibrary`, `TableLayouter`, `ImageLibrary`, `SignatoryModel`, `CodeHighlighter`, the theme, and the
document model are documented dependencies and are used for real; a private block type that the unit does not know is
defined in the tests to prove the fallback. Nothing is mocked. The tests that run the paginator over whole documents
(`LayoutSubsystem_*` in `Layout/TablePaginationTests.cs`, `Layout/FigureLayoutTests.cs`, and
`Layout/LayoutSubsystemContentTests.cs`) verify the Layout subsystem, not this unit.

#### Test Environment

No setup beyond the standard test runner. The figure tests write image files into a scratch directory that the tests
delete.

#### Acceptance Criteria

All scenarios below pass on every target framework. A line, marker, bar, or panel outside the content area (also at
extreme nesting), a wrong style or text color, wrong indentation or marker, a bar or panel with a gap, wrong spacing
between blocks, a missing or wrongly nested structure element (including a link split into several elements), a
character that is not replaced or reported once, a failure on an unknown block, a table whose rows lack a cell for a
column, a header that does not stay with its first row, a picture larger than its frame, a missing or unusable picture
that is not reported, an approval block without its lines, anchors, or fields as asked, or a missing report for a style
or a width that cannot be satisfied is a failure.

#### Test Scenarios

- `BlockLayouter_Layout_Paragraph_BecomesRowsOfBodyLinesInsideContentWidth`: a long paragraph gives one row per line in
  the body style, each inside the content width, in one paragraph element, with the line count recorded.
- `BlockLayouter_Layout_Paragraph_BaselineLiesInsideLineBox`: the baseline is in the lower half of the line box.
- `BlockLayouter_Layout_Alignment_CenterRightAndJustifyPlaceLines`: centered, right, and justified lines are placed as
  the alignment says.
- `BlockLayouter_Layout_Headings_UseLevelStyleAndKeepWithNext`: headings use the size and bold face of their level,
  carry the written level and a gap-free outline depth, and keep with the next row.
- `BlockLayouter_Layout_LongHeading_AllLinesKeepWithNext`: every line of a long heading keeps with the next row.
- `BlockLayouter_Layout_NumberedHeadings_PrefixSectionNumbers`: numbering follows the outline, including a document that
  starts at level 2 and levels that are skipped.
- `BlockLayouter_Layout_HeadingsWithoutNumbering_HaveNoNumber`: no numbers without the option.
- `BlockLayouter_Layout_Headings_OutlineLevelsNeverSkipALevel`: outline depths never skip a level.
- `BlockLayouter_Layout_InlineFormatting_SelectsMatchingStyles`: italic, bold, struck, code, and link text get the
  matching styles and the link element with the target address and the paragraph as parent.
- `BlockLayouter_Layout_NestedEmphasis_CombinesAndTogglesSlant`: emphasis in bold is bold italic and emphasis in
  emphasis turns upright.
- `BlockLayouter_Layout_SoftAndHardBreaks_JoinOrSplitLines`: a soft break is a space and a hard break splits the line.
- `BlockLayouter_Layout_BulletList_MarkersBesideIndentedContent`: bullets are right-aligned beside indented content on
  the baseline of the first line, with the list, item, label, and body elements.
- `BlockLayouter_Layout_NumberedList_CountsFromStartAndWidensIndentForWideMarkers`: numbers count from the start number
  and wide numbers widen the indent.
- `BlockLayouter_Layout_NestedList_IndentsAndUsesNextBullet`: nested content is indented one more level with the next
  bullet and nested elements.
- `BlockLayouter_Layout_TightAndLooseLists_SpaceItemsDifferently`: tight and loose lists use their item spacing.
- `BlockLayouter_Layout_EmptyListItem_StillShowsMarker`: an item without content still has a marker.
- `BlockLayouter_Layout_BlockQuote_IndentsWithJoinedBarAndColor`: quoted text is indented and colored, every row has a
  bar, bars join, and a nested quotation has a second bar.
- `BlockLayouter_Layout_QuotedHeadingAndCode_UseQuoteTextColor`: a heading and code inside a quotation take the
  quotation text color, while a heading and code outside it keep their own colors.
- `BlockLayouter_Layout_VeryDeepNesting_KeepsMinimumWidth`: forty nested quotations still lay out all text, inside the
  content area.
- `BlockLayouter_Layout_VeryDeepNestedLists_StayInsideContentArea`: forty nested lists with text and code keep every
  marker, text line, and panel between the left and right edges of the content area and lose no text.
- `BlockLayouter_Layout_VeryDeepNestedAdmonitions_StayInsideContentArea`: forty nested admonition boxes keep every fill,
  text line, and bar between the left and right edges of the content area (the text may be broken between characters in
  the narrowest column) and lose no text.
- `BlockLayouter_Layout_WrappedLinkOfSeveralPieces_IsOneStructureElement`: a link made of plain, bold, and code pieces
  that wraps over several lines is one link element shared by all its pieces.
- `BlockLayouter_Layout_CodeBlock_KeepsLinesVerbatimOnPaddedPanel`: code lines, blank lines, face, panel, joins,
  padding, and the single code element.
- `BlockLayouter_Layout_CodeWithTabs_ExpandsToTabStops`: tabs expand to stops of four columns.
- `BlockLayouter_Layout_LongCodeLine_WrapsInsidePanel`: a long code line wraps inside the padding and keeps all
  characters.
- `BlockLayouter_Layout_ThematicBreak_IsRuleRowWithThemeStyleAndSpacing`: a rule row with the theme width, thickness,
  color, and the larger of the neighboring spaces.
- `BlockLayouter_Layout_BlockSpacing_UsesLargerOfAdjacentSpaces`: the gap between blocks is the larger of the two spaces
  and there is none between lines.
- `BlockLayouter_Layout_UnshowableCharacters_AreReplacedAndReportedOncePerCharacter`: replaced text and one warning per
  character with the first source and line.
- `BlockLayouter_Layout_UnshowableCharactersInCodeAndBullets_AreReplaced`: code and bullets are made showable too.
- `BlockLayouter_Layout_UnknownBlock_IsSkippedWithWarning`: an unknown block is skipped, reported, and its neighbors
  laid out.
- `BlockLayouter_Layout_EmptyDocumentAndRepeatedRuns_StartFromCleanState`: an empty document gives no rows, and repeated
  runs give the same rows without accumulating diagnostics.
- `BlockLayouter_Reset_AfterRun_ClearsListingNumbersAndReportedStyles`: after a run with a captioned listing and an
  unknown signatory style, a reset makes the listing number 1 again and the unknown style is reported again.
- `BlockLayouter_Constructor_NullArguments_ThrowArgumentNullException`: null arguments are rejected.
- `BlockLayouter_Layout_SubstitutedSymbols_AreReportedAsWarningOncePerSymbol`: a symbol replaced by a look-alike is
  reported once as a warning, like a character replaced by a question mark, and the emoji selector after it is not
  reported.
- `BlockLayouter_MakeShowable_MixedUnsupportedCharacters_WarnsOncePerDistinctCharacter`: a look-alike, a character
  without look-alike, a symbol with a selector, and a zero-width space give three warnings (none for the break
  character), each once, at the first place, over two calls.
- `BlockLayouter_Layout_CodeOptions_SizeAndLineNumbers`: the font size of the fence applies and the line numbers count
  from the first line given, as decoration to the left of the code.
- `BlockLayouter_Layout_HighlightedLines_UseHighlightFill`: only the highlighted lines have the highlight fill.
- `BlockLayouter_Layout_Highlighting_UsesThemeTokenColors`: a known language gets the token colors of the theme and an
  unknown one the plain code color.
- `BlockLayouter_Layout_LongLine_WrapsAtSpacesWithHangingIndent`: a long line wraps at spaces with whole words and the
  continuation is indented.
- `BlockLayouter_Layout_NoWrap_ShrinksToFitOrWarns`: with wrapping off the text shrinks to fit one row, or wraps with a
  warning when it cannot.
- `BlockLayouter_Layout_Caption_IsNumberedAboveTheCode`: listing captions are numbered, above the code, kept with it,
  and unnumbered when the theme says so.
- `BlockLayouter_Layout_Admonition_IsABoxWithTitleAndContent`: spacer rows, bold title in the title color, indented
  content, border, fill, and bar on every row, one division element.
- `BlockLayouter_Layout_Admonition_UnknownNameAndGivenTitle`: an unknown kind uses its capitalized name and a given
  title wins.
- `BlockLayouter_Layout_CodeAndAdmonitions_ProducesStructuredRows` (in `CodeBlockTests.cs`; it was a compile-and-render
  test and is now a unit test of the layouter): Markdown with a captioned code block with line numbers and highlighted
  lines and two admonitions gives rows with the complete text, the numbered caption, line numbers as decoration outside
  the structure, a code element, a division element around the admonition content, and no diagnostics.
- `BlockLayouter_Layout_TableRows_AreTableRowsWithHeaderMarked`: the rows of a table share one flow and the header is
  marked.
- `BlockLayouter_Layout_TableWrappedCell_RowHasOneSlicePerLineAndKeepsTogether`: a wrapped cell makes one row per line,
  kept together, with the other cells on the first row.
- `BlockLayouter_Layout_TableHeader_KeepsWithFirstBodyRow`: the header stays with the first body row.
- `BlockLayouter_Layout_TableAlignment_RightAndCenter_PlacedInColumn`: right and centered cells are placed in their
  column.
- `BlockLayouter_Layout_TablePadding_MovesTextAndAddsHeight`: the padding moves the text and adds to the height.
- `BlockLayouter_Layout_TableWidth_FullFillsFrameAutoFitsContent`: a full-width table fills the frame and an automatic
  one fits its content.
- `BlockLayouter_Layout_TableWidth_ShortColumnsStayShortLongColumnGetsTheRest`: short columns keep their width and the
  long cell gets the rest.
- `BlockLayouter_Layout_TableWidth_RelativeWidthsHonored`: the relative widths of the source are followed.
- `BlockLayouter_Layout_TableTooNarrow_ReportsAndFillsFrame`: squeezed columns are reported and the table fills the
  frame.
- `BlockLayouter_Layout_TableColumnSpan_NoLineAcrossSpanningCell`: a spanning cell starts at its column and has no
  line across it.
- `BlockLayouter_Layout_TableFills_HeaderAndStripes`: the header fill and the stripe on every second row.
- `BlockLayouter_Layout_TableBorders_ModesDrawTheirLines`: each border mode draws the lines it names.
- `BlockLayouter_Layout_TableHeaderRule_UsesItsWidthAndColor`: the line under the header has its own width and color.
- `BlockLayouter_Layout_TableHeaderText_BoldInHeaderColor`: header cells are bold in the header color.
- `BlockLayouter_Layout_TableCellInlines_FormattingAndLinks`: formatting and links in a cell keep their styles and
  elements.
- `BlockLayouter_Layout_TableStructure_EveryRowHasAllCellsEmptyOnesAnchored`: every row has a cell for every column and
  the elements nest as table, head, body, row, and cell.
- `BlockLayouter_Layout_TableStructure_ShortRowPaddedSpanRecorded`: a short row is padded and a span is recorded.
- `BlockLayouter_Layout_TableCaption_NumberedAboveByDefaultOrBelow`: the caption of a table is above or below as the
  style says, numbered, and a table without a caption takes no number.
- `BlockLayouter_Layout_TableCaptionBelow_MultiLineCaption_KeepsAllLinesTogether`: a caption of several lines below a
  table keeps with the last table row and every caption line but the last keeps with the next one.
- `BlockLayouter_Layout_Figure_NaturalSizeInRowOfItsHeight`: a picture has its natural size in a row of its height.
- `BlockLayouter_Layout_Figure_WideCappedToFrameRequestedWidthHonored`: a wide picture is scaled to the frame and a
  requested width is honored.
- `BlockLayouter_Layout_Figure_CaptionBelowNumberedInOrder`: captions are numbered in order below their pictures, and a
  picture without a caption takes no number.
- `BlockLayouter_Layout_FigureFlow_PictureKeptWithCaption`: with the caption below the picture row keeps with the next
  row, with the caption above the caption rows keep with the picture.
- `BlockLayouter_Layout_FigureFlow_MultiLineCaptionBelow_KeepsAllLinesTogether`: a caption of several lines below a
  picture: the picture row and every caption row but the last keep with the next row.
- `BlockLayouter_Layout_Figure_DescribedHasFigureNodeDecorativeHasNone`: a described picture is a figure element with
  its text and a picture with neither text nor caption has none.
- `BlockLayouter_Layout_Figure_MissingImageReportedAndReplacedByText`: a missing image is reported with source and line,
  a line of text names it, and the failed figure takes no number.
- `BlockLayouter_Layout_Figure_CorruptImageReportedAndReplacedByText`: a file that is not an image is reported as not
  decodable and replaced by text.
- `BlockLayouter_Layout_Figure_InvalidDiagramReportedAndSourceShown`: a diagram that cannot be drawn is reported and its
  source shown as code.
- `BlockLayouter_BuildSignatoryRows_Group_HeadingHeaderAndOneRowPerSigner`: heading, column header, and one row per
  signer with a signature line and a date line each.
- `BlockLayouter_BuildSignatoryRows_Title_PrintedAboveTheGroups`: a title is printed above the groups.
- `BlockLayouter_BuildSignatoryRows_EmptyGroups_PrintedOnlyWhenShownOrNamed`: an empty group prints its empty text only
  when shown when empty or when the surface names its groups.
- `BlockLayouter_BuildSignatoryRows_Anchors_OnBothLinesOfEverySignerInOrder`: anchors on both lines of every signer in
  order, and none when off.
- `BlockLayouter_BuildSignatoryRows_SignatureFields_OnePerSignerOnlyWhenAsked`: a named field per signer only when
  asked.
- `BlockLayouter_BuildSignatoryRows_Group_FlowCarriesArtifactCopiesOfHeadings`: the rows of a group share a flow with
  artifact copies of the heading and header, none when repeating is off.
- `BlockLayouter_BuildSignatoryRows_UndefinedStyle_ReportedOnceAndBodyUsed`: an undefined style falls back to the body
  style with one warning.
- `BlockLayouter_BuildSignatoryRows_VeryNarrowWidth_ReportsTableTooNarrow`: columns that cannot hold their words are
  reported.
- `BlockLayouter_AppendSignatories_AfterHeading_ReturnsHeadingAndBlocks`: appended blocks keep the heading laid out
  before them.
- `BlockLayouter_BuildSignatoryRows_NullRequest_ThrowsArgumentNullException`: a null request is rejected.
- `BlockLayouter_Toc_NoPageNumbers_HasNoLeaderOrLabel`: with the default theme every entry ends with a leader and the
  label (7 in the test), and with page numbers off every entry is one segment of its title.
- `BlockLayouter_Toc_Connector_AddsColoredGlyphAtListedLevels`: a connector for level 2 puts a glyph and a space in the
  color of the connector before the number of the level 2 entries only, the title starts as far right as the glyph is
  wide, and the second line of a title that wraps starts that far right too.
- `BlockLayouter_Toc_LevelIndent_OverridesStep`: the entries of the levels 1, 2, and 3 stand at 0, at the 40 points of
  the style of level 2, and at two steps of 14 points.
- `BlockLayouter_Toc_TextTransform_ChangesEntriesNotLabels` (`PrintMark-BlockLayouter-TocTextTransform`): an entry on an
  uppercase level has its title in capitals
  with the number and the page label as they are, a list entry keeps `Figure 1:` and changes its title, and the title of
  the part follows its own lowercase style.
- `BlockLayouter_Toc_DefaultsRestated_IsIdenticalToNoKeys` (`PrintMark-BlockLayouter-TocDefaultsRestated`): a contents
  style that states page numbers on, no connector, and the indents 0, 14, and 28 points gives, for the table of contents
  and the list of tables, rows with the same offsets, texts, widths, and segment counts as the style that states none.
- `BlockLayouter_Heading_TextTransform_ChangesInlineTextAndCodeSpansButNotNumbers`: a numbered heading with an
  uppercase style shows its number first and its text and code span in capitals, a paragraph with a lowercase body style
  shows its text and its code span in lower case, and a code block is as written.
- `BlockLayouter_Table_TextTransform_TransformsCellsHeaderAndCaption`: the header, the cells, and the label and text of
  the caption are in capitals with the table and caption styles, and as written without them.
- `BlockLayouter_BuildSignatoryRows_ColumnHeaders_FollowTheTableTextTransform`
  (`PrintMark-BlockLayouter-TextTransformRuns`): with an uppercase or lowercase table style the column headers of the
  signatory table are "NAME", "ROLE", "COMPANY", "SIGNATURE", and "DATE" or their lower-case forms, each wider as
  capitals than as written (so the measure saw the capitals), the name of the signer and the group heading are as
  written, and no text leaves the width of a narrow table.
- `BlockLayouter_Layout_TableVerticalBorders_DrawsFrameAndColumnLines`: with the vertical mode a table of a header and
  two rows has three lines along the rows (the top, under the header, the bottom) and, on every row, the two lines of
  the frame and one line between the two columns, with no line between the body rows.
- `BlockLayouter_Layout_TableOuterBorderColor_ColorsOnlyTheFrame`: with a frame color, the top, the bottom, and the two
  sides are in that color (three of them on each of two rows), while the line between the columns keeps the color of the
  lines and the line under the header keeps the header rule color.
- `BlockLayouter_Layout_TableValign_TopMiddleBottom_ShiftWholeAndHalfLines`: the short cell of a tall row is 3 points
  (the padding) from the top of the row for `top`, half the missing lines lower for `middle`, and all the missing lines
  lower for `bottom`, every line of the tall cell stays at the padding or at the top of its slice, and the one-line
  header cell stays at the padding for all three.
- `BlockLayouter_Layout_TablePaddingPerSide_ChangesRowHeightAndTextPosition`: a padding of 2, 7, 11, and 13 points makes
  a one-line row as high as the line and 13 points, and puts its text 13 points from the left and 2 points from the top.
- `BlockLayouter_Layout_TablePaddingPerSide_LeftAndRightNarrowTheText`: the same text wraps into more rows with a large
  left padding than with a small one.
- `BlockLayouter_Layout_TableStripeStart_OddShadesFirstBodyRow`: with `odd` the first and third body rows have the
  stripe fill, with `even` and with no key the second and fourth do, and the rows of the two last are the same.
- `BlockLayouter_Layout_TableWidthPercent_NarrowsTheTable`: widths of 50% and 96% make the fill that share of the 468
  points, 100% and `full` the whole width, and `auto` less than 100 points for a table of two short cells.
- `BlockLayouter_Layout_TableDefaultsRestated_IsIdentical`: for the padding written as `[3, 5]`, as `[3, 5, 3, 5]`, and
  as `3 5`, a theme that states every table option at its default produces rows with the same gaps, heights, texts,
  positions, fills, lines, and colors as the theme that states none, for a table of six rows with a caption.
- `BlockLayouter_BuildSignatoryRows_PaddingPerSideAndFrameColor_FollowTheTableStyle`: the signatory tables use the sides
  of the padding and the frame color of the table style: equal sides give the same rows, and a padding of 1, 2, 9, and
  12 points makes the header row 4 points higher and puts its text 1 point from the top and 12 from the left, and a
  frame color is on the lines of the table.
