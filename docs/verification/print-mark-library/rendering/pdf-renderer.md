### PdfRenderer Verification

This document describes the unit-level verification strategy for the `PdfRenderer` unit.

#### Verification Approach

The unit is verified by unit tests in `Rendering/PdfRendererTests.cs` that build page layouts by hand (with the helpers
in `Rendering/RenderingTestSupport.cs`: runs, lines, link areas, and pages with exact positions), render them, and read
the resulting file back with PdfKit through `PdfReadback.cs`. Building the layout by hand makes each scenario about one
kind of placed item at a known position. The test of an unknown destination in `Navigation/NavigationRenderingTests.cs`
and the tests of kerning in `Rendering/PdfRendererKerningTests.cs` call the renderer the same way and are named in the
scenarios; the tests of figures and tables in `Layout/` compile small documents and read the structure back. The test
PNG of the figure test comes from `TestImages.cs`, and the vector drawings of the figure tests are written by hand (a
path and a text run in a bundled face) or compiled from Markdown (`Layout/FigureVectorRenderingTests.cs`).
`VectorPainter`, `StructureTagger`, `FontLibrary` (for real font faces), the layout types, and PdfKit are documented
dependencies and are used for real. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A box at the wrong position, a run in the wrong face, size, or
color, a missing page, a line of content that is not tagged or an empty line of content without an element that is
accepted, a decoration that is tagged or untagged instead of an artifact, a justified word at the wrong place, a link
without area, description, or target, a field of the metadata that is missing, wrong, or invented, metadata that is not
well-formed or that loses a valid character, a file that differs between two runs on one runtime, a page without its
size or label, a missing or wrong bookmark or destination, a missing or wrong PDF/A claim, a PDF/A claim together with
empty signature fields, an attachment that is missing or altered or without its description, date, or checksum, an
opacity, rotation, clip, or order of a layer that is wrong, a signature field at the wrong place or outside the
structure, decoration or watermark text in the structure, a picture without its element or alternative text, a vector
drawing that is written as an image or that is outside its figure element, a drawn
word that is not as wide as it was measured, a glyph of a spaced run that is not the spacing times the number of glyphs
before it from where it stands without spacing, a plain run, line, or file that is moved by the spacing of another run,
extracted text of a spaced run that differs from the text written, or a finding of the accessibility checker is a
failure.

#### Test Scenarios

- `PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition`: page size, text, and for each run the left edge, baseline
  (with the vertical axis converted), font face, size, and color follow the layout.
- `PdfRenderer_Render_LineEnds_RunningTextGetsTrailingSpaceButCodeDoesNot`: the text extracted from two lines of a
  paragraph has a space between them, and the lines of code are joined as written.
- `PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp`: title, author, subject, keywords, producer, language, and dates
  are in the information dictionary and the XMP packet with the values given, and the PDF/UA identification is present.
- `PdfRenderer_Render_Producer_CarriesTheLibraryVersionInInfoAndXmp`: with settings that name no producer, the
  information dictionary, the XMP producer, and the XMP creator tool hold the same text, which starts with
  `DemaConsulting.PrintMark `, has no plus sign, and has no surrounding white space.
- `PdfRenderer_Render_ProducerSetting_ReplacesTheDefaultEverywhere`: a producer text in the settings replaces the
  default in the information dictionary and in both XMP fields.
- `PdfRenderer_FormatProducer_Version_StripsBuildMetadataAndFallsBackToTheName`: a release, a release with a commit
  suffix, a pre-release with a commit suffix, and a version with white space give the name and the release without the
  suffix; an empty, blank, plus-only, or missing version gives the name alone.
- `PdfRenderer_Render_PdfALevel_IdentifiesTheFileAndPassesTheCheckers`: with each PDF/A level the XMP producer equals
  the information dictionary producer (PDF/A requires the two to agree), next to the identification and the checkers.
- `PdfRenderer_Render_CreationDate_IsWrittenToTheSecondWithOffset`: the date is in both places to the whole second with
  its offset, and the modification date is the same.
