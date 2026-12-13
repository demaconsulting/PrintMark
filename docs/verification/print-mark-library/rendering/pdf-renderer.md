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

All scenarios below pass on every target framework. A box at the wrong position, a missing page, a line of content that
is not tagged, a decoration that is tagged or untagged instead of an artifact, a justified word at the wrong place, a
link without area, description, or target, a field of the metadata that is missing, wrong, or invented, a file that
differs between two runs, or a finding of the accessibility checker is a failure.

#### Test Scenarios

- `PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition`: page size, text, left edge, and baseline follow the layout,
  with the vertical axis converted.
- `PdfRenderer_Render_LineEnds_RunningTextGetsTrailingSpaceButCodeDoesNot`: the text extracted from two lines of a
  paragraph has a space between them, and the lines of code are joined as written.
- `PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp`: information dictionary, XMP, language, and dates agree; user text
  is escaped, a control character is dropped, and a character outside the basic plane is kept.
- `PdfRenderer_Render_NoOptionalMetadata_WritesNoDatesAndNoOptionalFields`: without author, subject, keywords, and date
  nothing of them is in the file.
- `PdfRenderer_Render_InvalidArguments_Throw`: null layout and settings, and an empty or blank title or language.
- `PdfRenderer_Render_ContentWithoutStructure_ThrowsInvalidOperationException`: a content line without an element is
  refused.
- `PdfRenderer_Render_JustifiedLine_WidensEachSpaceByExtraSpace`: later words are shifted by one and two times the extra
  space, the first word and the text of the line are unchanged.
- `PdfRenderer_Render_FillAndRule_AreDrawnAsArtifactRectangles`: two rectangles at the layout distances from the top,
  drawn inside marked content, and no finding.
- `PdfRenderer_Render_ContiguousFills_AreDrawnAsOneRectangle`: rows of a panel that touch are one rectangle; another
  color and a row after a gap stay apart.
- `PdfRenderer_Render_RunDecorations_AreDrawnAroundTheText`: a panel over the line box, an underline below and a strike
  line above the baseline, each as wide as the run.
- `PdfRenderer_Render_HeaderAndFooter_AreArtifactsOutsideTheStructure`: header and footer carry the header and footer
  subtypes and are not in the structure.
- `PdfRenderer_Render_Link_HasAnnotationInsideLinkElement`: one annotation with the escaped address, the description,
  and the area of the linked text; a link element inside the paragraph; the paragraph text is whole.
- `PdfRenderer_Render_WrappedLink_IsOneElementWithAnAreaPerLine`: two areas, one link element, and an area that is
  derived when the layout gave none.
- `PdfRenderer_Render_UnwritableLinkTarget_ReportsWarningAndKeepsText`: two warnings `PM0010` (an address that is not
  valid and a link without address), no annotation, and the text is still there.
- `PdfRenderer_Render_ParagraphOverPageBreak_IsOneElementOnTwoPages`: one paragraph element for a line on each of two
  pages.
- `PdfRenderer_Render_SameLayout_GivesIdenticalBytes`: two renderings are identical; leaving the streams uncompressed
  gives other bytes with the same content.
- `PdfRenderer_Render_EmptyPageAndEmbeddedFont_AreValid`: a layout without items gives a valid blank page, and the font
  of a run is embedded as a subset.
