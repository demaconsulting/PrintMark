## Fonts

This document describes the integration and usage design for the `Fonts` Shared Package (the `DemaConsulting.Fonts`
NuGet package and its six data packages `DemaConsulting.Fonts.Liberation`, `.NotoSans`, `.NotoMath`, `.NotoSymbols`,
`.NotoEmoji`, and `.Montserrat`, which are released together). Fonts is produced by another repository of the same
program, so this document records the advertised features that PrintMark relies on and how PrintMark consumes them, not
the design of the packages. PrintMark bundles no font file of its own; the font files, and the license texts that must
accompany them, come from these packages. The Liberation Fonts, which PrintMark bundled in earlier releases, are now the
`Liberation` data package and no longer an item of their own.

### Advertised Features Consumed

Each feature has one requirement in `docs/reqstream/shared/fonts.yaml`.

- **Data packages** (`PrintMark-Shared-Fonts-DataPackages`) — each data package exposes its faces as static properties
  and as one `FontCollection`, embedded in the assembly: `LiberationFonts` (Liberation Sans, Serif, and Mono, each
  regular, bold, italic, and bold italic: twelve TrueType faces), `NotoSansFonts` (Noto Sans in regular, bold, italic,
  and bold italic; the regular face is the official upstream file), `NotoMathFonts` (Noto
  Sans Math), `NotoSymbolsFonts` (Noto Sans Symbols and Noto Sans Symbols 2), `NotoEmojiFonts` (Noto Emoji,
  monochrome), and `MontserratFonts` (Montserrat 7.222 in six faces: Light 300, Regular 400, Bold 700, ExtraBold 800,
  Italic, and Bold Italic). The Liberation faces are byte-identical to the files that PrintMark bundled before.
- **License text and provenance** (`PrintMark-Shared-Fonts-LicenseProvenance`) — `FontCollection.LicenseText` returns
  the text of the SIL Open Font License of the fonts and `FontCollection.Provenance` the provenance document (source,
  version, checksums); both also travel in the NuGet package of the data package under `licenses/thirdparty/`. The
  license is the SIL Open Font License 1.1 in two variants, which `FontFace.License` reports as the SPDX expression of
  each face: `OFL-1.1-RFN` for the Liberation fonts (they have a Reserved Font Name) and `OFL-1.1-no-RFN` for the Noto
  and Montserrat fonts (they have none). A face
  reports whether its license allows embedding (`FontFace.IsEmbeddable`, from the `fsType` bits of the font).
- **Face styles** (`PrintMark-Shared-Fonts-FaceStyles`) — `FontFace.IsBold`, `IsItalic`, `Weight`, `WeightClass`, and
  `IsFixedPitch` describe a face; the Liberation faces report the weight and slant of their style and only Liberation
  Mono is fixed-pitch, and the Noto Sans and Montserrat faces report their weights (400 and 700; 300, 400, 700, and
  800).
- **Weight resolution** (`PrintMark-Shared-Fonts-WeightResolution`) — `FontCollection.Find(family, weight, italic)`
  finds a face exactly, and `FontResolver.Resolve(familyList, weight, italic, out failure)` chooses, within the
  family, the face of the slant that was asked for and the nearest weight by the matching of CSS Fonts Level 4 (the
  Montserrat weight 600 gives Bold, 500 gives Regular, 900 gives ExtraBold, and 200 gives Light); the overloads with
  the bold flag are the weights 700 and 400 and find the same face.
- **Montserrat chain** (`PrintMark-Shared-Fonts-MontserratChain`) — the six Montserrat faces map no character that the
  other bundled fonts lack (the tests check every code point), so Montserrat as the last stage of the chain never
  changes which face draws a character.
- **Liberation coverage** (`PrintMark-Shared-Fonts-LiberationCoverage`) — `FontFace.Covers(codePoint)` reports whether a
  face maps a character. The exact set that the tests assert for every Liberation face is the printable ASCII characters
  (U+0020 to U+007E), the Latin-1 characters (U+00A0 to U+00FF), the typographic quotes and dashes (U+2018, U+2019,
  U+201C, U+201D, U+2013, U+2014), the ellipsis (U+2026), the bullets of the default list style (U+2022, U+25E6,
  U+25AA), the arrow U+2192, the euro sign (U+20AC), and the basic Greek (U+0391 to U+03A9, U+03B1 to U+03C9) and
  Cyrillic (U+0410 to U+044F) letters; other characters that a face happens to cover are not relied on.
