### BlockLayouter Verification

This document describes the unit-level verification strategy for the `BlockLayouter` unit.

#### Verification Approach

The unit is verified by unit tests that lay out small documents, built directly from the document model (using the
helpers of `Layout/LayoutTestSupport.cs`) or parsed from short Markdown text, with the built-in theme or a variant of
it, and assert on the rows: positions inside the content area, line texts, styles, spacing, group information for page
breaks, structure elements, and diagnostics. The tests are in `Layout/BlockLayouterTests.cs` (text, headings, lists,
quotations, rules, spacing, characters that cannot be shown), `Layout/BlockLayouterPandocTests.cs` (the markers of fancy
lists, unnumbered and unlisted headings, and page breaks), `CodeBlockTests.cs` (code options, wrapping, highlighting,
captions, and admonitions; the same file also holds tests of the parser, the theme binder, and the compiler, which are
verified as their own units), `Layout/TableLayoutTests.cs` (tables), `Layout/BlockLayouterFigureTests.cs` (figures; the
files and diagrams come from a scratch folder through `Layout/FigureTestSupport.cs`),
`Layout/BlockLayouterPictureOptionsTests.cs` (the size of a picture that has a scale or a size, and the report of an
option that the picture does not use), `Layout/BlockLayouterMathTests.cs` (TeX math: inline equations on the baseline of
their line, display equations, equation numbers and labels, and the equations that are written as their source),
`Layout/BlockLayouterMathContextTests.cs` (TeX math in a heading, a table, a caption, a term, link text, and the
contents, and the plain texts of math), and `Layout/BlockLayouterSignatoryTests.cs` (signatory blocks, with signers
resolved by `SignatoryModel`), `Layout/BlockLayouterEmptyRowsTests.cs` (a group without signers laid out by the
`empty-rows` of the stacked layout), and `Layout/CrossReferenceTests.cs` (the label registry, the label entry, and the
reference formatter of `Layout/CrossReferences.cs`, which are parts of this unit and not units of their own, see the
*Unit boundary* of the design, tested directly because they are pure types). `LineBreaker`, `FontLibrary`,
`TableLayouter`, `ImageLibrary`, `MathRenderer`, `SignatoryModel`, `CodeHighlighter`, the theme, and the document model
are documented dependencies and are used for real; a private block type that the unit does not know is defined in the
tests to prove the fallback. Nothing is mocked. The tests that run the paginator over whole documents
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

The criteria of the fidelity polish requirements are failures too: a drawn connector that is not at the stated place,
width, length, and color, that does not join the row above, that is drawn on a wrapped line or another level, or that
does not reserve its length, a leader that is not the stated distance apart (or overlaps), ends at another x on some
entry, or is drawn for a space, a number column below the widest number and one space (or above a gap that passes, or a
level without numbers that loses the gap that is stated for it), a leader glyph that is measured or drawn though the
fonts cannot show it, a row of a signer block that is not the row gap below the row before it (or that has it twice,
after a template left out, or in the table), a piece of small capitals that is not at the small size, text that is not
measured as drawn, a number or a page label that is split, a space at the top of a page that is on a row other than the
first of its block or on a style that did not ask for it, and a restated default that changes a row
(`PrintMark-BlockLayouter-TocConnectorLine`, `-TocLeaderPitch`, `-TocLeaderGlyph`, `-TocNumberGap`,
`-TocNumberGap-Unnumbered`, `-StackedRowGap`, `-SmallCaps`, `-TopSpace`, and `-FidelityPolishDefaults`).

The criteria of TeX math are failures too: an inline equation that does not stand on the baseline of its text, a row
that does not hold an equation above and below its baseline or that is drawn over another row, a line without math that
changed, a display equation that is not on a row of its own, not centered, or split, a number that is not at the right
edge on the baseline of the equation or that runs into it, a label that is not counted, registered, or resolved (also
ahead of the equation), a duplicate label that is not reported, an equation that cannot be drawn and is lost or not
reported, and math in a place that is drawn (a heading, a table cell, a caption, a term, a link, or the contents) that
is lost, written as its source, or reported, a row of a table that is drawn over another, text of cells that is not on
one baseline, a column that an equation squeezes, a plain text that is reported or has no TeX source
(`PrintMark-BlockLayouter-InlineMath`, `-InlineMathRowGrowth`, `-InlineMathScaled`, `-InlineMathUnchanged`, and
`-InlineMathDeterministic`, `-DisplayMath`, `-EquationNumbers`, `-MathProblems`, `-MathInHeadings`, `-MathInTables`,
`-MathInCaptionsAndTerms`, `-MathInContents`, `-MathPlainText`, and `-MathDisplayInline`).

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
- `BlockLayouter_Layout_UnnumberedHeading_NoNumberAndCountersDoNotAdvance`: with numbering on, an unnumbered heading
  (also one level below another) has no number and the headings after it continue the numbers as if it was not there.
- `BlockLayouter_Layout_UnnumberedHeading_KeepsOutlineDepth`: an unnumbered heading below a heading has the next outline
  depth.
- `BlockLayouter_Layout_UnlistedHeading_NotInContentsStillInBookmarks` (through the paginator): a contents part lists
  the two listed headings and the outline holds all three.
- `BlockLayouter_FormatListMarker_Numbering_FormatsNumberAndDelimiter` (a theory): digits, letters (`z.`, `aa.`, `az.`,
  `AB.`), and roman numerals (`iv)`, `(ix)`, `IV.`, `MMMCMXCIX.`) with the three delimiters, and digits for a number the
  numbering cannot express (4000 as roman, 0 and a negative number).
- `BlockLayouter_Layout_FancyList_MarkersFormatted` and `BlockLayouter_Layout_FancyList_WideMarkerPushesTextRight`: a
  lettered list that starts at 3, a roman list, and an ordinary list show `(c) (d) (e)`, `I. II. III. IV.`, and `1. 2.`
  in the label elements; a wide marker moves the text of the items to the right and ends before it.
- `BlockLayouter_Layout_PageBreak_StartsNewPage`, `BlockLayouter_Layout_TwoPageBreaks_OnePage`,
  `BlockLayouter_Layout_PageBreakAtEnd_NoBlankPage`, and `BlockLayouter_Layout_PageBreakFirstInPart_NoBlankPage`
  (through the paginator): one line on each of two pages for one break and for two in a row; one page for a break at the
  end and a break before the first block.
- `BlockLayouter_Layout_PageBreak_MarksTheNextRowOnly`: with and without a break the rows have the same heights and
  gaps, and only the row after the break starts a page.
- `BlockLayouter_Layout_PageBreakInsideItemAndQuote_BreaksThere` and
  `BlockLayouter_Layout_PageBreaks_DoNotLeakBetweenRuns`: a break inside a list item and a quotation marks the row after
  it, and a second layout of the same instance has no breaks of the first.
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
- `BlockLayouter_Reset_AfterRun_ReportsAnUndefinedSpanClassAgain`: a span class that the theme does not define is
  reported once for two uses in one run, the diagnostics are empty after a reset, and the class is reported once again
  in the next run.
- `BlockLayouter_Constructor_NullArguments_ThrowArgumentNullException`: null arguments are rejected.
- `BlockLayouter_MakeShowable_MixedUnsupportedCharacters_WarnsOncePerDistinctCharacter`: two characters that no face
  has, a symbol that another face of the chain has (not reported and not replaced), and a zero-width space give two
  warnings (none for the symbol and none for the break character), each once, at the first place, over two calls.
- `BlockLayouter_MakeShowable_MissingCharacterOfAScript_SuggestsInstalledFontsOnlyWhenOff`
  (`PrintMark-BlockLayouter-MissingGlyphHint`): with installed fonts off, a CJK ideograph, a Thai letter, and a Hangul
  syllable are reported with the script and the suggestions, first to name a font in `typography.fallback-fonts` of the
  theme and then `--system-fonts` (`CompileOptions.UseSystemFonts`), and the
  warning that the output depends on the installed fonts, a private-use character is reported without the suggestion,
  and all four keep the code `PM0035` and the severity Warning; with installed fonts on (the fixture fonts), the
  ideograph that an installed font has is not reported, and the character that only the face that forbids embedding has
  and the private-use character are reported without the suggestion.
- `BlockLayouter_MakeShowable_ThemeFallbackFonts_AreSearchedAndSuggestedBeforeInstalledFonts`
  (`PrintMark-BlockLayouter-MissingGlyphThemeFallback`, `PrintMark-BlockLayouter-MissingGlyphHint`): with the fixture
  CJK font as a theme fallback font, an ideograph that it has is not replaced or reported, and a Hangul syllable that
  nothing has is replaced and reported once with the text "not in any of the bundled fonts or the fallback fonts of the
  theme", the advice to add a font to `typography.fallback-fonts`, and then `--system-fonts` with the note that the
  output depends on the installed fonts, in that order.
- `BlockLayouter_MakeShowable_ThemeFallbackFontsAndInstalledFonts_NamesAllThatWereSearched`
  (`PrintMark-BlockLayouter-MissingGlyphThemeFallback`): with installed (fixture) fonts on as well, the Hangul syllable
  is drawn with the installed font, and the one character that nothing has is reported with the text "or the fallback
  fonts of the theme or of the installed fonts that may be embedded" and without `--system-fonts`.
- `BlockLayouter_MakeShowable_HostFallbackFonts_AreSearchedAndSuggested`,
  `_ThemeAndHostFallbackFonts_NamesBothAsSearched`, `_HostFallbackFontsAndInstalledFonts_NamesAllThatWereSearched`, and
  `_WithoutHostFallbackFonts_MessageIsUnchanged` (`BlockLayouterHostFallbackTests.cs`,
  `PrintMark-BlockLayouter-MissingGlyphHostFallback`): with the fixture CJK font as a host font, an ideograph that it
  has is not replaced or reported and a Hangul syllable is reported with "or the fallback fonts of the compilation", the
  advice to add a font to `typography.fallback-fonts` or to `CompileOptions.FallbackFonts`, and then `--system-fonts`;
  with a theme font and a host font the text is "the fallback fonts of the theme and of the compilation"; with installed
  fonts on it is "or the fallback fonts of the compilation or of the installed fonts that may be embedded" without the
  advice; and without host fonts the two messages (a Hangul syllable with the advice and a private-use character without
  it) equal the full text that they had before host fonts existed.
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
- `BlockLayouter_Layout_TableRow_FirstLineAnchorsTheCellsThatStartLower` (`PrintMark-BlockLayouter-TableCellAnchors`):
  for a row of several lines with a short ID and a short second cell beside a long cell, the first line of the row holds
  an anchor for each of the two short cells when the table is middle or bottom aligned, none when it is top aligned, and
  no later line holds any.
- `BlockLayouter_Layout_Table_NodeCarriesSourceFileAndLine` (`PrintMark-BlockLayouter-TableSource`): a table written at
  line 3 of `t.md` gives a table node with that file name and line.
- `BlockLayouter_Layout_TableAlignment_RightAndCenter_PlacedInColumn`: right and centered cells are placed in their
  column.
- `BlockLayouter_Layout_TablePadding_MovesTextAndAddsHeight`: the padding moves the text and adds to the height.
- `BlockLayouter_Layout_TableWidth_FullFillsFrameAutoFitsContent`: a full-width table fills the frame and an automatic
  one fits its content.
- `BlockLayouter_Layout_TableWidth_ShortColumnsStayShortLongColumnGetsTheRest`: short columns keep their width and the
  long cell gets the rest.
- `BlockLayouter_Layout_TableWidth_RelativeWidthsHonored`: the relative widths of the source are followed.
- `BlockLayouter_Layout_MatrixWithEqualDashes_UsesContentWidthsInsteadOfEqualShares`
  (`PrintMark-TableLayouter-ContentWidths`, in `TableLayoutTests.cs`): a 40-row table like a generated test matrix (test
  names of 31 or 76 to 100 characters, requirement ids of up to 28, two numeric columns, zero-width spaces after the
  separators) with a separator of equal dashes has no relative widths, is not reported as too narrow, is laid out the
  same on a second run, has at most 70 % of the lines that equal shares of a quarter of the frame give, has a numeric
  column narrower than 15 % of the frame, breaks an identifier only after an underscore or a hyphen (never inside a
  word), and keeps at least ten requirement ids whole.
