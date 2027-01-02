## PdfKit Verification

This document provides the verification evidence for the PdfKit Shared Package. Requirements for this Shared Package are
defined in the PdfKit Shared Package Requirements document (`docs/reqstream/shared/pdf-kit.yaml`).

### Verification Approach

PdfKit is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through tests
of this repository that use the real package, never a mock or test double. The tests are of two kinds:

- **Direct tests of the package** in `test/OtsSoftwareTests/`: `FontsTests.cs` loads the faces of the Fonts Shared
  Package in PdfKit, checks their coverage, measures text, and saves a PDF document and reads it back with the text
  extractor of PdfKit;
  `PdfKitTests.cs` builds small documents with PdfKit directly, introduces one defect at a time, and reads the saved
  files back with PdfKit's own readers (the accessibility checker, the logical structure, the text extractor, the
  outline, the page labels, the embedded files, the PDF/A checker, the annotations, and the document information). It
  also covers kerning, CFF subsets, PNG files, vector content, and the signature fields of the signing package.
- **Tests of the features through PrintMark**: the features used for drawing (including the vector drawings of figures),
  links, metadata, navigation, attachments,
  PDF/A, signature fields, and reproducibility are proven by the tests of the Rendering units (`PdfRendererTests`,
  `VectorPainterTests`, `StructureTaggerTests`), of the Compiler unit, and of
  the system (`PrintMarkLibraryTests`), which render documents and read the files back with the same readers.

The tests prove that PrintMark gets what it needs from the package; they do not re-verify the internals of the package.

### Test Environment

No setup beyond the standard test runner; the tests use only embedded font data and in-memory documents, and run on
every target framework. Equal bytes are asserted only between two files that are produced by the same runtime in the
same test run.

### Acceptance Criteria

All scenarios below pass on every target framework. A feature that does not read back as written, a defect that the
accessibility checker does not report, a document with an open element that is saved, a file with compression off that
is not larger or whose content differs, or two files that should be identical and are not, is a failure.

### Test Scenarios

**Embedded Fonts** (`PrintMark-Shared-PdfKit-EmbeddedFonts`): the TrueType fonts of the Fonts packages (Liberation and
Noto) load from the stream and face index of their faces as fonts that can be embedded and subset (and PdfKit would
refuse a font whose license forbids embedding). Tested by
`Fonts_Faces_LoadInPdfKitAndCoverageAgreesWithTheGlyphMapping`.

**Font Coverage** (`PrintMark-Shared-PdfKit-FontCoverage`): coverage is reported per character and agrees with the
coverage that the face reports, and the characters that a font lacks (a check mark, an emoji, and a private-use
character in every Liberation face) are reported as unmapped, while text of covered characters can be encoded. Tested by
`Fonts_Faces_LoadInPdfKitAndCoverageAgreesWithTheGlyphMapping` and
`Fonts_Liberation_UncoveredCharacters_AreReportedUnmappedByPdfKit`.

**Text Width** (`PrintMark-Shared-PdfKit-TextWidth`): text widths are measured, scale with the size, differ by style,
and are repeatable. Tested by `Fonts_Liberation_Metrics_WidthsScaleDifferByStyleAndAreRepeatable`.

**Font Subsets** (`PrintMark-Shared-PdfKit-FontSubsets`): a saved document holds an embedded subset of each font that it
uses (one tagged font program per face, much smaller than the font file; a document that uses all twelve Liberation
faces holds twelve subsets). Tested by `Fonts_Liberation_Embed_EachFaceIsSavedAsSubsetOfTheFace`.

**Text Extraction** (`PrintMark-Shared-PdfKit-TextExtraction`): the text that was drawn with the embedded fonts (every
Liberation face, and the Noto faces for a Vietnamese letter, a summation sign, a check mark, and an emoji) is extracted
again from the saved document. Tested by `Fonts_Embed_AllFaces_TextIsExtractableFromSavedDocument`.

