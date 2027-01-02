# Test font fixtures

`PrintMarkTestCff-Regular.otf` is a CFF-flavored OpenType font that stands for a custom theme font in the tests
(`PrintMarkLibrary_CustomCffFont_*`). It is a derived work of Liberation Sans Regular 2.1.5, reduced to printable ASCII
(96 glyphs, with its `GPOS` kerning), its TrueType outlines converted to CFF outlines, and renamed "PrintMark Test CFF"
because the original name is reserved. `make_cff.py` (fontTools) regenerates it from `LiberationSans-Regular.ttf` of the
`DemaConsulting.Fonts.Liberation` package (the same bytes as Liberation Fonts 2.1.5).

`PrintMarkTestNoSpace-Regular.otf` is the same font without the space glyph and the space entry of the character map (94
glyphs, family "PrintMark Test CFF No Space"), made with `python make_cff.py LiberationSans-Regular.ttf
PrintMarkTestNoSpace-Regular.otf --no-space`. It stands for a theme font that lacks the space (the tests
`FontLibrary_Runs_ThemeFontWithoutSpace_*`).

The four `PrintMarkTest*.ttf` files stand for fonts that are installed on the machine that builds a document (the tests
of `--system-fonts`, `FontLibrarySystemFontTests` and `PrintMarkCompilerSystemFontTests`), so that the tests never look
at the fonts of the machine that runs them. They are drawn from scratch by `make_script_fonts.py` (fontTools; run
`python make_script_fonts.py`), with plain box outlines and no third-party glyph data, so they carry no third-party
license; the tests tell the characters apart by the height of the box. `PrintMarkTestScripts-Regular.ttf` (family
"PrintMark Test Scripts", embedding allowed) has the letter A (which the bundled fonts have too) and one character each
of CJK (two), Hangul, Thai, Devanagari, and Arabic; `PrintMarkTestScripts-Bold.ttf` is its bold face with the first CJK
character. `PrintMarkTestLocked-Regular.ttf` (family "PrintMark Test Locked") has `fsType` 2, so its license flag
forbids embedding, and it has the first CJK character and a third one. `PrintMarkTestBroken-Regular.ttf` (family
"PrintMark Test Broken") has a well-formed header and character map but damaged outlines, so that PdfKit refuses to load
it; it has the first CJK character and a fourth one. The families sort as Broken, Locked, Scripts, which lets the tests
show that the unusable faces are skipped although they sort first.

The font is licensed under the SIL Open Font License, Version 1.1; the license and the copyright notices of the
original are in `OFL-LICENSE.txt`.

`PrintMarkTestCjk-Regular.ttf` (family "PrintMark Test CJK", about 4 KB) stands for a CJK font that a theme ships next
to its files and names in `typography.fallback-fonts` (the tests `FontLibrary_ThemeFallback_*`,
`PrintMarkCompiler_ThemeFallbackFonts_*`, and `PrintMarkLibrary_FallbackFonts_*`). It is a derived work of Noto Sans JP
(SIL Open Font License 1.1, Copyright 2014-2021 Adobe with Reserved Font Name "Source"): the regular weight of the
variable font, reduced to 14 characters (the Japanese and Chinese words of the acceptance text, two more ideographs, the
ideographic comma and full stop, a hiragana, a katakana, and the prolonged sound mark), without hinting and layout
features, with embedding allowed (`fsType` 0), and renamed because the original reserves the name "Source". The source
is not committed (9.6 MB); `make_cjk_font.py` (fontTools) regenerates the file from the variable font Noto Sans JP of
the Google Fonts repository (the script names the address and the SHA-256 of the file that was used):
`python make_cjk_font.py NotoSansJP-variable.ttf`. The glyphs are real CJK outlines, so the tests
prove the embedding and the text mapping of a real CJK font. The license text and the copyright notice of Noto Sans JP
are appended to `OFL-LICENSE.txt`. The font is also the host fallback font of the tests of
`CompileOptions.FallbackFonts` (`CustomFontsHostFallbackTests`, `PrintMarkCompilerHostFallbackFontTests`, and
`PrintMarkLibraryHostFallbackFontsTests`), which also use the script, CFF, locked, and broken fixtures above as host
fonts; no binary was added for them.
