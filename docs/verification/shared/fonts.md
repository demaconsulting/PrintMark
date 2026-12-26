## Fonts Verification

This document provides the verification evidence for the Fonts Shared Package. Requirements for this Shared Package are
defined in the Fonts Shared Package Requirements document (`docs/reqstream/shared/fonts.yaml`).

### Verification Approach

Fonts is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through tests
of this repository that use the real packages (the core package and the six data packages), never a mock or test
double. The tests are of two kinds:

- **Direct tests of the packages** in `test/OtsSoftwareTests/FontsTests.cs`: the tests call the Fonts API directly (the
  collections of the data packages, `FontFallbackChain`, `GlyphFallback`, `FontResolver`, and `FontFace`), and load the
  faces in PdfKit to prove that the faces can be measured, embedded, and read back. The test project references the
  packages at the versions of the library and reads the font data from the packages, so the tests read exactly the data
  that ships and never depend on the working directory or on the fonts installed on the machine. Vendor evidence is not
  used.
- **Tests of the features through PrintMark**: the use of the faces by layout (resolving faces, measuring and breaking
  text with fallback faces, replacing a character that no face has) and by the renderer (drawing and embedding one font
  for each face) is proven by the tests of the FontLibrary, SvgTranslator, BlockLayouter, and PdfRenderer units and by
  the system tests (`PrintMarkLibrary_Fonts_*`), which compile documents and read the files back with PdfKit.

The tests prove that PrintMark gets what it needs from the packages; they do not re-verify the internals of the
packages.

### Test Environment

No setup beyond the standard test runner; the tests use only the font data of the packages and in-memory documents, and
run on every target framework.

### Acceptance Criteria

All scenarios below pass on every target framework. A face that is missing, a license text or provenance that is
missing, a face whose license does not permit embedding, a weight or pitch that does not match its style, a missing
glyph for a required character, a symbol that no face of the chain covers, a private-use character that is reported as
covered, a space that leaves the primary face, a common name that does not resolve to a Liberation face or resolves to a
font of the machine, an added face that does not win, a face that is not equal to its copy, or two runs of the same
inputs that differ, is a failure.

### Test Scenarios

**Data Packages** (`PrintMark-Shared-Fonts-DataPackages`): the Liberation collection holds twelve faces in the families
Liberation Mono, Sans, and Serif, each in four distinct styles; the Noto Sans collection holds four faces (regular 400,
bold 700, italic, and bold italic); the other Noto collections hold Noto Sans Math, Noto Sans Symbols with Noto Sans
Symbols 2, and Noto Emoji; the Montserrat collection holds six faces of the one family (Light 300, Regular 400, Bold
700, ExtraBold 800, Italic, and Bold Italic); every face is a real font file. Tested by
`Fonts_DataPackages_EachCollection_ExposesItsFaces`.

**License Text and Provenance** (`PrintMark-Shared-Fonts-LicenseProvenance`): every collection returns the SIL Open Font
License text and a non-empty provenance document, and every face reports an embeddable license with the exact SPDX
expression of its package: `OFL-1.1-RFN` for every Liberation face and `OFL-1.1-no-RFN` for every Noto and Montserrat
face. Tested by
`Fonts_DataPackages_EachCollection_CarriesLicenseTextProvenanceAndEmbeddableFaces`. The packed files are checked by the
package assertions of the build (`.fileassert.yaml`): the tool package must hold, for each of the six data packages,
the provenance document and the license text (`LICENSE` and `AUTHORS` for Liberation, `OFL.txt` for each Noto and
Montserrat package)
in the folder of the package under `licenses/thirdparty/`, with the license wording, and nothing else there; the library
package must name the six data packages as dependencies.

**Face Styles** (`PrintMark-Shared-Fonts-FaceStyles`): weight 700 for the bold faces and 400 for the others, and only
the Mono family is fixed-pitch, in the Liberation faces; the Noto Sans faces have the weights 400 and 700, and the
Montserrat faces the weights 300, 400, 700, and 800 with two italics. Tested by
`Fonts_Liberation_EachFace_ReportsWeightSlantAndPitchOfItsStyle` and
`Fonts_DataPackages_EachCollection_ExposesItsFaces`.

