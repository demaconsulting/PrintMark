## PdfKit Verification

This document provides the verification evidence for the PdfKit Shared Package. Requirements for this Shared Package are
defined in the PdfKit Shared Package Requirements document (`docs/reqstream/shared/pdf-kit.yaml`).

### Verification Approach

PdfKit is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through tests
of this repository that use the real package, never a mock or test double. The font features are proven by the tests in
`test/OtsSoftwareTests/LiberationFontsTests.cs`, which load the bundled fonts, check their coverage, measure text, and
save a PDF document and read it back with the text extractor of PdfKit. The features used for drawing, tagging, links,
metadata, the accessibility check, and reproducibility are proven by the tests of the Rendering units
(`PdfRendererTests`, `StructureTaggerTests`), of the Compiler unit, and of the system (`PrintMarkLibraryTests`), which
render documents and read the files back with PdfKit's own readers (text extraction, logical structure, annotations, and
the accessibility checker). The tests prove that PrintMark gets what it needs from the package; they do not re-verify
the internals of the package.

### Test Scenarios

**Embedded Fonts** (`PrintMark-Shared-PdfKit-EmbeddedFonts`): fonts load (and PdfKit would refuse a font whose license
forbids embedding), coverage is reported per character, text widths are measured, and a saved document holds embedded
subsets from which the text is extracted again. Tested by
`LiberationFonts_Load_EachFace_LoadsAsEmbeddableSubsettableFont`,
`LiberationFonts_Coverage_EachFace_CoversLatinPunctuationAndBullets`,
`LiberationFonts_Coverage_UncoveredCharacters_AreReportedUnmapped`,
`LiberationFonts_Metrics_Widths_ScaleWithSizeAndDifferByStyle`, and
`LiberationFonts_Embed_AllFaces_SavedDocumentKeepsSubsetFontsAndExtractableText`.

**Page Content** (`PrintMark-Shared-PdfKit-PageContent`): pages have the requested media box, text appears at the
positions drawn (the letters read back have the expected positions), position adjustments move the following words by
the adjustment, and filled rectangles appear where they were drawn. Tested by
`PdfRenderer_Render_TextLine_DrawsTextAtLayoutPosition`, `PdfRenderer_Render_JustifiedLine_WidensEachSpaceByExtraSpace`,
`PdfRenderer_Render_FillAndRule_AreDrawnAsArtifactRectangles`, and
`PrintMarkLibrary_PageSize_A4AndLetter_ProduceMatchingMediaBoxes`.

**Tagged Structure** (`PrintMark-Shared-PdfKit-TaggedStructure`): nested elements of standard types appear in the
logical structure read back, in the order of the content, an element that is open across pages is one element, drawn
content is either tagged or an artifact, and a document with open elements is refused until they are ended. Tested by
`StructureTagger_Enter_NestedNode_OpensPathOutermostFirst`,
`StructureTagger_Finish_OpenElements_AreEndedAndDocumentCanBeSaved`,
`PdfRenderer_Render_ParagraphOverPageBreak_IsOneElementOnTwoPages`, and
`PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker`.

**Link Annotations** (`PrintMark-Shared-PdfKit-LinkAnnotations`): the annotation opens the address, carries its
description, lies where it was placed, and is part of the link element. Tested by
`PdfRenderer_Render_Link_HasAnnotationInsideLinkElement`,
`PdfRenderer_Render_WrappedLink_IsOneElementWithAnAreaPerLine`, and
`PrintMarkLibrary_Hyperlinks_AbsoluteLink_ProducesLinkAnnotation`.

**Document Metadata** (`PrintMark-Shared-PdfKit-DocumentMetadata`): the information dictionary, the XMP metadata (kept
and extended by the PDF/UA identification, with the title added), and the language read back as written. Tested by
`PdfRenderer_Render_Metadata_IsWrittenToInfoAndXmp`,
`PdfRenderer_Render_NoOptionalMetadata_WritesNoDatesAndNoOptionalFields`, and
`PrintMarkLibrary_Metadata_Options_AreWrittenToInfoAndXmp`.

**Accessibility Checker** (`PrintMark-Shared-PdfKit-AccessibilityChecker`): the checker finds nothing in a compiled
document and reports issues for a file without tags, title, and language. Tested by
`PrintMarkCompiler_CheckAccessibility_Findings_AreWarnings` and
`PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker`.

**Deterministic Output** (`PrintMark-Shared-PdfKit-DeterministicOutput`): two renderings of one layout, and two
compilations of one input, give identical bytes, and no date is in the file unless one is set. Tested by
`PdfRenderer_Render_SameLayout_GivesIdenticalBytes` and
`PrintMarkLibrary_Deterministic_SameInputTwice_GivesIdenticalBytes`.