**Page Content** (`PrintMark-Shared-PdfKit-PageContent`): pages have the requested media box, text appears at the
positions drawn (the letters read back have the expected positions), position adjustments move the following words by
the adjustment, and filled rectangles appear where they were drawn. A4 and Letter pages have media boxes of 595.28 by
841.89 and 612 by 792 points; text drawn at (72, 700) reads back starting at the left position given; an adjustment of
one em (1000 thousandths) after a word moves the next word by 12 points at the size of 12; and a red rectangle at (100,
100, 50, 20) is written with that position, size, and fill color. Tested by
`PdfKit_PageContent_PagesTextAdjustmentsAndRectangles_AreWrittenAsDrawn`,
`PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition`, `PdfRenderer_Render_JustifiedLine_WidensEachSpaceByExtraSpace`,
`PdfRenderer_Render_FillAndRule_AreDrawnAsArtifactRectangles`, and
`PrintMarkLibrary_PageSize_A4AndLetter_ProduceMatchingMediaBoxes`.

**Stream Compression** (`PrintMark-Shared-PdfKit-StreamCompression`): one document with many lines of text is saved
with compression on and off; both files open and give the same extracted text, and the file without compression is the
larger one. Tested by `PdfKit_Save_CompressionOnAndOff_GivesSameContentAndLargerFileWhenOff` and
`PrintMarkCompiler_Compile_CompressStreamsOff_GivesLargerFileWithSameContent`.

**Tagged Structure** (`PrintMark-Shared-PdfKit-TaggedStructure`): nested elements of standard types appear in the
logical structure read back, in the order of the content, and drawn content is either tagged or an artifact (an
accessible document passes the checker, which reports content that is neither). Tested by
`StructureTagger_Enter_NestedNode_OpensPathOutermostFirst`,
`PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker`, and
`PdfKit_AccessibilityChecker_AccessibleDocument_ReportsNothing`.

**Open Structure Elements** (`PrintMark-Shared-PdfKit-OpenStructureElements`): a paragraph element that is tagged on two
pages is one element in the structure read back, with content on both pages; saving a document that still has an open
element fails, and saving succeeds once every element is ended. Tested by
`PdfKit_Structure_ElementOpenAcrossPages_IsOneElementWithContentOnBothPages`,
`PdfKit_Save_OpenStructureElement_IsRefusedUntilItIsEnded`,
`PdfRenderer_Render_ParagraphOverPageBreak_IsOneElementOnTwoPages`, and
`StructureTagger_Finish_OpenElements_AreEndedAndDocumentCanBeSaved`.

**Link Annotations** (`PrintMark-Shared-PdfKit-LinkAnnotations`): the annotation opens the address, carries its
description, lies where it was placed, and is part of the link element. Tested by
`PdfKit_LinkAnnotations_UriLinkInsideLinkElement_IsReadBackWithAddressDescriptionAndRectangle`,
`PdfRenderer_Render_Link_HasAnnotationInsideLinkElement`,
`PdfRenderer_Render_WrappedLink_IsOneElementWithAnAreaPerLine`, and
`PrintMarkLibrary_Hyperlinks_AbsoluteLink_ProducesLinkAnnotation`.

**Document Metadata** (`PrintMark-Shared-PdfKit-DocumentMetadata`): the information dictionary, the XMP metadata (kept
and extended by the PDF/UA identification, with the title added), and the language read back as written, and the
preference to show the title is set. Tested by `PdfKit_DocumentMetadata_InformationLanguageAndXmp_AreReadBackAsGiven`,
`PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp`,
`PdfRenderer_Render_NoOptionalMetadata_WritesNoDatesAndNoOptionalFields`, and
`PrintMarkLibrary_Metadata_Options_AreWrittenToInfoAndXmp`.