- `PdfRenderer_Render_ModificationDate_IsItsOwnValueDefaultsToCreationAndCanStandAlone`
  (`PrintMark-PdfRenderer-ModificationDate`): a modification date with another offset than the creation date is in both
  places with its own value; without one the creation date is the modification date in both places; a modification date
  alone is written alone.
- `PdfRenderer_Render_DocumentId_IsThePermanentPartOfTheFileIdentifier` (`PrintMark-PdfRenderer-DocumentId`): the first
  part of the `/ID` of the trailer is the identifier for one page and for two pages, the second part differs with the
  content, and without an identifier the first part is not the identifier while the second is unchanged by setting it.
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
- `PdfRenderer_Render_LinkOfABrokenWord_DescribesTheWholeWordWithoutTheDrawnHyphen` (in `PdfRendererTokenTests.cs`): a
  link whose word a line broke inside (the first piece ends with a drawn hyphen, the rest is in two runs) has on each
  line an area described by the whole word once ("see Foo_BarBaz" and "Foo_BarBaz end"), never by the piece or the
  hyphen; no diagnostic and no accessibility finding.
- `PdfRenderer_Render_UnwritableLinkTarget_ReportsWarningAndKeepsText`: two warnings `PM0010` (an address that is not
  valid and a link without address), no annotation, and the text is still there.
- `PdfRenderer_Render_ParagraphOverPageBreak_IsOneElementOnTwoPages`: one paragraph element for a line on each of two
  pages.
- `PdfRenderer_Render_TablesWithUnequalRows_ReportsTheirSource` (`PrintMark-PdfRenderer-TableAudit`): two hand-built
  tables whose rows differ are returned with their file names and lines, in order; a page with no table returns none.
- `PdfRenderer_Render_SameLayout_GivesIdenticalBytes`: two renderings are identical on one runtime; leaving the streams
  uncompressed gives other bytes with the same content.
- `PdfRenderer_Render_EmptyPageAndEmbeddedFont_AreValid`: a layout without items gives a valid blank page, and the font
  of a run is embedded as a subset.
- `PdfRenderer_Render_EmbeddedFonts_AreSubsetsWithGlyphsForEveryDrawnCharacter`: two faces give two embedded TrueType
  subsets, every drawn character has a glyph, and the font program is small and grows with the glyphs that are used.
- `PrintMarkLibrary_Fonts_MixedSymbolsParagraph_RendersWithoutPM0035AndEmbedsExpectedFaces` (system test, cited from
  `PrintMarkLibraryFeatureTests.cs`, `PrintMark-PdfRenderer-Fonts`): a paragraph whose text has symbols that other faces
  draw is shown as stretches, one embedded font for each distinct face that a stretch uses, each a subset, with the text
  extractable as written.
- `PdfRenderer_Render_FigureVector_Text_EmojiJoinerAndSymbols_OneSubsetPerFaceWithTheDrawnGlyphs`
  (`PrintMark-PdfRenderer-Fonts`): the label of a drawing with an emoji, a joined emoji sequence, a check mark, and a
  warning sign is text in the Figure, each face is embedded once with the glyphs drawn with it (the joiner is an empty
  glyph, never a box), and the file is accessible.
- `PdfRenderer_Render_PageGeometryAndLabels_AreWrittenFromTheLayout`: a page with its own landscape size has that size
  and the others the size of the layout, and two label ranges (roman, then arabic with the prefix `A-` starting at 5)
  read back as i, ii, and A-5.
- `PdfRenderer_Render_PdfALevelAndAttachments_IdentifyTheFileAndEmbedTheFiles`: level u gives the PDF/A claim with part
  3 and conformance U next to the PDF/UA claim, passes both checkers, embeds the attachment with its name, media type,
  relationship, fixed date, valid checksum, and exact bytes, and the same layout without a level has no claim and no
  attachment.
- `PdfRenderer_Render_PdfALevel_IsIdentifiedNextToPdfUa` (levels a, b, and u): each level is written as asked next to
  the PDF/UA identification, the PDF/A checker and the accessibility checker find nothing, and no diagnostic is raised.
