### PdfRenderer Verification

This document describes the unit-level verification strategy for the `PdfRenderer` unit.

#### Verification Approach

The unit is verified by unit tests in `Rendering/PdfRendererTests.cs` that build page layouts by hand (with the helpers
in `Rendering/RenderingTestSupport.cs`: runs, lines, link areas, and pages with exact positions), render them, and read
the resulting file back with PdfKit through `PdfReadback.cs`. Building the layout by hand makes each scenario about one
kind of placed item at a known position. `StructureTagger`, `FontLibrary` (for real font faces), the layout types, and
PdfKit are documented dependencies and are used for real. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A box at the wrong position, a run in the wrong face, size, or
color, a missing page, a line of content that is not tagged or an empty line of content without an element that is
accepted, a decoration that is tagged or untagged instead of an artifact, a justified word at the wrong place, a link
without area, description, or target, a field of the metadata that is missing, wrong, or invented, metadata that is not
well-formed or that loses a valid character, a file that differs between two runs on one runtime, or a finding of the
accessibility checker is a failure.

#### Test Scenarios

- `PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition`: page size, text, and for each run the left edge, baseline
  (with the vertical axis converted), font face, size, and color follow the layout.
- `PdfRenderer_Render_LineEnds_RunningTextGetsTrailingSpaceButCodeDoesNot`: the text extracted from two lines of a
  paragraph has a space between them, and the lines of code are joined as written.
- `PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp`: title, author, subject, keywords, producer, language, and dates
  are in the information dictionary and the XMP packet with the values given, and the PDF/UA identification is present.
- `PdfRenderer_Render_CreationDate_IsWrittenToTheSecondWithOffset`: the date is in both places to the whole second with
  its offset, and the modification date is the same.
- `PdfRenderer_Render_Metadata_EscapesUserTextAndKeepsValidCharacters`: markup characters stay as text in a well-formed
  packet, a control character, an unpaired surrogate, and U+FFFE are dropped, and U+FFFD and an emoji are kept.
- `PdfRenderer_Render_NoOptionalMetadata_WritesNoDatesAndNoOptionalFields`: without author, subject, keywords, and date
  nothing of them is in the file.
- `PdfRenderer_Render_InvalidArguments_Throw`: null layout and settings, and an empty or blank title or language.
- `PdfRenderer_Render_ContentWithoutStructure_ThrowsInvalidOperationException`: a content line without an element is
  refused.
- `PdfRenderer_Render_EmptyContentLineWithoutStructure_ThrowsInvalidOperationException`: a content line with no runs and
  no element is refused as well, on the first and on a later page.
- `PdfRenderer_Render_EmptyContentLineWithStructure_IsAcceptedAndDrawsNothing`: a content line with no runs but with an
  element is accepted and draws nothing.
- `PdfRenderer_Render_JustifiedLine_WidensEachSpaceByExtraSpace`: later words are shifted by one and two times the extra
  space, the first word and the text of the line are unchanged.
- `PdfRenderer_Render_FillAndRule_AreDrawnAsArtifactRectangles`: two rectangles at the layout distances from the top,
  each inside an artifact of the type layout, and no finding.
- `PdfRenderer_Render_ContiguousFills_AreDrawnAsOneRectangle`: rows of a panel that touch are one rectangle; another
  color and a row after a gap stay apart; every rectangle is an artifact.
- `PdfRenderer_Render_RunDecorations_AreDrawnAroundTheText`: a panel over the line box, an underline below and a strike
  line above the baseline, each as wide as the run and each an artifact.
- `PdfRenderer_Render_HeaderAndFooter_AreArtifactsOutsideTheStructure`: header and footer glyphs are pagination
  artifacts with the header and footer subtypes, are not in the structure, and the body text is tagged.
- `PdfRenderer_Render_Link_HasAnnotationInsideLinkElement`: one annotation with the escaped address, the description,
  and the area of the linked text; a link element inside the paragraph that holds the annotation; the paragraph text is
  whole.
- `PdfRenderer_Render_WrappedLink_IsOneElementWithAnAreaPerLine`: two areas with the address, each described by the text
  of its line, one link element that holds both, and an area that is derived when the layout gave none.
- `PdfRenderer_Render_UnwritableLinkTarget_ReportsWarningAndKeepsText`: two warnings `PM0010` (an address that is not
  valid and a link without address), no annotation, and the text is still there.
- `PdfRenderer_Render_ParagraphOverPageBreak_IsOneElementOnTwoPages`: one paragraph element for a line on each of two
  pages.
- `PdfRenderer_Render_SameLayout_GivesIdenticalBytes`: two renderings are identical on one runtime; leaving the streams
  uncompressed gives other bytes with the same content.
- `PdfRenderer_Render_EmptyPageAndEmbeddedFont_AreValid`: a layout without items gives a valid blank page, and the font
  of a run is embedded as a subset.
- `PdfRenderer_Render_EmbeddedFonts_AreSubsetsWithGlyphsForEveryDrawnCharacter`: two faces give two embedded TrueType
  subsets, every drawn character has a glyph, and the font program is small and grows with the glyphs that are used.
