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
- **Character coverage**: printable ASCII and Latin-1, typographic quotes and dashes, the ellipsis, the bullet
  characters of the default list style, an arrow, the euro sign, and basic Greek and Cyrillic.
- **Glyph metrics**: advance widths from which layout measures text, and a fixed-pitch family for code.
- **Embedding**: the fonts' permission bits allow embedding and subsetting, so each saved document contains only the
  glyphs it shows.

The fonts have no glyphs for emoji, check marks, or the replacement character; the layout stage substitutes such
characters before drawing and reports them.

### Integration Pattern

The font files are shipped unmodified. They are stored under `Layout/Fonts/thirdparty/` in the library source and
embedded in the assembly as resources named by file name, so loading never touches the file system or the installed
fonts. The license text, the author list, and a provenance note (source, archive checksum, and the checksum of every
file) are packed into the NuGet package under `licenses/thirdparty/`. A loaded font is immutable and safe to share, so
the layout stage loads each face once, on first use, and shares it between compilations. The default theme refers to the
families only by name; resolving a name and style to a face is the job of the layout stage. Updating the fonts means
replacing the files in a new versioned folder, updating the provenance note and the project file entries, and re-running
the verification tests (`test/OtsSoftwareTests/LiberationFontsTests.cs`), which embed the very files that ship.