- `PdfRenderer_Render_SignatureFieldsOrPdfAAlone_RaiseNoDiagnostic`: empty signature fields without a PDF/A level, and a
  PDF/A level without fields, raise no diagnostic, and the level keeps its identification.
- `PdfRenderer_Render_PdfAWithSignatureFields_ReportsErrorAndWritesNoPdfAClaim`: a PDF/A level together with two empty
  signature fields gives exactly one error `PM0032` that names PDF/A and ISO 19005-3 6.3.3, no PDF/A claim in the file,
  and both widgets still written.
- `PdfRenderer_Render_Attachments_WriteNameMediaTypeDescriptionAndRelationship`,
  `PdfRenderer_Render_Attachments_DatesAreTheFixedDateOfTheSettings`, and
  `PdfRenderer_Render_Attachments_HaveValidChecksumAndTheGivenBytes`: two attachments (one without a description) are
  embedded with their names, media types, descriptions (a missing one stays missing), and relationships; both dates of
  every attachment are the fixed date of the settings; every checksum verifies and the bytes are those given.
- `PdfRenderer_Render_SignatureFields_AreFormElementsOfTheirCellAndDuplicatesAreReported`: one widget at the layout
  rectangle (converted to PDF coordinates), a form element in the structure, and one warning `PM0032` for the second
  field of the same name.
- `PdfRenderer_Render_LayerDecoration_IsDrawnAsArtifacts`: a shape is an artifact of the type layout, a watermark is
  text with the pagination type and the watermark subtype that is in no structure element, and the file has no finding.
- `PdfRenderer_Render_LayerPictureAndTextBlock_AreClippedArtifacts`: a picture and a text block each have a clip, the
  image is drawn inside a marked-content sequence for an artifact, the text of the block is an artifact of the type
  layout, and the file has no finding.
- `PdfRenderer_Render_LayerOpacityAndRotation_AreAppliedToTheLayerAlone`: one graphics state for each translucent layer
  and none for the body text, and the rotation of 30 degrees is in the content as a matrix with its cosine and sine.
- `PdfRenderer_Render_LayerBehindAndInFront_AreDrawnBeforeAndAfterTheContent`: the image of a layer behind the content
  is drawn before the first text operator, and the text of a layer in front after the text of the body.
- `PdfRenderer_Render_FigureImages_AreTaggedWithAlternativeTextOrDrawnAsArtifacts`: a picture with a figure element has
  the alternative text, one without is drawn as well, both are drawn, and the file has no finding.
- `PdfRenderer_Render_FigureDrawings_AreTaggedWithAlternativeTextOrDrawnAsArtifacts`
  (`PrintMark-PdfRenderer-FigureDrawings`, in `Layout/FigureVectorRenderingTests.cs`): a placed vector drawing of a path
  and a text run, built by hand, with a figure element is inside that figure with its alternative text and the bounding
  box of its area, a drawing without an element is drawn as an artifact, neither writes an image object or a `Do`
  operator, and the file has no finding.
- `PdfRenderer_Render_FigureVector_Tagged_FigureWithAltCaptionAndNoFindings`,
  `PdfRenderer_Render_FigureVector_Tagged_EveryDiagramGlyphIsMarkedContentOfItsFigureElement`,
  `PdfRenderer_Render_FigureVector_Decorative_ArtifactNoFigure`,
  `PdfRenderer_Render_FigureVector_Decorative_EveryDiagramGlyphIsALayoutArtifactOutsideTheStructure`, and
  `PdfRenderer_Render_FigureVector_Text_UsesOnlyEmbeddedFonts` (same file, compiled from Markdown): the figure with its
  alternative text and caption, every glyph of the drawing in the marked content of its figure element (or an artifact
  of the layout type for a decoration) and none untagged, the decoration as an artifact with no figure, and the text of
  a drawing in embedded fonts only.
