## Rendering Verification

This document describes the subsystem-level verification strategy for the Rendering subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Rendering/RenderingSubsystemTests.cs` that send documents, built
directly from the document model, through `Paginator.Paginate` with the built-in theme and then through
`PdfRenderer.Render`, so that layout and the three units of the subsystem work together the way the compiler uses them.
Each test reads the resulting PDF file back with PdfKit, independently of the code under test: the text and its glyphs
(font, size, color, and starting point), the logical structure (types, nesting, text, and pages of the elements), the
link annotations, the rectangles of the page content with the marked content around them, the embedded font programs,
the metadata, and the findings of the accessibility checker, and compares them with the layout that was rendered. The
helper `PdfReadback.cs` does the reading for all tests of the library, and `RenderingTestSupport.cs` adds the readers
that only the rendering tests need. The vector figures are read back one step further in
`Layout/FigureVectorRenderingTests.cs`: `Rendering/PageContentReadback.cs` interprets the content stream (the
transforms, the graphics states, and the opacity values in the resources of the page), and `EmbeddedFontReadback` in
`Layout/FigureTestSupport.cs` reads the glyphs that an embedded font program holds. The subsystem tests that use the
page templates of a theme make the theme from a small YAML text. Tables, figures, tables of contents, signature fields,
links, PDF/A, and attachments have scenarios of their own that go through the subsystem (hand-built layouts for the
placed items, the compiler for Markdown tables and for a project), and the feature tests of those features add further
evidence. Nothing is mocked; the subsystem has no dependencies beyond the layout types, the theme, the project types,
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
or link that does not go to the page of its heading, a PDF/A claim that is missing, that fails the checker, or that is
written next to empty signature fields, an attachment that is missing or has a wrong checksum, description, or date, an
unresolved link that is not reported, decoration that is in the structure, a table, figure, or table of contents without
its structure, a kerned word that is drawn with another width than it was measured, a glyph of a spaced run (positive or
negative spacing) that is not where its measured text plus the spacing of the glyphs before it puts it, a run without
spacing that is moved by the spacing of another run, a justified spaced line that does not end at the right margin,
words of spaced text that differ from the text written, a span panel that is missing, of another size than its run and
line, painted after the text of its run, not a layout artifact, or drawn for a run without a background, or a panel or
decoration text that is in the structure is a failure.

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
- `RenderingSubsystem_TableRows_RowCutByPageBreak_KeepsOneCellPerColumnInOrder`
  (`PrintMark-Rendering-StructureContinuity`): a generated table of three rows that are each taller than half a page
  with the long text in the middle column has a row cut by a page break; every row has three cells in column order, the
  long cell is whole, and the accessibility checker finds nothing.
- `RenderingSubsystem_TableAudit_TablesWithUnequalRows_AreReportedWithTheirSource` (`PrintMark-Rendering-TableAudit`):
  two hand-built tables whose second row has one cell more than the first are reported with their file names and lines
  in the order of the file; a table of generated rows that agree is not reported.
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
- `RenderingSubsystem_Render_ModificationDateAndDocumentId_ReachTheFile` (`PrintMark-Rendering-ModificationDateAndId`):
  a creation date, a modification date of its own, and a document identifier reach the information dictionary, the XMP
  packet, and the trailer, and rendering twice gives the same bytes.
- `RenderingSubsystem_Render_MetadataText_IsEscapedSoThatXmpStaysValid`: markup that would end the packet, control
  characters, and an unpaired surrogate leave the XMP well-formed, and the valid text is kept.
- `RenderingSubsystem_Render_PageRunsAndTemplates_WriteLabelsAndPageSizes`: a landscape front page and a portrait body
  page have their own sizes in the file, and the page labels read back are i and 1.
- `RenderingSubsystem_Render_Headings_WriteNestedBookmarksToTheirPages`: the headings of a document are the bookmarks
  Alpha, Beta (one level deeper), and Gamma, each with a resolved destination, the last one on the page that has Gamma.
- `RenderingSubsystem_Render_InternalLinks_GoToDestinationsOnTheirPages`: a link to a heading that is on a later page is
  one clickable area with a resolved named destination of the heading on that page.
- `RenderingSubsystem_Render_UnresolvedLinks_AreReportedAndWrittenAsText`: a link to a destination that the document
  does not have gives one warning that names it, its text is kept, and only the working link has an area.
- `RenderingSubsystem_Render_PdfAWithAttachments_PassesTheCheckers`: a file with PDF/A-3 level b and one attachment
  carries the PDF/A claim, passes the PDF/A and accessibility checks, and embeds the attachment under its name.
- `RenderingSubsystem_Render_PdfALevels_AreIdentifiedWithPdfUa` (levels a, b, and u): each level is written as asked
  next to the PDF/UA identification and the file passes the PDF/A and accessibility checks.
- `RenderingSubsystem_Render_NoPdfALevel_IdentifiesPdfUaOnly`: without a level the file has no PDF/A claim and the
  PDF/UA identification.
- `RenderingSubsystem_Render_PdfAWithSignatureFields_IsAnErrorWithoutPdfAClaim`: a PDF/A level together with an empty
  signature field gives one error and a file without a PDF/A claim.
- `RenderingSubsystem_Render_Attachments_WriteMetadataChecksumAndFixedDate`: an attachment has its name, media type,
  description, and relationship, a valid checksum, the bytes that were given, and the fixed date as creation and
  modification date.
- `RenderingSubsystem_Render_SignatureFields_AreWidgetsWithFormElements`: two empty signature fields are two widgets at
  the rectangles of the layout, each a form element of its table cell, with no diagnostic.
- `RenderingSubsystem_Render_PageLayers_AreArtifactsOutsideTheStructure`: the watermark glyphs are artifacts with the
  watermark subtype and are in no structure element, the color band is a layout artifact, and the checker finds nothing.
- `RenderingSubsystem_Render_PageLayerVariants_AreArtifactsWithOpacityRotationAndOrder`: a picture and a text block are
  clipped and drawn as artifacts, opacity sets a graphics state for each translucent layer, the rotation is in the
  content, and the layer behind is drawn before the body and the layer in front after it.
- `RenderingSubsystem_CharacterSpacing_PlacesEveryGlyphWhereLayoutMeasured` (`PrintMark-Rendering-CharacterSpacing`, a
  positive and a negative spacing): a document with a spaced heading, paragraph (with a strong run), and footer is drawn
  with every glyph of every spaced run at the start of the run plus the measured width of the text before it plus the
  spacing of each glyph before it (within 0.02 point); the spacing is negative for every spaced run of the negative
  case.
- `RenderingSubsystem_CharacterSpacing_DoesNotSpacePlainRuns` (`PrintMark-Rendering-CharacterSpacing-Isolation`): in
  the same document the run of the paragraph that sets its spacing back to zero (between spaced runs) and the code run
  stand at the start of the run plus the measured width of the text before each glyph (within 0.02 point); as a
  supplement, the sequence of spacing values on the page is, for each spaced run in page order, its spacing and then
  zero.
- `RenderingSubsystem_CharacterSpacing_JustifiedParagraphStillFillsTheLines`
  (`PrintMark-Rendering-CharacterSpacing-Justification`): a justified paragraph with spacing has every line but the last
  ending at the right margin (within 1.5 points), every word at its measured place plus the spacing of the glyphs before
  it plus the extra space of the earlier spaces (within 0.05 point), and the words unchanged.
- `RenderingSubsystem_CharacterSpacing_KeepsTheWordsAsWritten` (`PrintMark-Rendering-CharacterSpacing-Extraction`, a
  positive and a negative spacing): the paragraph element reads `Orchard rows run north and south fields.`, the heading
  holds `Alpha Grove`, the footer artifact reads `Rev 1`, and the checker finds nothing.
- `RenderingSubsystem_SpanPanels_AreDrawnWithTheSizeOfTheirRunAndLine` (`PrintMark-Rendering-SpanPanels`, for a
  paragraph, the header, the footer, the text of a layer that is part of the document, and the text of a decoration
  layer): exactly one panel stands at the left edge and top of the run, as wide as the run and as high as its line
  (within 0.01 point).
- `RenderingSubsystem_SpanPanels_ArePaintedBeforeTheirText` (`PrintMark-Rendering-SpanPanels-Ordering`, for the same
  five contexts): in the content stream of the page the rectangle of the panel comes before the move to the start of the
  text of its run.
- `RenderingSubsystem_SpanPanels_AreArtifactsAndLeaveTheStructureAndWordsUnchanged`
  (`PrintMark-Rendering-SpanPanels-Artifact`): the page has exactly five panels for the five tinted runs, each a layout
  artifact, the header and footer artifacts read `Head tint` and `Foot tint`, the decoration layer text is an artifact
  and in no structure element, the paragraph elements read `Body tint text.` and `Layer tint`, no letter is untagged,
  and the checker finds nothing. The paragraph and the layer text of the document are built from the document model; the
  header, footer, and layer text come from the page template of a theme.
- `RenderingSubsystem_Render_KernedLayout_DrawsTheMeasuredWidths`: a kerned word occupies in the file the width that
  layout measured, which is less than the plain width of the word.
- `RenderingSubsystem_Render_KernedLayout_PlacesEveryGlyphWhereLayoutMeasured`: every glyph of a kerned word starts
  where the width of the text up to and including it, less its own advance, puts it.
- `RenderingSubsystem_Render_Fonts_SubsetExcludesGlyphsThatNoTextUses`: the font program of a document of two letters is
  smaller than the font program of a document that uses the whole alphabet in the same face.
- `RenderingSubsystem_Render_Tables_AreTaggedWithHeadsSpansAndArtifactBorders`: a Markdown table and a grid table with a
  merged cell give table, head, body, rows, and cells (also an empty one), the column scope of the header cells, the
  column span, and layout artifacts for every fill and border, with no accessibility finding.
- `RenderingSubsystem_Render_Figures_HaveAlternativeTextOrAreArtifacts`: a figure element has its alternative text, a
  caption element follows it at the same depth, a picture without an element is drawn as an artifact, and the file has
  no finding.
- `PdfRenderer_Render_FigureVector_MermaidFlowchart_PathsAndTextNoImage`,
  `PdfRenderer_Render_FigureVector_PlantUmlSequence_PathsAndTextNoImage`,
  `PdfRenderer_Render_FigureVector_VegaLiteBar_PathsAndTextNoImage`, and
  `PdfRenderer_Render_FigureVector_SvgFile_ShapesDashOpacityAndText` (`PrintMark-Rendering-VectorFigures`, in
  `Layout/FigureVectorRenderingTests.cs`, which compile Markdown with the public compiler and a trusted scope and read
  the file back): a Mermaid flowchart, a PlantUML sequence, a Vega-Lite chart, and an SVG file with a rounded dashed
  rectangle, a translucent circle, curves, an arc, and bold text have paths painted (`m`, `c`, `f`, `S`) and text shown
  (`BT`, `Tf`, `Tj`), a dash and a graphics state where the picture has them, no image object and no `Do`, and the
  labels of the picture are in the extracted text.
- `PdfRenderer_Render_FigureVector_DesignView_MarkersAndLabelBackground_NoFallbackNote` (same file): a picture in the
  style of the design views of the SysML2 tool (arrowhead and diamond markers, a label with the white background) is a
  vector drawing with the markers as clipped shapes, the label with its white box before its text, extractable text, an
  accessible file, and no `PM0038`.
- `PdfRenderer_Render_FigureVector_Text_UsesOnlyEmbeddedFonts` (same file): the text of a drawing is shown in Liberation
  faces whose font programs are embedded, and no standard font is named.
- `PdfRenderer_Render_FigureVector_Tagged_FigureWithAltCaptionAndNoFindings` and
  `PdfRenderer_Render_FigureVector_Decorative_ArtifactNoFigure` (same file): a described drawing is a figure element
  with its alternative text, a caption beside it, a bounding box, no untagged letter, and no finding of the
  accessibility checker; a drawing with neither alternative text nor caption is an artifact with no figure and no
  caption.
- `PdfRenderer_Render_FigureVector_Tagged_EveryDiagramGlyphIsMarkedContentOfItsFigureElement` (same file): the glyphs of
  the file are read back with their marked-content tag. Every glyph is in an `H1`, `Figure`, `Caption`, `P`, or artifact
  sequence and none is untagged; the labels of an SVG file and of a Mermaid flowchart (`Hello SVG`, `Start`, `Check`,
  `Done`, `Retry`, `yes`, `no`) are in `Figure` sequences and in no other, the two `Figure` elements own exactly those
  glyphs as their text and have no child element, and the alternative text of each is the description of its picture
  (`Rich picture` and `Flow`), which is not the drawn text: the labels stay extractable text and the alternative text is
  not a replacement for them.
- `PdfRenderer_Render_FigureVector_Decorative_EveryDiagramGlyphIsALayoutArtifactOutsideTheStructure` (same file): every
  glyph of a drawing without alternative text and caption is an artifact of the type layout (and these glyphs spell the
  label, so the text is drawn), no element of the structure holds the label, and no glyph is untagged.
- `PdfRenderer_Render_FigureVector_SvgFile_OpacityValuesAreThoseOfTheSvgAndDoNotLeak` (same file): the graphics states
  are resolved from the resources of the page with the interpreter of `Rendering/PageContentReadback.cs`. Of the five
  paints of an SVG file (the white backing first) only the circle with `fill-opacity` 0.4 has a fill opacity below 1
  (0.4), only the arc with the color `#e8e8e880` has a stroke opacity below 1 (128 of 255), and all text is opaque.
