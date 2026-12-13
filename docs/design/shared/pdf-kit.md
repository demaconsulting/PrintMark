## PdfKit

This document describes the integration and usage design for the `PdfKit` Shared Package (the
`DemaConsulting.PdfKit.Core` NuGet package). PdfKit is produced by another repository of the same program, so this
document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design of the
package.

### Advertised Features Consumed

- **Embedded fonts** (`PrintMark-Shared-PdfKit-EmbeddedFonts`): loading TrueType font files (`PdfEmbeddedFont.Load`),
  reporting whether a font maps a character (`TryGetGlyphId`, `CanEncode`), measuring the width of text at a size
  (`MeasureWidth`), and writing the glyphs that a document shows as an embedded subset with a mapping back to text, so
  that the text can be extracted again.

The package offers further features that later work packages consume (writing a tagged structure tree, drawing content,
link annotations, document metadata, and the PDF/UA checker). Each is added to the requirements of the Shared Package
when the unit that uses it is added, together with the test that proves it.

### Integration Pattern

PdfKit is a runtime dependency referenced by the package reference of the library project and shipped as a dependency of
the NuGet package; only the Core package is used. Fonts are loaded from byte arrays read from the embedded resources of
the assembly. A loaded font is immutable and safe for concurrent use, so one instance serves any number of documents. In
this work package the library does not yet call PdfKit itself; the features are exercised by the verification tests of
the bundled fonts (`test/OtsSoftwareTests/LiberationFontsTests.cs`), which load every bundled face, check coverage,
measure text, and save and re-read a document through PdfKit.

### Assumptions

- A font that PdfKit loads without a license exception may be embedded; the bundled fonts do load without one.
- Text widths measured without kerning match the widths of text drawn without kerning, so layout and drawing agree.
- Saving the same document twice in one process gives the same bytes (a property of PdfKit that the reproducible output
  of PrintMark relies on and that later work packages verify with tests).
- The package follows its own release notes for breaking changes while it is a prerelease; upgrades are deliberate and
  re-verified (see *Shared Package Integration Design*).
