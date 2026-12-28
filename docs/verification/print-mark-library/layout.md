## Layout Verification

This document describes the subsystem-level verification strategy for the Layout subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Layout/LayoutSubsystemTests.cs` that send documents, built directly
from the document model, through `Paginator.Paginate` with the built-in theme (or a theme made from a small YAML text,
for the tests of page templates), the fonts of the font packages, and where a test needs one a custom font, so that
every unit of the subsystem (fonts, line breaking, block layout, pagination, page numbering, page layers, and the layout
types) works together the way the renderer consumes them. The tests assert on the boxes that come out: positions against
the margins and the page geometry, text of lines, sizes, faces, structure elements, link rectangles, page counts, page
identities and labels, decoration, destinations, outline entries, and diagnostics. Nothing is mocked; the subsystem has
no dependencies beyond the document model, the theme, the fonts of the font packages, the file scope for custom fonts
and pictures, and PdfKit, all of which are used for real. The helpers in `Layout/LayoutTestSupport.cs` build documents
and read layouts for the subsystem and the unit tests. The subsystem tests are in `Layout/LayoutSubsystemTests.cs` and
its parts `Layout/LayoutSubsystemTests.Text.cs` (text fidelity: letter spacing, number gaps, inline code, lists,
character styles, small capitals, the space kept at the top of a page, and the drawn contents connector and leader
spacing) and `Layout/LayoutSubsystemTests.Signatories.cs` (stacked signatories, their row gap and small capitals, and
the empty text of a group). The tests that compile whole projects and read the finished PDF files back
(`PrintMarkLibraryLayoutTests.cs`, with the prefix `PrintMarkLibrary_`) cross the Project, Compiler, and Rendering
boundaries, so they are system-level evidence for the features that the subsystem tests check on the layout, and are not
evidence of any requirement of this subsystem.

### Test Environment

No setup beyond the standard test runner. The tests need no network or installed fonts: the fonts come from the NuGet
packages of the Fonts Shared Package, and the one custom font used is a fixture file that is copied to the output folder
of the test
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

The criteria of the text fidelity requirements are also measurable failures: a run whose width is not its text with the
letter spacing of its place, a code block line that is spaced, a line of spaced text that leaves its box or a justified
line that does not fill its width (`PrintMark-Layout-LetterSpacing*`); a title (of a heading or a contents entry) whose
first or wrapped line is not at the column of its level, or a gap that moves the title closer than its number needs
(`PrintMark-Layout-NumberGap*`); a code span that is not at the size, color, or panel that the theme states, a panel
behind other text, or a list row that is not at the line height of the list style (`PrintMark-Layout-InlineCode*` and
`-ListLineHeight`); a span that does not take its style in its place (Markdown, header and footer, text layers, and
signatory texts), a value that forms a span, an unknown class that is reported more than once, without its source and
line, or not at all (`PrintMark-Layout-CharacterStyles*`); a default that is stated and changes a page
(`PrintMark-Layout-TextFidelity*`); a signer block that is split over pages when a page can hold it, a row that is lost
when no page can hold the block, a row left out or kept against the rule of the row omission, a line of the wrong
length, an anchor or line in the structure, a field in the wrong place, a part of a block drawn in a layer, or a table
that changes when the stacked keys are stated (`PrintMark-Layout-StackedSignatories*` and `-StackedSignatory*`); and an
empty text outside its area or a report of its columns that is missing or repeated
(`PrintMark-Layout-SignatoryEmptyText*`).

The criteria of the fidelity polish requirements are failures too: a contents connector of the style line that is not a
stem and a tick of the stated width, length, and color at the stated place, that does not run from the bottom of the row
above, or that does not move the number and the title by its length, and a leader whose characters overlap, are not the
stated distance apart, or do not end at the same place on every entry (`PrintMark-Layout-TocConnectorLine` and
`-TocLeaderSpacing`); a stacked signer row that is not the row gap below the row before it, a gap that a template left
out adds, a gap in the table layout, or a gap above the first row of a signer (`PrintMark-Layout-StackedRowGap`); a
lower case letter of small capitals that is not a capital at the small size, another character (also a title case
letter) that is not at the full size, a run that is not as wide as it was measured, and a line that leaves its box for
the width of the pieces (`PrintMark-Layout-SmallCaps`); a block that keeps its space at the top whose first row on a
page does not start that space below the top of the content area, a space that is kept for another row or style, or a
page that is filled without counting it (`PrintMark-Layout-KeepSpaceAtTop`); and a default of these settings that is
stated and changes a page (`PrintMark-Layout-FidelityPolishDefaults`).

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
- `Render_ConditionalGroupInHeaderAndFooter_FollowsTheField`,
  `Render_ConditionalGroupInTextLayerWhenAndCover_ExpandsEverywhere`,
  `Render_NestedConditionalGroupInHeader_IsReportedAsBadField`, and
  `BlockLayouter_BuildSignatoryRows_Stacked_ConditionalGroups_DecideTextAndRows` (`PrintMark-Layout-ConditionalGroups`):
  a conditional group is left out with its literal text when its fields are empty, in the cells of the header and the
  footer, in the text and the condition of a layer on a cover, and in the rows of a signatory block, and a group with
  bad syntax is reported.
- `LayoutSubsystem_Paginate_UnshowableCharacters_ReplacedAndReportedOnce`: characters that no face can show, in text,
  code, and a paragraph, are replaced by a question mark and reported once per distinct character as `PM0035`
  warnings, and a zero-width space is not reported.
- `LayoutSubsystem_Paginate_UnshowableCharactersInFurniture_AreReported`: the same for the header, the footer, and a
  text layer of the page template.
- `LayoutSubsystem_Paginate_SystemFonts_InstalledFaceDrawsOnlyTheUncoveredCharacter` (`PrintMark-Layout-SystemFonts`): a
  paragraph with an ideograph that only an installed (fixture) font has, a check mark, and Latin text is laid out as
  written with no diagnostic, the ideograph in the installed face and everything else in bundled faces, one installed
  font is reported, and the same paragraph laid out without installed fonts shows a question mark and one `PM0035`.
- `LayoutSubsystem_Paginate_ThemeFallbackFonts_DrawBodyTableAndFurnitureWithTheThemeFont`
  (`PrintMark-Layout-ThemeFallbackFonts`): a library with the fixture CJK font as a theme fallback font lays out an
  ideograph in the body, in a table cell, and in the header and the footer of a page template with no diagnostic, each
  text as written, the body text in stretches of the bundled face and the theme face, and the same document laid out
  without the font shows question marks and four `PM0035` warnings.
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
- `LayoutSubsystem_Paginate_FontWeights_DrawTheFaceOfTheStyleAndDerivedText` (`PrintMark-Layout-FontWeights`, in
  `LayoutSubsystemTests.Weights.cs`): a theme with a Light Montserrat body, running header, and table and an ExtraBold
  heading gives no diagnostic; the body and header words are in the Light face, the heading and a strong word in it in
  ExtraBold, an emphasized word in the italic face, a strong word in the body in Bold, inline code in Liberation Mono
  Regular, the bold header of the table in Bold, and its cells in Light.
- `LayoutSubsystem_Paginate_FaceTheFamilyLacks_IsReportedOncePerFamilyWeightAndSlant`
  (`PrintMark-Layout-FaceNotAvailable`, in `LayoutSubsystemTests.Weights.cs`): a theme whose body, header, and table ask
  for Light in Liberation Sans over a document with a heading, thirty paragraphs, and a table gives, from the library
  that served the layout, one `PM0052` for Liberation Sans Light, with the Regular face drawn and no `PM0052` in the
  diagnostics of the layout itself (the compiler asks for the report after the render); a Montserrat Light and
  ExtraBold theme, whose faces all exist, reports nothing.
- `SvgTranslator_TryTranslate_FontWeightTheFamilyLacks_ReportsNoMissingFace` (`PrintMark-Layout-PictureTextFaces`, in
  `SvgTranslatorFontWeightTests.cs`): a picture with Montserrat text at 300 in italic, monospace and sans-serif text at
  600, and a family that does not exist at 100 is drawn with the nearest faces (Montserrat Italic, Liberation Mono
  Bold, Liberation Sans Bold) and the font library that served the translation reports nothing.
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
- `LayoutSubsystem_FigureVector_PlacedAsDrawing_SameSizeAsRaster` (`PrintMark-Layout-VectorPictures`, in
  `Layout/FigureLayoutTests.cs`): the same 200 by 100 picture, once as an SVG that can be drawn as vectors and once with
  a pattern (so that it is pixels), placed 3 inches wide, has a drawing in the first case and an image in the second,
  with exactly the same bounds, no diagnostic for the drawing, and one warning `PM0038` that names the pattern for
  the pixels.
- `LayoutSubsystem_FigureVector_SvgFeatures_PlacedAsDrawingWithNoNote` (`PrintMark-Layout-VectorPictures`, in the same
  file): an SVG file with a style sheet, a clip path, `use`, two gradients, and three embedded images, placed 3 inches
  wide, is a drawing (no image of the picture) with exactly the width and the height that its proportions give, holds
  the three images as drawing operations, and has no diagnostic.
- `LayoutSubsystem_FigureVector_SpacingFontSizeAndUnevenScale_PlacedAsDrawingsWithNoNote`
  (`PrintMark-Layout-VectorSvgCoverage`, in `Layout/FigureVectorRenderingTests.cs`): the SVG files of the issue that
  reported them (letter spacing, the font size `initial`, and a view box of 100 by 100 with a width and height of 300 by
  100 and `preserveAspectRatio="none"`, with no size option) are placed as drawings (no image of the picture), have no
  diagnostic, the uneven one is 225 by 75 points and three paths of which two are strokes under a transform; the spaced
  label is a run with the character spacing 3.
- `LayoutSubsystem_FigureVector_FilterOnAShape_DrawingWithTheElementAsOneImageAndANote`
  (`PrintMark-Layout-VectorSvgCoverage`, in the same file): an SVG with a drop shadow on a rounded rectangle between a
  frame and a label is a drawing of a path, one image, and a text run (not an image of the picture), with no `PM0038`
  and one information note that says the element is pixels.
- `LayoutSubsystem_FigureVector_Fallback_DrawnAtResolutionOfPlacedWidth` (`PrintMark-Layout-VectorFallback`, in the same
  file): an SVG that a vector drawing cannot show (a pattern), placed 3 inches wide, is drawn as pixels at about 300
  dots per inch of the placed width (900 pixels), at 450 pixels when the figure style says 150 dots per inch, and at 500
  when its maximum pixel width is 500: the pixel settings apply to the picture that falls back.
- `PdfRenderer_Render_FigureVector_Layout_SameAsThePixelDrawing` (`PrintMark-Layout-VectorPictures`, in
  `Layout/FigureVectorRenderingTests.cs`): a document with an SVG file and every kind of diagram is laid out once with
  vector drawings and once with the diagrams as pixels: the pictures have the same positions and sizes, are on the same
  pages, and the documents have the same number of pages.
- `PdfRenderer_Render_FigureVector_Fallback_SvgFile_PixelsWithWarningPM0038`,
  `PdfRenderer_Render_FigureVector_NoScope_DiagramIsVectorNoFallback`,
  `PdfRenderer_Render_FigureVector_ContainedScope_DiagramAndSvgAreVector`,
  `PdfRenderer_Render_FigureVector_Fallback_UntranslatableDiagram_PixelsWithWarningPM0038`,
  `PdfRenderer_Render_FigureVector_AllVector_NoFallbackNote`, and
  `PdfRenderer_Render_FigureVector_HostileSvg_DocumentStillProduced` (`PrintMark-Layout-VectorFallback`, in
  `Layout/FigureVectorRenderingTests.cs`): compile small documents and show that an SVG with a pattern, an image, a
  character that no font face can show, or a missing marker, and a diagram whose SVG the translator cannot draw exactly
  (made with a renderer that gives such an SVG) are each drawn as
  pixels with exactly one warning `PM0038` that names the reason, the source, and the line (made an error by the strict
  layout stage for the untranslatable diagram), that a diagram with no resolver, and with a scope that confines file
  access (within and block), is a vector drawing (paths and extractable labels, no image object) with no `PM0038`, that
  an SVG file stays a vector drawing through a contained scope, that
  pictures that can be drawn give no note, and that a hostile SVG (a document type declaration with entities) still
  gives a document.
- `LayoutSubsystem_FigureWide_Drawing_PlacedAtTheAskedSize` and
  `LayoutSubsystem_FigureWide_VeryWideAndVeryTallDrawings_FitThePage` (`PrintMark-Layout-WideFigures`, in
  `Layout/FigureWideLayoutTests.cs`): the SVG of the issue (12000 by 600 units, with a marker and a label filter) with
  no width, with a width of 600 pixels, and with the full width is three drawings placed at the width of the page, 450
  points, and the width of the page with the proportions of 20 to 1 and no diagnostic; a 46446 by 3870 and a 3870 by
  46446 drawing are drawings placed within the page (the wide one at the width of the page, the tall one at most as high
  as the content) with their proportions and no diagnostic.
- `LayoutSubsystem_FigureWide_Pixels_DpiAndMaxPixelWidthApply` and
  `LayoutSubsystem_FigureWide_Pixels_NeverDroppedForTheNaturalSize` (`PrintMark-Layout-WideFigures`, in the same file):
  the same picture with a pattern, so that it is pixels, placed 3 inches wide is 900 pixels across at 300 dots per
  inch, 450 at 150, and 500 when the maximum pixel width is 500, in which case an information diagnostic `PM0026` says
  that the resolution was lowered by `max-pixel-width` (the pixels across, the 900 that were asked for, the 300 dots per
  inch) beside the one warning `PM0038`; the 12000 by 600 picture with no width, with 600 pixels, and with the full
  width, the 46446 by 3870 picture, and the 3870 by 46446 picture are five images of 1950, 1875, 1950, 1950 pixels
  across and a tall one within 8192 pixels, five `PM0038` warnings with five lines, and no `PM0025` or `PM0024`.
- `LayoutSubsystem_FigureWide_ThreeFiguresInTwoFiles_AreThreeDiagnostics` (`PrintMark-Layout-DiagnosticsPerPlace`, in
  the same file): three figures of two Markdown files that are pixels for the same reason (the same message) are three
  `PM0038` diagnostics with the files and lines `a.md` 1, `a.md` 5, and `b.md` 1, and three images.
- `LayoutSubsystem_FigureWide_ExtremeShapes_PixelsWithinASurfaceAndNeverDropped` (`PrintMark-Layout-ExtremeFigures`, in
  the same file): a picture one unit across and 10000 high and one 10000 across and one high, each with a pattern fill
  that the translator refuses (a blur filter drew only its element as pixels once the translator drew filters on
  elements), are two images of one to 8192 pixels on each side, with two `PM0038` warnings at lines 1 and 3 and no
  `PM0025` or `PM0024`.
- `LayoutSubsystem_FigureFile_PictureNamingAFileOutsideTheScope_FileIsReadOnlyWhereTheScopeAllows`
  (`PrintMark-Layout-PictureFileAccess`, in `Layout/FigureLayoutTests.cs`): with the image library of a scope that
  confines file access and of a trusted scope, an SVG picture that links to a real, readable PNG outside the folder of
  the scope is placed (one image) and, under the confined scope, has no pixel of the color of the PNG, while under the
  trusted scope it has the file; a Vega-Lite chart whose data file is a real,
  readable file outside the folder is not placed and is reported as `PM0026` (with none of the unique text of the data
  file) under the confined scope, and is placed as a drawing with the unique text of the data file under the trusted
  scope: the resolver of the compile is the whole policy.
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
- `LayoutSubsystem_TableRowSplit_ThreeTallRows_EveryRowHasOneCellPerColumnInOrder`,
  `LayoutSubsystem_TableRowSplit_LongCellInMiddleColumn_EveryRowHasOneCellPerColumnInOrder`,
  `LayoutSubsystem_TableRowSplit_RowTallerThanPage_StaysOneRowOfThreeCells`,
  `LayoutSubsystem_TableRowSplit_TwoSplitRows_AllRowsHaveThreeCells`, and
  `LayoutSubsystem_TableRowSplit_LowerAlignedShortCells_AreBeforeTheLongCell` (`PrintMark-Layout-TableRowStructure`):
  generated tables (the text is made of numbered tokens, not taken from any real document) of three rows that are each
  taller than half a page, so that no break between rows is allowed and a row is cut by a page break; a table with the
  long text in the middle column; one row taller than two pages with every cell continuing; seven rows with two rows
  cut; and a table with a short cell after the long one, each with the cells aligned to the top, the middle, and the
  bottom, a repeated header, stripes, padding `[3, 4.5]`, and a width of 99 percent. In the PDF file read back every row
  (the header row included) has exactly three cells in the order of the columns, each cell holds all the text of its
  source cell, and the accessibility checker has no finding. The scenarios failed before the cells were parked and
  anchored.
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
- `LayoutSubsystem_LetterSpacing_ListMarkersContentsCaptionsAndTextLayers_CarryTheSpacing`
  (`PrintMark-Layout-LetterSpacing`): with a body spacing of 0.5 and a furniture spacing of 0.25, every run of a page of
  contents, the list markers, the caption of a table, and the lines of a text layer is as wide as its characters and
  the spacing say, the markers, the entries, and the caption carry 0.5, the layer carries 0.25, and nothing is reported.
- `LayoutSubsystem_LetterSpacing_BreaksJustifiesAndAlignsByTheSpacedWidth` (`PrintMark-Layout-LetterSpacingBreaking`):
  the same paragraph needs more lines with a spacing of 0.8 points than without, no line leaves the content area, every
  line of a justified paragraph but the last fills 468 points, right aligned lines end at the right edge and centered
  lines are centered, and a footer text of 60 characters that fits without spacing is shortened to its cell with a
  spacing of 3 points and ends inside the content area.
- `LayoutSubsystem_LetterSpacing_CodeBlocksAreNeverSpacedAndCodeSpansFollowTheirLine`
  (`PrintMark-Layout-LetterSpacingCode`): with a body spacing of 0.5 and a heading spacing of 1 point, every run of the
  code block has no spacing and is as wide as its characters, and the code span of the heading is set in the code face
  at 1 point and the code span of a paragraph at 0.5 points, each as wide as its characters and the spacing say.
- `LayoutSubsystem_NumberGap_HangsHeadingsAndContents` (`PrintMark-Layout-NumberGap` and `-NumberGapContents`): with the
  gaps 30 and 44 points for the headings and 34 and 50 for the contents, the number of each heading is a line of its own
  at the left margin in the element of the heading and its title starts 30 or 44 points from the margin, the entries of
  the contents start their titles at 34 and 14 plus 50 points, and the outline entries and destinations equal those of
  the document without gaps.
- `LayoutSubsystem_NumberGap_LongHeadings_HangEveryLineAtTheTitleColumnOfItsLevel` (`PrintMark-Layout-NumberGap`): a
  level 1 and a level 2 heading whose titles take several lines have their numbers at the left margin and every line of
  each title at 30 and 44 points from it, inside the content area.
- `LayoutSubsystem_NumberGap_LongContentsEntries_HangEveryLineAtTheTitleColumnOfItsLevel`
  (`PrintMark-Layout-NumberGapContents`): the entries of a table of contents for two long titles take several lines, the
  first line of each title and every wrapped line start at 34 points (level 1) and at 14 plus 50 points (level 2) from
  the margin, and every line stays inside the content area.
- `LayoutSubsystem_InlineCodeAndLists_SizeColorAndLinePitch` (`PrintMark-Layout-InlineCodeAndListTypography` and
  `-ListLineHeight`): with an inline code size of 8 points and a color, the code spans of a heading and a paragraph are
  8 points and green and nothing else is 8 points; the lines of a wrapped list item are 1.8 times the size apart,
  against 1.45 without the key.
- `LayoutSubsystem_InlineCode_WithoutSize_ScalesWithTheSurroundingText`
  (`PrintMark-Layout-InlineCodeAndListTypography`): with a scale of 0.8 and no size, a code span in a 30-point heading
  is 24 points, in a paragraph and a list item 8.8 points, the text around them keeps its size, and the code has the
  color of the text around it and no panel.
- `LayoutSubsystem_InlineCodeBackground_IsDrawnBehindCodeSpansAndFallsBackToTheSurroundingPanel`
  (`PrintMark-Layout-InlineCodeBackground`): with an inline code background, the code spans of a heading, a paragraph
  (also inside a span with a panel), a list item, and a table cell have that panel and nothing else does, the lines of a
  code block have none, and without the key a code span has no panel, or the panel of the span around it.
- `LayoutSubsystem_ListLineHeight_EmptyItemRowAndDefault_FollowTheListStyle` (`PrintMark-Layout-ListLineHeight`): an
  empty list item takes a row of its own, 1.8 times the size of the text high with a list style of 1.8 and as high as
  the line of the body without one, with its marker in that row, and the next item follows below it.
- `LayoutSubsystem_ContentGap_MovesTheBodyAwayFromTheRule` (`PrintMark-Layout-ContentGap`): a header and footer rule
  with a content gap of 0 and of 15 points leave the rules where they were, put the first body line 3 points nearer and
  12 points farther from the header rule than the default, and stop every body line above the footer rule by at least
  the gap.
- `LayoutSubsystem_TemplateStyles_ReachHeaderFooterCellsAndTheSpaceTheyReserve` (`PrintMark-Layout-TemplateStyles`): a
  page template with its own cell style (50 points, 2 points of spacing) and its own color for a class gives header and
  footer cells of that size, spacing, and color, the same template without its own styles gives the style and color of
  the theme, the first body line of the template with its own styles lies lower, and nothing is reported.
- `LayoutSubsystem_TextFidelity_DefaultsRestated_LaysOutAsBefore` (`PrintMark-Layout-TextFidelityDefaults`): a theme
  that writes a letter spacing of 0, the scale and family of inline code, the line height of the body for the lists, a
  content gap of 3 points, and a character style that nothing names lays out every item of every page (the text, the
  fills, the rules, and the links, each with its box) as the theme that writes none, and a theme with a letter spacing
  does not.
- `LayoutSubsystem_TextFidelity_NumberGapAtItsLeast_PlacesTitlesAndContentsWhereTheyWere`
  (`PrintMark-Layout-TextFidelityNumberGapDefaults` and `-NumberGapContents`): a heading number gap of 0 puts the title
  of each heading where the rest of its line stood without the gap (after the number and a space), gives the same
  outline, and lays out the page of contents with the same items as without the key, and a contents number gap of 0
  starts the title of an entry one space after the widest number, which is 0.6 em less one space nearer than the title
  of the contents without the key.
- `LayoutSubsystem_NumberGapContents_WidestNumberOfSeveralDigits_SetsTheColumnOfTheTitles`
  (`PrintMark-Layout-NumberGapContents`): a contents of one chapter and ten sections (numbers 1.1 to 1.10, so that the
  numbers of the level have one and two digits after the dot) with the gaps 20 and 1 puts the number of each entry at
  the indent of its level and every title of level 2 at the end of the widest number (1.10) and one space of the entry
  font, whatever the width of its own number, while the gap of 20 for level 1 is kept, and a gap of 60 for level 2 is
  kept as it is.
- `LayoutSubsystem_TextFidelity_ContentsNumberGapAtItsOwnColumn_LaysOutAsBefore`
  (`PrintMark-Layout-TextFidelityContentsNumberGapDefaults`): a contents number gap that states, for each of the two
  levels, the width of its number and 0.6 em of the font (read from the runs of the contents without the key) puts every
  run of the contents and the body at the same place and width as without the key, and a gap of level 1 that is one
  point wider moves the titles.
- `LayoutSubsystem_TextFidelity_ContentsDefaultsRestated_LaysOutAsBefore`
  (`PrintMark-Layout-TextFidelityContentsDefaults`): a theme that writes the leader `.`, the indent 14, the page gap 6,
  and the connector none for the contents lays out the contents and the body with the same items and the same runs
  (text, place, and width) as a theme that writes none, and an indent of 20 does not.
- `LayoutSubsystem_TextFidelity_SignatoryDefaultsRestated_LaysOutAsBefore`
  (`PrintMark-Layout-TextFidelitySignatoryDefaults`): a theme that writes the table layout, the default rows, the body
  row style, a signer gap of 14, a rule line of 160 points with a drop of 1.5, and an empty text with an inset of 0 lays
  out a signatories part (with an empty group) with the same items as a theme that writes none, so does the same
  restatement in the stacked layout, and a signer gap of 20 does not.
- `LayoutSubsystem_SmallCaps_HeadingsParagraphsTablesCaptionsSpansAndContents_DrawCapitalsAtTheSmallSize`
  (`PrintMark-Layout-SmallCaps`): with small capitals for `h1` (75%), the body (80%), the table, the caption (50%), and
  `toc-2`, and a span that resets the variant, the heading is the runs "P", "EAR", " G", and "ROVE" at the size of the
  heading and 75% of it, the paragraph the runs "H", "ARBOR", " ", "ROWS", ", fine ", "PEARS", and "." at the full size
  and 80% of it (the span as written), the caption and the cells of the table (header and body) take their sizes, the
  entry of the contents is "B", "ETA", " R", and "OW" at the two sizes followed by a leader and a page label at the full
  size and ends at the right edge, every run is as wide as its text at its size, and nothing is reported.
- `LayoutSubsystem_SmallCaps_LongParagraph_WrapsByTheDrawnWidthAndKeepsWordsWhole` (`PrintMark-Layout-SmallCaps`): a
  paragraph of 120 words in small capitals at 90% reads as the words in capitals over more than five lines, every line
  is inside the content area and as wide as its runs, every run has one of the two sizes, and the text takes no more
  lines than the capitals at the full size.
- `LayoutSubsystem_SmallCaps_HeaderFooterCellsAndTextLayers_DrawCapitalsAtTheSmallSize` (`PrintMark-Layout-SmallCaps`):
  with small capitals for the furniture style and a layer style at 60%, the header cell "Harbor Row" is the runs "H",
  "ARBOR", " R", and "OW" at 10 and 8 points, the right cell "P", ". 1" ends at the right edge, the footer cell is
  centered, and the text layer wraps its words inside its box of 150 points with every line as wide as its runs and
  every run at 10 or 6 points.
- `LayoutSubsystem_KeepSpaceAtTop_PagesThatABlockBegins_KeepTheSpaceBeforeIt` (`PrintMark-Layout-KeepSpaceAtTop`): with
  a heading space of 36 points that is kept, the two headings that start a page by their style, and the two headings of
  parts that start a new page, are 36 points below the top of the content area (at the top without the key), and with a
  body space of 12 that is kept every page of a flow of 120 paragraphs begins 12 points below the top, with the same
  text on at least as many pages and nothing reported.
- `LayoutSubsystem_TocConnectorLineAndLeaderSpacing_DrawHairlinesAndSetTheLeaderSolid`
  (`PrintMark-Layout-TocConnectorLine` and `-TocLeaderSpacing`): with a green connector line of 0.75 points and 8 points
  for level 2 and a solid leader, the contents have a stem and a tick for each of the two entries and none for the top
  level, each stem starts at the bottom of the row above and ends at the bottom of its tick (at the bottom of its row
  when another entry of its level follows), the ticks are 8 points long and 0.26 em above the baseline, both start at
  the indent of the entry, the number stands 8 points after the indent, and the leader of each entry is dots one advance
  apart that end 6 points before the page label at the same place on every entry.
- `LayoutSubsystem_TocLeaderSpacing_PositiveSpacingCustomGlyphAndClamp_SetThePitchAndTheCommonEnd`
  (`PrintMark-Layout-TocLeaderSpacing`): with the glyph `-` (not the dot) and a spacing of 5 points the leader of each
  of three entries is a run of hyphens that is 5 points per character wide, whose letter spacing makes up the difference
  to the advance of the hyphen, with a spacing of 0.5 points (below the advance) the same entries have hyphens one
  advance apart and no letter spacing, so that they never overlap, the leader of every entry in both cases ends one page
  gap (6 points) before the widest page label at the same x, the label ends at the right edge, and the wider spacing
  leaves fewer hyphens on the same line.
- `LayoutSubsystem_TocConnectorLine_NestedEntriesAcrossPages_BridgeTheStemAndLeaveNoOrphan`
  (`PrintMark-Layout-TocConnectorLine`): a contents of one chapter, 60 sections of level 2, and 12 subsections of level
  3 (after every fifth section), with a green connector of 0.5 points and 8 points on levels 2 and 3, over at least two
  pages: every entry has a tick (72), the stems of level 2 on each page form one line without a gap between two stems
  (also over the rows of the subsections) from the first row to the last row of the page, the row of a subsection
  between two sections is crossed by exactly one stem of level 2 from its top to its bottom and has its own stem of
  level 3 ending at its tick, the stem runs to the bottom of the last row of the first page, the next page begins with a
  stem at the top of its first row (not above it), and the stem of level 2 of the last page ends at the tick of the last
  section and does not run through the row of the subsection after it.
- `LayoutSubsystem_KeepSpaceAtTop_AlignmentAndTightPage_CountTheKeptSpaceOnTheFirstRowOnly`
  (`PrintMark-Layout-KeepSpaceAtTop`): with a heading space of 36 points that is kept and a short page, a page whose
  content is centered puts the first row 18 points (half of the space) lower than without the key, a page whose content
  is at the bottom has the first row and the last row where they are without the key, in both the distances between the
  rows are those of the page without the key, and with a flow of one-line rows of 12 points that fills the first page,
  the kept space takes the room of three rows from it (the first page has three rows fewer), the first row stands 36
  points below the top and the second page begins at the top, because the paragraphs have no kept space, with the same
  text.
- `LayoutSubsystem_FidelityPolish_DefaultsRestated_LaysOutAsBefore` (`PrintMark-Layout-FidelityPolishDefaults`): a theme
  that writes the leader as a map with its glyph, the glyph connector with its style, the variant normal at 80% and no
  kept space for the text styles, and a row gap of 0 lays out a contents, a body with a table, and stacked signers with
  the same items as a theme that writes none, and a row gap of 5 or small capitals with kept space does not (the
  differing layouts of this one document show that the comparison is not vacuous; the effect of each setting is proven
  by the tests of the requirement of that setting).
- `LayoutSubsystem_CharacterStyles_MixInCellsLayersAndText` (`PrintMark-Layout-CharacterStyles` and
  `-CharacterStylesFurniture`): with three classes, a document with a span in a heading, a paragraph (also in strong
  text), and a table cell, a header with a label and a tinted page number, a footer with capitals, and a text layer with
  a tinted word is laid out with the runs of each line in the styles of their classes (the paragraph in six runs under
  one structure element with the panel on the tinted one, the heading in capitals, the footer spaced by a tenth of its
  size), the outline entry is plain text, and a class that is not defined is reported once (`PM0036`) with the source of
  the Markdown file, the only warning.
- `LayoutSubsystem_CharacterStyles_NestedStylesAndLiteralSyntax_InnermostWinsAndNonSpansStayText`
  (`PrintMark-Layout-CharacterStyles`): a span in strong text is bold and in its own color, a span in a link has the
  color of the span, a link in a span has the color of links at the size of the span, and a paragraph with a bracket
  without braces, braces without a bracket, a class written without its dot, and an escaped marker has the words as
  written and no report.
- `LayoutSubsystem_CharacterStyles_SignatoryTitleHeadingAndEmptyText_CarryTheirStyles`
  (`PrintMark-Layout-CharacterStylesSignatories`): the title of a signatories part is in capitals for its span, the
  group heading is bold, the empty text has the color and slant of its span with the field of the document filled in (a
  value that looks like a span stays text), and the rows of a stacked block take the weight of their span.
- `LayoutSubsystem_CharacterStyles_UnknownClass_IsReportedOncePerClassWithSourceAndLine`
  (`PrintMark-Layout-CharacterStylesUnknownClass`): with a theme that has lost its classes, a class used twice in
  Markdown is reported once as `PM0036` (a warning) with the file and the line of its first use, a class in a header
  cell is reported once without a place, and the words are drawn as the text around them.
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
listed with `Layout/LayoutSubsystemTests.cs` and its parts in the SysML model of the subsystem.

- `LayoutSubsystem_SignatoryPart_ManySigners_RollOverWithRepeatedHeading` (`PrintMark-Layout-Signatories`): a
  signatories part with 40 signers in the table layout needs at least three pages, every signer is content exactly once,
  and every later page that holds signers carries the heading of the group again, marked "(continued)", as decoration
  (not as content).
- `LayoutSubsystem_StackedSignatories_ManySigners_KeepEachBlockOnOnePage` (`PrintMark-Layout-StackedSignatories`): a
  signatories part of sixteen signers in the stacked layout (rows of a line of 40 underscores, the name, and the role)
  needs more than one page, every name stands with its role on one page, the names and roles are content in order, the
  16 underscore lines are decoration and no content text holds an underscore or an anchor, the heading of the part is
  the first content, there is no table text and no cell anchor, and there is no diagnostic above information.
- `LayoutSubsystem_StackedSignatories_BlockTallerThanAPage_SplitsWithoutLosingRowsAndReports`
  (`PrintMark-Layout-StackedSignatoriesOverflow`): on a page whose content area (40 points) holds neither the headings
  with the first block nor a block, the names, roles, and both signature lines are all placed in order over more than
  two pages and each of the two blocks is reported once, with its signer, as a text overflow warning (`PM0022`), while
  pages with room hold both blocks whole on one page with the same content and report nothing.
- `LayoutSubsystem_StackedSignatories_RowTemplates_ExpandFieldsInOrderAndWrapLikeParagraphs`
  (`PrintMark-Layout-StackedSignatoryRows`): rows with the name, role, and company show the company of the signer for
  the signer that has one and the company of the document for the other, a long row wraps into several lines of one
  paragraph inside the content area, and each signer's rows are in a division of their own.
- `LayoutSubsystem_StackedSignatories_RowOmission_LeavesOutRowsWithoutAValueOrText`
  (`PrintMark-Layout-StackedSignatoryRowOmission`): of seven row templates (literal text, literal text with a role, a
  missing field with a role, a field with a white space value, a name and a role, a line, and two braces) the signer
  without a role keeps the literal row, the name row, the line row, and the braces, the signer with a role also keeps
  the two rows with the role, and the only report is the `MissingField` note for the missing field, which nothing
  defines, that the omitted rows do not add to.
- `LayoutSubsystem_StackedSignatories_RowFields_GroupIndexAndNumber_AreOnEverySignersRow`
  (`PrintMark-Layout-SignatoryRowFields`): with one author and thirty approvers and the row `{group} {index}/{n}` plus a
  line, every one of the 31 signing lines starts with its own group (`Author 1/1`, `Approver 1/2`, ... `Approver
  30/31`), the place restarts in each group, the number counts over the document, the group that needs a second page
  repeats the label on its rows there, nothing is reported, and a row with `{group.heading}` is reported once as a
  `MissingField` note for all signers.
- `LayoutSubsystem_SignatoriesLayerBox_BottomAnchoredWithoutMax_GrowsOnlyToTheContentTop`,
  `LayoutSubsystem_SignatoriesLayerBox_TopAnchoredWithoutHeight_StopsAtTheContentBottom`,
  `LayoutSubsystem_SignatoriesLayerBox_ExactFit_NeverDropsASigner`,
  `LayoutSubsystem_SignatoriesLayerBox_ManySigners_SpreadOverSeveralContinuationPages`, and
  `LayoutSubsystem_SignatoriesLayerBox_TableLayout_EndsAtBottomAndContinues` (`PrintMark-Layout-SignatoryLayerBounds`,
  in `Layout/SignatoriesLayerBoxTests.cs`; the border is read back as the stroked rectangle, 0.75 points inside the
  box): with 40 approvers and `bottom: 66` the box ends at y 726 and its top is between the content top (72) and one
  signer below it; with `top: 400` and the page as reference 30 approvers end the box at or above y 720; the smallest
  `max-height` (found by halving to 0.01 points) at which three signers stay on the cover is the height of the box, a
  fraction less continues one signer on a second page, for the stacked layout and the table; 60 approvers in 200 points
  fill at least two continuation pages; 14 approvers in a table of 250 points end at y 726 and continue; in every case
  each name is there once and in order.
- `LayoutSubsystem_SignatoriesLayerBox_DateLayer_FollowsTheTopOfTheBox`,
  `LayoutSubsystem_SignatoriesLayerBox_DateLayer_KeepsItsDistanceWhileTheBoxGrows`,
  `LayoutSubsystem_SignatoriesLayerBox_ChainOfLayers_FollowsEveryEdge`, and
  `LayoutSubsystem_SignatoriesLayerBox_BelowALateFieldText_SettlesWithoutDroppingASigner`
  (`PrintMark-Layout-LayerRelativeEdges`): a text layer with `bottom: {above: approvals, gap: 6pt}` stands within 10
  points above the box for 0, 1, 5, and 13 signers (the same distance for 1, 3, and 6 signers while the top of the box
  rises), a note above the Date line above the box follows both edges, and an approvals box placed below a note whose
  text is the page count (`Pages {pages}`, which includes the continuation pages) settles with every signer once and the
  right count printed.
- `PrintMark-Layout-SignatoryLayerNoLoss` has no test of its own: it is proved by the tests of its children,
  `PrintMark-PageLayerPainter-SignatoriesNoRoom` (a box with no room for a signer is a `PM0032` error in every mode, a
  box lower than one signer continues every signer) and `PrintMark-PageLayerPainter-ContinuationEdges` (a layer placed
  against a layer that a continuation page leaves out is placed as if the edge was not written, with no report).
- `PrintMark-Layout-SignatoryGroupHeadings` has no test of its own: it is proved by the tests of its child, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-SignatoryGroupHeadings`: no heading row, repeated heading, or continued
  marker for a hidden heading in either layout, the choice of a group over the theme, the empty text, the space around
  the first row, and every signer once after any cut).