- `BlockLayouter_Layout_TwoHundredCharacterHashWithoutRatio_ContentGivesTheHashTheRoom`
  (`PrintMark-TableLayouter-ContentWidths`, in `TableLayouterLadderTests.cs`): the table of the 200-character hash with
  a separator of equal dashes is reported once, the hash breaks into two or three pieces that join back, no prose word
  breaks, and the short ID stays whole (not `REQ-` and `001`: the step to the floors starts from the whole words), where
  the same table with a ratio also keeps the ID whole and breaks the hash into more pieces
  (`BlockLayouter_Layout_TwoHundredCharacterHash_CharacterBreaksWithPm0027AndOthersStayWhole`).
- `BlockLayouter_Layout_DistinctDashes_KeepTheRatioAndTheLongestWord` (`PrintMark-TableLayouter-RelativeWidths`): dashes
  of 5 and 20 give the 20/80 split, and a column given 2 % keeps its 43-character hyphenated word on one line.
- `BlockLayouter_Layout_SeventyCharacterTokenAndOneGlyphFloor_KeepTheLadder` (`PrintMark-LineBreaker-WholeTokenLimit`):
  a 70-character token stays on one line in an automatic table with a short column and no report, and fourteen
  40-character words in one table still break between characters with the report (`PM0027`).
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
- `BlockLayouter_Layout_InlineImage_ScaledToLine`, `BlockLayouter_Layout_InlineImage_WidthAttribute`: an inline picture
  without a size is as high as a line of text with its proportions kept, in the row of its line between the text before
  and after it; a width, or a width and a height, set the size, and a wide picture is limited to the frame.
- `BlockLayouter_Layout_InlineImage_MidSentence_XPositionsFollowText` and
  `BlockLayouter_Layout_InlineImage_Justified_XIncludesExtraSpace`: the picture starts where the text before it ends and
  the text after it starts where the picture ends, also on a justified line, where the extra space of the spaces is
  counted and the line ends at the right margin.
- `BlockLayouter_Layout_InlineImage_TallerThanLine_RowGrows` and
  `BlockLayouter_Layout_InlineImage_SmallPicture_RowKeepsLineHeight`: a picture taller than the room above the baseline
  makes the row grow by the difference and moves the text down by it, with the bottom of the picture on the baseline; a
  small picture leaves the row as high as a line.
- `BlockLayouter_Layout_InlineImage_WrapsLikeAWord`: twelve pictures in a long paragraph wrap with the words and none
  passes the right margin.
- `BlockLayouter_Layout_InlineImage_VectorSvg_StaysVectorWithFigureNode`: a vector picture stays a drawing, a described
  picture is a figure element that is a child of the paragraph with the alternative text, and one without has none.
- The size and the report of the options of a picture (`PrintMark-BlockLayouter-PictureOptionSizes`,
  `-PictureOptionSizesInline`, and `-PictureOptionsUnused`, in `Layout/BlockLayouterPictureOptionsTests.cs`):
  `BlockLayouter_Layout_FigureWithScale_IsPlacedAtTheScaledNaturalSize` (a PNG file of 40 by 20 pixels is 30 by 15
  points, and 60 by 30 with a scale of 2; a diagram with a scale of 0.5 is half the size of the same diagram, under a
  trusted scope and a contained scope in each link mode, with nothing reported),
  `BlockLayouter_Layout_FigureWithSize_IsPlacedAtThatSize` (`size=200x100` is 150 by 75 points, and a `width` still
  wins), `BlockLayouter_Layout_InlineImageWithScaleOrSize_KeepsItsOwnSize` (a picture in a line of text with a scale or
  a size has that size and not the height of a line, and without them it has the height of a line), and
  `BlockLayouter_Layout_ParameterThatThePictureDoesNotUse_IsPM0044WithTheLine` (a `theme` on a PNG file is one PM0044
  warning with the line of the figure and the name of the option, for a figure and for a picture in a line of text, and
  the picture is placed).
- `BlockLayouter_Layout_InlineImage_Missing_PM0024AndAltText`,
  `BlockLayouter_Layout_InlineImage_PixelFallback_ReportedOnce`, and
  `BlockLayouter_Layout_InlineImageInTableCell_StaysAltText`: a missing picture is reported with the code, source and
  line of a figure (an error when strict) and replaced by text, a picture drawn as pixels is reported once as `PM0038`,
  and a table cell holds no picture.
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
- `BlockLayouter_Toc_ConnectorLine_DrawsStemAndTickAndReservesItsLength` (`PrintMark-BlockLayouter-TocConnectorLine`): a
  connector line of 0.75 points, 8 points long, in green for level 2 gives the entries of level 2 a stem (at x 14, with
  its lower end at the bottom of its row for the entry that another of its level follows and at the bottom of the tick
  for the last one, joining the row above) and a tick (8 by 0.75 points, 0.26 em above the baseline) in that color under
  the text, the entry of level 1 and the wrapped lines of a title only the text, a space of 8 points before the number
  and no glyph, the title and the wrapped lines 8 points farther right than without the connector, and every last line
  of an entry ends at the right edge.
- `BlockLayouter_Toc_ConnectorLine_RunsOnThroughDeeperEntriesToTheNextEntryOfItsLevel`
  (`PrintMark-BlockLayouter-TocConnectorLine`): the stem of an entry that another entry of its level follows runs on to
  the bottom of its row, over its wrapped lines and through the rows of its deeper entries (which also carry their own
  stem and tick), ends at the tick of the last entry of its level, and the entries of level 1 have none.
- `BlockLayouter_Toc_ConnectorLine_DefaultLengthIsOneEmInTheColorOfTheEntry`
  (`PrintMark-BlockLayouter-TocConnectorLine`): a connector line without length and color reserves one em of the entry
  (a tick one em long and a space of the same width), has the color of the text of the entry, applies to the levels 2 to
  6 only, and a glyph connector draws no stem.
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
- `BlockLayouter_Layout_LetterSpacing_WidensParagraphHeadingAndListMarkers`
  (`PrintMark-BlockLayouter-LetterSpacingRuns`): a paragraph with 0.5 points, a heading of 20 points with `0.1em`, and
  the marker of a list item with the body spacing are as wide as their text in the face plus the spacing of each
  character, their runs carry the spacing, and the paragraph without the key has none.
- `BlockLayouter_Layout_LetterSpacing_Paragraph_WrapsByTheSpacedWidth`: a paragraph of 120 words with 1 point of spacing
  has more lines than without, every line is inside the content width, and the words are the same.
- `BlockLayouter_Toc_LetterSpacing_IsPartOfEveryWidthAndLabelsStillEndAtTheEdge`
  (`PrintMark-BlockLayouter-TocLetterSpacing`): with 0.5 points on the body every segment of every entry carries it, the
  page label is as wide as its digit and the spacing, and every line ends exactly at the content width with and without
  spacing.
- `BlockLayouter_Layout_HeadingNumberGap_PutsTheTitleInAColumnAndHangsItsLines`
  (`PrintMark-BlockLayouter-HeadingNumberGap`): with the gaps 28 and 40 the number is a row item at the left edge in
  front of the title in the same element and on the same baseline, the title is at 28 or 40 points for depth 1 and 2,
  and every line of a long title starts at 28 and fits the width that is left.
- `BlockLayouter_Layout_HeadingNumberGap_NeverOverlapsAndKeepsEmptyTitlesAndNumbersWithoutGap`: a gap of 3 starts the
  title after the number and one space, a heading without a title has only its number, without a gap the number is the
  first word of the title, and a gap wider than the frame leaves the minimum width to the title.
- `BlockLayouter_Toc_NumberGap_WidensTheNumberColumnAndNeverNarrowsIt` (`PrintMark-BlockLayouter-TocNumberGap`): with
  the gaps 40 and 60 the title of level 1 starts 40 points and those of levels 2 and 3 60 points after the number, the
  wrapped lines hang there, a gap of 2 gives the widest number and one space, and without the key the column is the
  widest number and 0.6 em.
- `BlockLayouter_Toc_NumberGap_FloorIsTheWidestNumberAndOneSpace` (`PrintMark-BlockLayouter-TocNumberGap`): with the
  numbers 1, 12, and 123 a gap of 0 and a gap of the widest number plus 1 point both give a column of the widest number
  and one space for every entry (and an entry without a number starts its title there), a gap of exactly that floor and
  a gap of 90 points are kept as they are, and without the key the column is the widest number and 0.6 em.
- `BlockLayouter_Toc_NumberGap_LevelWithoutNumbers_KeepsItsStatedColumn`
  (`PrintMark-BlockLayouter-TocNumberGap-Unnumbered`): with the gaps 30, 50, and 70, the titles of the entries of level
  1 that have no number (the first and the last entry) start 30 points from the left edge although another level has
  numbers, the entry of level 2 keeps its column of 50 points after its indent, the wrapped lines of the long title of
  level 3 without a number start 28 plus 70 points from the edge on every line, and without the key such a level has no
  column (its titles start at its indent).
- `BlockLayouter_Toc_Leader_GlyphTheFontsCannotShow_IsReplacedAndReportedOnce`
  (`PrintMark-BlockLayouter-TocLeaderGlyph`): a leader glyph that no font face has (U+4E2D), in the dotted form
  and with a spacing of 6 points, is replaced by a question mark in every segment of the leader (no segment holds the
  glyph), gives the text and the width of the same contents with a question mark as the leader, ends every line at the
  right edge, and is reported once as a warning (`PM0035`) however many entries have a leader.
- `BlockLayouter_Toc_LeaderPitch_SetsTheDistanceAndEndsAtTheSameXOnEveryEntry`
  (`PrintMark-BlockLayouter-TocLeaderPitch`): with a leader spacing of 0 and of 1 point (below the advance of the dot)
  the dots of every entry are one advance apart with no letter spacing, end 6 points before the page label at the same x
  on every entry, and are the most that fit; with 6 points the dots are 6 points apart through a letter spacing of 6
  less the advance, there are fewer of them, and the segment is as wide as its dots and the spacing say; every line
  still ends at the right edge, and without the key the leader is the dot and a space as before.
- `BlockLayouter_Toc_LeaderPitch_SpaceLeaderDrawsNoLeader` (`PrintMark-BlockLayouter-TocLeaderPitch`): with a space as
  the leader and a spacing of 2 points the entry has no leader and the label ends at the right edge.
- `BlockLayouter_Layout_InlineCodeAbsoluteSize_IgnoresTheSurroundingSizeAndUsesTheColor`
  (`PrintMark-BlockLayouter-InlineCodeSize`): with a size of 9 and a color the code spans of a heading of 30 points and
  of a paragraph are 9 points in that color and the text around them is not; without a size they are 0.9 times the size
  around them.
- `BlockLayouter_Layout_InlineCodeBackground_IsDrawnBehindCodeSpansOnlyAndFallsBackToTheSurroundingPanel`
  (`PrintMark-BlockLayouter-InlineCodeBackground`): with a background for inline code the code spans of a heading, a
  paragraph (also in a span that has a panel), a list item, and a table cell carry that panel, no other run has one but
  the span with its own, the code block line has none, and without the key a code span has no panel or the one of the
  span around it.
- `BlockLayouter_Layout_ListLineHeight_AppliesToItemParagraphsOnly` (`PrintMark-BlockLayouter-ListLineHeight`): with a
  line height of 1.6 the paragraphs of a list item, of a nested list, and the row of an empty item are 1.6 times the
  size high, the marker follows, the paragraph before the list keeps the body line height, and a theme without the key
  keeps it everywhere.
- `BlockLayouter_Layout_EmptyListItem_RowFollowsTheListLineHeightAndShowsItsMarker`
  (`PrintMark-BlockLayouter-ListLineHeight`): an empty list item is a row 1.8 times the text size high with a list style
  of 1.8 and as high as the body line without one, holds only its marker (`1.`) in the element of the label, at the top
  of the row and on the baseline of that height.
