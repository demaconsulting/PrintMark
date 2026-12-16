## Layout Verification

This document describes the subsystem-level verification strategy for the Layout subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Layout/LayoutSubsystemTests.cs` that send documents, built directly
from the document model, through `Paginator.Paginate` with the built-in theme (or a theme made from a small YAML text,
for the tests of page templates), the bundled fonts, and where a test needs one a custom font, so that every unit of the
subsystem (fonts, line breaking, block layout, pagination, page numbering, page layers, and the layout types) works
together the way the renderer consumes them. The tests assert on the boxes that come out: positions against the margins
and the page geometry, text of lines, sizes, faces, structure elements, link rectangles, page counts, page identities
and labels, decoration, destinations, outline entries, and diagnostics. Nothing is mocked; the subsystem has no
dependencies beyond the document model, the theme, the bundled fonts, the file scope for custom fonts and pictures, and
PdfKit, all of which are used for real. The helpers in `Layout/LayoutTestSupport.cs` build documents and read layouts
for the subsystem and the unit tests. The tests of themed projects in `Layout/ThemedProjectTests.cs` compile whole
projects and read the finished PDF files back; they are system-level evidence for the features that the subsystem tests
check on the layout.

### Test Environment

No setup beyond the standard test runner. The tests need no network or installed fonts: the bundled fonts are embedded
in the library assembly, and the one custom font used is a fixture file that is copied to the output folder of the test
project.

### Acceptance Criteria

All scenarios below pass on every target framework. Content outside the content area of its own page (other than a
single row taller than the area), a lost or reordered line, a lost blank line or character of code, a code line that is
clipped instead of wrapped, a panel or bar with a gap or one that does not continue on a following page, a heading at
the end of a page, a paragraph split so that one line is left alone, a justified line that should not be stretched or
one that is not, a missing link rectangle, a missing structure element, a character that is not replaced and reported, a
page of the wrong template or geometry, a missing or superfluous blank page, a wrong page label or running text,
decoration that moves the content or is not behind or in front of it, a missing destination or bookmark, a table of
contents that prints a page number that is not the real one, a kerned line that is not narrower or whose runs are not as
wide as measured, a custom font that is not used, a footer cell that is not aligned as the theme says or a theme
constant that does not appear in the furniture, a layout that can be changed through its collections, or two different
layouts for the same input is a failure.

The criteria of the layout fidelity requirements are measurable and each is part of the failure rule above: a rule of a
header or footer that is not at its offset (or content that starts above the space of the offset), a row or rule that is
not moved by its inset on every page, a header or footer cell line that is not flush with the edge or the middle that
its alignment names, and a template that states these keys at their defaults but lays out differently
(`PrintMark-Layout-HeaderFooter*`); a contents or list entry that keeps a label or a leader with page numbers off, an
entry run that is not a link, a connector glyph in another place or color or one that moves the wrapped lines of the
title, an entry at an offset other than its indent, and contents that change when their keys are restated at the default
(`PrintMark-Layout-Toc*`); a part that is left out of the contents but loses its destination, outline entry, or the
entries of its figures and tables (`PrintMark-Layout-TocExclusion`); text that is not changed by its style (paragraphs,
inline text, code spans, cells, captions, titles and entries of the contents, header, footer, and text layer) or text
that is changed against the rule (code blocks, numbers, markers, page labels, the data of the signers, outline titles)
(`PrintMark-Layout-TextTransform*`); a table with a line missing or extra for its border mode on any page, a frame in
the wrong color, or a line across a spanning cell (`PrintMark-Layout-TableVerticalBorders` and `-TableFrameColor`); and
a table whose cell text, padding of any side, first shaded row, or width differs from its style on any page, for the
tables of the text and of the signatories (`PrintMark-Layout-TableCell*`, `-TableStripeStart`, `-TableWidth`, and
`-TableDefaults`).

### Test Scenarios

- `LayoutSubsystem_Paginate_MixedDocument_PlacesEveryBoxInsideContentArea`: a document with every kind of block spans
  several pages, every content box lies inside the margins, and below the header and above the footer of its page.
- `LayoutSubsystem_Paginate_Blocks_AreSeparatedByThemeSpacing`: the space between two paragraphs is the larger of the
  space below the first and above the second.
- `LayoutSubsystem_Paginate_DeeplyNestedContent_StaysInsideContentArea`: thirty nested lists and quotations stay between
  the margins and keep their text.
- `LayoutSubsystem_Paginate_EmptyDocument_HasOnePage`: a document without content has one page with header and footer.
- `LayoutSubsystem_Paginate_PageSizes_UseThemePageGeometry`: Letter and A4 give pages of the theme's size and lines that
  fit the content width of each.
- `LayoutSubsystem_Paginate_LongParagraph_WrapsInsideContentWidthKeepingAllWords`: a long paragraph with a hard break
  wraps inside the margins and keeps all words in order.
- `LayoutSubsystem_Paginate_Headings_SizedByLevelAndKeptWithText`: heading sizes never grow from level 1 to level 6 and
  level 1 is larger than level 6, headings come in document order, and each heading is on the same page as the first
  line of the block after it (a paragraph, a list, a code block, or a quotation: no page ends with a heading).
- `LayoutSubsystem_Paginate_NumberedHeadings_PrefixSectionNumbers`: numbered headings read "1", "1.1", "1.2", "2".
- `LayoutSubsystem_Paginate_InlineFormatting_UsesMatchingFacesAndKeepsText`: italic, bold, struck-through, and code runs
  use the matching faces and decorations and the text is complete.
- `LayoutSubsystem_Paginate_NestedLists_MarkersAndIndentation`: markers come in reading order with the items, nested
  content is indented further, and every marker ends before its text.
- `LayoutSubsystem_Paginate_BlockQuote_IndentedWithBar`: quoted text is indented by the quotation indent, has a bar, and
  a quoted code block is included.
- `LayoutSubsystem_Paginate_BlockQuoteAcrossPages_BarContinuesOnEachPage`: on every page of a quotation that spans
  several pages the bar is one connected stretch from the top of the content area to the last quoted line.
- `LayoutSubsystem_Paginate_CodeBlock_VerbatimMonospaceOnPanel`: code lines keep indentation, a blank line is kept as an
  empty panel row (the next line lies two rows lower), and the text is in the fixed-pitch face on a panel of the theme
  color.
- `LayoutSubsystem_Paginate_CodeBlockAcrossPages_KeepsTextAndPanelContinuous`: a code block of sixty lines with a blank
  line, an indented line, and a line far wider than the page spans several pages, keeps every character in order, wraps
  the long line inside the margins, and has a panel that is one connected stretch from the top of the content area on
  every page.
- `LayoutSubsystem_Paginate_ThematicBreak_PlacesRuleBetweenParagraphs`: a rule rectangle lies between the paragraphs.
- `LayoutSubsystem_Paginate_WrappedLink_ProducesRectanglePerLine`: a link over several lines has one rectangle per line,
  all for one link element, and its runs are underlined in the link color.
- `LayoutSubsystem_Paginate_JustifiedParagraph_FillsLineWidth`: the lines of a justified paragraph span the content
  width except the last one.
- `LayoutSubsystem_Paginate_JustifiedParagraphWithExplicitBreak_LeavesBreakLinesAlone`: the line that ends at an
  explicit break and the last line have no extra space; all other lines span the content width.
- `LayoutSubsystem_Paginate_LongWordAndLongCodeLine_StayInsideContentArea`: a very long word and code line stay inside
  the margins and keep all characters.
- `LayoutSubsystem_Paginate_LongDocument_BreaksPagesInOrderWithoutLoss`: pages are numbered and the complete text of
  every paragraph appears once, in order.
- `LayoutSubsystem_Paginate_PageEnd_KeepsHeadingWithNextAndAvoidsWidowsAndOrphans`: on a short page, no page ends with a
  heading and no split paragraph leaves a single line on a page.
- `LayoutSubsystem_Paginate_RunningText_ShowsTitleAndPageNumbersOnEveryPage`: every page has the title and "Page N of M"
  inside the margins, the header above the content and the footer below it.
- `LayoutSubsystem_Paginate_AllText_UsesBundledFaces`: every run, content and running text, uses a bundled face and has
  a positive width.
- `LayoutSubsystem_Paginate_UnshowableCharacters_ReplacedAndReportedOnce`: unshowable characters in text, code, and a
  paragraph, and a status symbol, are replaced (by a question mark or a look-alike) and reported once per distinct
  character as warnings, and a zero-width space is not reported.
- `LayoutSubsystem_Paginate_UnshowableCharactersInFurniture_AreReported`: the same for the header, the footer, and a
  text layer of the page template.
- `LayoutSubsystem_Paginate_Content_CarriesStructureNodes`: heading, paragraph, list marker, quotation, code, and link
  boxes carry the right structure elements with the right nesting.
- `LayoutSubsystem_Paginate_OversizedAndUnknownContent_StillLaysOutEverything`: a page shorter than a line and a block
  of an unknown kind give a complete layout and a warning.
- `LayoutSubsystem_Paginate_SameInputTwice_GivesSameLayout`: two layouts of one input (with page runs, labels, an
  outline, decoration text blocks, a diagnostic, and also with a table of contents that has to settle) describe the same
  value graph: every page and identity, every item with its values, runs, and structure kinds, the labels, the outline,
  and the diagnostics.
- `LayoutSubsystem_Paginate_Layout_CannotBeChangedThroughItsCollections`: the pages, diagnostics, labels, outline,
  items, runs, and lines of text blocks of a layout are read-only: add, clear, set, and remove all fail, and the
  description of the layout is unchanged afterwards.
- `LayoutSubsystem_Paginate_PartsWithTemplates_GivePagesOfTheirTemplateInsideTheirMargins`: three parts (portrait,
  landscape that must start on a right-hand page, and a centered divider) with mirrored margins give a blank page before
  the landscape part that carries the footer of the blank template and no content, pages of the right size, content
  that lies in the frame of the side of each page (the gutter on the inside edge), and the divider text in the middle of
  its page.
- `LayoutSubsystem_Paginate_MirroredGutter_PutsTheInsideMarginOnTheBindingEdge`: with a gutter of 30 the content starts
  at 102 on a right-hand page and at 72 on a left-hand page and stays inside the other margin.
- `LayoutSubsystem_Paginate_TemplateProblems_AreReportedAndLayoutContinues`: an undefined template and a first-page
  template of another content width are errors, and the text of both parts is still laid out.
- `LayoutSubsystem_Paginate_PageRuns_NumberPagesAndFillTheRunningText`: a roman front run and an arabic body run print
  "i of 1", "1 of N", and "N of N" in the footer and give two label ranges in roman and arabic style.
- `LayoutSubsystem_Paginate_PageRuns_PrefixLetterStyleStartAndBlankPolicy`: an upper-case letter run with the prefix
  "F-" that starts at 3 prints "F-C", a body run that starts at 10 prints "10", and a blank page between them prints
  "F-D" when blanks count and no number when they are skipped, with the label ranges following the same rules.
- `LayoutSubsystem_Paginate_PageLayers_DecorateBehindAndInFrontOfTheContent`: a color band, a rule, a verso-only shape,
  a watermark, a text layer, a cramped text layer, and a layer with a missing picture: the same pages and the same line
  positions as without the layers, layers behind come first with their colors and opacity and layers in front come after
  the content, the verso layer is only on verso pages, and the missing picture and the cramped text are reported once.
- `LayoutSubsystem_Paginate_HeaderAndFooterFirstNone_FirstPageHasNoRowAndNoRule`: with `first: none` the first page has
  no header, footer, or rules, and the second page has both rules and both rows.
- `LayoutSubsystem_Paginate_OverfullHeaderRow_CellsStayInsideTheFrame`: three header cells wider than the frame stay
  inside it and keep a gap of 12 points.
- `LayoutSubsystem_Paginate_KerningAndCustomFonts_AreUsedForMeasuringAndDrawing`: kerned text is narrower than plain
  text and each of its runs is as wide as its face measures it, and text in a theme that names a custom family is set in
  that family.
- `LayoutSubsystem_Paginate_FailedCustomFont_FallsBackToBundledFaceAndKeepsTheReport`: text in a family whose only font
  file is not a font is laid out in the bundled sans-serif face, and the load reported the file as an error.
- `LayoutSubsystem_Paginate_HeadingsAndTableOfContents_GiveOutlineDestinationsAndSettledPageNumbers`: headings give
  outline entries by depth, each with a destination, and a table of contents lists them with the labels of the pages
  that they are really on, without a warning about unsettled numbers.
- `LayoutSubsystem_Paginate_TocAndLists_LinkToTheirTargetsAndPrintRealLabels` (in the same file): a table of contents
  and the lists of tables and figures of a document of six chapters with a table and a diagram each have one link
  rectangle per entry, to the destination of the heading, table, or figure, and print at the end of each line the label
  of the page of that destination.
- `LayoutSubsystem_CodeBlock_FontSizeCaptionAndWrapOption_ReachThePage` (in `Layout/LayoutSubsystemContentTests.cs`):
  the font size of a fence is the size of the code runs, a numbered caption stands above the code, a line that is not
  to wrap is shrunk to one line inside the margin, and the same line wraps over several lines without the option.
- `LayoutSubsystem_FigureFlow_MultiLineCaptionBelow_NeverSplitFromPictureAcrossPages` (in
  `Layout/FigureLayoutTests.cs`): for thirty amounts of text before it, a picture and its caption of several lines are
  always on one page.
- `LayoutSubsystem_TablePagination_WrappedRows_AreAtomic` (in `Layout/TablePaginationTests.cs`): sixty rows of three
  lines each, with a marker in each description, appear once in order and every row is complete and unmixed on its page.
- `LayoutSubsystem_Paginate_FooterWithValign_PlacesPageNumberOnSecondLine`: a themed footer whose left cell has two
  lines, the second showing a theme constant, and whose right cell is `Page {page} of {pages}` aligned at the bottom,
  puts the page number on the same line as the second line of the left cell, on the bottom line of the footer, on an
  odd and on an even page (where the cells swap sides), with no diagnostic above information.
- `LayoutSubsystem_Paginate_FooterValign_TopMiddleBottomAndNone_PlaceTheCellInTheRow`: a footer whose left cell has
  three lines and whose right cell is the page number puts the page number on the first line with top and with no
  alignment (identical boxes), centered on the height of the left cell with middle, and on its last line with bottom,
  while the boxes of the lines of the three-line cell do not move.
- `LayoutSubsystem_Paginate_FooterValign_KeepsRolesRuleAndTheContentInPlace`: for a document of several pages, the
  footer with bottom alignment has the same items as the one without alignment (the same roles and texts, the same
  rule, the same number of items), the lines of the content have the same boxes, and a row with top alignment has the
  same boxes as one with none.
- `LayoutSubsystem_HeaderFooterGeometry_RulePositionRowWidthAndAlign` (`PrintMark-Layout-HeaderFooterRuleOffset`,
  `-HeaderFooterInset`, and `-HeaderFooterCellAlign`): for a document of two pages, the header row is
  widened by 8 points on the left and narrowed by 16 points on the right together with its rule, the rule stands 10
  points under the row, the footer is narrowed by 24 points on both sides with its rule 6 points above the row, the
  first line of a right-aligned two-line footer cell ends where the second does, and the content starts 3 points under
  the rule of the header, with no diagnostic above information.
- `LayoutSubsystem_HeaderFooterGeometry_CellAlign_LeftCenterAndRight_AlignTheLinesOfTheCell`
  (`PrintMark-Layout-HeaderFooterCellAlign`): a header whose three cells have two lines each, aligned right, left, and
  center, has the short second line ending where the first ends, starting where the first starts, and centered on the
  first, on both pages of the document.
- `LayoutSubsystem_HeaderFooterGeometry_DefaultsRestated_LaysOutAsBefore` (`PrintMark-Layout-HeaderFooterDefaults`): a
  template that states the rule offset (3 points), the inset (zero), and the alignment of the place of each cell for its
  header and footer lays out every item of both pages (texts, rules, and fills, with their boxes and colors) as the
  template that states none, and the same template with other geometry does not.
- `LayoutSubsystem_TocPresentation_NoPageNumbersConnectorAndIndent` (`PrintMark-Layout-TocNoPageNumbers`,
  `-TocConnector`, and `-TocLevelIndent`): with page numbers off, a green connector for level 2, and indents of 30 and
  50 points for levels 2 and 3, the contents are the title, "Alpha", "└ Beta", and "Gamma" with no digit and no leader,
  the glyph run is green, the entries stand at 72, 102, and 122 points, every run is part of a link, with no diagnostic
  above information.
- `LayoutSubsystem_TocPresentation_NoPageNumbers_ListsAndWrappedEntriesStayLinks` (`PrintMark-Layout-TocNoPageNumbers`):
  with page numbers off, the contents, the list of tables, and the list of figures have no entry that ends with a digit
  or a leader (while the built-in look ends every entry with the label), every run of every entry is a link, and the
  long caption of each list wraps onto at least two lines that are all links to the same destination and end with the
  last word of the caption.
- `LayoutSubsystem_TocPresentation_Connector_WrapsTheTitleAfterTheGlyph` (`PrintMark-Layout-TocConnector`): a long title
  of a level 2 entry wraps, the first line starts with the green glyph and a space and then the title, the lines of the
  wrapped title start at the same place as the title of the first line, the glyph appears only once, and the title of
  the contents and the entry of level 1 have no glyph.
- `LayoutSubsystem_TocPresentation_DefaultsRestated_LaysOutAsBefore` (`PrintMark-Layout-TocDefaults`): a theme that
  states page numbers on, no connector, and the indents of 0, 14, and 28 points lays out the contents, the list of
  tables, and the list of figures (every text, fill, rule, and link with its box) as the theme that states none, and a
  theme with page numbers off does not.
- `LayoutSubsystem_TocExclusion_PartNotInToc_DropsHeadingsKeepsOutlineAndCaptions`: a part that is not in the contents
  has its heading on its own page with its destination and its entry of the outline but not in the contents, and the
  heading of a listed part is in them.
- `LayoutSubsystem_TocExclusion_PartNotInToc_KeepsTheEntriesOfItsTablesAndFigures` (`PrintMark-Layout-TocExclusion`): an
  excluded part with a captioned table and figure is left out of the contents, while the list of tables and the list of
  figures have the same lines as when the part is listed, with links to the destinations of the two captions.
- `LayoutSubsystem_TextTransform_ParagraphsTablesFurnitureAndLayers_AreChangedOthersAreNot`
  (`PrintMark-Layout-TextTransformContent`, `-TextTransformContents`, `-TextTransformFurniture`, and
  `-TextTransformExclusions`): with an uppercase body style, the paragraph with an inline code span, the list item, the
  cells, and the caption are in capitals; the lower-case contents title and entry keep the label of the page ("App-A");
  the footer "Rev {title} {page}" and the text layer are in capitals after their fields are expanded; and the code
  block, the list marker, the digits, the heading of a style without the key, and the entry of the outline are as
  written.
- `LayoutSubsystem_Table_VerticalBorders_DrawTheWholePatternOnEveryPageAndNotAcrossSpans`
  (`PrintMark-Layout-TableVerticalBorders`): a grid table with a cell that spans two columns has four, three, and four
  vertical lines on its three rows and three horizontal lines, and a table of sixty rows has on every page the two sides
  of the frame and four vertical lines on every row, the top line and the line under the header on every page, and the
  bottom line on the last page only.
- `LayoutSubsystem_Table_CellLayout_AlignPaddingStripesAndWidthFollowTheStyle` (`PrintMark-Layout-TableCellValign`,
  `-TableCellPadding`, `-TableStripeStart`, and `-TableWidth`): in a table whose second cell has several lines, the
  first cell stands at the first line for `top`, at the middle for `middle` (within half a line), and at the last line
  for `bottom`; a padding of 6, `[2, 10]`, and `[1, 2, 3, 4]` puts the text 6, 10, and 4 points from the left edge and
  the right-aligned text 6, 10, and 2 points from the right edge and changes the distance of two rows by the padding
  above and below; a width of 50% fills 234 points; and the stripes start at the first body row for `odd` and at the
  second for the default.
- `LayoutSubsystem_Table_CellPadding_ReachesTheSignatoryTables` (`PrintMark-Layout-TableCellPadding`): the header text
  of the signatories table stands 5 points from the edge by default and 12 points for a padding of `[2, 6, 2, 12]`, and
  the padding that restates the default lays the part out as no padding does.
- `LayoutSubsystem_LetterSpacing_WidensLinesTablesAndFurniture` (`PrintMark-Layout-LetterSpacing`): with a letter
  spacing on the body, the first-level heading, and the footer style, every placed run (paragraph, heading, table cell,
  list item, footer) is as wide as its text in its face plus the spacing of each of its characters, carries the spacing
  of its place (0.5, 1, and 0.25 points) and the code block carries none, and the words of the document are the words of
  the document without spacing.
- `LayoutSubsystem_NumberGap_HangsHeadingsAndContents` (`PrintMark-Layout-NumberGap`): with the gaps 30 and 44 points
  for the headings and 34 and 50 for the contents, the number of each heading is a line of its own at the left margin in
  the element of the heading and its title starts 30 or 44 points from the margin, the entries of the contents start
  their titles at 34 and 14 plus 50 points, and the outline entries and destinations equal those of the document without
  gaps.
- `LayoutSubsystem_InlineCodeAndLists_SizeColorAndLinePitch` (`PrintMark-Layout-InlineCodeAndListTypography`): with an
  inline code size of 8 points and a color, the code spans of a heading and a paragraph are 8 points and green and
  nothing else is 8 points; the lines of a wrapped list item are 1.8 times the size apart, against 1.45 without the key.
- `LayoutSubsystem_ContentGap_MovesTheBodyAwayFromTheRule` (`PrintMark-Layout-ContentGap`): a header and footer rule
  with a content gap of 0 and of 15 points leave the rules where they were, put the first body line 3 points nearer and
  12 points farther from the header rule than the default, and stop every body line above the footer rule by at least
  the gap.
- `LayoutSubsystem_TextFidelity_DefaultsRestated_LaysOutAsBefore` (`PrintMark-Layout-TextFidelityDefaults`): a theme
  that writes a letter spacing of 0, the scale and family of inline code, the line height of the body for the lists, a
  content gap of 3 points, and a character style that nothing names lays out every item of every page (the text, the
  fills, the rules, and the links, each with its box) as the theme that writes none, and a theme with a letter spacing
  does not.
- `LayoutSubsystem_CharacterStyles_MixInCellsLayersAndText` (`PrintMark-Layout-CharacterStyles`): with three classes, a
  document with a span in a heading, a paragraph (also in strong text), and a table cell, a header with a label and a
  tinted page number, a footer with capitals, and a text layer with a tinted word is laid out with the runs of each line
  in the styles of their classes (the paragraph in six runs under one structure element with the panel on the tinted
  one, the heading in capitals, the footer spaced by a tenth of its size), the outline entry is plain text, and a class
  that is not defined is reported once (`PM0036`) with the source of the Markdown file, the only warning.
- `LayoutSubsystem_Table_StripeStartAndWidth_ContinueOnEveryPageOfALongTable` (`PrintMark-Layout-TableStripeStart` and
  `-TableWidth`): in a table of sixty rows with `stripe-start: odd` and a width of 50%, every page has fills 234 points
  wide and exactly the odd rows (by their number in the table) shaded, also the first row of a continuation page.
- `LayoutSubsystem_TextTransform_TransformsContentsAndFurniture` (`PrintMark-Layout-TextTransformContents` and
  `-TextTransformFurniture`): with uppercase `h1`, `toc-1`, and `furn` styles the
  heading is "ALPHA GROVE", its entry in the contents is "ALPHA GROVE" with the page label as it is, the paragraph is
  as written, the header "Orchard {title}" is "ORCHARD SUBSYSTEM", and a text layer is "QUIET LANE", with no diagnostic
  above information.
- `LayoutSubsystem_Table_VerticalBordersValignPaddingStripeWidth` (`PrintMark-Layout-TableVerticalBorders`,
  `-TableFrameColor`, `-TableCellValign`, and `-TableWidth`): for a table of sixty rows in a theme with the
  vertical border mode, a frame color, middle alignment, a padding of four sides, and a width of 50%, the fills are 234
  points wide, the lines of the frame in the frame color stand at the left edge and at the half width on every page and
  the lines between the columns have another color,
  the text of the first cell starts at the left padding (10 points from the edge), no text leaves the bottom margin, and
  there is no diagnostic above information.
- `LayoutSubsystem_Table_DefaultsRestated_LaysOutAsBefore`: a table of ninety rows that continues over several pages is
  laid out with the same texts, fills, and lines (positions, sizes, and colors) whether the theme states the table
  options at their defaults or none.
- `LayoutSubsystem_Paginate_ThemeConstants_ReachFurnitureTextLayersWatermarkAndEmptySignatories`: a theme with constants
  shows `{theme.name}` in a header cell, a footer cell, a text layer, a watermark, and the empty-group text of a
  signatories part, with no diagnostic above information.
- `LayoutSubsystem_Paginate_ThemeConstants_SelectImageSourceAndLayerCondition`: a theme whose image layer reads its
  source as `{theme.logo}.png` draws the picture that the constant names (a tall one, drawn 50 by 100 points in a square
  box), a layer with the condition `{theme.show}` is drawn, and one with the condition `{theme.off|}` is not, with no
  diagnostic above information.

The evidence for the figure, table, code, and signatory requirements of the subsystem is held in
`Layout/LayoutSubsystemContentTests.cs`, `Layout/FigureLayoutTests.cs`, and `Layout/TablePaginationTests.cs`, which are
listed with `Layout/LayoutSubsystemTests.cs` in the SysML model of the subsystem.

- `LayoutSubsystem_StackedSignatories_ManySigners_KeepEachBlockOnOnePage` (`PrintMark-Layout-StackedSignatories`): a
  signatories part of sixteen signers in the stacked layout (rows of a line of 40 underscores, the name, and the role)
  needs more than one page, every name stands with its role on one page, the names and roles are content in order, the
  16 underscore lines are decoration and no content text holds an underscore or an anchor, the heading of the part is
  the first content, there is no table text and no cell anchor, and there is no diagnostic above information.
- `LayoutSubsystem_SignatoryEmptyText_Area_PlacesTheTextOnThePage` (`PrintMark-Layout-SignatoryEmptyText`): the empty
  text of a group stands at the left edge of the content area without a setting and with an inset of 0, ends 12 points
  from the right edge when aligned right with that inset, is centered in the page, starts 30 points in with a left
  inset, and starts well to the right of the left edge when it is bounded by two columns.