**Accessibility Checker** (`PrintMark-Shared-PdfKit-AccessibilityChecker`): the issue set that the checker must report
is the following, each with the kind that PdfKit gives it, and each proven by a document that has exactly that defect
(`PdfKitTests.cs`):

- No structure tree: kind `NotTagged`, tested by
  `PdfKit_AccessibilityChecker_UntaggedDocumentWithoutTitleAndLanguage_ReportsEachProblem`.
- Content outside every tag and artifact: kind `UntaggedContent`, tested by
  `PdfKit_AccessibilityChecker_ContentOutsideTagsAndArtifacts_ReportsUntaggedContent`.
- No title: kind `MissingTitle`, tested by
  `PdfKit_AccessibilityChecker_UntaggedDocumentWithoutTitleAndLanguage_ReportsEachProblem` and
  `PdfKit_AccessibilityChecker_TaggedDocumentWithoutLanguageOrTitle_ReportsEach`.
- No document language: kind `MissingLanguage`, tested by the same two tests.
- First heading is not level 1, or a heading skips a level: kind `HeadingStructure`, tested by
  `PdfKit_AccessibilityChecker_FirstHeadingNotLevelOne_ReportsHeadingStructure` and
  `PdfKit_AccessibilityChecker_SkippedHeadingLevel_ReportsHeadingStructure`.
- Text drawn with a font that is not embedded: kind `FontNotEmbedded`, tested by
  `PdfKit_AccessibilityChecker_FontWithoutEmbedding_ReportsFontNotEmbedded`.
- Link annotation that is not part of the structure: kind `UnreferencedAnnotation`, tested by
  `PdfKit_AccessibilityChecker_AnnotationOutsideStructure_ReportsUnreferencedAnnotation`.

A document that is tagged, titled, in a language, has headings that start at level 1, embeds its fonts, and keeps its
annotations in the structure gives no issue (`PdfKit_AccessibilityChecker_AccessibleDocument_ReportsNothing`), and a
document compiled by PrintMark passes the checker
(`PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker`). Every issue has a message, and the Compiler
turns each issue into one warning (`PrintMarkCompiler_CheckAccessibility_Findings_AreWarnings`).

**Deterministic Output** (`PrintMark-Shared-PdfKit-DeterministicOutput`): on one runtime, saving one document twice
(with compression on and off), and building the same document twice from scratch and saving each, give identical bytes;
a document has no creation or modification date unless one is set, and a date that is set is read back and does not make
the output vary. The two independent builds are the evidence that nothing random or dependent on the clock is written;
that no value depends on the machine is not tested separately, because nothing machine-specific is part of the documents
that PrintMark writes (the producer is the name and the version of the library build, which is fixed for one build, and
the creation date is supplied by the caller). Bytes are not compared across runtimes, because the compression of
different .NET runtimes may differ; both files decode to the same content (the stream-compression scenario above).
Tested by `PdfKit_Save_SameDocumentTwice_GivesIdenticalBytes`,
`PdfKit_Save_IndependentBuildsOfSameContent_GiveIdenticalBytes`, `PdfKit_Save_DatesOnlyWhenSet_AndStillReproducible`,
`PdfRenderer_Render_SameLayout_GivesIdenticalBytes`, and
`PrintMarkLibrary_Deterministic_SameInputTwice_GivesIdenticalBytes`.

**Kerning** (`PrintMark-Shared-PdfKit-Kerning`): a word with kerning pairs (`AVATAR`) is measured narrower with
kerning than without, a word without pairs is measured the same, and the distance that the drawn word advances (read
back from the glyph positions of the saved file) equals the width measured with the same setting; kerning never reaches
across a space in the way PrintMark draws text. Tested by
`PdfKit_Kerning_MeasuredAndDrawnText_PairsNarrowWordsAndDrawingMatchesMeasure`,
`PdfRenderer_Render_KernedWord_DrawnAdvanceEqualsMeasuredWidth`, and
`PdfRenderer_Render_KernedText_NoKerningAcrossSpaces`.