- `PdfRenderer_Render_FigureVector_Text_SubsetHoldsExactlyTheGlyphsOfTheDrawing` and
  `PdfRenderer_Render_FigureVector_Text_MixedWithOrdinaryText_OneSubsetWithTheUnionOfTheGlyphs` (same file): the glyphs
  of the embedded font program, read back from its glyph location table, are exactly the glyphs that the pages draw with
  that font, for the text of a drawing alone and for a drawing mixed with ordinary text (one program for the face).
- `PdfRenderer_Render_FigureVector_PdfA_NoFindings` (same file, for PDF/A-3a, 3u, and 3b): a document with vector
  figures and translucent fills and strokes is free of findings of the PDF/A and the accessibility checkers and carries
  the identification of the level.
- `PdfRenderer_Render_EmptyTableCell_IsPartOfTheStructure`: an empty cell is a `TD` element beside the cell with text.
- `PdfRenderer_Render_FigureStructure_FigureWithAltAndCaptionSibling`,
  `PdfRenderer_Render_FigureStructure_DecorativeImage_ArtifactNoFigure`, and
  `PdfRenderer_Render_TableStructure_TableCaptionHeadBodyRowsCells` (in `Layout/FigureRenderingTests.cs` and
  `Layout/TableRenderingTests.cs`, renamed from `FigureRendering_*` and `TableRendering_*`): documents compiled from
  Markdown give a figure element with its alternative text and a caption beside it, a decorative picture as an artifact,
  and a table with caption, head, body, rows, and cells including empty ones.
- `PdfRenderer_Render_Outline_NestsByDepthAndLeadsToDestinationPages`: three outline entries of the layout (and one with
  an unknown destination) give bookmarks nested by depth with the open state of the entry, each on the page of its
  destination, and the entry with the unknown destination is left out.
- `PdfRenderer_Render_NoOutlineEntries_WritesNoOutline`: a layout with destinations but no outline entries gives no
  outline and no diagnostic.
- `PdfRenderer_Render_InternalLink_GoesToNamedDestinationOnLaterPage`: a link on the first page to a destination on the
  second page is one clickable area with a resolved named destination on that page and its text as description, and no
  diagnostic.
- `PdfRenderer_Render_UnknownDestination_ReportsAndWritesNoLink` (in `Navigation/NavigationRenderingTests.cs`): a link
  to a destination that no page defines gives a warning and no annotation.
- `PdfRenderer_Render_KernedWord_DrawnAdvanceEqualsMeasuredWidth`,
  `PdfRenderer_Render_KernedText_NoKerningAcrossSpaces`,
  `PdfRenderer_Render_TextWithoutKerning_DrawnAdvanceEqualsPlainWidth`, and
  `PdfRenderer_Render_CffFont_KernedAndSubsettable` (in `Rendering/PdfRendererKerningTests.cs`): a drawn word advances
  by the measured width for bundled and CFF fonts, also with justification and never across a space, text without
  kerning advances by the plain width, and the CFF font is embedded as a subset.
- `PdfRenderer_Render_LetterSpacing_PlacesEveryGlyphBySpacingAndMovesLineEnd`
  (`PrintMark-PdfRenderer-CharacterSpacing`): for a spacing of 1.5 points and for a spacing of -0.5 points every glyph
  of an eleven-character run stands as many times the spacing from where it stands without spacing as there are glyphs
  before it (within 0.05 point), the line starts where the run does, ends ten spacings further right (or left when
  negative; within 0.1 point), and keeps its top and bottom; the spaced line is wider than the plain one for the
  positive and narrower for the negative spacing.
- `PdfRenderer_Render_LetterSpacing_DoesNotSpaceTheRunsAroundIt`
  (`PrintMark-PdfRenderer-CharacterSpacing-Isolation`): on a line with a plain run, a spaced run, and a plain run, and a
  plain line below it, the glyphs of every plain run are where they are with no spacing at all (within 0.01 point), the
  glyphs of the spaced run are the spacing further for each glyph before them; as a supplement the spacing is set to the
  value and back to zero once.
