### FontLibrary Verification

This document describes the unit-level verification strategy for the `FontLibrary` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/FontLibraryTests.cs`. The Fonts Shared Package (the faces, the family
resolution, and the glyph fallback) and PdfKit are documented dependencies and are used for real, because the behavior
under test (which face, which width, which glyphs, which fallback) is the behavior of the real fonts; each test creates
its own `FontLibrary` so that no state is shared. The custom font tests use a small CFF OpenType font fixture
(`Fixtures/Fonts/PrintMarkTestCff-Regular.otf`, a derived work of a Liberation font that is described in
`Fixtures/Fonts/README.md`) and files made in a scratch folder, read through a trusted file scope that is a real
dependency. Nothing is mocked. The use of the unit by the system (a paragraph with symbols, a character that no face
has, and the same input twice) is verified by the system tests `PrintMarkLibrary_Fonts_*`.

#### Test Environment

No setup beyond the standard test runner; the fonts come from the NuGet packages of the Fonts Shared Package that the
library references, and the font fixture is copied to the output folder of the test project.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong family or style, a common name that does not resolve to a
bundled family, a width that is not proportional to the size or not additive or that differs from the sum of the widths
of the stretches of a text with symbols, a covered character reported as missing or an uncovered one reported as
covered, a symbol that a face of the chain has and that is replaced, a character that no face has and that is left in
the text, a kerning adjustment across a space, a space that leaves the face that was asked for, a custom family that
does not replace a bundled family of the same name or that is used as a fallback face, or a font problem that is not
reported or that stops the other faces from loading is a failure.

#### Test Scenarios

- `FontLibrary_Resolve_EachFamilyWeightAndSlant_ReturnsMatchingFace`: all twelve Liberation faces resolve to a face
  reporting the requested family, weight, and slant; only the fixed-pitch family is fixed-pitch.
- `FontLibrary_Resolve_SameFaceTwice_ReturnsSameInstance`: repeated requests give one instance, also through the default
  library.
- `FontLibrary_Resolve_FamilyNameInOtherCase_ReturnsTheBundledFace`: a family name in other case resolves to the
  canonical face.
- `FontLibrary_Resolve_UnknownOrNullFamily_ThrowsArgumentException`: an unknown family and a null family are rejected.
- `FontLibrary_BundledFamilies_ListsTheFamiliesOfTheStandardChain`: the families of the bundled chain are listed, with
  the three Liberation families first.
- `FontLibrary_BundledFamilies_CallerCannotChangeTheSharedList`: the list is a read-only view, not the backing array: an
  attempt to assign an element fails and the names and the resolution of families are unchanged.
- `FontLibrary_Measure_Text_ScalesWithSizeAndIsAdditiveAndRepeatable`: width doubles with the size, equals the sum of
  the widths of the parts, repeats, and is 0 for empty text.
- `FontLibrary_Measure_BoldAndMono_DifferByStyleAndPitch`: bold text is wider and the fixed-pitch family gives equal
  widths.
- `FontLibrary_LineMetrics_AscentDescentAndBaseline_ScaleAndCenter`: ascent and descent are positive and scale with the
  size, and the baseline offset centers the glyphs in a line box.
- `FontLibrary_CanShow_Characters_ReportsCoverage`: Latin, punctuation, bullets, and euro are covered by the face; an
  emoji, a check mark, and the replacement character are not covered by the face itself.
- `FontLibrary_Runs_MixedFaces_MeasureAndLineBreakAgree`: a paragraph with Latin text and symbols (a check mark, a
  cross, a warning sign, an arrow, and an emoji) splits into stretches of the faces that have the glyphs, white space
  stays on the face that was asked for, the measured width is the sum of the widths of the stretches, a word with a
  symbol is one word of the line breaker whose width is that sum, the lines fit the width, and justification widens
  only the spaces.
- `FontLibrary_MakeShowable_UncoveredCharacter_ReplacedAndReported`: a character that no face of the chain covers (the
  private-use code point U+E000) becomes one question mark and is reported, while a check mark, an arrow, and an emoji
  stay in the text and are not reported; showable text comes back as the same string, and white space that layout
  folds into spaces is left alone.
- `FontLibrary_MakeShowable_StandaloneUncoveredCombiningMark_BecomesQuestionMarkAndIsReported`: a combining mark that no
  face has becomes `?` and is reported at the start of a text and after a space, is dropped with a report after a shown
  character, and goes without a second `?` with a character that was replaced.
- `PrintMarkLibrary_Fonts_StandaloneUncoveredCombiningMark_IsQuestionMarkAndPM0035` (system test): a paragraph with such
  a mark at its start and after a space shows `?` in the file and reports one `PM0035` warning.
- `FontLibrary_IsBreakingWhitespace_Characters_ClassifiesBreakingAndNonBreaking`: spaces, tabs, and wide spaces are
  breaking white space; the non-breaking space and letters are not.
- `FontLibrary_Measure_Kerning_AppliesPairsInsideWordsButNeverAcrossSpaces`: with kerning a word with real pairs is
  narrower than without, a phrase measures as its words and spaces added, and a library without kerning gives the plain
  widths.
- `FontFace_Pieces_SplitsWordsAndSpaces` (in `Rendering/PdfRendererKerningTests.cs`): a text splits into its words and
  its single spaces, with nothing lost.
- `FontLibrary_Resolve_CustomFamily_WinsOverBundledAndFallsBackToNearestFace`: a custom family loaded from the CFF test
  font replaces a bundled family of the same name (found ignoring case), a family with only a regular face gives it for
  bold and italic requests (each wrapped as asked), and an unrelated bundled family is unaffected.
- `FontLibrary_Resolve_ThemeFontViaAdditionalFaces_WinsAndChainFillsItsGaps`: a theme font (the CFF test font, whose
  glyphs are ASCII only) wins over the bundled family of the same name, is the face of the primary run, and is never a
  fallback face; the characters that it lacks (a check mark, an accented letter, an arrow) are drawn with faces of the
  standard chain, and a request for another bundled family is unaffected.
- `FontLibrary_Resolve_PartialCustomFamily_FallsBackInTheDocumentedOrder` (eleven cases): families with a regular face
  and some of bold, italic, and bold italic (each face is a separate font, so the identity of the font tells them
  apart) give, for a face that is missing, the upright face of the same weight when an italic face was asked for (bold
  italic with regular and bold gives bold), the regular weight of the same slant (bold italic with regular and italic
  gives italic), and otherwise the regular face; an upright request never gives an italic face (bold with regular and
  bold italic gives regular); a face that the family has is returned as asked.
- `FontLibrary_CustomFonts_Load_UnusableFiles_AreReportedAndTheRestLoads`: a file that is not a font, a file that does
  not exist, and a family whose regular face is unusable are each an error that names the file, the family with a good
  regular face keeps it and the families without one are not defined.
- `FontLibrary_CustomFonts_Load_CollectionLicenseAndFormatProblems_AreReportedWithTheirSeverity`: a font collection
  (a file made from a Liberation font by wrapping it in a collection header with two faces), a font whose license
  forbids embedding (the license bits of the font set to restricted), and a web font (WOFF, which PdfKit does
  not support) are each an error that names the file and the reason; a font whose license forbids subsetting is
  defined and reported as information that it is embedded whole; the good CFF family still loads.
- `FontLibrary_Resolve_FamilyWhoseFontsFailedToLoad_FallsBackToTheBundledSansFace`: a family of the theme whose only
  font file is not a font is resolved (by any case) to the bundled sans-serif face of the requested weight and slant,
  the diagnostic of the failed load is kept, and a family that nothing defines is still rejected.
- `FontLibrary_CustomFonts_NullScope_ReportsFacesAndFallsBackToBundledFont`: loading two families with no file scope
  reports one `PM0018` error per named face (three), each saying that there is no file scope and naming the file,
  defines no family, and resolves both families to the bundled sans-serif face, with no exception.
- `PrintMarkCompiler_Compile_Resources_ThemeAssetsInMemory_FontAndImageAreUsed` and
  `PrintMarkCompiler_Compile_Resources_ThemeWithItsOwnResolver_FontAndImageAreUsed` (through the public compiler,
  `PrintMark-FontLibrary-CustomFontsResources`; see *Compiler Verification*): the custom font of a theme whose files are
  held in memory, or that the theme brings in a resolver of its own, is read through the resolver and used for the text,
  with no file and no diagnostic, while `FontLibrary_CustomFonts_Load_UnusableFiles_AreReportedAndTheRestLoads` shows
  that a file that the resolver cannot give is reported and the rest still loads.
- `PrintMarkLibrary_Fonts_MixedSymbolsParagraph_RendersWithoutPM0035AndEmbedsExpectedFaces` (system test,
  `PrintMark-FontLibrary-GlyphFallback`): a paragraph with Latin text, a check mark, a cross, a warning sign, an arrow,
  and an emoji compiles without a `PM0035`, the saved file embeds the fallback faces as subsets, and the text extracts
  again.
- `PrintMarkLibrary_Fonts_SameInputTwice_IsByteIdentical` (system test, `PrintMark-FontLibrary-GlyphFallback`): a
  document with symbols compiled twice gives identical bytes.
- `FontLibrary_Runs_ThemeFontWithoutSpace_DrawsTheSpaceWithAChainFace` (`PrintMark-FontLibrary-GlyphFallback`): with a
  theme font that has no space glyph, the stretches keep the space (drawn with the first chain face that has it), the
  width is the sum of the stretches, a no-break space stays, and the line breaker measures the spaces.
- `PrintMarkLibrary_Themes_FontWithoutSpace_KeepsTheWordSpacing` (system test, `PrintMark-FontLibrary-GlyphFallback`):
  body text in such a font keeps its word spaces in the file, with no diagnostic, and the line is as wide as measured.
- `PrintMarkLibrary_Fonts_JustifiedKernedParagraphWithSymbols_FillsTheLines` (system test,
  `PrintMark-FontLibrary-GlyphFallback`): justified, kerned text with symbols from other faces fills its lines to the
  right margin and never runs past it.
- `PrintMarkLibrary_Fonts_FallbackFaces_PdfAAndAccessibilityPass` (system test, `PrintMark-FontLibrary-GlyphFallback`):
  a document with symbols from the fallback faces is a clean PDF/A-3a, 3b, and 3u file and passes the accessibility
  checker.
