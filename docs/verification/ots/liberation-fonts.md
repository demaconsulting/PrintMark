## Liberation Fonts Verification

This document provides the verification evidence for the Liberation Fonts runtime OTS software item. Requirements for
this OTS item are defined in the Liberation Fonts OTS Software Requirements document
(`docs/reqstream/ots/liberation-fonts.yaml`).

### Verification Approach

The fonts are verified by integration tests in `test/OtsSoftwareTests/LiberationFontsTests.cs`. The test project embeds
the very font files that the library ships (linked from the library sources as embedded resources), so the tests read
exactly the shipped data and never depend on the working directory or installed fonts. The tests load each face through
PdfKit (the Shared Package that PrintMark uses for fonts), which validates the font completely and refuses fonts whose
license forbids embedding, and then assert on the properties PrintMark relies on. Vendor evidence is not used.

### Test Environment

No setup beyond the standard test runner; the tests use only the embedded font data and in-memory documents, and run on
every target framework.

### Acceptance Criteria

All scenarios below pass on every target framework. A face that is missing or fails to load, a weight or pitch that does
not match its name, a missing glyph for a required character, a width that does not scale or differs between
measurements, or a saved document that lacks an embedded subset or its extractable text is a failure.

### Test Scenarios

- `LiberationFonts_Load_EachFace_LoadsAsEmbeddableSubsettableFont`,
  `LiberationFonts_Load_EachFace_ReportsWeightMatchingItsStyle`, and `LiberationFonts_Load_EachFace_PitchMatchesFamily`
  (`PrintMark-OTS-LiberationFonts-Faces`): all twelve faces load as TrueType fonts with many glyphs, are subsettable,
  report weight 700 for bold and 400 otherwise, and only the Mono family is fixed-pitch.
- `LiberationFonts_Coverage_EachFace_CoversLatinPunctuationAndBullets` and
  `LiberationFonts_Coverage_UncoveredCharacters_AreReportedUnmapped` (`PrintMark-OTS-LiberationFonts-Coverage`): every
  face maps printable ASCII and Latin-1, typographic punctuation, the list bullets, an arrow, the euro sign, and Greek
  and Cyrillic letters; an emoji and the replacement character are reported as unmapped.
- `LiberationFonts_Metrics_Widths_ScaleWithSizeAndDifferByStyle` and `LiberationFonts_Metrics_Widths_AreDeterministic`
  (`PrintMark-OTS-LiberationFonts-Metrics`): widths double with the size, bold is wider than regular, the Mono family
  gives every character the same width, and two loads of a face measure the same.
- `LiberationFonts_Embed_AllFaces_SavedDocumentKeepsSubsetFontsAndExtractableText`
  (`PrintMark-OTS-LiberationFonts-Embedding`): a page that shows a line in each of the twelve faces is saved and read
  back; every line is extractable, the fonts are embedded as tagged subsets, and the document is far smaller than the
  twelve font files.

The license text and the provenance of the files are checked by review of the packed `licenses/thirdparty/` content and
the package assertions of the build, not by a test of the files in the repository.