- `PdfRenderer_Render_ZeroLetterSpacing_FileEqualsFileWithoutSpacing`
  (`PrintMark-PdfRenderer-CharacterSpacing-Isolation`): a run with a spacing of zero gives a file byte for byte equal to
  that of a run without spacing, and no spacing operator is written.
- `PdfRenderer_Render_JustifiedSpacedLine_ExtraSpaceAddsToTheSpacing`
  (`PrintMark-PdfRenderer-CharacterSpacing-Justification`): the words of a justified spaced line start the extra space
  (6 and 12 points) farther right than in the unjustified spaced line, the line ends 12 points farther right, and the
  text is as written.
- `PdfRenderer_Render_LetterSpacing_ExtractedTextIsUnchanged` (`PrintMark-PdfRenderer-CharacterSpacing-Extraction`): for
  a positive and a negative spacing the extracted lines are exactly the text as written and the checker finds nothing.
- `PdfRenderer_Render_FurnitureAndLayerRunsWithBackground_DrawTheirPanelsAsArtifactsBeforeTheText`
  (`PrintMark-PdfRenderer-DecorationPanels`): a header line with a tinted and a plain run and a layer line with a tinted
  run give exactly two panels, each a layout artifact at the left edge, the width of its run, and the top and height of
  its line, painted before the first text of the page, and the text of the header and the layer is still an artifact in
  no structure element.
- `PdfRenderer_Render_Rise_IsSetForTheRunAndPutBack` (`PrintMark-PdfRenderer-TextRise`): a raised run and a lowered run
  set the text rise to their value once and back to zero, their glyphs are higher and lower by that rise, the text of
  the line is read in order, the file has no accessibility finding, and a run with a rise of zero gives exactly the file
  of a run that never had one and writes no rise operator.
- `PdfRenderer_Render_BrokenToken_PiecesCarryTheWholeTokenAsReplacementText` and
  `PdfRenderer_Render_WordContinues_AddsNoLineEndSpace` (`PrintMark-PdfRenderer-TokenReplacementText`): a token of two
  pieces on two lines, followed by a word, adds two spans (two more `BDC` and `EMC` than the same lines without
  fragments), and its text is "Foo_BarBaz next" (the same lines without fragments read "Foo_Ba rBaz next"); a line that
  ends at a hyphen with the mark that the word goes on reads "alpha-beta", and without the mark "alpha- beta"; the file
  has no accessibility finding.
- `PrintMarkCompiler_Compile_NumberedMath_HasNumbersReferencesAndReplacementText` (`PrintMark-PdfRenderer-FormulaText`,
  in `PrintMarkCompilerMathTests.cs`, compiled from Markdown): a document with inline and numbered display equations has
  the replacement text `/ActualText (E = mc^2)` and `/ActualText (\\frac{a}{b})` (the TeX, with the backslash escaped in
  the string), the text of the page holds the numbers `(1)` and `(2)`, the references "Equation 1" and "Equation 2", and
  the TeX of the equations, and no dollar sign. The file of the document is also free of findings of the accessibility
  checker and the PDF/A checkers (`PrintMarkCompiler_Compile_Math_IsPdfAAndAccessible`, verified with the Compiler).
- `PrintMarkCompiler_Compile_LinkMath_KeepsTheLinkAreaOverTheEquation` (`PrintMark-PdfRenderer-FormulaLinkArea`, in
  `PrintMarkCompilerMathContextTests.cs`): a link whose text is "the link", an equation `\frac{a}{b}`, and "text" has
  three link annotations that go to the same address, one of them with the contents `\frac{a}{b}`, ordered from the left
  each starts at most 5 points after the end of the one before it and not before it, and the structure has one link
  element that holds the formula; a picture without a link has no annotation (the other tests of math in the file have
  none).

#### Custom properties (`Rendering/PdfRendererCustomPropertiesTests.cs`)

The tests render hand-built layouts with a `ResolvedProperties` and read the finished file back with the PDF library.

