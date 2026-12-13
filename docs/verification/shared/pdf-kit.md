## PdfKit Verification

This document provides the verification evidence for the PdfKit Shared Package. Requirements for this Shared Package are
defined in the PdfKit Shared Package Requirements document (`docs/reqstream/shared/pdf-kit.yaml`).

### Verification Approach

PdfKit is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through tests
of this repository that use the real package, never a mock or test double. The font features are proven by the tests in
`test/OtsSoftwareTests/LiberationFontsTests.cs`, which load the bundled fonts, check their coverage, measure text, and
save a PDF document and read it back with the text extractor of PdfKit. The tests prove that PrintMark gets what it
needs from the package; they do not re-verify the internals of the package.

### Test Scenarios

**Embedded Fonts** (`PrintMark-Shared-PdfKit-EmbeddedFonts`): fonts load (and PdfKit would refuse a font whose license
forbids embedding), coverage is reported per character, text widths are measured, and a saved document holds embedded
subsets from which the text is extracted again. Tested by
`LiberationFonts_Load_EachFace_LoadsAsEmbeddableSubsettableFont`,
`LiberationFonts_Coverage_EachFace_CoversLatinPunctuationAndBullets`,
`LiberationFonts_Coverage_UncoveredCharacters_AreReportedUnmapped`,
`LiberationFonts_Metrics_Widths_ScaleWithSizeAndDifferByStyle`, and
`LiberationFonts_Embed_AllFaces_SavedDocumentKeepsSubsetFontsAndExtractableText`.
