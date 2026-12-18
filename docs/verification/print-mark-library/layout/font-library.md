### FontLibrary Verification

This document describes the unit-level verification strategy for the `FontLibrary` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/FontLibraryTests.cs`. The bundled Liberation Fonts and PdfKit are
documented dependencies and are used for real, because the behavior under test (which face, which width, which glyphs)
is the behavior of the real fonts; each test creates its own `FontLibrary` so that no state is shared. The custom font
tests use a small CFF OpenType font fixture (`Fixtures/Fonts/PrintMarkTestCff-Regular.otf`, a derived work of a bundled
font that is described in `Fixtures/Fonts/README.md`) and files made in a scratch folder, read through a trusted file
scope that is a real dependency. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner; the bundled fonts are embedded in the library assembly, and the font fixture
is copied to the output folder of the test project.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong family or style, a width that is not proportional to the
size or not additive, a covered character reported as missing or an uncovered one reported as covered, a character
replaced that can be shown, a character left in the text that cannot be shown, a kerning adjustment across a space, a
custom family that does not replace a bundled family of the same name, or a font problem that is not reported or that
stops the other faces from loading is a failure.

#### Test Scenarios

- `FontLibrary_Resolve_EachFamilyWeightAndSlant_ReturnsMatchingFace`: all twelve faces resolve to a face reporting the
  requested family, weight, and slant; only the fixed-pitch family is fixed-pitch.
- `FontLibrary_Resolve_SameFaceTwice_ReturnsSameInstance`: repeated requests give one instance, also through the default
  library.
- `FontLibrary_Resolve_FamilyNameInOtherCase_ReturnsTheBundledFace`: a family name in other case resolves to the
  canonical face.
- `FontLibrary_Resolve_UnknownOrNullFamily_ThrowsArgumentException`: an unknown family and a null family are rejected.
- `FontLibrary_BundledFamilies_ListsTheThreeFamilies`: the three family names are listed.
- `FontLibrary_BundledFamilies_CallerCannotChangeTheSharedList`: the list is a read-only view, not the backing array: an
  attempt to assign an element fails and the names and the resolution of families are unchanged.
- `FontLibrary_Measure_Text_ScalesWithSizeAndIsAdditiveAndRepeatable`: width doubles with the size, equals the sum of
  the widths of the parts, repeats, and is 0 for empty text.
- `FontLibrary_Measure_BoldAndMono_DifferByStyleAndPitch`: bold text is wider and the fixed-pitch family gives equal
  widths.
- `FontLibrary_LineMetrics_AscentDescentAndBaseline_ScaleAndCenter`: ascent and descent are positive and scale with the
  size, and the baseline offset centers the glyphs in a line box.
- `FontLibrary_CanShow_Characters_ReportsCoverage`: Latin, punctuation, bullets, and euro are covered; an emoji, a
  snowman, and the replacement character are not.
- `FontLibrary_Substitute_ShowableText_ReturnsSameString`: showable text comes back as the same string with nothing
  reported.
- `FontLibrary_Substitute_UnshowableCharacters_AreReplacedByQuestionMarkAndReported`: unshowable characters, including
  one outside the basic plane, become one question mark each and are reported in order.
- `FontLibrary_Substitute_StatusSymbols_AreReplacedByLookAlikes`: check marks, crosses, and the warning sign become the
  substitutes in every bundled family, are reported as substituted, and the emoji selector that follows a replaced
  symbol is dropped without a report of its own.
- `FontLibrary_Substitute_LookAlikeMissingInFace_FallsBackToQuestionMark`: a symbol without a table entry becomes a
  question mark while a neighboring symbol with an entry is substituted.
- `FontLibrary_Substitute_StatusSymbolsWithoutLookAlikeInFace_BecomeQuestionMarksAndAreReported`: with a face that has
  neither the square root sign nor the multiplication sign (the ASCII-only CFF test font) a check mark and a cross
  become question marks and are reported as replaced with their own code points, none as substituted, while the warning
  sign still becomes `!`.
- `FontLibrary_Substitute_InvisibleFormatCharacters_AreDroppedOnlyWhenBreakOnlyOrPartOfASymbol`: the word joiner and
  the zero-width no-break space vanish without a report, a selector after a replaced symbol goes with it, and the same
  selector standing alone is replaced by a question mark and reported.
- `FontLibrary_Substitute_SelectorsAfterReplacedSymbol_AreDroppedEvenWhenTheFaceHasAGlyph`: with a custom family whose
  font has glyphs for the zero-width joiner and non-joiner (the bundled sans font loaded as a custom font), the ones
  behind a replaced symbol are dropped without a report (`?? x`), the ones behind a shown character and a joiner
  standing alone are kept because the face can show them, and only the two symbols are reported. (The bundled fonts have
  a glyph for U+200C and U+200D but none for U+FE0E and U+FE0F, so this case is the one where a selector or joiner of a
  replaced symbol had survived.)
- `FontLibrary_Substitute_BreakingWhitespaceAndNoCollection_LeavesWhitespaceAlone`: tabs, line feeds, and wide spaces
  survive and replacement works without a collection.
- `FontLibrary_Substitute_NullArguments_ThrowArgumentNullException`: null face and null text are rejected.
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
  (a file made from the bundled font by wrapping it in a collection header with two faces), a font whose license
  forbids embedding (the license bits of the bundled font set to restricted), and a web font (WOFF, which PdfKit does
  not support) are each an error that names the file and the reason; a font whose license forbids subsetting is
  defined and reported as information that it is embedded whole; the good CFF family still loads.
- `FontLibrary_Resolve_FamilyWhoseFontsFailedToLoad_FallsBackToTheBundledSansFace`: a family of the theme whose only
  font file is not a font is resolved (by any case) to the bundled sans-serif face of the requested weight and slant,
  the diagnostic of the failed load is kept, and a family that nothing defines is still rejected.
- `FontLibrary_CustomFonts_NullScope_ReportsFacesAndFallsBackToBundledFont`: loading two families with no file scope
  reports one `PM0018` error per named face (three), each saying that there is no file scope and naming the file,
  defines no family, and resolves both families to the bundled sans-serif face, with no exception.