**Weight Resolution** (`PrintMark-Shared-Fonts-WeightResolution`): a collection finds each Montserrat face by weight
and slant exactly (and the regular and bold faces by the flags), a weight that the family lacks (600, or 300 italic)
finds none; the resolver gives Light for 300 and 200, Regular for 400 and 500, Bold for 600, and ExtraBold for 800 and
900, the flags give the faces of the weights 700 and 400, and Noto Sans gives Regular for 300 and Bold for 600 and for
the bold flag with the italic flag Bold Italic. Tested by `Fonts_Collection_FindByWeight_FindsTheExactFaceOnly` and
`Fonts_Resolver_Weight_ChoosesTheNearestFace`.

**Montserrat Chain** (`PrintMark-Shared-Fonts-MontserratChain`): every code point that one of the six Montserrat faces
maps (all of the range up to U+10FFFF is tested) is also mapped by a face of the other five data packages. Tested by
`Fonts_Montserrat_NoCodePointsBeyondTheOtherBundledFonts`.

**Liberation Coverage** (`PrintMark-Shared-Fonts-LiberationCoverage`): every Liberation face covers U+0020 to U+007E,
U+00A0 to U+00FF, the typographic quotes and dashes, the ellipsis, the three list bullets, the arrow, the euro sign, the
Greek capitals U+0391 to U+03A9 (except the unassigned U+03A2) and small letters U+03B1 to U+03C9, and the Cyrillic
letters U+0410 to U+044F. Tested by `Fonts_Liberation_EachFace_CoversLatinPunctuationGreekAndCyrillic`.

**Metrics** (`PrintMark-Shared-Fonts-Metrics`): in every Liberation face the width of a sentence is positive, doubles
with the size, and is the same after the face is loaded again; in the Sans and Serif families bold is wider than regular
and bold italic wider than italic; in each of the four Mono faces narrow, wide, and mixed characters measure the same.
Tested by `Fonts_Liberation_Metrics_WidthsScaleDifferByStyleAndAreRepeatable`.

**Glyph Fallback** (`PrintMark-Shared-Fonts-GlyphFallback`): with the standard chain and Liberation Sans as the primary
face, a text with a check mark (U+2713), a cross (U+274C), a warning sign (U+26A0), an arrow (U+2192), a summation sign
(U+2211), or an emoji (U+1F600) between letters splits into covered runs whose run for the character is of a face that
covers it and whose lengths add up to the text; a private-use character (U+E000) is in a run that is not covered, and no
face of the chain covers it. Tested by `Fonts_Fallback_StandardChain_CoversSymbolsAndMarksPrivateUseUncovered`.

**Fallback White Space** (`PrintMark-Shared-Fonts-FallbackWhitespace`): in a text with symbols between spaces no space
is in a run of a fallback face, the runs are contiguous and cover the text, and a text without symbols is one covered
run of the primary face. Tested by `Fonts_Fallback_Whitespace_StaysOnThePrimaryFace`.

**Family Resolution** (`PrintMark-Shared-Fonts-FamilyResolution`): with the options of PrintMark, Arial, Segoe UI, and
`sans-serif` resolve to Liberation Sans, Times New Roman and `serif` to Liberation Serif, Courier New and `monospace` to
Liberation Mono, a list such as `"Segoe UI", Arial, sans-serif` to the first family that is found, weight and slant
select the face, and a list of names that nothing bundled has (although the machine may have Calibri or Consolas)
resolves to a bundled face and never to a font of the machine. Tested by
`Fonts_Resolver_CommonAliasesAndKeywords_ResolveToLiberationFaces`.

**Additional Faces** (`PrintMark-Shared-Fonts-AdditionalFaces`): a face added under the family name Arial wins over the
common name, a face added under the name Liberation Sans wins over the bundled family, both report the source
`AdditionalFace`, other names are unaffected, and no added face is in the faces of the chain or is chosen as a fallback
face. Tested by `Fonts_Resolver_AdditionalFaces_WinOverAliasesAndAreNeverFallback`.

**Faces from Bytes** (`PrintMark-Shared-Fonts-FacesFromBytes`): a face made from the bytes of a font file under another
family name and style reports them (and keeps the original family), two faces made from copies of the same bytes with
the same family and style are equal, have the same hash code, and are one entry of a dictionary, a face with another
family or style is different, the bytes read back are those of the font, and a copy of the font whose `fsType` forbids
embedding reports that it is not embeddable. Tested by
`Fonts_FaceFromBytes_WithFamilyAndStyle_IsEqualByDataFamilyAndStyleAndReportsEmbedding`.