- **Metrics** (`PrintMark-Shared-Fonts-Metrics`) — the glyph widths that PdfKit reads from a Liberation face give text
  widths that scale with the size, make bold wider than regular, and give the Mono faces one width for every
  character, repeatably.
- **Glyph fallback** (`PrintMark-Shared-Fonts-GlyphFallback` and `-FallbackWhitespace`) —
  `FontFallbackChain.CreateStandard(collections)` builds the standard chain (Liberation, Noto Sans, Noto Sans Math, Noto
  Sans Symbols, Noto Sans Symbols 2, and Noto Emoji, in that order, and then a collection that is not a standard stage,
  here Montserrat, as its own last stage) and `GlyphFallback.SplitRuns(primary, text, chain)`
  splits a text into `GlyphRun` values (`Face`, `Start`, `Length`, `IsCovered`): the primary face where it has the
  glyphs, the best face of the chain for the other characters, a run with `IsCovered == false` for a character that no
  face covers (for example a private-use code point), white space kept on the primary face, and a combining mark or
  joiner kept with the character before it. `GlyphFallback.NeedsGlyph` and `IsIgnorable` tell the characters that have
  nothing to draw.
- **Family resolution** (`PrintMark-Shared-Fonts-FamilyResolution`) —
  `FontResolver.Resolve(familyList, bold, italic, out failure)` resolves a CSS `font-family` list to a `ResolvedFont`
  (face, family, source, weight, slant). With `FontResolverOptions.MapCommonAliasesToBundled` the common names (Arial,
  Helvetica, Segoe UI, Times New Roman, Courier New, and others) and the generic keywords (`sans-serif`, `serif`,
  `monospace`) resolve to the Liberation family of their design, and with `UseSystemFonts` off the fonts of the machine
  are never consulted. A request always resolves; a name that nothing has gives the default face (Liberation Sans).
- **Additional faces** (`PrintMark-Shared-Fonts-AdditionalFaces`) — `FontResolverOptions.AdditionalFaces` registers
  faces (a theme or brand font) that are found by their family name ahead of a common name and of a bundled family of
  the same name, report `FontSource.AdditionalFace`, and are never used as a fallback face.
- **Faces from bytes** (`PrintMark-Shared-Fonts-FacesFromBytes`) — `FontFace.FromBytes(bytes, name)` makes a face from a
  font file, `WithFamily` and `WithStyle` give the same data another family name and style (`OriginalFamily` keeps the
  name of the font), and two faces are equal, with equal hash codes, when their data, family, and style are equal, so a
  `FontFace` is a usable dictionary key and one PDF font serves one face. `IsEmbeddable` reports the embedding
  permission.
- **Use with PdfKit** (`PrintMark-Shared-Fonts-PdfKitInterop`) — `FontFace.Open()` and `FaceIndex` give what
  `PdfEmbeddedFont.Load(stream, faceIndex)` needs, and the coverage that a face reports agrees with
  `PdfEmbeddedFont.TryGetGlyphId`.
- **Installed fonts** (`PrintMark-Shared-Fonts-SystemFonts`) — `FontFace.FromFile(path)` makes a face from a font file
  (`FilePath`, `FileName`, `Family`, `FaceIndex`, `IsBold`, `IsItalic`), `FontFace.IsEmbeddable` reports whether the
  license flag of the font permits embedding it in a PDF file, `FontFace.Covers(codePoint)` reports whether the face
  maps the character (it never throws, and reads only the character map, once), and `SystemFontCatalog.Faces` lists the
  faces of the fonts installed on the machine, scanned once per process on first use and never otherwise.
- **Determinism** (`PrintMark-Shared-Fonts-Deterministic`) — the same inputs give the same resolutions and the same
  runs, whichever instance of a chain or resolver is asked.