- `PrintMark-Layout-SignatoryRowWidths` has no test of its own: it is proved by the tests of its children, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-SignatoryRowWidths`: the lines at the same x in every row, wrapping
  inside the width and never cutting, the gap, the units, every kind of field, the last text, the anchors and signature
  fields, and rows without widths as before; `PrintMark-BlockLayouter-SignatoryBadRowWidth`: `PM0016` for a malformed
  width and no `PM0015` for a field with a width).
- `PrintMark-Layout-SignatoryRowLineBreaks` has no test of its own: it is proved by the tests of its child, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-SignatoryRowLineBreaks`: the break of the last text of a row with a
  gap, a width, or a line at the line feeds of a value, the next line at the x of the first, a line feed that is not
  honored as a space, a value that is also too long, several breaks with an empty line, a line ending of Windows, a
  break in an earlier text of the row, and the fixed-width field and a value without a break as before).
- `PrintMark-Layout-SignatoryRowAlign` has no test of its own: it is proved by the tests of its children, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-SignatoryRowAlign`: right, center, and left inside the width, line by
  line for wrapped text, the lines not moved, a group and a default; `PrintMark-BlockLayouter-SignatoryBadRowAlign`:
  `PM0016` for a word that is not one of the three, once for each, and the malformed widths that an alignment on a gap
  or without a width is).
- `PrintMark-Layout-PartTitleStyles` has no test of its own: it is proved by the tests of its children, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-PartTitleStyles`: the style of each title and its fallbacks, row for
  row as an ordinary level-1 heading; `PrintMark-BlockLayouter-PartTitleStructure`: the level, the outline depth, the
  marker, and the entry of the contents unchanged).