**CFF Font Subsets** (`PrintMark-Shared-PdfKit-CffFontSubsets`): an OpenType font with CFF outlines is loaded, reports
the CFF outline format and that it can be subset, kerns (`GPOS` pairs), and is saved as a `CIDFontType0C` subset, so
that the whole file is far smaller than the font. Tested by
`PdfKit_FontSubsets_OpenTypeFontWithCffOutlines_IsKernedAndEmbeddedAsSubset`,
`PdfRenderer_Render_CffFont_KernedAndSubsettable`, and `PrintMarkLibrary_CustomCffFont_IsSubsetWithoutDiagnostic`.

**PNG Images** (`PrintMark-Shared-PdfKit-PngImages`): a plain PNG file is accepted with its size; a file with an alpha
channel, an interlaced file, and a palette file with a partly transparent entry are refused with the error code of
their reason (`image.png-alpha`, `image.png-interlaced`, and `image.png-palette-transparency`); a file with a damaged
checksum is refused as malformed; and decoded pixels make an image. A plain RGB file, a palette file, and a palette file
whose entry 0 is fully transparent are drawn on a page and the saved document is read back with the image extractor of
PdfKit: each image has the size, the bit depth 8, the color space (`DeviceRGB` or `Indexed`), and the one compression
filter of its file, its encoded data equals the `IDAT` data of the file byte for byte (the pass-through), and the
fully transparent palette entry is a color key mask. The PNG files are built by the test from scratch. Tested by
`PdfKit_Image_PngFiles_AcceptsPlainPngAndRefusesTheRestWithErrorCodes`,
`PdfKit_Image_PngFiles_AreEmbeddedAsTheyAreAndReadBackFromTheSavedDocument`,
`ImageLibrary_TryGetPicture_PngSubset_PassesThroughWhatPdfKitTakesAndDecodesTheRest`, and
`ImageLibrary_TryGetPicture_DamagedPng_ReportedAsDamaged`.

**Vector Content** (`PrintMark-Shared-PdfKit-VectorContent`, `-VectorShadings`, `-VectorImages`, `-VectorText`, and
`-VectorPdfA`): a figure element with alternative text and a bounding box is drawn with a clip, a flipping
transformation, a filled and stroked rectangle, a dashed rounded line, a circle with a translucent graphics state, and a
text with an embedded font at a text matrix, all inside the marked content of the figure; the saved document, opened
again, has the operators of the clip, the fill and stroke, the dash, the curves, the graphics state, the text object,
and the marked content, no image, the text `Label` extracted as text, and no finding of the accessibility checker or of
the PDF/A-3 checker. Tested by `PdfKit_ContentBuilder_VectorOperations_WriteTaggedPathsAndEmbeddedText`,
`VectorPainter_Draw_Path_PaintOperatorFollowsFillStrokeAndRule`,
`VectorPainter_Draw_Opacity_GraphicsStateInsideSavedStateAndShared`, `VectorPainter_Draw_Text_FontSizeMatrixAndText`,
and `PdfRenderer_Render_FigureVector_PdfA_NoFindings`.

**Named Destinations** (`PrintMark-Shared-PdfKit-NamedDestinations`) and **Outlines**
(`PrintMark-Shared-PdfKit-Outlines`): three pages with two named destinations and three outline items (one with a
child) are saved and read back; the items keep their titles, nesting, and open state, and each leads to the right page,
the named ones through their names. Tested by
`PdfKit_Navigation_OutlineAndNamedDestinations_AreWrittenAndResolvedOnReadBack`,
`NavigationSubsystem_Compile_Headings_WriteOutlineWithNumbersAndPages`, and
`NavigationSubsystem_Compile_CrossFileLink_GoesToNamedDestinationOnTheRightPage`.

