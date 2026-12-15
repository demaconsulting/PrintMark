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
wide as measured, a custom font that is not used, a layout that can be changed through its collections, or two different
layouts for the same input is a failure.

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
- `LayoutSubsystem_Paginate_Headings_SizedByLevelAndKeptWithText`: heading sizes fall with the level, headings come in
  document order, and each heading is on the same page as the paragraph after it (no page ends with a heading).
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
  paragraph are replaced and reported once per distinct character.
- `LayoutSubsystem_Paginate_Content_CarriesStructureNodes`: heading, paragraph, list marker, quotation, code, and link
  boxes carry the right structure elements with the right nesting.
- `LayoutSubsystem_Paginate_OversizedAndUnknownContent_StillLaysOutEverything`: a page shorter than a line and a block
  of an unknown kind give a complete layout and a warning.
- `LayoutSubsystem_Paginate_SameInputTwice_GivesSameLayout`: two layouts of one document describe the same boxes.
- `LayoutSubsystem_Paginate_Layout_CannotBeChangedThroughItsCollections`: the pages, diagnostics, items, and runs of a
  layout are read-only.
- `LayoutSubsystem_Paginate_PartsWithTemplates_GivePagesOfTheirTemplateInsideTheirMargins`: two parts with a portrait
  and a landscape template and mirrored margins give a blank page before the landscape part that must start on a
  right-hand page, pages of the right size, and content that lies inside the margins of each page.
- `LayoutSubsystem_Paginate_PageRuns_NumberPagesAndFillTheRunningText`: a roman front run and an arabic body run print
  "i of 1", "1 of N", and "N of N" in the footer and give two label ranges in roman and arabic style.
- `LayoutSubsystem_Paginate_PageLayers_DecorateBehindAndInFrontOfTheContent`: a color band behind and a watermark in
  front of the content of every page, with the same pages and the same lines as without the layers.
- `LayoutSubsystem_Paginate_KerningAndCustomFonts_AreUsedForMeasuringAndDrawing`: kerned text is narrower than plain
  text and each of its runs is as wide as its face measures it, and text in a theme that names a custom family is set in
  that family.
- `LayoutSubsystem_Paginate_HeadingsAndTableOfContents_GiveOutlineDestinationsAndSettledPageNumbers`: headings give
  outline entries by depth, each with a destination, and a table of contents lists them with the labels of the pages
  that they are really on, without a warning about unsettled numbers.
