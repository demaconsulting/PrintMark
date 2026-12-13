## Rendering Verification

This document describes the subsystem-level verification strategy for the Rendering subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Rendering/RenderingSubsystemTests.cs` that send documents, built
directly from the document model, through `Paginator.Paginate` with the built-in theme and then through
`PdfRenderer.Render`, so that layout and both units of the subsystem work together the way the compiler uses them. Each
test reads the resulting PDF file back with PdfKit, independently of the code under test: the text and its lines, the
logical structure (types and text of the elements and the pages they are on), the link annotations, the rectangles of
the page content, the fonts of the glyphs, the metadata, and the findings of the accessibility checker. The helper
`PdfReadback.cs` does the reading for all tests of the library. Nothing is mocked; the subsystem has no dependencies
beyond the layout types, the theme, and PdfKit, all of which are used for real.

### Test Environment

No setup beyond the standard test runner. The tests need no files, network, or installed fonts.

### Acceptance Criteria

All scenarios below pass on every target framework. A finding of the accessibility checker, text that is not tagged, an
element that is split at a page break, a heading tag that skips a level, a link without a clickable area on one of its
lines, header or footer text in the structure, a font that is not embedded as a subset, or two different files for one
document is a failure.

### Test Scenarios

- `RenderingSubsystem_Render_MixedDocument_IsTaggedAndAccessibilityClean`: a document with every kind of block over
  several pages gives the structure types document, headings, paragraphs, lists with items, markers and bodies,
  quotations, and code, and no finding.
- `RenderingSubsystem_Render_ElementsOverPageBreaks_StayOneElement`: a paragraph and a code block that are longer than a
  page are one element each, with content on several pages.
- `RenderingSubsystem_Render_SkippedHeadingLevels_AreNormalizedInTagsButNotInSize`: headings written at levels 3, 5, 3,
  1 are tagged `H1`, `H2`, `H1`, `H1` and drawn in the sizes of the written levels.
- `RenderingSubsystem_Render_WrappedLink_IsOneLinkWithAnAreaPerLine`: a link that wraps is one link element with an area
  per line, each opening the address, and the paragraph keeps its text.
- `RenderingSubsystem_Render_JustifiedParagraph_DrawsFullLines`: every line but the last of a justified paragraph ends
  at the right margin in the file, and the words are unchanged.
- `RenderingSubsystem_Render_Decorations_AreDrawnAsArtifacts`: a rule, a quotation bar, code panels, and a
  strike-through line are drawn as rectangles and are not in the structure; the checker finds no untagged content.
- `RenderingSubsystem_Render_PageDecoration_IsArtifactNotStructure`: header and footer text is on every page and not in
  the structure.
- `RenderingSubsystem_Render_Fonts_AreEmbeddedAsSubsets`: every glyph is from a subset of a Liberation face with a
  subset tag, several faces are used, and the file stays small.
- `RenderingSubsystem_Render_SameDocumentTwice_GivesIdenticalBytes`: two layouts of one document render to identical
  bytes.
- `RenderingSubsystem_Render_MetadataAndPageSize_ReachTheFile`: A4 gives the A4 media box, and title, author, and
  language are in the file.