**Page Labels** (`PrintMark-Shared-PdfKit-PageLabels`): a roman range, an arabic range that restarts at one, and a range
with a prefix give each of seven pages the expected label. Tested by
`PdfKit_PageLabels_RangesWithStylesPrefixAndStart_GiveEachPageItsLabel` and
`PageFlow_PageRuns_WriteLabelsAndCountPerRun`.

**Embedded Files** (`PrintMark-Shared-PdfKit-EmbeddedFiles`) and **PDF/A-3** (`PrintMark-Shared-PdfKit-PdfA3`): a file
is embedded with its name, media type, description, relationship, and fixed dates; read back it has the same bytes and a
valid checksum; the document that carries it is identified as PDF/A-3 with the level asked for, keeps its PDF/UA
identification, and passes the PDF/A checker. A document that claims PDF/A-3 but draws text with a standard font that is
not embedded is reported by the checker as a font that is not embedded (kind `FontNotEmbedded`, naming the font), and a
document with no PDF/A identification is reported as a missing identification (kind `MissingIdentification`). Tested by
`PdfKit_Attachments_EmbeddedFileAndPdfA3_AreReadBackAndPassTheChecker`,
`PdfKit_PdfA3_NonConformantDocuments_AreReportedByTheChecker`,
`PdfRenderer_Render_AttachmentsSources_AreEmbeddedAsAssociatedFiles`, and
`PdfRenderer_Render_PdfALevel_IdentifiesTheFileAndPassesTheCheckers`.

**Signature Fields** (`PrintMark-Shared-PdfKit-SignatureFields`): an empty signature field is a widget on the page that
it was added to, at its rectangle (left, bottom, right, and top all read back as given), is a signature field with its
name, and a second field of the same name is refused.
Tested by `PdfKit_Signing_EmptySignatureField_IsAWidgetOnThePageAndNamesAreUnique` and
`PrintMarkLibrary_SignatureFields_Enabled_AreOnTheSignatureLinesAndTagged`.

**Custom Properties** (`PrintMark-Shared-PdfKit-CustomProperties`): text properties written with `SetXmpProperty` (under
a namespace and prefix that the caller names) and entries written with `Info.SetCustomEntry` are read back exactly
(white space, markup characters, non-ASCII text, an emoji, and a line feed) and in the order of the packet, a property
is found only under its own namespace, and the title is unchanged. A document with a property, an entry, and the PDF/UA
identification passes the PDF/A checker at PDF/A-3 b and u with the extension schema description in the packet (the
order of `SetXmpProperty` and `EnablePdfA` being free); checked against PDF/A-1b, PDF/A-2b, and PDF/A-3b neither the
property nor the entry is a finding, and against PDF/A-4 the custom entry is reported as a forbidden feature while the
property alone is not. A file with a property and an entry that is signed afterwards verifies (every signature intact)
and reads both back. The refusals are an `ArgumentException`: a name that is not an XML name without a colon (`1a`, `a
b`, `a:b`, empty), a prefix that the library manages or that starts with `xml`, a namespace that is relative or managed,
a value with a carriage return, a control character, or a lone surrogate, and the nine standard keys of the information
dictionary; a tab, a line feed, an empty text, and a surrogate pair are accepted. Two documents that are built the same
way save to the same bytes, also when a value is set twice. Tested by
`PdfKit_CustomProperties_XmpAndInfo_AreWrittenAndReadBack`,
`PdfKit_CustomProperties_PdfA3_PassTheCheckerWithTheExtensionSchema`,
`PdfKit_CustomProperties_InfoEntriesAreFlaggedAtPdfA4OnlyAndXmpIsNot`,
`PdfKit_CustomProperties_BeforeSigning_AreKeptAndIntact`,
`PdfKit_CustomProperties_InvalidNamesAndValues_AreRefusedWithArgumentException`, and
`PdfKit_CustomProperties_Save_IsDeterministic`. The PDF library does not check a key of the information dictionary as a
PDF name (it accepted `a/b` and a name of 200 characters), so PrintMark checks the name before it asks.
