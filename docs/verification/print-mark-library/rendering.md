## Rendering Verification

This document describes the subsystem-level verification strategy for the Rendering subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Rendering/RenderingSubsystemTests.cs` that send documents, built
directly from the document model, through `Paginator.Paginate` with the built-in theme and then through
`PdfRenderer.Render`, so that layout and both units of the subsystem work together the way the compiler uses them. Each
test reads the resulting PDF file back with PdfKit, independently of the code under test: the text and its glyphs (font,
size, color, and starting point), the logical structure (types, nesting, text, and pages of the elements), the link
annotations, the rectangles of the page content with the marked content around them, the embedded font programs, the
metadata, and the findings of the accessibility checker, and compares them with the layout that was rendered. The helper
`PdfReadback.cs` does the reading for all tests of the library, and `RenderingTestSupport.cs` adds the readers that only
the rendering tests need. The subsystem tests that use the page templates of a theme make the theme from a small YAML
text. The structure of tables, figures, tables of contents, and signature fields is verified by the feature tests of
those features, which render real layouts and read the finished files back in the same way; they are named in the
scenarios. Nothing is mocked; the subsystem has no dependencies beyond the layout types, the theme, the project types,
and PdfKit, all of which are used for real.

### Test Environment

No setup beyond the standard test runner. The tests need no files, network, or installed fonts.

### Acceptance Criteria

All scenarios below pass on every target framework. A finding of the accessibility checker, a page of the wrong size,
text that is not tagged or that differs from the layout in text, face, size, color, or place, an element that is split
at a page break, a heading tag that skips a level, a link without a clickable area, address, or description on one of
its lines, a decoration that is not an artifact, header or footer text in the structure, a font that is not embedded as
a subset or an embedded font that no text uses, a metadata field that is missing, wrong, or invented, metadata that is
not well-formed, two different files for one document on one runtime, a page without its own size or label, a bookmark
or link that does not go to the page of its heading, a PDF/A claim that is missing or that fails the checker, an
attachment that is missing or has a wrong checksum, decoration that is in the structure, a table, figure, or table of
contents without its structure, or a kerned word that is drawn with another width than it was measured is a failure.

### Test Scenarios

- `RenderingSubsystem_Render_MixedDocument_IsTaggedAndAccessibilityClean`: a document with every kind of block over
  several pages has one page of the file per layout page and the elements document, headings, paragraphs, lists with
  items, markers and bodies, quotations, and code, nested the way the blocks are, each with the text of its block, no
  untagged text, and no finding.
- `RenderingSubsystem_Render_PageSizes_AreThoseOfTheLayout`: for Letter and A4 every page of the file has the size of
  the layout.
- `RenderingSubsystem_Render_Text_UsesFontsSizesColorsAndPositionsOfLayout`: every run of a document with several faces,
  sizes, and colors is in the file with its text, face, size, color, and starting point, and the file has no other
  text.
- `RenderingSubsystem_Render_WrappedText_ExtractsAsWrittenWithWordsApart`: a wrapped paragraph extracts as the written
  words and code lines extract without padding.
- `RenderingSubsystem_Render_ElementsOverPageBreaks_StayOneElement`: a paragraph and a code block that are longer than a
  page are one element each, with all their text and with content on exactly the pages where layout put their lines.
- `RenderingSubsystem_Render_SkippedHeadingLevels_AreNormalizedInTagsButNotInSize`: headings written at levels 3, 5, 3,
  1 are tagged `H1`, `H2`, `H1`, `H1` and drawn in the sizes of the written levels.
- `RenderingSubsystem_Render_WrappedLink_IsOneLinkWithAnAreaPerLine`: a link that wraps is one link element with an area
  per line, each at the place layout gave, opening the address, and described by the linked text of its line; the
  paragraph keeps its text.
- `RenderingSubsystem_Render_JustifiedParagraph_DrawsFullLines`: every line but the last of a justified paragraph ends
  at the right margin in the file, every word starts where layout computed it, and the words are unchanged.
- `RenderingSubsystem_Render_Decorations_AreDrawnAsArtifacts`: every rectangle of the file is an artifact of the type
  layout; the rule is drawn at the place of the layout, the quotation bar and the code panel are covered, and the
  strike-through line and the underline are as wide as their runs on the right side of the baseline; nothing of it is
  in the structure and the checker finds no untagged content.
- `RenderingSubsystem_Render_PageDecoration_IsArtifactNotStructure`: on every page the header text and the "Page n of
  m" footer are pagination artifacts with the header and footer subtype and are not in the structure.
- `RenderingSubsystem_Render_Fonts_AreEmbeddedAsSubsets`: the embedded fonts are exactly the faces that layout used,
  once each, as small TrueType subsets with a subset tag, and every drawn character has a glyph that maps back to it.
- `RenderingSubsystem_Render_PlainDocument_EmbedsOnlyTheFaceItUses`: a document of plain text embeds one font file.
- `RenderingSubsystem_Render_SameDocumentTwice_GivesIdenticalBytes`: two layouts of one document render to identical
  bytes on the same runtime, and the file without stream compression has the same text and structure.
- `RenderingSubsystem_Render_Metadata_ReachesInfoAndXmp`: title, author, subject, keywords, and language are in the
  information dictionary, the XMP packet, and the document language.
- `RenderingSubsystem_Render_CreationDate_IsWrittenOnlyWhenGiven`: a given date is in both places with its offset, and
  without one no date is in either.
- `RenderingSubsystem_Render_MetadataText_IsEscapedSoThatXmpStaysValid`: markup that would end the packet, control
  characters, and an unpaired surrogate leave the XMP well-formed, and the valid text is kept.
- `RenderingSubsystem_Render_PageRunsAndTemplates_WriteLabelsAndPageSizes`: a landscape front page and a portrait body
  page have their own sizes in the file, and the page labels read back are i and 1.
- `RenderingSubsystem_Render_Headings_WriteNestedBookmarksToTheirPages`: the headings of a document are the bookmarks
  Alpha, Beta (one level deeper), and Gamma, each with a resolved destination, the last one on the page that has Gamma.
- `RenderingSubsystem_Render_PdfAWithAttachments_PassesTheCheckers`: a file with PDF/A-3 level b and one attachment
  carries the PDF/A claim, passes the PDF/A and accessibility checks, and embeds the attachment under its name.
- `RenderingSubsystem_Render_PageLayers_AreArtifactsOutsideTheStructure`: the watermark glyphs are artifacts with the
  watermark subtype and are in no structure element, the color band is a layout artifact, and the checker finds nothing.
- `RenderingSubsystem_Render_KernedLayout_DrawsTheMeasuredWidths`: a kerned word occupies in the file the width that
  layout measured, which is less than the plain width of the word.
- `TableRendering_Structure_TableCaptionHeadBodyRowsCells`, `TableRendering_Structure_HeaderScopeColumnAndLinkInCell`,
  `TableRendering_Structure_SpanningCellHasColSpan`, and `TableRendering_Painting_RectanglesAreArtifacts` (in
  `Layout/TableRenderingTests.cs`): the structure of a table (table, head, body, rows, cells, caption), the column scope
  of its header cells, the column span of a merged cell, and the artifacts of its fills and borders.
- `FigureRendering_Structure_FigureWithAltAndCaptionSibling` and
  `FigureRendering_Structure_DecorativeImage_ArtifactNoFigure` (in `Layout/FigureRenderingTests.cs`): a figure element
  with its alternative text and a caption beside it, and a decorative picture that is an artifact.
- `NavigationSubsystem_TocRendering_Structure_IsTocItemLinkAndAccessible` (in `Navigation/TocRenderingTests.cs`): a
  table of contents is a `TOC` whose entries are `TOCI` items with links, and the file has no accessibility finding.
- `PrintMarkLibrary_SignatureFields_Enabled_AreOnTheSignatureLinesAndTagged` (in `Layout/SignatureFieldTests.cs`): one
  empty signature field per signer on its signature line, tagged as a form element of its cell.

Equivalence of the files of two runtimes is not testable in one test run; it follows from the compressor being the only
part of the file that the runtime decides.