- `PdfRenderer_Render_FigureVector_Text_SubsetHoldsExactlyTheGlyphsOfTheDrawing` (same file): the embedded TrueType
  program of each font is read back (`EmbeddedFontReadback` in `Layout/FigureTestSupport.cs` reads the glyph location
  table) and its glyphs with an outline are compared with the glyphs that the pages draw with that font: for a document
  whose only text is a two-letter label and for one with a label of the whole alphabet, the subset holds every glyph
  that is drawn (the label, the header, and the footer) and no other, and the subset of the large label has the glyphs
  of the small one and more.
- `PdfRenderer_Render_FigureVector_Text_MixedWithOrdinaryText_OneSubsetWithTheUnionOfTheGlyphs` (same file): a paragraph
  and the label of a drawing in one face (with no letter in common) give one embedded font program for the face (one
  `FontFile2` for each font of the file), and its glyphs are exactly the union of those of the paragraph, the label, the
  header, and the footer.
- `PdfRenderer_Render_FigureVector_PdfA_NoFindings` (same file, for PDF/A-3a, PDF/A-3u, and PDF/A-3b): a document with
  every kind of vector figure and translucent fills and strokes (the test reads them back, so the checker did see
  transparency) has no `PM0034` and no `PM0011`, no image object, no finding of the PDF/A checker and none of the
  accessibility checker, and is identified as part 3 with the conformance letter that was asked for next to PDF/UA
  part 1.
