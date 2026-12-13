### BlockLayouter Verification

This document describes the unit-level verification strategy for the `BlockLayouter` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/BlockLayouterTests.cs` that lay out small documents, built directly from
the document model (using the helpers of `Layout/LayoutTestSupport.cs`), with the built-in theme or a variant of it, and
assert on the rows: positions inside the content area, line texts, styles, spacing, group information for page breaks,
structure elements, and diagnostics. `LineBreaker`, `FontLibrary`, the theme, and the document model are documented
dependencies and are used for real; a private block type that the unit does not know is defined in the tests to prove
the fallback. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A line, marker, bar, or panel outside the content area (also at
extreme nesting), a wrong style or text color, wrong indentation or marker, a bar or panel with a gap, wrong spacing
between blocks, a missing or wrongly nested structure element (including a link split into several elements), a
character that is not replaced or reported once, or a failure on an unknown block is a failure.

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
- `BlockLayouter_Constructor_NullArguments_ThrowArgumentNullException`: null arguments are rejected.
