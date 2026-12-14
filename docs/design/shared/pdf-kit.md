## PdfKit

This document describes the integration and usage design for the `PdfKit` Shared Package (the
`DemaConsulting.PdfKit.Core` NuGet package). PdfKit is produced by another repository of the same program, so this
document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design of the
package.

### Advertised Features Consumed

- **Embedded fonts** (`PrintMark-Shared-PdfKit-EmbeddedFonts`): loading TrueType font files (`PdfEmbeddedFont.Load`),
  reporting whether a font maps a character (`TryGetGlyphId`, `CanEncode`), and measuring the width of text at a size
  (`MeasureWidth`).
- **Font subsets** (`PrintMark-Shared-PdfKit-FontSubsets`): writing the glyphs that a document shows as an embedded
  subset of each font, with a mapping back to text, so that the text can be extracted again.
- **Page content** (`PrintMark-Shared-PdfKit-PageContent`): creating a document and pages of a given media box, and
  drawing text at exact positions (text objects, fonts, colors, and text with explicit position adjustments between its
  parts) and filled rectangles.
- **Stream compression** (`PrintMark-Shared-PdfKit-StreamCompression`): saving with the compression of the streams on
  or off (`PdfSaveOptions.CompressStreams`); both files hold the same content.
- **Tagged structure** (`PrintMark-Shared-PdfKit-TaggedStructure`): the structure builder (nested elements of standard
  structure types), tagging drawn content as content of an element, and marking drawn content as an artifact (layout
  and pagination artifacts with the header or footer subtype).
- **Open structure elements** (`PrintMark-Shared-PdfKit-OpenStructureElements`): an element stays open across pages
  until it is ended, and a document with an open element cannot be saved. PrintMark ends every element before saving
  (`StructureTagger.Finish`), so the refusal is a safeguard that a defect of the rendering stage would meet as an
  exception instead of a damaged file.
- **Link annotations** (`PrintMark-Shared-PdfKit-LinkAnnotations`): adding a link annotation that opens an address, with
  a description, to a page, and making it part of a structure element.
- **Document metadata** (`PrintMark-Shared-PdfKit-DocumentMetadata`): the document information dictionary, an XMP packet
  that is set before the PDF/UA identification is added (which then extends it and adds the title), the document
  language, and the preference to show the title.
- **Accessibility checker** (`PrintMark-Shared-PdfKit-AccessibilityChecker`): opening a finished file and checking it
  for accessibility problems (`PdfUaChecker.Check`). The checker returns issues, each with a kind
  (`PdfUaIssueKind`) and a message. PrintMark relies on the checker for these problems, because they are the ones that
  its output could have: no structure tree (`NotTagged`), content outside every tag and artifact (`UntaggedContent`), no
  title (`MissingTitle`), no document language (`MissingLanguage`), headings that do not start at level 1 or that skip
  a level (`HeadingStructure`), text drawn with a font that is not embedded (`FontNotEmbedded`), and an annotation that
  is not part of the structure (`UnreferencedAnnotation`). The checker may report further issues (for example, a missing
  PDF/UA identification, a missing description of a link, or a table or list that is not structured correctly); the
  `Compiler` unit turns every issue into a warning, so a new kind of issue is reported without a change of PrintMark.
- **Deterministic output** (`PrintMark-Shared-PdfKit-DeterministicOutput`): on one runtime, saving the same document
  twice gives the same bytes, building the same content twice gives the same bytes, and nothing that varies (a date, a
  random value, a value derived from the clock) is written unless it is set. Different .NET runtimes may compress
  streams to different bytes, so the files that they write are equivalent (they decode to the same content) but not
  necessarily byte-identical.

PdfKit can write outlines, named destinations, page labels, attachments, and PDF/A-3, but PrintMark does not use
these features and does not claim them. PdfKit can also apply pair kerning when text is drawn or measured with kerning
on; PrintMark measures and draws with kerning off, so its layout does not depend on it.

### Integration Pattern

PdfKit is a runtime dependency referenced by the package reference of the library project and shipped as a dependency of
the NuGet package; only the Core package is used. Fonts are loaded from byte arrays read from the embedded resources of
the assembly by `FontLibrary`. A loaded font is immutable and safe for concurrent use, so one instance serves any number
of documents. The `PdfRenderer` unit creates one `PdfDocument` per rendering and disposes it when the bytes have been
produced; the `StructureTagger` unit drives the structure builder of that document; the `Compiler` unit opens the
finished bytes to run the accessibility checker. The font features, the accessibility checker, and the structure,
compression, and reproducibility features are verified by direct tests of the package in `test/OtsSoftwareTests`
(`LiberationFontsTests.cs` and `PdfKitTests.cs`); the other features are verified by tests of the Rendering units and
of the system, which read the produced files back with PdfKit (text extraction, logical structure, annotations, page
boxes, and the accessibility checker).

### Assumptions

- A font that PdfKit loads without a license exception may be embedded; the bundled fonts do load without one.
- Text widths measured without kerning match the widths of text drawn without kerning, so layout and drawing agree.
- On one runtime, saving the same document twice, or building the same content twice, gives the same bytes, and PdfKit
  writes no date or random value unless one is set (a property that the reproducible output of PrintMark relies on and
  that the tests of the package and of the Rendering subsystem and the system verify). Across runtimes only the content
  is the same, not the bytes.
- The package follows its own release notes for breaking changes while it is a prerelease; upgrades are deliberate and
  re-verified (see *Shared Package Integration Design*).