- `BlockLayouter_Layout_TextFidelityDefaultsRestated_IsIdenticalToNoKeys`
  (`PrintMark-BlockLayouter-TextFidelityDefaults`): a theme that writes a letter spacing of 0, the scale and family of
  inline code, the body line height for lists, and a character style that the text never names lays out a heading,
  paragraph (with brackets and braces that are not spans), list, table, and code block with the
  same rows (gaps, heights, positions, widths, sizes, and spacings) as the theme that writes none, and a theme with
  another list line height does not.
- `BlockLayouter_Layout_UnusedSpans_LayOutAsBefore` (`PrintMark-BlockLayouter-TextFidelityDefaults`): a document with
  brackets, braces, a link, and odd marks lays out with the same rows with and without a theme that defines a character
  style, and a document that uses the style differs.
- `BlockLayouter_Layout_StyleWeight_IsTheWeightOfTheFace` (`PrintMark-BlockLayouter-StrongWeight`, in
  `BlockLayouterWeightTests.cs`): a Light body and an ExtraBold heading in Montserrat keep the weight that was asked for
  and draw the Light and the ExtraBold face.
- `BlockLayouter_Layout_StrongText_IsAtLeastBoldAndNeverLighter` (same requirement): strong text in the Light body is
  700 and strong text in the ExtraBold heading stays 800.
- `BlockLayouter_Layout_Emphasis_KeepsTheWeight` (same requirement): emphasis keeps the weight 300 and turns italic, and
  strong emphasis is 700 and italic.
- `BlockLayouter_Layout_InlineCode_TakesTheWeightClassOfTheText` (same requirement, five cases): inline code in the code
  family is 400 for a text weight below 600 and 700 from 600 up.
- `BlockLayouter_Layout_SpanWeight_ReplacesTheSurroundingWeight` (same requirement): a class with the weight 800 draws
  800 and a class that states no weight keeps the weight 300 of the body.
- `BlockLayouter_Layout_HeadingWithRegularWeight_IsNotBold` (same requirement): a heading whose style states 400 is not
  bold, so that the weight and not the built-in bold decides.
- `BlockLayouter_Layout_Span_AppliesItsStyleToItsTextOnly` (`PrintMark-BlockLayouter-SpanRuns`): a paragraph with a
  tinted italic span, capitals at 50 percent of the size with a tenth of that size as spacing, and a bold span is cut
  into segments of those styles in order with the words unchanged, the capitals uppercase, the segments before and after
  the spans in the style of the body, and a line width that is the sum of the widths of its segments; a heading and a
  table cell take the styles of their spans over their own.
- `BlockLayouter_Layout_Span_InnerStyleWins` (`PrintMark-BlockLayouter-SpanRuns`): a span that sets regular weight and
  upright slant inside strong and emphasized text is regular and upright while the rest of the text stays bold and
  slanted, a link inside a span has the link color and its element, a span inside a link has the color of the span and
  the link element, and a span with another family inside strong text has that family in bold.
- `BlockLayouter_ApplySpan_StatedValuesReplaceAndOthersAreKept` (`PrintMark-BlockLayouter-SpanRuns`): a style that
  states nothing gives the style around it, a relative size of 1.5 and a relative spacing of 0.2 give 15 and 3 points
  for text of 10 points, an absolute size, a transform, colors, weight, and slant replace the ones around the text and
  underline is kept, and spacings of 100 times the size and of -9 points are held to 50 and -5 points.
- `BlockLayouter_Layout_Span_NextToFieldLikeBraces_KeepsTheBraces` (`PrintMark-BlockLayouter-SpanRuns`): `{title}` and a
  span that holds `{version}` in one paragraph give the text with both braces and a bold segment for the span.
- `BlockLayouter_Layout_Span_UnknownClass_IsReportedOncePerClass` (`PrintMark-BlockLayouter-SpanUnknownClass`): two uses
  of an undefined class and one of another give one warning (`PM0036`) for each class, at the source and line of the
  block that uses it, with the text drawn in the style around it and a defined class unreported.
- `BlockLayouter_BuildSignatoryRows_Spans_StyleTitleHeadingAndEmptyText` (`PrintMark-BlockLayouter-SignatorySpans`): the
  title, a group heading, and the empty text of a group (with a field of the metadata) are laid out in the styles of
  their spans, a text without a span is one run, and a theme that lost its classes reports each class once and lays the
  text out plain.
- `BlockLayouter_BuildSignatoryRows_Stacked_RowsLinesAnchorsAndKeepTogether`
  (`PrintMark-BlockLayouter-StackedSignerRows`): two signers (one without a role) give the heading and three rows for
  the first (the signature and date lines, the name, the role) and two for the second, no table flow, two rules of 160
  by 0.75 points in the line row with the anchors of the signer on their left ends, no signature field, one division of
  the structure for each signer holding a paragraph for each row of text, rows that keep with the next but the last of
  each signer, the space after the group heading above the first signer and the signer gap above the second, and no line
  outside the width.
- `BlockLayouter_BuildSignatoryRows_Stacked_RowTemplate_ExpandsFieldsAndDropsEmptyRows`
  (`PrintMark-BlockLayouter-StackedSignerRows` and `-StackedRowOmission`): fields of the signer win over those of the
  document and a field only the document has is read from it, a row whose fields all lack a value is left out (no
  `MissingField` note, no diagnostic), a row of literal text and `{{x}}` stay, and a span makes its piece bold.
- `BlockLayouter_BuildSignatoryRows_Stacked_RowEmptiness_LeavesOutOnlyRowsWithoutValueOrText`
  (`PrintMark-BlockLayouter-StackedRowOmission`): of eight row templates, a signer without a role keeps the literal row,
  the row of a name and an empty role, the two rows with a line (one of them with an empty field), and `{{x}}`, and
  loses the row of literal text and an empty role, the row of a missing and an empty field, and the row whose only field
  is white space; the signer with a role keeps all the rows with a value; the one report is the `MissingField` note
  for the field `{ghost}` that nothing defines, and an omitted row adds none.
- `BlockLayouter_BuildSignatoryRows_Stacked_RuleVsUnderscore_Artifact` (`PrintMark-BlockLayouter-StackedLines`): a rule
  is a box of the thickness and color of the line, 20 underscore widths or 50 points wide, at the baseline plus the drop
  of the row, after the text; with the underscore style the same row has no box but two decoration texts in the color of
  the line, of 20 underscores and of 50 points rounded to whole characters, as wide as they are measured, and the texts
  of the row are not decoration.
- `BlockLayouter_BuildSignatoryRows_Stacked_LettersSpacedBeyondTheUnderscore_KeepNonNegativeLines`
  (`PrintMark-BlockLayouter-StackedLines`): with a letter spacing that cancels the underscore exactly and one that is
  wider than the underscore, both line styles give lines whose widths are finite and not negative, a line without width
  is not drawn, a rule in points keeps its length, and the underscore style writes at most the characters a line
  names.
- `BlockLayouter_BuildSignatoryRows_Stacked_WideRows_ShortenLinesWrapTextAndReport`
  (`PrintMark-BlockLayouter-StackedLines`): lines of 400 and 200 points in a block of 300 shrink by the same factor and
  end at the edge without a report; a row of text that is too wide by itself is reported once (`PM0032`); a row without
  a line wraps into several lines of one group inside the width; a malformed field is a field error; and the alignment
  of the row style centers a row with a line.
- `BlockLayouter_BuildSignatoryRows_Stacked_SignatureField_ParentedToTheSignerDivision`
  (`PrintMark-BlockLayouter-StackedLines`): with signature fields on there is one field for each signer, named by the
  pattern, as wide as its line and as high as the theme, whose bottom is the top of the rule, parented to the division
  of the signer, only on the first signature line; the row is higher than without fields, and the anchors are written
  for the first line of each kind only.
- `BlockLayouter_BuildSignatoryRows_EmptyText_AlignInsetAndColumns_PlaceTheText`
  (`PrintMark-BlockLayouter-SignatoryEmptyTextArea`): the empty text is at the left edge without a setting, ends at the
  right inset when aligned right, is centered, starts after the cell padding of the first column plus the inset when it
  names two columns and ends before the cell padding of the last, columns that are not drawn give one warning (`PM0032`)
  and the whole width, and the stacked layout ignores the columns.
- `BlockLayouter_BuildSignatoryLayout_EmptyRows_LabelEndsInTheColumnAndTextStartsAtTheSigningLine`,
  `BlockLayouter_BuildSignatoryLayout_NoEmptyRows_IsOneParagraphAtTheLeftEdge`,
  `BlockLayouter_BuildSignatoryLayout_TableLayout_IgnoresEmptyRows`,
  `BlockLayouter_BuildSignatoryLayout_EmptyRows_LongTextWrapsUnderItsOwnStart`, and
  `BlockLayouter_BuildSignatoryLayout_RequestEmptyRows_WinOverTheTheme` (`PrintMark-BlockLayouter-SignatoryEmptyRows`,
  in `Layout/BlockLayouterEmptyRowsTests.cs`): with the signer rows `{group:99pt:right}{gap:20pt}{signature-line:160pt}`
  and the empty rows `{group:99pt:right}{gap:20pt}{empty}`, the label of a group without signers ends at 99 points and
  its text starts at 119 points, the x of the signing line, in one row without a line; without the key the text is one
  paragraph at x 0 and no label; the table layout gives the rows of the same theme without the key; a text of many words
  wraps with every line at 119 points and a row taller than one line; and the empty rows of the request replace those of
  the theme (the label at 0, the text at 50 points).
- `BlockLayouter_BuildSignatoryLayout_TwoEmptyRows_AreKeptTogetherWithTheRowGap`,
  `BlockLayouter_BuildSignatoryLayout_EmptyField_IsTheExpandedPlainEmptyText`, and
  `BlockLayouter_BuildSignatoryLayout_EmptyRowsWithHeading_HeadingStaysWithTheRows`
  (`PrintMark-BlockLayouter-SignatoryEmptyRows`): two templates with a row gap of 5 are two rows, 5 points apart, the
  first kept with the second and both tagged with the flow of the group; `{empty}` of `[N/A]{.label}{? - {why}} ...` is
  "N/A - minor change ..." with the character class taken off, the condition decided, and the text never read again as a
  template; a shown heading is kept with the rows under it.
- `BlockLayouter_BuildSignatoryLayout_EmptyRows_NeverWriteLinesAnchorsOrSignatureFields`
  (`PrintMark-BlockLayouter-SignatoryEmptyRows`): with anchors and signature fields on, and signature and date lines
  written in three templates and in the empty text, the signer has one rule, one field, and the anchor, and the rows of
  the group without signers have only plain texts (no rule, no anchor, no field).
- `BlockLayouter_BuildSignatoryLayout_EmptyRowsWithSignerFields_ReportsMissingFieldOnce`,
  `BlockLayouter_BuildSignatoryLayout_EmptyFieldInSignerRows_IsReportedWithAHint`,
  `BlockLayouter_BuildSignatoryLayout_LineInEmptyRows_IsReportedAndLeftOut`, and
  `BlockLayouter_BuildSignatoryLayout_BadWidthInEmptyRows_IsReported` (`PrintMark-BlockLayouter-SignatoryEmptyRows`):
  `{name}`, `{index}`, and `{n}` in the empty rows are one `PM0015` each (a note, a warning with strict) while
  `{role|}`, a field of the metadata, `{group}`, and `{empty}` are not reported; `{empty}` in the rows of a signer is
  one `PM0015` that says it belongs to `empty-rows`; `{signature-line}` and `{date-line}` in the empty rows are one
  `PM0032` each (a warning, an error with strict) and no rule is drawn; the width `99xx` is one `PM0016` and the field
  is written without it.
- `BlockLayouter_BuildSignatoryLayout_EmptyFieldInSignerRowsWithMetadataKey_IsStillReportedAndShowsNothing`,
  `BlockLayouter_BuildSignatoryLayout_EmptyRowsWithIndexAndNInMetadata_AreStillReportedAndShowNothing`, and
  `BlockLayouter_BuildSignatoryLayout_IndexAndNInSignerRowsWithMetadataKeys_ShowTheSignerValues`
  (`PrintMark-BlockLayouter-SignatoryEmptyRows`): with a key `empty` in the metadata, `{empty}` in the rows of a signer
  is still one `PM0015` (a note, a warning with strict) and shows nothing (no "LEAKED" text), while
  `{empty|fallback}` is not reported and gives "fallback"; with keys `index` and `n` in the metadata, `{index}` and
  `{n}` in the empty rows are still one `PM0015` each (a note, a warning with strict) that says they are reserved,
  the empty group shows "xy" for `{index|x}{n|y}` and "Plan" for the ordinary key `{title}`, and no metadata value of
  the reserved names is drawn; the rows `{index}/{n}` of a signer still give `1/1` with the same keys in the metadata
  and no report.
