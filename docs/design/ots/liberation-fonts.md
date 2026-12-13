## Liberation Fonts

### Purpose

The Liberation Fonts are the typefaces that PrintMark bundles and embeds in its output. They were chosen because they
are metric-compatible with common document fonts, cover Latin, Greek, and Cyrillic text with the punctuation and symbols
that documents use, and are licensed under the SIL Open Font License, which allows bundling, embedding, and
redistribution with software provided that the copyright notice and license text accompany the fonts. Bundling the fonts
makes the output independent of the fonts installed on the machine that compiles a document, which is a precondition for
tagged PDF output and for reproducible results.

### Features Used

- **Twelve faces**: the Sans, Serif, and Mono families, each in regular, bold, italic, and bold italic. The default
  theme uses Sans for text and headings and Mono for code; Serif is available to themes.
- **Character coverage**: the printable ASCII characters (U+0020 to U+007E), the Latin-1 characters (U+00A0 to U+00FF),
  the typographic quotes and dashes (U+2018, U+2019, U+201C, U+201D, U+2013, U+2014), the ellipsis (U+2026), the bullet
  characters of the default list style (U+2022, U+25E6, U+25AA), the arrow U+2192, the euro sign (U+20AC), and the
  basic Greek letters (capitals U+0391 to U+03A9, small letters U+03B1 to U+03C9) and Cyrillic letters (U+0410 to
  U+044F), in every face. This is the exact set that the verification tests assert; other characters that a face
  happens to cover are not relied on.
- **Glyph metrics**: advance widths from which layout measures text, and a fixed-pitch family for code in which every
  character has the same width.
- **Embedding**: the fonts' permission bits allow embedding and subsetting, so each saved document contains only the
  glyphs it shows, as one subset per face used.

The fonts have no glyphs for emoji, check marks, or the replacement character in any face; the layout stage substitutes
such characters before drawing and reports them.

### Integration Pattern

The font files are shipped unmodified. They are stored under `Layout/Fonts/thirdparty/` in the library source and
embedded in the assembly as resources named by file name, so loading never touches the file system or the installed
fonts. The license text, the author list, and a provenance note (source, archive checksum, and the checksum of every
file) are packed into the NuGet package under `licenses/thirdparty/`. A loaded font is immutable and safe to share, so
the layout stage loads each face once, on first use, and shares it between compilations. The default theme refers to the
families only by name; resolving a name and style to a face is the job of the layout stage. Updating the fonts means
replacing the files in a new versioned folder, updating the provenance note and the project file entries, and re-running
the verification tests (`test/OtsSoftwareTests/LiberationFontsTests.cs`), which embed the very files that ship.
