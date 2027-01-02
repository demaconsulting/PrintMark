### FontLibrary Verification

This document describes the unit-level verification strategy for the `FontLibrary` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/FontLibraryTests.cs`, and, for the opt-in installed fonts, in
`Layout/FontLibrarySystemFontTests.cs` (see *Installed fonts* below). The Fonts Shared Package (the faces, the family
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
  the three Liberation families first and Montserrat last.
- `FontLibrary_Resolve_Montserrat_FourStylesAreTheRealFaces` and
  `FontLibrary_Resolve_NotoSans_FourStylesAreTheRealFaces`: the regular, bold, italic, and bold italic requests of
  Montserrat (also in other case) and of Noto Sans each give the face of the family with the weight 400 or 700 and the
  slant that was asked for (the face of the font package, not the regular face for every style), and the same instance
  again.
- `FontLibrary_Measure_Montserrat_IsMeasuredWithItsOwnWidths`: a sentence in Montserrat is wider than in Liberation
  Sans, so the faces are measured with their own advance widths.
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
  apart) give, for a face that is missing, the face by the matching of CSS Fonts Level 4: the slant that was asked for
  first, then the nearest weight (bold italic with regular, bold, and italic gives italic; italic with regular and bold
  italic gives bold italic; bold italic with regular and bold gives bold, because the family has no italic face); an
  upright request never gives an italic face while the family has an upright face (bold with regular and bold italic
  gives regular); a face that the family has is returned as asked.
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

##### Installed fonts (`Layout/FontLibrarySystemFontTests.cs`)

The installed fonts are opt-in, and the tests never look at the fonts of the machine that runs them. The installed faces
are the faces of four fixture fonts (`Fixtures/Fonts/PrintMarkTest*.ttf`, drawn from scratch by
`Fixtures/Fonts/make_script_fonts.py`, described in `Fixtures/Fonts/README.md`) that the tests give to `SystemFonts`
through its face source, listed in an order that is not the stable order: a regular and a bold face of the family
"PrintMark Test Scripts" (embeddable, with a CJK ideograph, a second ideograph, a Hangul syllable, a Thai letter, a
Devanagari letter, an Arabic letter, and the letter A that the bundled fonts have too), a face of the family "PrintMark
Test Locked" whose license flag forbids embedding (it sorts before the first family and has the first ideograph and a
third one), and a face of the family "PrintMark Test Broken" whose header and character map are well formed but whose
outlines are damaged, so that PdfKit refuses to load it (it sorts first and has the first ideograph and a fourth one). A
source that counts its calls and fails proves what is not read. A fixture that was a mere stub would prove nothing, so
the unit tests check the family and the character of the face that was chosen, not only that nothing is reported.

- `FontLibrary_SystemFonts_Off_UncoveredCharacterStaysMissing` (`PrintMark-FontLibrary-SystemFontsOptIn`): a library
  without installed fonts replaces the ideograph by `?`, reports it as missing, draws nothing with an installed face,
  and has an empty report.
- `FontLibrary_SystemFonts_BundledTextOnly_NeverReadsTheSource` (`PrintMark-FontLibrary-SystemFontsOptIn`,
  `PrintMark-FontLibrary-SystemFontReport`): a library with installed fonts whose source fails when it is read, given
  Latin text, symbols of the chain, and a no-break space, never reads the source and reports nothing.
- `FontLibrary_SystemFonts_UncoveredCharacter_IsDrawnWithTheInstalledFace` (`PrintMark-FontLibrary-SystemFonts`): the
  ideograph is kept, the text splits into the bundled face, the installed fixture face, and the bundled face, the
  installed face can show the character, and the width counts it.
- `FontLibrary_SystemFonts_CharacterBothHave_BundledFaceWins` (`PrintMark-FontLibrary-SystemFonts`): the letter A, which
  the bundled fonts and the fixture both have, stays one bundled stretch, measures as without installed fonts, and
  reports nothing.
- `FontLibrary_SystemFonts_CustomFamily_WinsAndTheInstalledFaceDrawsTheRest` (`PrintMark-FontLibrary-SystemFonts`): in a
  custom family of the theme the ASCII text is drawn with the custom face and the ideograph with the installed face, and
  only the installed face is reported.
- `FontLibrary_SystemFonts_FaceThatForbidsEmbedding_IsSkipped` (`PrintMark-FontLibrary-SystemFontsEmbeddable`): the face
  whose license flag forbids embedding is never used although its family sorts first: the ideograph that both have is
  drawn with the other fixture, the ideograph that only the locked face has stays `?` and is reported as missing, and
  the report never names the locked file.
- `FontLibrary_SystemFonts_FaceThatCannotBeLoaded_IsSkipped` (`PrintMark-FontLibrary-SystemFontsEmbeddable`): the face
  that PdfKit refuses is skipped without an error, the next face that has the character is used, and the character that
  only the broken face has stays missing.
- `FontLibrary_SystemFonts_UsedTwice_IsReportedOnce` (`PrintMark-FontLibrary-SystemFontReport`): two characters used
  several times through measuring and splitting give one information note `PM0046` that names the family and the file
  name without a folder, lists both characters in order, and says that the document depends on the machine.
- `FontLibrary_SystemFonts_BoldText_PrefersTheBoldFace` (`PrintMark-FontLibrary-SystemFonts`,
  `PrintMark-FontLibrary-SystemFontReport`): bold text takes the bold face of the family and regular text the regular
  one, and the two faces are reported separately.
- `FontLibrary_SystemFonts_OtherListingOrder_GivesTheSameChoice` (`PrintMark-FontLibrary-SystemFontsEmbeddable`): the
  same faces listed in another order and with a repeat give the same stable order, the same choices, and the same
  report, also on a second run.
- `SystemFonts_Faces_KeepEmbeddableFacesInStableOrderAndReadTheSourceOnce`: the snapshot drops the face that forbids
  embedding, orders the rest by family, then regular before bold, and calls the source once however often it is read.
- `SystemFonts_ScriptOf_Character_NamesTheScriptOrNothing` (`PrintMark-BlockLayouter-MissingGlyphHint`): CJK, kana,
  Hangul, Thai, Devanagari, Arabic, Hebrew, and the other Indic scripts are named, and a private-use character, a
  combining mark, an emoji, a check mark, and a Latin letter are of no script.

The use of the installed fonts by the layout is verified by
`LayoutSubsystem_Paginate_SystemFonts_InstalledFaceDrawsOnlyTheUncoveredCharacter` (see *Layout Subsystem
Verification*), the message of the missing character by
`BlockLayouter_MakeShowable_MissingCharacterOfAScript_SuggestsInstalledFontsOnlyWhenOff` (see *BlockLayouter
Verification*), and the option, the report, PDF/A, and the accessibility checker through the compiler by the tests
`PrintMarkCompiler_SystemFonts_*` (see *Compiler Verification*). The Fonts features that the unit relies on are verified
by `Fonts_SystemFonts_FaceFromFileAndInstalledCatalog_ReportFileEmbeddingAndCoverage` (see *Fonts Integration
Verification*).

##### Theme fallback fonts (`Layout/FontLibraryThemeFallbackTests.cs`)

The fallback fonts of the theme (`typography.fallback-fonts`) are verified with the fixture
`Fixtures/Fonts/PrintMarkTestCjk-Regular.ttf`, a subset of 14 characters of Noto Sans JP (SIL Open Font License 1.1,
renamed "PrintMark Test CJK", made by `Fixtures/Fonts/make_cjk_font.py` and described in `Fixtures/Fonts/README.md`),
loaded through `CustomFonts.Load` as the family "Cjk" of a theme, and with the script fixtures as a second theme font
and as installed fonts. The font files are real fonts, so the width, the embedding, and the text mapping are proved with
a real CJK outline, not with a stub.

- `FontLibraryWeightTests.cs` (`PrintMark-FontLibrary-FaceWeights`):
  `FontLibrary_Resolve_MontserratWeightItHas_ReturnsThatFace` (300, 400, 700, and 800 give the face of that weight and
  keep the request), `_MontserratWeightItLacks_ReturnsNearestFace` (100, 200, and 350 give Light, 500 Regular, 600 Bold,
  750 and 900 ExtraBold, the weight that was asked for is kept), `_FamilyWithRegularAndBold_ReturnsTheNearerOfTheTwo`
  (Liberation and Noto Sans give the regular face for 500 or less and the bold face from 501 up),
  `_MontserratItalicWeights_ReturnsItalicFaces`, `_BoldFlagAndWeight_ReturnSameInstance` (the bold flag and 700, and the
  regular flag and 400, for a family and for a list, give the same instance), `FontFace_Bold_FollowsTheRequestedWeight`
  (599 is not bold, 600 is), `FontLibrary_ResolveList_WeightInFamilyList_PicksTheFaceOfTheFirstKnownFamily`, and
  `FontLibrary_Resolve_WeightOutsideTheScale_Throws` (0, -5, and 1001 for `Resolve` and `ResolveList`).
- `FontLibraryCustomWeightTests.cs` (`PrintMark-FontLibrary-CustomFontWeights`; the files are the real Montserrat faces
  written to a scratch folder): `FontLibrary_Resolve_CustomFamilyWithWeightSlots_GivesTheFaceOfTheNearestSlot` (a family
  with regular, light, semi-bold, and extra-bold slots: 300 and 100 give light, 400 and 500 regular, 600 the semi-bold
  slot, 700, 800, and 900 the extra-bold slot, the font of the slot by identity),
  `CustomFonts_Load_WeightSlot_DecidesTheWeightWhateverTheFileSays` (a light file in the `black` slot is the face of the
  weight 900), `FontLibrary_Resolve_CustomFamilyWithItalicWeightSlots_GivesItalicFacesFirst`,
  `CustomFonts_FacesOf_WeightSlots_AreInWeightOrderUprightFirst` (a repeated family counts once),
  `CustomFonts_Load_BadWeightSlotFile_IsReportedAndTheFamilyStaysUsable` (a junk light file is one error, the other
  faces of the family load, and a family with a junk regular file is not defined), and
  `FontSpec_Equality_ComparesTheFilesOfTheOtherWeightsByValue`.
- `FontLibraryFaceFallbackTests.cs` (`PrintMark-FontLibrary-FaceNotAvailable`; the bundled families, and custom families
  made from the real Montserrat Regular face or a junk file in a scratch folder):
  `FontLibrary_FaceFallbackReport_NoRequest_IsEmpty`; `_WeightTheFamilyLacks_IsOneWarningThatNamesBothFaces` (Noto Sans
  at 300 gives one Warning `PM0052` with no source and no line (the library knows no theme) whose text is "The font
  'Noto Sans' has no Light face; its Regular face is used instead." plus the advice, and the face that is drawn is the
  Regular one); `_ItalicTheFamilyLacks_NamesTheItalicFaces` (Montserrat Light italic gives "no Light Italic face; its
  Italic face", and Extra-Bold italic gives "no Extra-Bold Italic face; its Bold Italic face");
  `_WeightWithoutKeyword_IsNamedByItsNumber` (350 upright and italic in Liberation Sans);
  `_SameRequestManyTimes_IsReportedOnce` (500 rounds through a family name and through a family list give one warning);
  `_ExactAndSubstitutedRequestForTheSameFace_OnlyTheSubstituteIsReported`;
  `_DistinctRequests_AreReportedOnceEachInASortedOrder` (five requests, asked twice and out of order, give five warnings
  sorted by family, weight, and slant); `_OrderOfTheRequests_DoesNotChangeTheReport` (two libraries asked in opposite
  orders give the same messages); `_StandardCasesOfBundledFamilies_ReportNothing` (regular, bold, italic, and bold
  italic by the flags and by 400 and 700, for a family name and a family list, for Liberation Sans, Serif, and Mono,
  Noto Sans, Montserrat, and the common names `Arial` and `monospace`); `_MontserratFaces_ReportNothing` (300, 400, 700,
  and 800 upright and 400 and 700 italic); `_LiberationMonoLight_IsReportedAndBoldIsNot` (the bold theme on a bundled
  family is exact and 300 is not); `_CustomFamilyWithoutBold_IsReportedUntilTheFaceIsDeclared` (a family with a regular
  file only is reported under its own name, in weight and slant order, for bold, italic, and bold italic, and a family
  that names the regular file for those slots is not); `_UnusableFamily_IsNotReported` (a junk file: the stand-in face
  is drawn and nothing is reported); `_UnusableFamilyThenTheStandIn_StillReportsTheRealRequest` (the stand-in request
  first does not hide the same request for Liberation Sans); `_GlyphsFromAnotherFamilyOfTheChain_ReportNothing` (Greek,
  an arrow, and an emoji in Montserrat Light text are drawn by other families, `Split` gives more than one stretch,
  nothing is reported); `_ListRequests_AreNeverReported` (the text of a picture asks through `ResolveList`: 300 for an
  unknown list, 600 for `sans-serif` and `monospace`, Light Italic for `monospace`, 900 italic for a Noto Sans list, and
  Montserrat 100 italic give the nearest faces, the unknown list gives Liberation Sans, and the report is empty);
  `_ListRequestNextToStyleRequest_DoesNotChangeTheReport` (a list request before, between, and after the request of a
  style for Liberation Mono Light gives the one warning that the style alone gives, with the same message);
  `_StyleOfTheTheme_IsNamedInTheMessageAndTheLocation` (a record that names Light `Arial` in `style 'heading-1'`, key
  `weight`, line 12 of `brand.theme.yaml` makes the request for Liberation Sans 300 report "(theme 'brand.theme.yaml',
  style 'heading-1', key 'weight')" before the advice, with that file and line as the source and line, once for two
  requests); `_StyleOrder_DecidesWhichStyleIsNamedAndDerivedTextNamesItsStyle` (the first of two styles that ask for the
  same face is named, two libraries asked in opposite orders give the same messages, and emphasis in a Light Noto Sans
  style is named by that style with ", for its strong or emphasized text" and the line of its key); and
  `_SpanClassWithoutFamily_IsNamedAndUnknownRequestHasNoPlace` (a span class that asks for 300 without a family is named
  for Noto Sans, and a request that no style states has no place, source, or line).
  `FontWeight_FaceName_WeightAndSlant_ReturnsTheNameOfTheFace` (in `FontWeightTests.cs`) proves the names of the faces.
- `FontLibrary_ThemeFallback_Runs_LatinKeepsTheStyleFontAndCjkUsesTheThemeFont`
  (`PrintMark-FontLibrary-ThemeFallbackFonts`): A sentence of Latin words and five ideographs (Japanese U+65E5 U+672C
  U+8A9E and Chinese U+4E2D U+6587) splits into five stretches, the
  Latin ones with the style face (the same instance as the primary face) and the Japanese and Chinese words with the
  theme face; nothing is replaced or missing, every character of a stretch can be shown by its face, and the width
  counts the ideographs.
- `FontLibrary_ThemeFallback_NotNamed_BehavesAsBefore` (`PrintMark-FontLibrary-ThemeFallbackFonts`): a plain library, a
  library whose custom font is defined but not named, an empty list, a name that nothing defines, and a list with no
  custom fonts all replace the five characters by `?` and report them, and `HasThemeFallbackFonts` is false.
- `FontLibrary_ThemeFallback_CharacterOfABundledFont_IsNeverDrawnWithAThemeFont`
  (`PrintMark-FontLibrary-ThemeFallbackFonts`): with two theme fonts, one of which has the letter A that the bundled
  fonts have, a check mark, an accented letter, an arrow, and the letter A are drawn with bundled faces and only the
  ideograph with the theme font.
- `FontLibrary_ThemeFallback_TwoFontsWithTheCharacter_TheFirstListedWins` (`PrintMark-FontLibrary-ThemeFallbackFonts`):
  an ideograph that both theme fonts have is drawn with the font listed first (in both orders of the list), and a
  character that only one has is drawn with that one.
- `FontLibrary_ThemeFallback_WithInstalledFonts_InstalledFontDrawsOnlyWhatTheThemeFontLacks`
  (`PrintMark-FontLibrary-ThemeFallbackFonts`): an ideograph that both the theme font and an installed (fixture) font
  have is drawn with the theme font, a Hangul syllable that only the installed font has with the installed font, a
  private-use character stays `?`, and the report of installed fonts names only the Hangul syllable.
- `FontLibrary_ThemeFallback_CoveredByTheThemeFont_NeverReadsTheInstalledFonts`
  (`PrintMark-FontLibrary-ThemeFallbackFonts`): with installed fonts on and a source that fails when read, text that the
  theme font covers never reads the source.
- `FontLibrary_ThemeFallback_BoldWithOnlyARegularFace_UsesItAndTheFamilyAsPrimaryIsItself`
  (`PrintMark-FontLibrary-ThemeFallbackFonts`): bold italic text draws an ideograph with the regular face of the theme
  font, and text whose style font is the fallback family itself draws its ideograph with that primary face.
- `FontLibrary_ThemeFallback_CharacterNoFontHas_IsStillReplaced` (`PrintMark-FontLibrary-ThemeFallbackFonts`): a
  character that no font has stays `?` and is reported next to the ideograph that is drawn, and a no-break space is
  kept.
- `FontLibrary_ThemeFallback_SameInput_GivesTheSameStretchesAndWidths` (`PrintMark-FontLibrary-ThemeFallbackFonts`): two
  libraries made from the same fonts give the same stretches, faces, and width.
- `FontLibrary_ThemeFallback_UnusableFamily_ContributesNothingAndIsReportedOnce`
  (`PrintMark-FontLibrary-ThemeFallbackFontsUnusable`): a family whose file does not exist gives one `PM0018` error when
  the fonts are loaded and nothing to the chain; the library with only that family replaces the ideograph, and the
  library with the family and a working one draws it.
- `FontLibrary_ThemeFallback_DamagedFontFile_IsReportedAndTheNextFontStillDraws`
  (`PrintMark-FontLibrary-ThemeFallbackFontsUnusable`): the damaged fixture is reported as a font problem and never
  draws, the next font draws the ideograph, and the character that only the damaged font has is `?`.

The use of the fonts by the layout is verified by
`LayoutSubsystem_Paginate_ThemeFallbackFonts_DrawBodyTableAndFurnitureWithTheThemeFont` (see *Layout Subsystem
Verification*), the message by `BlockLayouter_MakeShowable_ThemeFallbackFonts_*` (see *BlockLayouter Verification*), and
the compilation, SVG text, PDF/A, and the accessibility checker by the tests `PrintMarkLibrary_FallbackFonts_*` and
`PrintMarkCompiler_ThemeFallbackFonts_*` (see *Compiler Verification*).

##### Host fallback fonts (`Layout/CustomFontsHostFallbackTests.cs`)

The fonts that a host gives as bytes (`CompileOptions.FallbackFonts`) are loaded by `CustomFonts.LoadHost`, combined
with the theme fonts by `WithHostFallback`, and placed in the chain after the theme fonts. The fixtures are the same as
above and no new binary is added: `PrintMarkTestCjk-Regular.ttf` (3,880 bytes; the font table says `fsType` 0, family
"PrintMark Test CJK", and a license name of the SIL Open Font License 1.1; the license text and the reserved-name notice
of Noto Sans JP are in `Fixtures/Fonts/OFL-LICENSE.txt`), the CFF font, the script fixtures (regular and bold, one
declared family), `PrintMarkTestLocked-Regular.ttf` (forbids embedding), and `PrintMarkTestBroken-Regular.ttf` (damaged
outlines).

- `FontFallbackChain_HostFaces_RelabeledFamilyIsOneStageAndNeverJoinsABundledFamily` (the spike that the design rests
  on, written before the implementation; `PrintMark-FontLibrary-HostFallbackFonts`): the regular and bold script faces
  get the family `host-fallback: PrintMark Test Scripts` and the weights of their files (400 and 700), the chain has one
  stage more than the standard chain, a regular request gets the regular face of that stage and a bold request the bold
  face, and the stage is the last one.
- `CustomFonts_LoadHost_FacesAreNotFamilies` and
  `CustomFonts_Relabel_FontDeclaringABundledFamily_NeverJoinsTheBundledStage`
  (`PrintMark-FontLibrary-HostFallbackFonts`): a loaded host face is in `HostFallbackFaces` and has a PDF font but is
  not in `Faces`, `Families`, or `Contains` (by either name), a library over it resolves neither the declared nor the
  relabeled family (`Resolve` throws, `ResolveList` gives the bundled sans-serif face), and a face that declares the
  name of a bundled family, once relabeled and appended, adds exactly one stage after the unchanged stages of the
  bundled fonts.
- `FontLibrary_HostFallback_FacesOfOneFamily_BoldTextGetsTheBoldFace`, `_ThemeFontsComeBeforeHostFonts`,
  `_DrawsOnlyWhatNothingEarlierHas`, and `FontLibrary_FallbackChain_WithoutHostFonts_HasNoHostStage`
  (`PrintMark-FontLibrary-HostFallbackFonts`): regular text gets the regular host face and bold text the bold one; an
  ideograph that a theme font and a host font both have is drawn with the theme font and a Hangul syllable only the host
  font has with the host font; a check mark stays with the bundled fonts, ideographs go to the host font, and a
  character that nothing has is replaced and reported; and `HasHostFallbackFonts` and the `FallbackChain` accessor (the
  handle that issue #82 will use) say that the chain has exactly one host stage more, or none.
- `CustomFonts_LoadHost_CffFont_Loads`, `_LockedFont_IsReportedAndSkipped`, `_BrokenFont_IsReportedAndSkipped`,
  `_EmptyAndGarbageContent_AreReported`, `_FontOverTheLimit_IsReported`, and
  `CustomFonts_WithHostFallback_DoesNotChangeTheInstanceItIsCalledOn`
  (`PrintMark-FontLibrary-HostFallbackFontsLoading`): a CFF font loads and is subset; each font that cannot be used is
  one `PM0018` Error whose source is the name, and the good font next to it still loads; a font one byte over the limit
  is refused and one at the limit loads; and the set a project shares is not changed by a combination (the same instance
  comes back when there is nothing to add).