- `BlockLayouter_BuildSignatoryLayout_EmptyRowsAndShowEmptyFalse_LeavesTheGroupOut`,
  `BlockLayouter_BuildSignatoryLayout_EmptyRows_SpaceAboveIsThatOfASigner`,
  `BlockLayouter_BuildSignatoryLayout_OversizedEmptyRows_AreReported`,
  `BlockLayouter_RestAfter_EmptyGroupWithoutRows_HasNothingToContinue`,
  `BlockLayouter_RestAfter_EmptyGroupWithoutRowsAndWithoutEmptyRows_HasNothingToContinue`,
  `BlockLayouter_RestAfter_EmptyGroupWithoutRowsBetweenGroupsWithRows_StaysInTheRest`, and
  `BlockLayouter_BuildSignatoryLayout_EmptyRows_IsDeterministic` (`PrintMark-BlockLayouter-SignatoryEmptyRows`): a group
  with `show-empty: false` is still left out; the space above the rows of a group without signers (hidden heading, a
  signer gap of 22) is the space above the first row of the same group with a signer; rows taller than a page of 3
  points are reported as a text overflow (`PM0022`); a rest whose only group has no row, whether its templates show
  nothing or (without `empty-rows`) its empty text is blank with the heading hidden, is no rest (`RestAfter` gives
  `null`); a group without a row between two groups with rows stays in the rest, as in the layout, so the space after
  it is unchanged on the continuation page; two layouts give the same rows.
- `BlockLayouter_BuildSignatoryRows_Stacked_RowGap_OpensTheSpaceAboveEveryTemplateAfterTheFirstOneShown`
  (`PrintMark-BlockLayouter-StackedRowGap`): of four signers (one without a role, one without a name, one without a role
  and a company, one with a name only) a row gap of 7 puts 7 points above every row except the first of each signer,
  which keeps the space of the heading or of the signer gap, so that a template that is left out adds no gap, the
  heights and the keep flags are those of the rows without the key, a gap of 0 gives the same rows as no key, and the
  second template after a template that wraps has the gap above its first line only while the continuation lines have
  none.
- `BlockLayouter_BuildSignatoryRows_Table_IgnoresTheRowGap` (`PrintMark-BlockLayouter-StackedRowGap`): the rows of the
  signer table (heading, column header, and one row for each signer) are the same with and without a row gap of 9.
- `BlockLayouter_BuildSignatoryRows_Stacked_SmallCaps_SplitTheTextOfRowsWithLines`
  (`PrintMark-BlockLayouter-SmallCaps`): with a row style of small capitals at 70% the row "Task by {name}" with a
  signature line is the segments "T", "ASK", " ", "BY", " A", "NN", " B", and "ELL" at the full size and 70% of it,
  each as wide as its text at its size, with no segment carrying the flag, the line (100 by 0.75 points) starts after
  the text, and the row "{role} and more" without a line is "WRITER AND MORE" in the same pieces.
- `BlockLayouter_Layout_SmallCaps_HeadingsParagraphsTableCellsAndCaptions_SplitAtTheSmallSize`
  (`PrintMark-BlockLayouter-SmallCaps`): with small capitals for the heading (75%), the paragraph, the table (80%), and
  the caption (50%) the heading is "P", "EAR", " G", and "ROVE", the header cell "P" and "EAR", a cell "PIP", the
  paragraph "P", "LAIN", " ", "TEXT", and " 42.", and the caption has its capitals at half the size of its other text,
  each piece at the full or the scaled size and as wide as its text at that size.
- `BlockLayouter_Layout_Span_FontVariantNormalResetsAndSmallCapsTurnsOn` (`PrintMark-BlockLayouter-SmallCaps`): in a
  paragraph of small capitals a span with the variant normal is drawn as written at the full size (merged with the plain
  spaces around it), a span with 60% and a span that states only 90% take their sizes (the second being small capitals
  by the text around it), and in a paragraph without the variant a span with small capitals at 60% makes its text
  capitals at that size and leaves the text around it as written.
- `BlockLayouter_Toc_SmallCaps_SplitsTitlesButNotNumbersLeadersOrLabels` (`PrintMark-BlockLayouter-SmallCaps`): with
  small capitals for level 2 the entry "Beta Row" is the number "1.1", its space, and the title "B", "ETA", " R", "OW"
  at the full size and 80%, the number is as wide as it is measured, the leader and the page label are whole, a long
  title wraps over several lines that each fit, and every last line ends at the right edge.
- `BlockLayouter_Layout_KeepSpaceAtTop_SetsTopSpaceOnTheFirstRowOfTheBlockOnly` (`PrintMark-BlockLayouter-TopSpace`):
  with a kept space of 9 points for the body and 36 for the first level heading, a paragraph of several lines has 9
  points on its first row and none on the others, a heading that follows a paragraph that leaves 50 points below has 36
  points as its top space (and 50 above it) on its first row only, a heading of a style that asks for nothing and the
  rows of a style without the key have none, the title of a contents has the 36 points of the level 1 heading while its
  entries have none, and the rows of a table and its caption have none.
- `BlockLayouter_Toc_FidelityPolishDefaultsRestated_IsIdenticalToNoKeys`
  (`PrintMark-BlockLayouter-FidelityPolishDefaults`): a theme that writes the leader as a map with its glyph, the glyph
  connector with its style, and the variant normal at 80% and no kept space for the title and levels of the contents
  gives the same rows (texts, widths, segments, items) as one that writes none, with no row carrying top space or a
  connector line, and a level with small capitals does not.
- `BlockLayouter_Layout_FidelityPolishDefaultsRestated_IsIdenticalToNoKeys`
  (`PrintMark-BlockLayouter-FidelityPolishDefaults`): a theme that writes the variant normal at 80% (and no kept space
  where it is accepted) for the body, headings, table, caption, and a class gives the same rows as a theme that writes
  none for headings, paragraphs, lists, a table with its caption, and code, and a heading that keeps its space does not.
- `BlockLayouter_BuildSignatoryRows_Stacked_ConditionalGroups_DecideTextAndRows`
  (`PrintMark-BlockLayouter-SignatoryConditionalGroups`): with the rows `{name}{?, {role}}`, `{?Company: {company}}`,
  a group with a styled span and a field no signer has, and `x{? {signature-line:10ch}}`, a signer with a role and a
  company shows the name, a comma, and the role and a row with the company, a signer with neither shows only the name,
  the row with only a group that is left out is not there, the line token in a group is a line for each signer, and
  the only report is the `MissingField` note for `{docnumber}`, which nothing defines (a group that is left out
  does not hide a name that nothing defines).
- `BlockLayouter_BuildSignatoryRows_Stacked_GroupField_StartsEverySigningLineWithTheHeading`
  (`PrintMark-BlockLayouter-SignatoryRowFields`): the issue 60 rows `{group}  {signature-line:200pt}  Date
  {date-line:80pt}` and `{name}{?, {role}}` give three signing lines for one author and two approvers, beginning with
  `Author`, `Approver`, and `Approver`, each holding `Date`, with no report.
- `BlockLayouter_BuildSignatoryRows_Stacked_IndexAndNumber_RestartPerGroupAndInGroups`
  (`PrintMark-BlockLayouter-SignatoryRowFields`): the row `{group} {index}/{n}{? [{note}]}` gives `Author 1/1 [x]`,
  `Approver 1/2`, and `Approver own/3` (the third signer has a key `index` of its own, which wins), although the
  metadata of the document has a `group` key and an `n` key (the built-in fields win over them), and the group with a
  field of a signer works in a conditional group.
- `BlockLayouter_BuildSignatoryRows_Table_BuiltInFieldColumns_ShowGroupIndexAndNumber`
  (`PrintMark-BlockLayouter-SignatoryRowFields`): the columns `group`, `index`, `n`, and `name` of the table layout show
  `Author 1 1 Ann`, `Approver 1 2 Bob`, and `Approver own 3 Cy`.
- `BlockLayouter_BuildSignatoryRows_Stacked_UnknownField_IsReportedAsInfoOrStrictWarning`
  (`PrintMark-BlockLayouter-SignatoryUnknownField`): of the fields `{group.heading}`, `{heading}` (twice),
  `{nickname}` in a group left out for every signer, `{x|}`, `{role}`, `{badge}` (only the second signer has it),
  `{title}`, `{part.p|}`, `{theme.t|}`, `{page}`, `{n}`, and `{author.0.name}`, exactly `{group.heading}`, `{heading}`,
  and `{nickname}` are reported, once each, as `MissingField` notes, and as warnings when the context is strict; each
  message names `{group}`.
- `BlockLayouter_BuildSignatoryRows_Stacked_UnknownPartAndThemeField_IsReportedAsInfoOrStrictWarning` and
  `BlockLayouter_BuildSignatoryRows_Stacked_DefinedPartAndThemeFields_AreNotReported`
  (`PrintMark-BlockLayouter-SignatoryUnknownField`): of `{part.approver}`, `{part.approvers}`, `{theme.company}`, and
  `{theme.companies}` with a part that has `approver` and a theme that has `company`, exactly the two misspelled names
  are reported, once each, as `MissingField` notes, and as warnings when the context is strict; `{part.approver}`,
  `{part.blank}` (a value that exists and is empty), `{theme.company}`, and `{theme.legal.line}` report nothing in a
  strict context. (`PrintMark-BlockLayouter-SignatoryUnknownField`): with no signer at all and with one signer a
  misspelled field that two templates repeat is reported once, a row with the fields `{x|}` and `{y|none}` reports
  nothing, and the table layout reports nothing.
- `BlockLayouter_BuildSignatoryLayout_Stacked_GroupHeadingsOff_PrintsNoHeadingAndKeepsGroupField`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): with the rows `{group}  {signature-line:100pt}` and `{name}`, one
  author, and two approvers, the headings off give six rows (two for each signer, none for a heading) whose texts are
  `Author`, the name, `Approver`, the name, `Approver`, and the name, with no decoration text, no artifact row, and the
  first row of each group as its first signer row; with the headings on the same layout has the heading above each
  group, so the label is there twice for the first signer of each.
- `BlockLayouter_BuildSignatoryLayout_Table_GroupHeadingsOff_KeepsColumnHeaderAndDropsHeading`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): in the table layout with the headings off the first row of each
  group is its column header and no text is a heading; the repeated header of the flow is the column header alone with
  no space above it; with column headers off the rows are the three signers and the flow repeats nothing.
- `BlockLayouter_BuildSignatoryLayout_PerGroupShowHeading_OverridesTheThemeBothWays`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): with the theme off and `show-heading: true` on the first group,
  and with the theme on and `show-heading: false` on the second, only the first group has its heading.
- `BlockLayouter_BuildSignatoryLayout_GroupHeadingsOff_RepeatHeaderHasNoHeadingOrContinuedMarker`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): with both groups marked as continued by the request, the stacked
  flow repeats nothing, the table flow repeats the column header alone, and no text of either layout holds
  "continued".
- `BlockLayouter_BuildSignatoryLayout_GroupHeadingsOff_EmptyGroupPrintsEmptyTextWithoutHeading`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): a group without a signer prints only its empty text when the
  headings are off, and the heading and the empty text when the group chooses `show-heading: true`.
- `BlockLayouter_BuildSignatoryLayout_GroupHeadingsOff_GapBetweenGroupsEqualsSignerGap`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): the first row has the space that the caller gives (0 and 7
  points), the first row of the second group of the stacked layout has the signer gap (20 points), the rows inside a
  signer have none, and the first row of the second table is the space after the table.
- `BlockLayouter_RestAfter_GroupHeadingsOff_ContinuesEverySignerOnce`
  (`PrintMark-BlockLayouter-SignatoryGroupHeadings`): for a cut after each row count from none to all, the signers shown
  and the signers that remain add up to the three signers, with numbers that stay in order.