- `PdfRenderer_Render_FigureVector_SvgFeatures_ShadingsClipsAndImagesInsideTheFigure` and
  `PdfRenderer_Render_FigureVector_SvgFeatures_PdfA_NoFindings` (same file): a drawing with two gradients (one with a
  stop opacity), a clip, and three embedded images (one with an alpha channel) is inside its figure element with its
  alternative text (two `sh`, three `Do`, and a clip in the page content, no untagged letter, no accessibility finding),
  and for PDF/A-3a, 3u, and 3b the file has the soft masks, no PM0038, and no finding of the PDF/A checker or the
  accessibility checker.
- `RenderingSubsystem_Render_TableOfContents_IsTaggedWithItemsAndLinks`: a project with a table of contents and a list
  of tables gives two `TOC` elements whose entries are `TOCI` items that each hold a link, and no finding.

The feature tests that render real documents (`Layout/TableRenderingTests.cs`, `Layout/FigureRenderingTests.cs`,
`Navigation/TocRenderingTests.cs`, and `Layout/SignatureFieldTests.cs`) remain as further evidence of the units and of
the features; the requirements of this subsystem cite only the scenarios above, which run at the level of the subsystem.
Equivalence of the files of two runtimes is not testable in one test run; it follows from the compressor being the only
part of the file that the runtime decides.

#### Text Rise

- `RenderingSubsystem_TextRise_ScriptsAreShiftedFromTheLineAndTheTextReadsInOrder` (`PrintMark-Rendering-TextRise`): a
  document with two superscripts and a subscript sets the text rise for three runs, each to a value that is not zero and
  back to zero, with both a raised and a lowered value, has the text of the same document without scripts, passes the
  accessibility checker, and the document without scripts has no rise operator.

#### Footnotes

- `RenderingSubsystem_Footnotes_NotesAndReferencesAreTaggedAndLinked` (`PrintMark-Rendering-Footnotes`): a document with
  a note and an inline note has, after its paragraph, two references that each hold a link, then two notes that each
  hold a label with a link and a paragraph; four internal links that resolve, two to the notes and two back; the text of
  the note on the page; and no accessibility finding.

#### Broken tokens

- `RenderingSubsystem_BrokenTokens_NamesReadWholeAndTheStructureIsUnchanged` (`PrintMark-Rendering-BreakTokens`): a
  table of a requirement id and two 75-character test names that break over several lines reads "id name name" with each
  name whole and each cell separated from the next, has three cells with the three texts and three header cells, and no
  accessibility finding, as a table that needs no break does.