- `PdfRenderer_Render_CustomProperties_AreReadBackFromXmpAndInfo` (`PrintMark-PdfRenderer-CustomProperties`): two facts,
  one with white space, markup characters, non-ASCII text, an emoji, and a line feed, are read back exactly from XMP, in
  the order given, and from the information dictionary, and the producer is unchanged.
- `PdfRenderer_Render_CustomPropertiesWithoutInfoCopy_LeaveTheInfoDictionaryAlone` and
  `PdfRenderer_Render_NoCustomProperties_OutputIsByteIdenticalToBefore`: no copy gives no custom entry and a fact is
  found only under its namespace; an empty set gives the bytes of a rendering without the setting.
- `PdfRenderer_Render_Properties_AreWrittenBeforeTheSignatureFieldAndSurviveSigning`: a layout with an empty signature
  field is rendered with facts, signed with a self-signed certificate, and the signature verifies (intact, no issue)
  with the facts read back from XMP and the information dictionary.
- `PdfRenderer_Render_PropertyRefusedByPdfKit_IsPM0059AndTheFileIsStillWritten` and
  `PdfRenderer_Render_InfoEntryRefusedByPdfKit_IsPM0059AndTheFactStaysInXmp`: a prefix that the PDF library manages, and
  a standard key as an information entry, are refused by the library; each is one `PM0059` error, nothing is thrown, and
  the title is written.
- `PdfRenderer_Render_Deterministic_TwoRendersGiveIdenticalBytes`: the same layout and settings with facts, a copy, and
  PDF/A-3 give the same bytes twice.
- `PdfRenderer_Render_PdfA3EachLevelWithProperties_PassesPdfAndPdfUaCheckers`
  (`PrintMark-PdfRenderer-CustomPropertiesInfoPolicy`; six rows): each PDF/A-3 level with and without the copy has no
  finding of the PDF/A checker (also against the level itself) or of the accessibility checker, and the PDF/UA and PDF/A
  claims stay.
- `PdfRenderer_AllowsCustomInfo_Levels_OnlyPdfA4FamilyForbids` and
  `PdfRenderer_AllowsCustomInfo_EveryPdfAConformanceMember_IsDecided`: the rule for no level and for each of the eleven
  levels of the PDF library, so that a member that a later version adds has to be decided here.

#### Cancellation and progress (`Rendering/PdfRendererCancellationTests.cs`)

The tests render a layout of three empty pages with a `CompileControl` whose sink records the reports and cancels the
token at a chosen one; the renderer reports synchronously, so the cancel happens at a known page.

- `PdfRenderer_Render_LiveControl_ReportsEveryPageAndChangesNothing` (`PrintMark-PdfRenderer-Progress-Pages`,
  `-PagePart`, `-NoEffect`): every page is announced in order with the page count and, for pages without an identity, no
  part, and the bytes are those of a rendering with no control.
- `PdfRenderer_Render_CancelledAtThePage_Throws` (`PrintMark-PdfRenderer-Cancellation-AtPages`): the cancel at the
  report of the first page ends the rendering with an `OperationCanceledException` and no bytes, before the second page
  is announced.
- `PdfRenderer_Render_CancelledBeforeTheFirstPage_ThrowsWithoutAReport` (`-AtPages`): a token that is cancelled before
  the rendering ends it at the first page without a report.
- `PdfRenderer_Render_CancelledAtTheCheckBeforeTheSave_ReturnsNoBytes`
  (`PrintMark-PdfRenderer-Cancellation-BeforeSave`): the token is live while the three pages are announced and drawn,
  and an internal seam (the `Checkpoint` of the `CompileControl`, `null` in every real compilation) cancels it when the
  check after the last page is reached. The rendering ends with an `OperationCanceledException` and no bytes, all three
  pages were announced, and the check is the only checkpoint reached; the same rendering with no cancellation reaches
  the check once, after the report of the last page, and returns bytes. The check that follows the report of a page
  cannot stand in for it, because the seam does not cancel before the last page is drawn, and without the check the
  rendering returns bytes and the test fails.