PrintMark uses the installed fonts only when the caller asks (`CompileOptions.UseSystemFonts`), and then through
`SystemFontCatalog.Faces`, `IsEmbeddable`, and `Covers`, not through `FontResolverOptions.UseSystemFonts` or
`EmbeddableOnly` (the resolver options only find a family by name, and stay off: the resolver never consults the
machine) and not through `FontFallbackChain.Append` for installed fonts (see *FontLibrary Design* for why the last
resort is a step after the bundled chain; `Append` is used for the fallback fonts that the theme names,
`typography.fallback-fonts`, a handful of families that PrintMark has loaded itself, appended after the standard
stages). The scanning of further font directories (`AdditionalDirectories`) is not used. The font API of CanvasNet is
not used either: CanvasNet depends on the same Fonts packages and resolves the font family of a diagram with them, so
the text that it measures and the text that PrintMark draws use the same fonts, and CanvasNet no longer bundles fonts of
its own.

### Integration Pattern

- **A runtime dependency of the library.** The library project references the core package and the six data packages,
  so they ship as dependencies of the `DemaConsulting.PrintMark` NuGet package and are bundled by the
  tool package. The OTS test project references the same versions directly, so that the evidence stays separate from the
  tests of the library; the versions must match.
- **One chain, one resolver.** `FontLibrary` creates the standard chain over the six collections once, and one
  `FontResolver` with `MapCommonAliasesToBundled = true` and `UseSystemFonts = false` (so that a family never resolves
  to a font of the machine). The installed fonts are read in a separate step (see *FontLibrary Design*), and only on
  request. A library with the custom faces of a theme creates its own resolver with those faces as `AdditionalFaces`.
  The resolver serves the theme families and the `font-family` lists of pictures; PrintMark keeps no alias table of its
  own.
- **Splitting text.** Every text is split with `GlyphFallback.SplitRuns` inside `FontFace.Runs`, which
  `FontFace.Measure` and the renderer both use, so a stretch is measured, line-broken, and drawn with the face that has
  its glyphs (see *FontLibrary Design*). The line breaker is unchanged. A run that is not covered becomes a `?` and the
  diagnostic `PM0035`.
- **PDF fonts.** A face is loaded in PdfKit with `PdfEmbeddedFont.Load(face.Open(), face.FaceIndex)` on first use, once
  per face for the whole process; one embedded font exists for each distinct `FontFace` (equality by data, family, and
  style), and the saved document holds a subset of each.
- **Custom fonts.** The bytes of a theme font file are read through the file scope and become a face with
  `FontFace.FromBytes(bytes, name).WithFamily(themeName).WithStyle(bold, italic)`, so the theme decides the family and
  the slot, whatever the font file says about itself.
- **Licenses.** The SIL Open Font License requires that the license text and the copyright notice accompany the fonts.
  The data packages carry them in the package and in `FontCollection.LicenseText` and `Provenance`; the library package
  depends on the data packages, and the tool package ships their license files under `licenses/thirdparty/`. A PDF file
  that embeds a subset of a font is a use that the license permits, and the fonts are not modified. Updating the fonts
  means updating the package versions of the library and of the OTS test project together and re-running the
  verification tests (`test/OtsSoftwareTests/FontsTests.cs`).
- **Framework and release status.** The packages target `netstandard2.0` (the data packages) and `net10.0`, `net11.0`,
  and others (the core package), which PrintMark's targets use. They are stable releases, as are PdfKit, FileScope, and
  CanvasNet, so none of them forces PrintMark to be a prerelease version (see *Shared Package Integration Design*).

### Assumptions

- A face that the packages report as embeddable may be embedded and subset in a PDF file, and the fonts are not
  modified.
- The standard chain covers, between its seven stages, the symbols that documents use (check marks, crosses, warning
  signs, arrows, mathematical symbols, and monochrome emoji); a character that none covers is replaced and reported,
  never drawn as an empty box.
- The coverage that a face reports agrees with the glyph mapping of the font that PdfKit loads from the same face, so a
  character that layout decided is covered is drawn with a glyph.
- The same inputs give the same faces and runs, on every runtime, so that output stays reproducible. The font files of
  the Liberation package are the files that PrintMark bundled before, so the existing text widths are unchanged. The
  regular face of Noto Sans is now the official upstream file in place of the instanced file of the earlier package; the
  Fonts documentation gives the same advance widths, which the page counts of the samples and of the documents of this
  repository confirm (no page count changed).
- The package follows its own release notes for breaking changes; upgrades are deliberate and re-verified (see *Shared
  Package Integration Design*).