- `PrintMark-Layout-TableAlignment` has no test of its own: it is proved by the tests of its children, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-TableAlignment`: the cells of a Markdown table by the marker, `align`,
  and `header-align`; `PrintMark-BlockLayouter-TableAlignmentGenerated`: the revision history and the signer table).
- `PrintMark-Layout-HeadingNumberSuffix` has no test of its own: it is proved by the tests of its child, the
  `BlockLayouter` unit (`PrintMark-BlockLayouter-HeadingNumberSuffix`: the suffix after the number of its level in the
  heading, the number column, the navigation mark, and the appendix numbers, the bare number of a reference, and the
  unchanged layout without the key).
- `PrintMark-Layout-SignatoryContinuationTitle` has no test of its own: it is proved by the tests of its children, the
  `Paginator` unit (`PrintMark-Paginator-SignatoryContinuationTitle`: the title on every continuation page, with the
  headings shown, not repeated, or hidden, the override and the marker, nothing placed on the first page, the title as
  decoration that takes its room) and the `BlockLayouter` unit (`PrintMark-BlockLayouter-SignatoryRepeatTitle`: the
  artifact rows of the title and the page height of the oversized-block report).
- `LayoutSubsystem_SignatoryContinuation_BoxedLayer_RowsStandInTheBoxOnEveryPage`
  (`PrintMark-Layout-SignatoryContinuationBox`): a cover whose layer is 40 points in from the left of the content frame,
  padded by 12 points, bordered, with the title above the box and thirty signers has every signer once and in order at
  124 points (72 + 40 + 12) on every page, a border at 112 points on the cover and on each continuation page and none
  on the body page, the title at 112 points above the border on each continuation page, and nothing reported.
  `PrintMark-Layout-SignatoryContinuationBox` is also proved by its children, the `Paginator` unit
  (`PrintMark-Paginator-SignatoryContinuationBox`, `PrintMark-Paginator-SignatoryContinuationBorder`,
  `PrintMark-Paginator-SignatoryContinuationTitlePosition`, and `PrintMark-Paginator-SignatoryContinuationTitleGap`) and
  the `PageLayerPainter` unit (`PrintMark-PageLayerPainter-ContinuationBox`).
- `LayoutSubsystem_StackedSignatories_EmptyRows_LineUpAnEmptyGroupWithTheSignersAndTheTableIgnoresThem`
  (`PrintMark-Layout-SignatoryEmptyRows`): with the signer row `{group:99pt:right}{gap:20pt}{signature-line:160pt}` and
  the empty row `{group:99pt:right}{gap:20pt}{empty}`, "Approver:" of a group without signers ends at 171 points
  (72 + 99) on the same line as "N/A: none", which starts where the one signing line starts; without the key the text
  stands at 72 points with no label; only the signer has a rule and an anchor; the table layout of the same theme is the
  same page with and without the key; and nothing is reported. `PrintMark-Layout-SignatoryEmptyRows` is also proved by
  its children, the `BlockLayouter` unit (`PrintMark-BlockLayouter-SignatoryEmptyRows`) and the `Paginator` unit
  (`PrintMark-Paginator-SignatoryContinuationEmptyRows`).
- `LayoutSubsystem_StackedSignatories_Lines_AreDrawnAtTheirLengthAndShortenedToFit`
  (`PrintMark-Layout-StackedSignatoryLines`): a signature line of 20 characters and a date line of 50 points are rules
  of 20 underscore widths and of 50 points below the text of their row, as underscores they are decoration and not
  content, lines of 400 and 200 points in a block that is too narrow are shortened by one factor to end inside the
  content area with no report, and a row too wide without its line is reported once as a warning.
- `LayoutSubsystem_StackedSignatories_AnchorsAndSignatureFields_SitOnTheFirstLinesAndStayOutOfTheStructure`
  (`PrintMark-Layout-StackedSignatoryAnchors`): two signers with a row of three lines have the anchors `\s1\`, `\d1\`,
  `\s2\`, and `\d2\` as decoration, no content text holds an anchor, one signature field for each signer (`Signature1`
  and `Signature2`, 100 by 30 points) stands with its bottom on the first signature line only when fields are asked for,
  and no anchor is written when the theme switches them off.
- `LayoutSubsystem_StackedSignatories_RowStyleAndSpans_StyleAndAlignTheRows`
  (`PrintMark-Layout-StackedSignatoryRowStyle`): with a centered, bold 14-point row style the rows are centered in the
  content area at that size, the piece of a row in a span is italic, and a value that looks like a span is text in the
  style of the row.
- `LayoutSubsystem_StackedSignatories_Layer_StacksInItsBoxAndContinuesWholeBlocksOnTheNextPage`
  (`PrintMark-Layout-StackedSignatoryLayer`): a layer on the cover page stacks three signers (heading, name, and role of
  each) while the part on the next page is the table, a box that is tall enough for the names and
  roles of two signers but not for the line of the second draws the heading and the first signer only, and the page
  after it carries "Signers (continued)" with the other two signers whole, with no report.
- `LayoutSubsystem_StackedSignatories_TableLayout_StaysATableWhateverTheStackedKeysSay`
  (`PrintMark-Layout-StackedSignatoryTableFallback`): a theme that states a signer gap, rows, and an underscore line but
  not the stacked layout gives the column header, the cell texts, and the cell anchors of the table, with the same items
  as the theme without those keys.
- `PageLayerPainter_SignatoriesLayer_SignerTallerThanAPage_IsPlacedAndReportedAndFailsStrict`
  (`PrintMark-Lib-SignatoryRollover`, `PrintMark-Compiler-StrictModeOverflow`): in
  `Layout/SignatoriesLayerTests.cs`: a signer whose company text is several pages tall is still placed on the pages that
  follow the cover and is reported once, with its name, as the text overflow warning that leaves the result successful,
  and the same input in a strict project has the error and a result that is not successful.
- `PageLayerPainter_SignatoriesLayer_CoverBox220_FiveSigners_AllAppearInOrderAcrossCoverAndContinuationPage`, and the
  other signatory rollover tests of `Layout/SignatoriesLayerTests.cs` (`PrintMark-Layout-SignatoryLayerRollover`): a
  cover with a box of 220 points and five signers shows each once and in order over the cover and a continuation page
  with the footers and labels counting 1, 2, 3; the stacked layout does the same with five signature lines and five
  anchors; the cover in its own page run keeps the labels i and ii and the body 1; 45 signers spread over three or more
  pages with the headings repeated and the structure holding each heading once; the anchor of the fifth signer is
  on the continuation page with table cells and paragraphs there; and the same input gives the same bytes and a valid
  PDF/A-3u file with no accessibility finding.
- `LayoutSubsystem_SignatoryEmptyText_Area_PlacesTheTextOnThePage` (`PrintMark-Layout-SignatoryEmptyText`): the empty
  text of a group stands at the left edge of the content area without a setting and with an inset of 0, ends 12 points
  from the right edge when aligned right with that inset, is centered in the page, starts 30 points in with a left
  inset, and starts well to the right of the left edge when it is bounded by two columns.
- `LayoutSubsystem_SignatoryEmptyText_Columns_ReportedOnceWhenNotDrawnAndIgnoredInTheStackedLayout`
  (`PrintMark-Layout-SignatoryEmptyTextColumns`): with two empty groups, a pair of columns that are drawn in order moves
  the text of both between them and gives no report, a pair with a column that is not drawn and a pair in the wrong
  order each give exactly one warning (`PM0032`, without a source or line) with the text at the left edge, and the
  stacked layout ignores the pair with no report and the text at the left edge.
- `LayoutSubsystem_StackedSignatories_RowGap_SpacesTheRowsOfASignerAndTheTableIgnoresIt`
  (`PrintMark-Layout-StackedRowGap`): of two signers (the first without a company, the second with a role only) a row
  gap of 14 puts the role of the first signer 14 points lower than without the key and moves everything below it by the
  same 14 points, the second signer starts with its role at the signer gap and not the row gap, a gap of 0 gives the
  items of a theme without the key, the table layout gives the same items with and without a gap, and nothing is
  reported.
- `LayoutSubsystem_StackedSignatories_SmallCaps_SplitTheRowsWithLinesAndThoseWithout` (`PrintMark-Layout-SmallCaps`):
  with a row style of small capitals at 70%, the row "Task" with a signature line of 100 points is the runs "T" and
  "ASK" at the full size and 70% of it, the line starts after the text and is 100 points long, the row with the name
  is the runs "A", "NN", " B", and "ELL" at the same two sizes, each run is as wide as its text at its size, and
  nothing is reported.

#### Definition Lists, Task Lists, and Scripts

These scenarios are in `Layout/LayoutSubsystemTests.Markdown.cs` and run documents through the paginator.

- `LayoutSubsystem_DefinitionList_LongList_ContinuesOverPagesAndKeepsEachTermWithItsDefinition`
  (`PrintMark-Layout-DefinitionLists`): sixty entries with long definitions run over several pages with every term
  before its definition in the order of the source, no page ends with a term, and every line is inside the content area.
- `LayoutSubsystem_Scripts_LineHeightAndWordsAreUnchangedAndRunsCarryTheShift` and
  `LayoutSubsystem_TaskList_Boxes_StandInPlaceOfBulletsAndTextStaysAlignedAcrossPages`
  (`PrintMark-Layout-ScriptsAndTaskLists`): a paragraph with a superscript and a subscript has the words, the line
  height, and the baseline of the same paragraph without them, exactly the scripts carry a rise and a smaller size; a
  task list of eighty items runs over pages with one box for each item (half of them done), no bullet, and the text of
  all items at one left edge, right of the boxes.

#### Footnotes

- `LayoutSubsystem_Footnotes_NotesStandAtTheBottomOfThePageOfTheirReferenceAndLongNotesContinue`
  (`PrintMark-Layout-Footnotes`, in `Layout/LayoutSubsystemTests.Markdown.cs`): forty paragraphs with a note each, the
  notes of different lengths and one of 900 words, give more pages than the same text without notes, every word of every
  note once and in the order of the references, the notes below the text of their page, and nothing below the bottom
  margin. The scenarios `Paginator_Footnotes_GeneratedDocuments_PlaceEveryNoteOnceAndInOrder` (24 generated documents of
  paragraphs, lists, tables, and admonitions with notes of four lengths: every word and label once and in order, no
  overlap with the text or the footer, the note on the page of its reference unless the reference is the first line of
  its page, and the same layout when repeated) is cited too.

#### Break tokens

- `LayoutSubsystem_LongTokens_TraceMatrixFitsWithBrokenNamesAndRoomyTablesAreUnchanged` (`PrintMark-Layout-BreakTokens`,
  in `Layout/LayoutSubsystemTests.Tokens.cs`): a trace matrix with two 75-character test names is laid out with no
  `PM0027`, no run past the right margin, two names that start a fragment and whose fragments all hold the whole name; a
  table that has room has no fragment; and paginating the matrix twice gives the same lines and bounds.
- `LayoutSubsystem_ShortIds_StayWholeInATableWithANarrowIdColumn` (`PrintMark-Layout-BreakTokens`, in the same file):
  the table of issue 59 (an ID column that the delimiter row makes far narrower than its IDs) with a 75-character test
  name in one row and a paragraph with two IDs is laid out with no diagnostic, no run past the right margin, each ID as
  one run (`REQ-001` in the table and in the paragraph, `REQ-002`) and none as `REQ-`, its digits, or a piece of
  `SYS-1042`, the long name as fragments of the whole name, and the same runs and bounds when paginated twice.
- `LayoutSubsystem_BreakLadder_WordDescendsAloneAndOtherColumnsStayWhole` (`PrintMark-Layout-BreakTokens`, in the same
  file): a table with `REQ-001`, `REQ-002`, a hash of 200 characters, and short text is laid out with one `PM0027`, no
  run past the right margin, both IDs whole without a fragment, the hash in fragments that join to it, and the same text
  and bounds when paginated twice.
- `LayoutSubsystem_BreakLadder_FloorScalesTheTableTextAndRoomyTablesKeepTheirSize` (`PrintMark-Layout-BreakTokens`, in
  the same file): forty columns of ten capitals are laid out through the paginator with one `PM0027` whose message holds
  "one character per line in every column; text is scaled", no run past the right margin, runs smaller than those of a
  table that has room, all 400 capitals present, and no report for the table that has room.
- `LayoutSubsystem_BreakHints_ParagraphTableCellAndInlineCode_BreakAtHintsAndKeepTheTokenWhole`
  (`PrintMark-Layout-BreakHints`, in the same file): a paragraph with `<wbr>`, a table cell with `&shy;`, and inline
  code with a zero-width space, each with a token wider than a line, are laid out through the paginator with no report,
  no run past the margin, no hint character in a run, three tokens broken with the whole token as the fragment of each
  piece (three first pieces and three last pieces), hyphens only at the end of runs that break at a soft hyphen, a short
  token with hints that fits a line as plain text, and the same layout when paginated twice.
- `LayoutSubsystem_BreakHints_Heading_BreaksAtTheHintsAndTheOutlineHasNone` (`PrintMark-Layout-BreakHints`, in the same
  file): a level 1 heading of eight pieces with soft hyphens is broken over several lines, every run a fragment of the
  whole word (one first, one last), each line but the last ends with a whole piece and a drawn hyphen, no run holds a
  hint character, no run is past the margin, and the outline entry is the plain word.
- `LayoutSubsystem_ShortTokensWithSeparators_StayWholeInATableWithNarrowColumns` (`PrintMark-Layout-BreakTokens`, in the
  same file): a table whose delimiter row makes five columns far narrower than their short tokens (`SYS_REQ-001`,
  `pump.driver`, `src/main`, `key:value`, `camelCaseId`) and a paragraph with two of them are laid out with no
  diagnostic, no run past the right margin, each token as one run without a fragment, and the same runs and bounds when
  paginated twice.

#### Appendices

- `LayoutSubsystem_Appendices_PartsAndHeadingClass_AreLetteredInTheContentsAndOutline` (`PrintMark-Layout-Appendices`,
  in `Layout/LayoutSubsystemTests.Appendices.cs`): a body part, a contents part, an appendix part, and a part whose
  heading has the class give the outline "1 Purpose", "1.1 Scope", "Appendix A Tools", "A.1 Compiler", "Appendix B
  Limits", "B.1 Channel", the contents page lists the appendices with the same labels, there is no report, and
  paginating twice gives the same outline, lines, and bounds.

#### Cross-references

- `LayoutSubsystem_CrossReferences_AcrossPartsAndForward_UseThePrintedNumbersAndPages`
  (`PrintMark-Layout-CrossReferences`, in `Layout/LayoutSubsystemTests.CrossReferences.cs`): a body part that refers to
  a table further down and to a section of the appendix part that follows, and an appendix that refers back, give "Table
  1", "Appendix A", "Appendix A on page ..." and "Section 1", an unknown figure is "Figure ??" and one `PM0039` warning,
  there is no `PM0040`, `PM0041`, or `PM0029`, and paginating twice gives the same lines and bounds.