- `BlockLayouter_BuildSignatoryLayout_Stacked_GroupWidth_StartsEverySigningLineAtTheSameX`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): with the rows `{group:W}{signature-line:100pt}  Date
  {date-line:40pt}` and `{gap:W}{name}{?, {role}}`, one author and two approvers, the signing line of all three signers
  starts at the same x (60 points for `60pt` also in the row styles of 12 and 7 points, 56.7 for `20mm`, and for `8ch`
  a positive x that is the same in every row and in the row style of 16 points), and the name row of each signer starts
  at that x.
- `BlockLayouter_BuildSignatoryLayout_Stacked_ChWidth_IsTheWidthOfZeroInTheRowFont`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): the line starts ten times as far for `10ch` as for `1ch`, one
  character is between 3 and 9 points at 10 points, and it doubles at 20 points.
- `BlockLayouter_BuildSignatoryLayout_Stacked_LongLabelWrapsWithinWidthAndGrowsTheRow`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): a label of four words in a width of 60 points wraps in several
  lines, each within the width and at the left edge, the words in order and none missing, the row is taller by the
  extra lines, and the line is at the same x and at the same height as that of a short label.
- `BlockLayouter_BuildSignatoryLayout_Stacked_WordWiderThanWidth_IsBrokenAndNeverCut`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): a word of fifteen letters in a width of 30 points, and in a width
  of half a point (narrower than any letter), is broken between characters, every character is there in order, and the
  line keeps its length.
- `BlockLayouter_BuildSignatoryLayout_Stacked_ShorterTextIsLeftAlignedInItsWidth`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): the name in `{name:80pt}X{signature-line:50pt}` stands at 0, the `X`
  at exactly 80 points, and the line after the `X`.
- `BlockLayouter_BuildSignatoryLayout_Stacked_GapOnlyRowsKeepTheLeaveOutRule`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): `{gap:30pt}{role}` shows the role at 30 points for a signer with a
  role and is left out for one without (a gap is not a field), and `{role:40pt}{signature-line:50pt}` keeps the 40
  points blank and the line for a signer without a role.
- `BlockLayouter_BuildSignatoryLayout_Stacked_Units_GiveTheWidthInPoints`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): a gap of `60pt`, `60`, `25.4mm`, `2.54cm`, `1in`, `0.5pt`, `12.5pt`
  with white space around it, and `2000pt` (in a block wide enough) is 60, 60, 72, 72, 72, 0.5, 12.5, and 2000 points,
  with no diagnostic.
- `BlockLayouter_BuildSignatoryLayout_Stacked_WidthOnEveryKindOfField_StartsEachCellAtItsPlace`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): `index`, `n`, a key of the signer, a default (`{note:30pt|none}`), a
  field inside a group that stays, a group without a value (it takes no room), a metadata field, `part.`, and `theme.`
  fields, each with its width, start at 0, 20, 40, 90, 120, 160, 220, and 240 points and the text after them at 260,
  with no diagnostic in a strict context.
- `BlockLayouter_BuildSignatoryLayout_Stacked_LastRunWrapsInTheRemainingWidth`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): a name of sixty words after `{gap:60pt}` wraps in one row of several
  lines that all start at 60 points and end inside the block, no word is lost, and there is no warning.
- `BlockLayouter_BuildSignatoryLayout_Stacked_WidthWiderThanTheBlock_IsReportedAndNothingDropped`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): a label of 500 points in a block of 468 is reported with `PM0032`,
  the lines shrink away, and every row and label is there.
- `BlockLayouter_BuildSignatoryLayout_Stacked_AnchorsAndSignatureFieldStayOnTheFirstLine`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`, a theory of the rule and the underscore style): with a long group label
  that wraps, the signature field and the line of every signer are at 60 points, the row of the long label is taller,
  and its signature field is at the same height as that of the short one.
- `BlockLayouter_BuildSignatoryLayout_Stacked_RowsWithoutWidths_AreLaidOutAsBefore`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): the rows `{group}  {signature-line:100pt}` and `{name}` still put the
  line after the text of the label, give rows of the same height, and the texts in order.
- `BlockLayouter_BuildSignatoryLayout_Stacked_NoSignerInAGroup_KeepsTheOtherGroupAligned`
  (`PrintMark-BlockLayouter-SignatoryRowWidths`): a group without a signer is one row of empty text, and the signer of
  the other group has its line and its name at 60 points.
- `BlockLayouter_BuildSignatoryLayout_Stacked_BadWidth_IsWarningOrStrictErrorPM0016ThenWrittenWithoutWidth`
  (`PrintMark-BlockLayouter-SignatoryBadRowWidth`, a theory of `60xx`, `0pt`, `-5pt`, `abc`, nothing, `2em`, `10%`,
  `3000pt`, `0ch`, `201ch`, and `1.5ch`): `{group:W}` and `{gap:W}` are each reported once with `PM0016` as a warning
  and as an error in a strict context, with the width in the message, nothing is reported with `PM0015`, and all three
  signers are laid out with the label as plain text before the line and the name row at the left edge.
- `BlockLayouter_BuildSignatoryLayout_Stacked_WidthOnKnownField_IsNotPM0015_ButUnknownFieldIs`
  (`PrintMark-BlockLayouter-SignatoryBadRowWidth`): `{group:60pt}` and `{name:30pt}` report nothing, and `{bogus:60pt}`
  is reported once with `PM0015` under the name `{bogus}`.
- `BlockLayouter_BuildSignatoryLayout_Stacked_RightAlign_EndsEveryLabelAtTheSameX`
  (`PrintMark-BlockLayouter-SignatoryRowAlign`, in `Layout/BlockLayouterSignatoryAlignTests.cs`): the issue 84 row
  `{group:80pt:right}{signature-line:160pt}` with the labels `Author:` and `Approver:` gives two rows without a report,
  the labels differ in width and start at different x, both end at 80 points, and both signing lines start at 80
  points.
- `BlockLayouter_BuildSignatoryLayout_Stacked_CenterAlign_CentersTheTextInItsWidth`
  (`PrintMark-BlockLayouter-SignatoryRowAlign`): with `{group:80pt:center}` the middle of each label is at 40 points
  and the line starts at 80.
- `BlockLayouter_BuildSignatoryLayout_Stacked_LeftOrNoAlign_IsTheDefault`
  (`PrintMark-BlockLayouter-SignatoryRowAlign`, a theory of no word, `:left`, and `: left `): the rows have the same
  texts at the same x and y, the same lines and the same heights as those of `{group:80pt}`, the label is at 0, and
  nothing is reported.
- `BlockLayouter_BuildSignatoryLayout_Stacked_WrappedText_IsAlignedLineByLine`
  (`PrintMark-BlockLayouter-SignatoryRowAlign`, a theory of `right` and `center`): a label of four words in 60 points
  wraps in several lines of different widths, each line ends at 60 points (right) or has its middle at 30 (center), the
  words are in order, the row has the height and the line tops of the left aligned row, and the line starts at 60 points
  as in it.
- `BlockLayouter_BuildSignatoryLayout_Stacked_Align_NeverMovesTheSigningLine`
  (`PrintMark-BlockLayouter-SignatoryRowAlign`, a theory of the three words): with a width of `10ch` and a second
  aligned field after the line, the lines and the text after them are at the same x as in the row without alignments,
  and nothing is reported.
- `BlockLayouter_BuildSignatoryLayout_Stacked_Align_WorksInAGroupAndWithADefault`
  (`PrintMark-BlockLayouter-SignatoryRowAlign`): in `{?{role:50pt:right}}{note:40pt:right|none}|` the role ends at 50
  points for a signer with a role, the default `none` ends 40 points after it, a signer without a role has the group
  left out and the default ends at 40 points, and nothing is reported.
- `BlockLayouter_BuildSignatoryLayout_Stacked_BadAlign_IsWarningOrStrictErrorPM0016ThenAlignedLeft`
  (`PrintMark-BlockLayouter-SignatoryBadRowAlign`, a theory of `bogus`, nothing, `justify`, `Right`, and `middle`):
  `{group:80pt:W}` is reported once with `PM0016` as a warning and as an error in a strict context, with the field and
  the three words in the message, nothing is reported with `PM0015`, and every row is there with the label at 0 and the
  line at 80 points.
- `BlockLayouter_BuildSignatoryLayout_Stacked_BadAlign_IsReportedOncePerDistinctField`
  (`PrintMark-BlockLayouter-SignatoryBadRowAlign`): the same word on the same field and width in two rows is one report,
  another word and another width are each reported, and a valid word is not.
- `BlockLayouter_BuildSignatoryLayout_Stacked_AlignOnGapOrWithoutWidth_IsMalformedWidthPM0016`
  (`PrintMark-BlockLayouter-SignatoryBadRowAlign`): `{gap:20pt:right}` and `{group:right}` are each one `PM0016` warning
  about the width, the gap is left out and the label is plain text, and every signer is printed.
- `BlockLayouter_TitleStyles_Issue85Repro_CentersTheRevisionTitleAndLeavesChapters`
  (`PrintMark-BlockLayouter-PartTitleStyles`, in `Layout/BlockLayouterTitleStyleTests.cs`): with `h1` left, blue, and 20
  points, `toc-title` centered at 14 points, and `revisions-title` centered, bold, and black, the chapter heading is at
  0, blue, and 20 points, the revision title is centered in the content width, black, and 20 points, the contents title
  is centered at 14 points, and without the key the revision title is at 0 and blue.
- `BlockLayouter_TitleStyles_SignatoriesTitle_StylesTheSignatoriesTitleOnly`
  (`PrintMark-BlockLayouter-PartTitleStyles`): `signatories-title` (right, 11 points) styles the title of the
  signatories part and not the revision title, and `revisions-title` does not reach the signatories title, which is the
  row of an ordinary heading.
- `BlockLayouter_TitleStyles_RevisionsAndSignatories_FallBackToH1RowForRow` (`PrintMark-BlockLayouter-PartTitleStyles`):
  with neither name the title rows of the revisions and the signatories are those of a level-1 heading with the same
  text (positions, size, color, space), and restating `h1` in the title styles changes no row.
- `BlockLayouter_TitleStyles_ListTitles_FallBackToTheContentsTitleStyle` (`PrintMark-BlockLayouter-PartTitleStyles`, a
  theory of the list of figures and the list of tables): with only `toc-title` set the title row of each list is that
  of the contents with the same text (centered, 14 points), and `list-title`, the per-list titles, restated as the
  contents title, change no row.
- `BlockLayouter_BuildSignatoryLayout_Stacked_GapRow_BreaksAtTheLineBreakAndHangsAfterTheGap` and
  `..._GapRow_LinesHaveTheTextAndTheXOfTheIndent` (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`, in
  `Layout/BlockLayouterSignatoryLineBreakTests.cs`): the issue 100 row `{gap:119pt}{name}{?, {role}}{?, {company}}`
  with a role written with `<br>` and a role of a block scalar gives, for each, two lines of text, `Doe, Jane, Job
  Title` or `Roe, Rick, Job Title` and `Program Role, Example Co.`, both at 119 points, the second below the first, a
  row as tall as the two lines, and no doubled space and no joined words.
- `BlockLayouter_BuildSignatoryLayout_Stacked_RowWithoutGap_SecondLineStartsUnderTheFirstLineText`
  (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): in `{group:60pt}{name}{?, {role}}` the two lines of the text start
  at the same x after the 60 points of the field, the second below the first.
- `BlockLayouter_BuildSignatoryLayout_Stacked_BreakThatIsNotHonored_IsASpaceAndNeverNothing` and
  `..._BreakWithoutRoom_IsASpace` (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): a text followed by a signing line
  and a text after a gap of the whole block stay one line with a single space where the break was, so the words are
  never joined.
- `BlockLayouter_BuildSignatoryLayout_Stacked_FixedWidthField_StillBreaksInsideItsWidth` and
  `..._ValueWithoutBreak_StaysOneLine` (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): `{role:200pt}` still breaks
  inside its width, and a value without a break is one line at 119 points as before.
