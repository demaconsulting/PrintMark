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
not match its name, a missing glyph for a required character, a character outside the coverage that is not reported as
unmapped in some face, a width that does not scale, differs between measurements, or differs between the characters of a
Mono face, a face that is not embedded as a subset of its own, or text that cannot be extracted from a saved document is
a failure.

### Test Scenarios

- `LiberationFonts_Load_EachFace_LoadsAsEmbeddableSubsettableFont` (`PrintMark-OTS-LiberationFonts-Faces`): all twelve
  faces load as TrueType fonts with many glyphs and are subsettable (PdfKit refuses a font whose license forbids
  embedding).
- `LiberationFonts_Load_EachFace_ReportsWeightMatchingItsStyle` (`PrintMark-OTS-LiberationFonts-Weights`): weight 700
  for the bold faces and 400 for the others.
- `LiberationFonts_Load_EachFace_PitchMatchesFamily` (`PrintMark-OTS-LiberationFonts-FixedPitch`): only the Mono family
  is fixed-pitch.
- `LiberationFonts_Coverage_EachFace_CoversLatinPunctuationAndBullets` (`PrintMark-OTS-LiberationFonts-Coverage`): every
  face maps U+0020 to U+007E, U+00A0 to U+00FF, the typographic quotes and dashes, the ellipsis, the three list bullets,
  the arrow, and the euro sign.
- `LiberationFonts_Coverage_EachFace_CoversBasicGreekAndCyrillic` (`PrintMark-OTS-LiberationFonts-GreekCyrillic`): every
  face maps the Greek capitals U+0391 to U+03A9 (except the unassigned U+03A2), the Greek small letters U+03B1 to
  U+03C9, and the Cyrillic letters U+0410 to U+044F.
- `LiberationFonts_Coverage_UncoveredCharacters_AreReportedUnmapped` (`PrintMark-OTS-LiberationFonts-Unmapped`): in
  every face an emoji, a check mark, and the replacement character have no glyph and text with an emoji cannot be
  encoded, while text made of covered characters can.
- `LiberationFonts_Metrics_Widths_ScaleWithSize` and `LiberationFonts_Metrics_BoldFaces_AreWiderThanRegularFaces`
  (`PrintMark-OTS-LiberationFonts-Metrics`): in every face the width of a sentence is positive and doubles with the
  size; in the Sans and Serif families bold is wider than regular and bold italic wider than italic.
- `LiberationFonts_Metrics_MonoFaces_GiveEveryCharacterTheSameWidth` (`PrintMark-OTS-LiberationFonts-MonoWidths`): in
  each of the four Mono faces narrow, wide, and mixed characters measure the same.
- `LiberationFonts_Metrics_Widths_AreDeterministic` (`PrintMark-OTS-LiberationFonts-MetricsRepeatable`): two loads of a
  face measure the same text the same.
- `LiberationFonts_Embed_EachFace_IsSavedAsSubsetOfTheFace` and
  `LiberationFonts_Embed_AllFaces_SavedDocumentHoldsOneSubsetPerFace` (`PrintMark-OTS-LiberationFonts-Embedding`): a
  document that uses one face embeds one font program whose name carries a six-letter subset tag and the PostScript
  name of that face and which is less than half the size of the font file; a document that uses all twelve faces
  holds twelve font programs, one tagged subset per face, and is far smaller than the twelve font files together.
- `LiberationFonts_Embed_AllFaces_TextIsExtractableFromSavedDocument` (`PrintMark-OTS-LiberationFonts-TextExtraction`):
  a line in each of the twelve faces, with a bullet, an accented letter, a Cyrillic letter, and a Greek letter, is
  extracted again from the saved and reopened document.

The license text and the provenance of the files are checked by review of the packed `licenses/thirdparty/` content and
the package assertions of the build, not by a test of the files in the repository.