**Use with PdfKit** (`PrintMark-Shared-Fonts-PdfKitInterop`): every face of the six collections loads in
PdfKit from its stream and face index as a subsettable font, and for a sample of characters (Latin, Greek, Cyrillic, a
dash, an arrow, a mathematical symbol, a check mark, a warning sign, a cross, an emoji, and a private-use character) the
coverage that the face reports equals whether PdfKit maps the character to a glyph other than the missing-glyph
placeholder; a document that uses all six Montserrat faces holds six subsets, each tagged with the name of its face,
and the text is extracted again. Tested by `Fonts_Faces_LoadInPdfKitAndCoverageAgreesWithTheGlyphMapping` and
`Fonts_Montserrat_Embed_EachFaceIsSavedAsSubsetOfTheFace`.

**Determinism** (`PrintMark-Shared-Fonts-Deterministic`): two independent chains and resolvers resolve the same request
to the same face, and a text with symbols, an emoji, and an uncovered character splits into the same runs with the same
faces, starts, lengths, and coverage, also when it is split again. Tested by
`Fonts_SameInputs_GiveSameRunsAndSameResolutions`.

**Installed Fonts** (`PrintMark-Shared-Fonts-SystemFonts`): a face made from a font file (a copy of a Liberation face in
a scratch folder) reports its path and file name, its family, the face index 0, an embeddable license, and that it
covers the letter A and neither an ideograph nor a private-use character; every face of the catalog of installed fonts
reports a path, a file name, and a family and answers the questions about embedding and coverage without throwing. Which
fonts the machine has is not asserted, so the test gives the same result on a machine without fonts. Tested by
`Fonts_SystemFonts_FaceFromFileAndInstalledCatalog_ReportFileEmbeddingAndCoverage`.

**Features of PdfKit through the faces**: the PdfKit requirements for fonts are proven with the faces of these packages
(see the PdfKit verification): the faces load as embeddable subsettable fonts, characters outside a Liberation face are
reported as unmapped by PdfKit, widths scale with the size, each face is saved as a subset with its own tagged name (a
document that uses all twelve Liberation faces holds twelve subsets), and text drawn with the Liberation, Noto Sans,
Noto Sans Math, Noto Sans Symbols 2, Noto Emoji, Noto Sans Bold Italic, and Montserrat ExtraBold, Light, and Bold Italic
faces is extracted again from the saved document. Tested by
`Fonts_Liberation_UncoveredCharacters_AreReportedUnmappedByPdfKit`,
`Fonts_Liberation_Embed_EachFaceIsSavedAsSubsetOfTheFace`, and
`Fonts_Embed_AllFaces_TextIsExtractableFromSavedDocument`.

**Use by PrintMark**: the FontLibrary, SvgTranslator, BlockLayouter, and PdfRenderer units and the system use the
packages as described in the design, and are verified by their own tests: a paragraph with Latin text and a check mark,
a cross, a warning sign, an arrow, and an emoji compiles without PM0035 and embeds the fallback faces
(`PrintMarkLibrary_Fonts_MixedSymbolsParagraph_RendersWithoutPM0035AndEmbedsExpectedFaces`); a private-use character is
reported as PM0035 (a warning, an error in a strict project) and replaced by a question mark
(`PrintMarkLibrary_Fonts_UncoveredCharacter_IsPM0035WarningAndErrorWhenStrict`,
`FontLibrary_MakeShowable_UncoveredCharacter_ReplacedAndReported`); a face of a theme wins over a bundled family and the
chain fills its gaps (`FontLibrary_Resolve_ThemeFontViaAdditionalFaces_WinsAndChainFillsItsGaps`); a paragraph with
symbols is measured and broken consistently (`FontLibrary_Runs_MixedFaces_MeasureAndLineBreakAgree`); a symbol in the
text of a diagram is drawn with a fallback face (`SvgTranslator_Text_SymbolInDiagramText_RendersWithFallbackFace`); and
the same input twice gives the same bytes (`PrintMarkLibrary_Fonts_SameInputTwice_IsByteIdentical`).