- `BlockLayouter_BuildSignatoryLayout_Stacked_LongValueWithBreak_BreaksThenWrapsAndHangs`
  (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): in a block of 269 points with the gap of 119 points, a role of
  `Job Title <br> Program Role Leader of the Long Running Program Office` gives the line `Doe, Jane, Job Title`, then
  the second part wrapped into at least two lines of no more than 150 points, every line at 119 points, each below the
  one before, the words of the wrapped lines in order, and a row as tall as all the lines.
- `BlockLayouter_BuildSignatoryLayout_Stacked_SeveralBreaksAndAnEmptyLine_KeepEveryLineAtTheIndent`
  (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): a role of `Lead<br>Program Role<br><br>Office` gives the four
  lines `Doe, Jane, Lead`, `Program Role`, an empty line, and `Office`, all at 119 points, at an equal distance from the
  one before (the empty line keeps its height), and a row as tall as the four lines.
- `BlockLayouter_BuildSignatoryLayout_Stacked_CarriageReturnLineEnding_BreaksLikeALineFeed`
  (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`, a theory of CR LF, a lone CR, and a CR LF at the end): each gives
  the two lines `Doe, Jane, Job Title` and `Program Role` at 119 points, with no carriage return in a line.
- `BlockLayouter_BuildSignatoryLayout_Stacked_BreakInAnEarlierText_IsASpaceAndTheLaterTextFollows`
  (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): in `{gap:20pt}{role}{gap:10pt}{company} {signature-line:80pt}` the
  break of the role (an earlier text, with a text and a line after it) is one space, so each row is one line `Job Title
  Program Role` and `Example Co.` on the same top, with no doubled space.
- `BlockLayouter_BuildSignatoryLayout_Stacked_BreakInEarlierAndLastText_OnlyTheLastBreaks`
  (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`): with a break in the role and another in the company of
  `{gap:20pt}{role}{gap:10pt}{company}`, the role is one line `Job Title Program Role` and the company breaks into
  `Example` and `Co.` at one x, the second below the first.
- `BlockLayouter_TitleStyles_ListTitle_StylesBothListsAndPerListWins` (`PrintMark-BlockLayouter-PartTitleStyles`):
  `list-title` (12 points, right) styles both lists and not the contents title, and `list-of-tables-title` (9 points,
  left) wins for the list of tables only.
- `BlockLayouter_TitleStyles_StyledTitle_KeepsTheStructureOfALevelOneHeading`
  (`PrintMark-BlockLayouter-PartTitleStructure`, a loop over the revisions and the signatories): the row of a title with
  its own style differs from the one without, while its marker, its entry (kind, destination, label, text, depth), its
  page start, and its structure element (heading level 1, outline depth 1) are the same.
- `BlockLayouter_TableAlign_Issue86Repro_CentersTheHeaderCellsAndLeavesTheData`
  (`PrintMark-BlockLayouter-TableAlignment`, in `Layout/BlockLayouterTableAlignTests.cs`): with a header fill theme and
  `header-align: center` the header cells of `| Name | Value |` are centered against the widest cell of their columns
  and the data cells are left; without the key the header cells are left.
- `BlockLayouter_TableAlign_Precedence_MarkdownThenAlignThenLeft_HeaderAlignOverAll`
  (`PrintMark-BlockLayouter-TableAlignment`, a theory of nine themes over a table with a centered, a right, an
  explicitly left, and an unmarked column): the data cells take the marker, then `align`, then left (an explicit left
  beats `align: center` and `align: right`), `header-align` moves every header cell whatever the marker and `align`, and
  a header cell without it follows the data cells of its column.
- `BlockLayouter_TableAlign_NoKeys_RowsAreUnchanged` (`PrintMark-BlockLayouter-TableAlignment`): a table of a theme with
  no key and the same table with `align: left`, `header-align: left`, or `align: left` alone have the same row heights
  and the same position of every text.
- `BlockLayouter_TableAlign_WrappedHeader_IsAlignedLineByLine` (`PrintMark-BlockLayouter-TableAlignment`): a header that
  wraps in a narrow column starts every line at the left padding without the key, and has the middle of every line on
  one place with `header-align: center`.
- `BlockLayouter_TableAlign_SpanningHeaderCell_FollowsItsFirstColumn` (`PrintMark-BlockLayouter-TableAlignment`): the
  header cell that spans two columns and the cell after it move to the right with `header-align: right`.
- `BlockLayouter_TableAlign_NoMarkerColumns_FollowTheStyleAlign` (`PrintMark-BlockLayouter-TableAlignment`): with
  `align: right` the header cells and the data cells of two unmarked columns are right aligned.
- `BlockLayouter_TableAlign_RevisionColumns_ExplicitAlignWinsAndUnsetFollowsTheStyle`
  (`PrintMark-BlockLayouter-TableAlignmentGenerated`): with `align: center`, the revision column that states `right` has
  right aligned cells and the column that states none has centered cells.
- `BlockLayouter_TableAlign_RevisionColumns_DefaultsAreLeftAndExplicitLeftWins`
  (`PrintMark-BlockLayouter-TableAlignmentGenerated`): the cells of the built-in revision columns are left aligned, and
  a column that states `left` stays left under `align: right` while the column that states none is right aligned.
- `BlockLayouter_TableAlign_RevisionHeader_HeaderAlignAppliesToEveryHeaderCell`
  (`PrintMark-BlockLayouter-TableAlignmentGenerated`): with `header-align: center` the header of the right aligned
  column is centered between the padding and the right edge of its cells and the other header moves off the left
  padding, while the data keep the alignment of their columns.
- `BlockLayouter_TableAlign_SignerTable_TakesHeaderAlignAndAlign` (`PrintMark-BlockLayouter-TableAlignmentGenerated`):
  in a signer table with `header-align: center` and `align: center` the header cells move, the column without an
  alignment is centered, and the column that states `right` keeps its right edge.
- `BlockLayouter_HeadingSuffix_Issue87Repro_PrintsTheSuffixOnlyAfterItsOwnLevel`
  (`PrintMark-BlockLayouter-HeadingNumberSuffix`, in `Layout/BlockLayouterHeadingSuffixTests.cs`): with
  `format: "{1}.{2}.{3}"` and `suffix: [".", "", ""]` the headings `One`, `Two`, and `Three` read "1. One", "1.1 Two",
  and "1.1.1 Three".
- `BlockLayouter_HeadingSuffix_DeeperLevel_IsPrintedAfterThatLevelOnly` (`PrintMark-BlockLayouter-HeadingNumberSuffix`):
  with `suffix: ["", "", ")"]` only the level 3 numbers end in a parenthesis ("1.1.1)", "1.1.2)"), nothing is put before
  the next level, and the counters go on.
- `BlockLayouter_HeadingSuffix_ShortListAndLevelBelowDepth_HaveNoSuffix`
  (`PrintMark-BlockLayouter-HeadingNumberSuffix`): with one text and `depth: 2` the level 2 number has no suffix and the
  level 3 heading has neither a number nor a suffix.
- `BlockLayouter_HeadingSuffix_NumberGap_HoldsTheSuffixInTheNumberColumn`
  (`PrintMark-BlockLayouter-HeadingNumberSuffix`): with a gap per level the first row of a level 1 heading has the text
  "1." in the column at the left and the title at the gap of its level.
- `BlockLayouter_HeadingSuffix_NavigationMark_CarriesTheNumberWithTheSuffix`
  (`PrintMark-BlockLayouter-HeadingNumberSuffix`): the navigation marks of the three headings have the labels "1.",
  "1.1", and "1.1.1" and the titles as their texts, which is what the contents and the bookmarks print.
- `BlockLayouter_HeadingSuffix_CrossReference_ShowsTheBareNumber` (`PrintMark-BlockLayouter-HeadingNumberSuffix`): a
  reference to the first and to the second heading reads "Section 1" and "Section 1.1" while the heading reads "1. One",
  and the list of numbered headings has the bare numbers as its plain numbers and the printed numbers as its text.
- `BlockLayouter_HeadingSuffix_Appendix_IsPrintedAfterTheNumberOfItsLevel`
  (`PrintMark-BlockLayouter-HeadingNumberSuffix`): the appendix headings read "Appendix A. Alpha", "A.1 Sub", "A.1.1
  Deep", and "Appendix B. Beta", the plain numbers are the letters without the prefix and the suffix, and the labels of
  the navigation marks have the suffix.
- `BlockLayouter_HeadingSuffix_NoSuffix_LaysOutLikeATextWithoutTheKey` (`PrintMark-BlockLayouter-HeadingNumberSuffix`):
  a theme without the key, with `suffix: []`, and with a list of empty texts lay out the same text and the same
  positions.
- `BlockLayouter_BuildSignatoryLayout_RepeatTitle_IsArtifactRowsBesideTheRowsAndTakesItsRoom`
  (`PrintMark-BlockLayouter-SignatoryRepeatTitle`, in `Layout/BlockLayouterSignatoryTests.cs`): a request with the
  repeated title "Approvals (continued)" has one decoration row of that text (no table flow, keeps with the next row,
  no gap above) in `RepeatTitle`, not among its `Rows`, which are those of a request without it, and the space of the
  heading style below it in `RepeatTitleGap`; a request without it or with an empty text has none; and a page height
  that holds the tallest block by half a point reports no overflow without the repeated title and a text overflow
  warning (`PM0022`) with it.
- `BlockLayouter_RestAfter_CutInsideAGroup_KeepsTheLaterSignersAndMarksTheGroupContinued`
  (`PrintMark-BlockLayouter-SignatoryRestAfter`, `-SignatoryContinuedHeading`, `-SignatoryAnchorsContinuation`): of
  three approvers a cut at the row of the second keeps the second and third with their numbers 2 and 3, marks the group
  as continued, keeps the groups of the whole for the column widths, and lays out as "Approvers (continued)", the column
  header, and the two names; a cut at the start keeps every group and marks none; a cut after the last row leaves
  nothing.
- `BlockLayouter_BuildSignatoryLayout_PageHeightSmallerThanABlock_ReportsTheBlockAndKeepsItsRows`
  (`PrintMark-BlockLayouter-SignatoryOversizedBlock`): with a page height of 40 points two stacked signers are reported
  once each, with their names, as text overflow warnings and all their rows are laid out, while a page height of 600
  points reports nothing.

The scenarios of definition lists, task lists, and scripts are in `Layout/BlockLayouterDefinitionTests.cs`:

- `BlockLayouter_DefinitionList_TermAndDefinition_TermBoldAndDefinitionIndented`,
  `BlockLayouter_DefinitionList_Structure_IsListItemsWithLabelAndBody`,
  `BlockLayouter_DefinitionList_SeveralTerms_ShareTheLabelOfTheFirstItem`,
  `BlockLayouter_DefinitionList_ThemeSpacing_SetsTheGapsAndTheIndent`,
  `BlockLayouter_DefinitionList_DefinitionOfSeveralBlocks_KeepsParagraphSpacing`, and
  `BlockLayouter_DefinitionList_TermStyle_FollowsTheThemeAndKeepsWhatItLeavesOut`
  (`PrintMark-BlockLayouter-DefinitionLists`): the term is bold at the left edge and keeps with its definition, the
  definition is indented by the indent of the style, the structure is a list with a label for the terms of an entry in
  its first item and a body for each definition (so no item has two bodies), several terms share the label, the gaps and
  the indent of the theme are applied, a definition of several blocks keeps its paragraph spacing and holds a nested
  list in the indent, and the term style follows the theme and keeps the bold body text for the keys it leaves out.
- `BlockLayouter_TaskList_Items_ShowBoxesInPlaceOfBullets`, `BlockLayouter_TaskList_ThemeBoxesAndColor_AreUsed`, and
  `BlockLayouter_TaskList_BoxWiderThanABullet_ContentStaysRightOfTheBox` (`PrintMark-BlockLayouter-TaskLists`): an open
  and a done task show their boxes and an ordinary item of the same list keeps its bullet, the theme changes the boxes
  and their color, and the content stays right of the box.
