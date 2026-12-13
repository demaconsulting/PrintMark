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
- **Page content** (`PrintMark-Shared-PdfKit-PageContent`): creating a document and pages of a given media box,
  drawing text at exact positions (text objects, fonts, colors, and text with explicit position adjustments between its
  parts), filled rectangles, and saving with the compression of the streams on or off.
- **Tagged structure** (`PrintMark-Shared-PdfKit-TaggedStructure`): the structure builder (nested elements of standard
  structure types that stay open across pages until they are ended), tagging drawn content as content of an element, and
  marking drawn content as an artifact (layout and pagination artifacts with the header or footer subtype).
- **Link annotations** (`PrintMark-Shared-PdfKit-LinkAnnotations`): adding a link annotation that opens an address, with
  a description, to a page, and making it part of a structure element.
- **Document metadata** (`PrintMark-Shared-PdfKit-DocumentMetadata`): the document information dictionary, an XMP packet
  that is set before the PDF/UA identification is added (which then extends it and adds the title), the document
  language, and the preference to show the title.
- **Accessibility checker** (`PrintMark-Shared-PdfKit-AccessibilityChecker`): opening a finished file and checking it
  for common accessibility problems.
- **Deterministic output** (`PrintMark-Shared-PdfKit-DeterministicOutput`): saving the same document twice gives the
  same bytes within a process, and nothing that varies (a date, a random value, a machine name) is written unless set.

PdfKit does not yet write outlines, named destinations, page labels, attachments, or PDF/A; PrintMark neither works
around that nor relies on it.

### Integration Pattern

PdfKit is a runtime dependency referenced by the package reference of the library project and shipped as a dependency of
the NuGet package; only the Core package is used. Fonts are loaded from byte arrays read from the embedded resources of
the assembly by `FontLibrary`. A loaded font is immutable and safe for concurrent use, so one instance serves any number
of documents. The `PdfRenderer` unit creates one `PdfDocument` per rendering and disposes it when the bytes have been
produced; the `StructureTagger` unit drives the structure builder of that document; the `Compiler` unit opens the
finished bytes to run the accessibility checker. The font features are verified by the tests of the bundled fonts
(`test/OtsSoftwareTests/LiberationFontsTests.cs`); the other features are verified by tests of the Rendering units and
of the system, which read the produced files back with PdfKit (text extraction, logical structure, annotations, page
boxes, and the accessibility checker).

### Assumptions

- A font that PdfKit loads without a license exception may be embedded; the bundled fonts do load without one.
- Text widths measured without kerning match the widths of text drawn without kerning, so layout and drawing agree.
- Saving the same document twice in one process gives the same bytes, and PdfKit writes no date or random value unless
  one is set (a property that the reproducible output of PrintMark relies on and that the tests of the Rendering
  subsystem and of the system verify).
- The package follows its own release notes for breaking changes while it is a prerelease; upgrades are deliberate and
  re-verified (see *Shared Package Integration Design*).