- `BlockLayouter_Scripts_SuperscriptAndSubscript_AreSmallerAndShifted`,
  `BlockLayouter_Scripts_ThemeTypography_ChangesScaleRiseAndDrop`, and
  `BlockLayouter_Scripts_RaisedRun_IsASegmentOfItsOwn` (`PrintMark-BlockLayouter-Scripts`): a superscript and a
  subscript are runs of the scale of the typography, raised and lowered by its rise and drop, the plain text around them
  has no rise, the theme changes the three numbers, and a raised run is a segment of its own.

The scenarios of footnotes are in `Layout/BlockLayouterFootnoteTests.cs`:

- `BlockLayouter_Footnote_Reference_IsRaisedSmallNumberThatLinksToTheNote`,
  `BlockLayouter_Footnote_ThemeStyle_ChangesReferenceLabelAndText`, and
  `BlockLayouter_Footnote_Numbering_DocumentRunsOnAndPartRestarts` (`PrintMark-BlockLayouter-Footnotes`): the reference
  is the number in a smaller size, raised, with the note and a link whose structure is a link in a reference in the
  paragraph; the theme changes its size, color, boldness, link, and the label and text of the note; and the numbers run
  on through the document or start again in every part with unique destinations.
- `BlockLayouter_Footnote_Note_HasLabelLinkingBackAndHangingText`,
  `BlockLayouter_Footnote_Rows_FirstRowHasDestinationAndNoSpaceAbove`, and
  `BlockLayouter_Footnote_InList_NoteUsesFullWidthAndNoteTextSize` (`PrintMark-BlockLayouter-Footnotes`): a note has its
  label first in a label element (a link back to the reference) of the note element, its paragraphs hang after the
  label, the first row has the destination and no space above it, the second paragraph is a gap below, and a note
  referenced from a nested list is laid out at the full width and the size of the note text.
- `BlockLayouter_Footnote_UsedTwice_GivesTwoNotesWithOwnDestinations`,
  `BlockLayouter_Footnote_InBlocks_NotesBelongToTheRowOfTheReference`,
  `BlockLayouter_Footnote_InTableCell_ReferenceIsInsideTheCell`, and `FootnoteBody_Of_ArtifactRow_HasNoNotes`
  (`PrintMark-BlockLayouter-Footnotes`): two references of one definition are two notes, the notes of a heading, a table
  cell, a list item, an admonition, and a quotation are on the rows of their lines, the reference in a cell is inside
  the cell, and a repeated header has no notes.
- `BlockLayouter_Footnote_InlineNoteAndBlocks_AreLaidOut`, `BlockLayouter_Footnote_NestedAndEmptyNotes_AreHandled`,
  `BlockLayouter_Footnote_Note_IsNotPartOfTheRowsOfThePart`, and
  `FootnoteBody_HeightOf_Stretch_LeavesOutTheSpaceAboveTheFirstRow` (`PrintMark-BlockLayouter-Footnotes`): an inline
  note, a list, and code are laid out as notes; a note in a note is left out and an empty note has a row for its label;
  the note is not in the rows of the part; and the height of a stretch of rows leaves out the space above its first row.
- `BlockLayouter_Layout_TableWithLongTokens_FitsWithoutReportUnlessSwitchedOff` and
  `BlockLayouter_Layout_BreakTokensFlag_FollowsTheThemeSwitches` (`PrintMark-BlockLayouter-BreakTokens`): a table of
  three columns of a 75-character test name is laid out without `PM0027` and with three broken names (each first
  fragment starts the whole name), and with `break-tokens: false` on the table style it is reported once and has no
  fragment; the flag of the text style is off for plain text and on for inline code, table cells, and the header by
  default, and the other way round with the three switches set the other way.
- `BlockLayouter_Layout_TableWithShortIds_KeepsEveryIdOnOneLine` (`PrintMark-BlockLayouter-BreakTokens`): the table of
  issue 59 (the delimiter row gives the ID column 3 of 72 parts of the width) and a table sized by its content, each
  with `REQ-001` and `SYS-1042`, give every ID as one text segment and none as `REQ-`, `SYS-`, or its digits, with no
  report, under the default theme, `break-tokens: false` on the table style, and either value on the typography.
- `BlockLayouter_Layout_TableWhereAllMinimumsExceedTheWidth_BreaksTheIdsLastAndReportsOnlyWhenNothingFits`
  (`PrintMark-BlockLayouter-BreakTokens`): eight columns of an ID of 17 characters, whose whole widths do not fit the
  text area, are laid out with the IDs broken at their hyphens (fragments) and no `PM0027`; sixty such columns do not
  fit even one character per line and are reported (the scaled text, see below).
- `BlockLayouter_Layout_CrowdedTable_ShortIdsBreakAtTheirHyphenBeforeAnyCharacterBreak`
  (`PrintMark-BlockLayouter-BreakTokens`, in `Layout/TableLayouterLadderTests.cs`): six columns of the ID
  `SYS-REQ-0001234` are laid out with every piece one of `SYS-`, `REQ-`, `SYS-REQ-`, and `0001234`, each a fragment of
  the whole ID, and no `PM0027`; three such columns keep the whole ID and have no fragment.
- `BlockLayouter_Layout_LongTestNames_BreakAtNaturalPointsNeverBeforeADigit` (`PrintMark-BlockLayouter-BreakTokens`):
  four columns of a 63-character test name with `-001` in it are laid out with no report, no piece that ends at a
  hyphen, and `Ladder-001` in one piece.
- `BlockLayouter_Layout_TwoHundredCharacterHash_CharacterBreaksWithPm0027AndOthersStayWhole`
  (`PrintMark-BlockLayouter-BreakTokens`): a table with `REQ-001`, a hash of 200 characters, and a sentence has exactly
  one `PM0027` warning (the message names breaking between characters, not one character per line), the hash in pieces
  that join to it, the ID whole without a fragment, and the words of the sentence whole.
- `BlockLayouter_Layout_BreakTokensFalse_SkipsNaturalAndHyphenRungsButNeverOverflows`
  (`PrintMark-BlockLayouter-BreakTokens`): the crowded table of IDs breaks at the hyphens without a report by default,
  and with `break-tokens: false` it has no fragment, is reported once, and every character of every cell is still there.
- `BlockLayouter_Layout_FortyColumns_ScalesTheTextAndReportsTheFloorMessage` (`PrintMark-BlockLayouter-TextScaleFloor`):
  forty columns of ten capitals have exactly one `PM0027` warning whose message holds "the table cannot fit one
  character per line in every column; text is scaled", "landscape", and "fewer columns"; every run is smaller than the
  table text of the theme; every character is still there; and in every line of cells a run ends before the run of the
  next cell starts and the last run before the right edge of the frame.
- `BlockLayouter_Layout_TableWhoseFloorsFit_KeepsTheThemeTextSize` (`PrintMark-BlockLayouter-TextScaleFloor`): a table
  with a hash that is reported for breaking characters has the text size of the theme (nothing is scaled when the floors
  fit).
- `BlockLayouter_Layout_FortyColumns_IsDeterministic` (`PrintMark-BlockLayouter-TextScaleFloor`): the same table twice
  gives the same positions, texts, and widths.
- `BlockLayouter_Layout_TypographyBreakTokens_DecidesTheHyphensOfLongTokensInProse`
  (`PrintMark-BlockLayouter-BreakTokens`): 30 variants of a paragraph with an ID and a 38-character hyphenated token at
  different places of the lines: the ID is whole in every variant under both values; with
  `typography: {break-tokens: true}` the long token is whole in every variant, and with `false` it wraps at its hyphens
  (the standard Unicode UAX #14 wrap, which the switch does not disable) in at least one variant, and the pieces always
  join to the token.

The scenarios of appendix numbering are in `Layout/BlockLayouterAppendixTests.cs`:

- `BlockLayouter_Appendix_HeadingClass_LettersTheRestOfThePart`,
  `BlockLayouter_Appendix_PartFlag_LettersWholePartsAndContinuesAcrossParts`, and
  `BlockLayouter_Appendix_Reset_StartsOverAtTheFirstLetter` (`PrintMark-BlockLayouter-AppendicesReset`): a level-1
  heading with the class starts the appendices at that heading ("Appendix A Annex", "A.1", "A.1.1", then "Appendix B")
  and the mark is not in the text; a part that is an appendix part is lettered, the letters go on in the next appendix
  part, and the part after them has the numbers of the body again; a reset starts at A again.
- `BlockLayouter_Appendix_FirstHeadingBelowTop_AndMoreThanTwentySix_UseTheFirstLetterThenAa`,
  `BlockLayouter_Appendix_Theme_SetsPrefixStyleFormatAndDepth`, and
  `BlockLayouter_Appendix_PrefixAndStyle_ChangeTheFirstLevel` (`PrintMark-BlockLayouter-AppendicesPrefix`): a part that
  begins with a level-2 heading after a chapter has "A.1"; the 26th appendix is Z and the 27th AA; the theme's prefix,
  small letters, a format such as `{1}-{2}-{3}`, and a depth of 2 give "Annex a", "a-1" and no number below the depth;
  an empty prefix gives the letter alone and the decimal style gives "Appendix 1" and "1.1".
- `BlockLayouter_Appendix_NavigationMark_CarriesTheLabelAndTheFlag` and
  `BlockLayouter_Appendix_NumberedHeadings_ExposeThePlainNumberAndTheFlag`
  (`PrintMark-BlockLayouter-AppendicesNumberedHeadings`): the navigation marks have the labels "1", "Appendix A", "A.1"
  with the appendix flag on the last two, the text without the number, and the destination of the custom identifier;
  `NumberedHeadings` has the plain numbers "1", "A", "A.1", the printed numbers, the flags, the anchors (`body`,
  `sec:limits`, `channel`), the depths, and a destination each, and is empty after a reset.
- `BlockLayouter_Appendix_NumberingOff_ReportsOnceAndPrintsNoNumber` and
  `BlockLayouter_Appendix_UnnumberedPart_IsReportedAndTheLettersGoOn` (`PrintMark-BlockLayouter-AppendicesIgnored`):
  with heading numbers off, the marker of a part and the marker of a heading are one `PM0042` warning each and no
  heading has a number; a part with `numbered: false` that is an appendix part is reported once, prints no number, and
  the next appendix part starts at A.

The scenarios of numbered cross-references are in `Layout/CrossReferenceTests.cs`:

- `LabelRegistry_Register_KeepsTheFirstAndSeparatesKinds`, `LabelRegistry_BeginRun_KeepsEarlierLabelsForLookupOnly`, and
  `LabelEntry_Ordinal_IsTheWholeNumberOfCountedTargetsOnly` (`PrintMark-BlockLayouter-CrossReferences`): a label is
  registered once, the same name of another kind is another label, the labels of the run before are found but not
  current (so they can be registered again), and only counted targets have an ordinal for ranges.
- `CrossReferenceFormatter_Format_SingularPluralCapitalizedSuppressedAndCustom`,
  `CrossReferenceFormatter_Capitalize_CapitalizesTheFirstLetterOfEachWord`,
  `CrossReferenceFormatter_Format_Ranges_CollapseThreeOrMoreConsecutiveNumbers`, and
  `CrossReferenceFormatter_Format_LinksTheWholeSingleReferenceAndEachNumberOfAGroup`
  (`PrintMark-BlockLayouter-CrossReferencesLinks`):
  "Figure 1", "Figures 1, 5", "Figure 1, Table 2", "1", "Panel 1"; a lower-case prefix of the theme is capitalized word
  by word; "Figures 1-3, 5, 7-9", no range for two numbers, with ranges off, or for sections; a single reference is one
  link over the prefix and number and a group links each number.
- `CrossReferenceFormatter_Format_UnknownAndUnnumberedTargets`,
  `CrossReferenceFormatter_Format_AppendixUsesTheAppendixPrefixAtLevelOne`, and
  `CrossReferenceFormatter_Format_PageForm_UsesTheTemplateAndStandsAlone`
  (`PrintMark-BlockLayouter-CrossReferencesFormat`): "Figure ??", "Figures ??, ??", the title of a target without a
  number and "??" without a title; "Appendix A", "Section A.1", "Appendices A, B", and the words of the theme; "Figure 1
  on page 7", "on page ?" when the page is not known, the template of the theme, and a page reference that stands apart
  from its neighbors.
- `BlockLayouter_CrossReferences_TablesListingsAndSections_UseThePrintedNumbers`,
  `BlockLayouter_CrossReferences_Figure_UsesTheNumberOfItsCaption`, and
  `BlockLayouter_CrossReferences_Appendices_UseTheLettersOfTheHeadings` (`PrintMark-BlockLayouter-CrossReferences`): the
  references write "Table 2", "Listing 1", "Section 1.1", "Figures 2, 1", "Appendix A", "Section A.1", and "Appendices
  A, B", link to the destinations `pm:table-2`, `pm:listing-1`, the destination of the heading, and `pm:figure-n`, with
  no report.
- `BlockLayouter_CrossReferences_ForwardReference_ResolvesInTheSecondRun` and
  `BlockLayouter_CrossReferences_PageReference_SettlesWithThePageLabels`
  (`PrintMark-BlockLayouter-CrossReferencesFormat`): a reference before its target is "Table ??" in the first run, which
  asks for another run, and "Table 1" in the second; a page reference is "?" until it has the labels, asks for another
  run when they differ, and settles when they are the same.
- `BlockLayouter_CrossReferences_UnknownLabel_IsReportedOnceAndWrittenWithQuestionMarks`,
  `BlockLayouter_CrossReferences_DuplicateLabel_IsReportedAndTheFirstWins`, and
  `BlockLayouter_CrossReferences_TargetWithoutNumber_IsReportedAndWrittenAsItsTitle`
  (`PrintMark-BlockLayouter-CrossReferencesReported`):
  `PM0039` once for each unknown label with the line of its first use, `PM0040` at the second target naming the first,
  `PM0041` once for a heading and for a figure without a number, all warnings, and the references written as said.
- `BlockLayouter_RegisterLabel_SyntheticEquation_ResolvesAndLinks` (`PrintMark-BlockLayouter-CrossReferences`): the
  registration seam for equations: a label that is registered by the public call resolves like any other, links to the
  destination given, is refused with `PM0040` the second time, and an empty name throws.
- `BlockLayouter_CrossReferences_InHeadingAndCaption_NavigationTextIsTheResolvedText`,
  `BlockLayouter_Reset_ForgetsLabelsAndPendingReferences`, and
  `BlockLayouter_CrossReferences_InsideALinkOfTheModel_IsText` (`PrintMark-BlockLayouter-CrossReferencesInTitles`): the
  navigation marks of a heading and a caption hold "About Table 1" and "Like Table 1"; a reset forgets the labels, the
  page references, and the pending references; a reference inside a link is text with no link of its own.

#### TeX Math

These scenarios are in `Layout/BlockLayouterMathTests.cs`. The expectations are computed with a `MathRenderer` of the
same font library, which is a documented dependency used for real, so that the positions are exact.

- `BlockLayouter_Layout_InlineMath_StandsOnTheBaselineOfTheText`, `BlockLayouter_Layout_LinesWithoutMath_AreUnchanged`,
  `BlockLayouter_Layout_TallInlineMath_GrowsTheRowUpAndDownWithoutOverlap`,
  `BlockLayouter_Layout_TallInlineMath_StaysInsideItsRowInAParagraphOfSeveralLines`,
  `BlockLayouter_Layout_InlineMathWiderThanTheLine_IsScaledToTheLine`,
  `BlockLayouter_Layout_MathInListQuoteAndEmphasis_IsDrawn`, and `BlockLayouter_Layout_Math_IsDeterministic`
  (`PrintMark-BlockLayouter-InlineMathDeterministic`): an inline equation is a vector drawing (no image) that comes
  between the text before and after it, with its baseline at the baseline of the text, the size that the renderer gives,
  and no diagnostic, in a row as high as a line; a paragraph of many lines with one small equation, and one without,
  have rows of the height of a line; a fraction of fractions makes the row as high as a line plus the growth above the
  baseline (the text moved down by it) plus the growth below, with the equation inside the row and every other row at a
  line; a tall equation in a paragraph of several lines lies inside its own row; an equation of sixty terms is no wider
  than the content width; equations in a list item, a quotation, emphasis, and strong text are all drawn; and the same
  text laid out twice gives rows of the same heights and the same picture positions.
- `BlockLayouter_Layout_DisplayMath_IsCenteredOnItsOwnRow`,
  `BlockLayouter_Layout_NumberedDisplayMath_PrintsTheNumberOnTheRight`, and
  `BlockLayouter_Layout_WideNumberedMath_MakesRoomForTheNumber` (`PrintMark-BlockLayouter-DisplayMath`): a display
  equation between two paragraphs is one row of its own with no text, centered on the content width, at least a line
  high, with the size that the renderer gives, as a formula element of a paragraph element with the TeX as its
  alternative text, with no label registered and nothing reported; a labeled narrow equation is still centered; and an
  equation of forty terms with a label ends before the number starts.
- `BlockLayouter_Layout_NumberedDisplayMath_PrintsTheNumberOnTheRight`,
  `BlockLayouter_Layout_NumberedMath_CountsAndRegistersTheLabels`,
  `BlockLayouter_Layout_DuplicateEquationLabel_IsReported`,
  `BlockLayouter_Layout_ReferenceToLaterEquation_ResolvesInTheSecondRun`, and
  `BlockLayouter_Paginate_ForwardReferenceToEquation_IsALinkedNumber` (`PrintMark-BlockLayouter-EquationNumbers`): the
  number `(1)` is the text of the row, ends at the right edge of the content, stands on the baseline of the equation in
  the size of the body text, and is in the same paragraph element as the formula; of three equations the two with a
  label are `(1)` and `(2)` and the one without has none and no anchor, each label is an equation of the registry with
  its number, the destination `pm:equation-n` that is the anchor of its row, and the TeX as its title; two equations
  with one label are both numbered and are one `PM0040`; a reference before its equation is `Equation ??` and asks for
  another run in the first run, is `Equation 1` in the second, and a reference to a label that does not exist is one
  `PM0039`; and in a paginated document both references (the bare and the bracket form) read "Equation 1" with a link to
  `pm:equation-1`, and nothing is reported.
- `BlockLayouter_Layout_MathWithProblems_IsItsSourceAndReported` and
  `BlockLayouter_Layout_MathProblemInAnyPlace_IsItsSourceAndPM0045` (`PrintMark-BlockLayouter-MathProblems`): an
  unsupported command, a syntax error, and a character that no font has, inline and display, are written as their
  source, each is one `PM0045` of the source that names the reason, the source name is the one of the document, and a
  labeled display equation that is not drawn is written with its number after the source and is still registered under
  that number; the same unsupported command in a heading, a pipe table cell, a caption, a definition term, a definition,
  and link text is written as its source with the dollar signs, no picture is made, and each is one `PM0045` warning
  that names the command, with the source name of the document.

The places other than a paragraph are in `Layout/BlockLayouterMathContextTests.cs`, with a `MathRenderer` of the same
font library for the expected sizes. A heading, a cell, a caption, a term, and the entries of the contents are laid out
with the real fonts, themes, and paginator, and nothing is mocked.

- `BlockLayouter_Layout_HeadingMath_IsDrawnAtHeadingSizeOnTheBaseline`,
  `BlockLayouter_Layout_HeadingWithTallMath_WrapsKeepsWithNextAndGrowsItsRow`,
  `BlockLayouter_Layout_NumberedHeadingWithTallMath_KeepsTheNumberOnTheBaseline`, and
  `BlockLayouter_Layout_MathInHeadingCellTermAndLink_IsDrawn` (`PrintMark-BlockLayouter-MathInHeadings`): the equation
  of a heading is a picture of the size that the renderer gives at the heading size (bigger than the same equation at
  the body size), a formula element inside the heading element with the TeX as its alternative text, on the baseline of
  the heading text, and nothing is reported and no dollar sign is written; a heading with a long text and a fraction of
  fractions wraps, keeps with the next block on every row, and has one row that is as high as the line plus the growth
  while its other rows are as high as a line, and the picture is inside its row; a numbered heading whose number stands
  in a column of its own has the number and the text on one baseline although the equation moved the text down.
- `BlockLayouter_Layout_PipeTableMath_IsDrawnInHeaderAndBodyCells`,
  `BlockLayouter_Layout_TallMathInATableCell_GrowsTheRowWithoutOverlap`,
  `BlockLayouter_Layout_MathInATableCell_CountsForTheColumnWidth`,
  `BlockLayouter_Layout_GridAndMultilineTableMath_IsDrawnInTheCells`, and
  `BlockLayouter_Layout_MathInAMiddleAlignedTable_StaysInsideItsSlices` (`PrintMark-BlockLayouter-MathInTablesRows`):
  the equations of the cells of a header and of the body are formulas inside `TH` and `TD` at the size of the table text
  and on one baseline with the text of their row; a fraction of fractions in one cell makes its row as high as the line
  plus the growth, with the text of the other cell on the same baseline, the picture inside the row, and every other row
  as high as before; an equation of twelve terms in a column of its own is not scaled while the table has room, and one
  that is wider than the table is scaled to it without `PM0027`; grid and multi-line tables draw their equations in
  `TD`; and a middle aligned row keeps every picture and every line inside its own slice.
- `BlockLayouter_Layout_TableCaptionMath_IsDrawnAndItsLabelTitleIsPlain`,
  `BlockLayouter_Layout_DefinitionListMath_IsDrawnInTermAndDefinition`, and
  `BlockLayouter_Layout_LinkMath_IsInsideTheLinkElement` (`PrintMark-BlockLayouter-MathInCaptionsAndTerms`): the
  equation of a caption is a formula inside the caption element at the size of the caption, with the label `Table 1:`
  kept; the term has its formula inside the label element at the size of the term style and the definition inside its
  paragraph; the equation in link text (also in a heading) is a child of the link element, its picture has the link, and
  the text before and after it has the same link while the text outside the link has none.
- `BlockLayouter_Paginate_TocEntryMath_IsDrawnAndTheOutlineIsPlain` and
  `BlockLayouter_Paginate_ListOfTablesMath_IsDrawnAndAProblemIsReportedOnce`
  (`PrintMark-BlockLayouter-MathInContentsReported`): the entry of a heading with an equation in the contents has the
  picture inside the link of the `TOCI` entry (the heading without math has none), no run of the lines of the entries
  holds a dollar sign, the outline has the plain titles with the TeX as typed, the entry of a list of tables draws the
  equation of the caption, and a caption with an equation that has a problem shows its source in the list and is one
  `PM0045`, where the caption is.
- `BlockLayouter_Layout_HeadingMathPlainTexts_AreTheTexSourceWithoutADiagnostic`
  (`PrintMark-BlockLayouter-MathPlainText`, with the caption and contents tests above): the mark of the heading, the
  text of its destination, and the title of its label are `Head $x^2$ end` with the dollar signs, a heading without math
  has no content for the contents, and nothing is reported; the title of the label of a table is its caption as typed.
- `BlockLayouter_Layout_DisplayMathInAHeadingOrCell_IsSetAsInlineMath` (`PrintMark-BlockLayouter-MathDisplayInline`): a
  `$$...$$` equation in a heading and in a cell has the size and the height of the same equation in inline style (not
  those of display style, which are different), and nothing is reported.
- `BlockLayouter_Layout_ListQuoteAdmonitionAndSpans_DrawTheirMath` and
  `BlockLayouter_Layout_MathAfterAFootnoteReference_IsStillDrawn` (`PrintMark-BlockLayouter-InlineMath`): ordered,
  unordered, task, and nested list items, a quotation, an admonition, emphasis, strong, and struck text have a formula
  in a paragraph element each, and an equation after a footnote reference in the same paragraph is drawn although the
  note was laid out in the middle of the paragraph.

#### Cancellation (`Layout/PaginatorCancellationTests.cs`)

- `BlockLayouter_Layout_CancelledToken_ThrowsAtTheFirstBlock` (`PrintMark-BlockLayouter-Cancellation-AtBlocks`): a
  layouter that is made with a cancelled token ends at the first block with an `OperationCanceledException` and lays no
  block out, so a part of thousands of blocks stops without laying the others out, and the same blocks are laid out with
  a live token. The system scenario
  `PrintMarkLibrary_Cancellation_CompileCancelledAfterFirstPicture_StopsBeforeTheNextBlock` shows it through the whole
  compilation (it is not evidence of this unit).
