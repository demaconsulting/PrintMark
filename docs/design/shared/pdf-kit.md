## PdfKit

This document describes the integration and usage design for the `PdfKit` Shared Package (the
`DemaConsulting.PdfKit.Core` and `DemaConsulting.PdfKit.Signing` NuGet packages, which are released together). PdfKit is
produced by another repository of the same program, so this
document records the advertised features that PrintMark relies on and how PrintMark consumes them, not the design of the
package.

### Advertised Features Consumed

- **Embedded fonts** (`PrintMark-Shared-PdfKit-EmbeddedFonts`, `-FontCoverage`, and `-TextWidth`): loading TrueType font
  files (`PdfEmbeddedFont.Load`), reporting whether a font maps a character (`TryGetGlyphId`, `CanEncode`), and
  measuring the width of text at a size (`MeasureWidth`).
- **Font subsets** (`PrintMark-Shared-PdfKit-FontSubsets` and `-TextExtraction`): writing the glyphs that a document
  shows as an embedded subset of each font, with a mapping back to text, so that the text can be extracted again.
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
- **Kerning** (`PrintMark-Shared-PdfKit-Kerning`): measuring the width of text with or without the pair kerning of a
  font (`MeasureWidth`, `GetKerning`) and drawing text with the same setting (`ShowText` with kerning), so that a
  measured width is exactly the width that is drawn. PrintMark applies kerning inside words only, never across a
  space, because layout measures words and spaces separately and justification widens each space (see *FontLibrary
  Design*); it draws a kerned run piece by piece for that reason.
- **CFF font subsets** (`PrintMark-Shared-PdfKit-CffFontSubsets`): loading an OpenType font with CFF outlines
  (`OutlineFormat`), asking whether it can be subset (`IsSubsettable`, false only when the license of the font forbids
  subsetting), reading its pair kerning (including `GPOS`), and embedding the used glyphs as a subset of the CFF
  program.
- **PNG images** (`PrintMark-Shared-PdfKit-PngImages`): `PdfImage.FromPng` embeds a PNG file of its documented subset
  as it is (pixel data passed through unchanged, with the size, bit depth, and color space of the file); a palette whose
  entries are fully transparent or fully opaque is accepted, the fully transparent range becoming a color key mask; it
  refuses the files outside the subset with a `PdfUnsupportedFeatureException` whose `Code` names the
  reason (`ImagePngAlpha`, `ImagePngInterlaced`, `ImagePngPaletteTransparency`, `ImageUnsupported`) and a damaged file
  with a `PdfFormatException`; `PdfImage.FromPixels` makes an image from decoded RGBA pixels. PrintMark sends a
  refused file to the renderer of the CanvasNet package for the reasons that pixels can cure, and reports a damaged or
  unexpectedly refused file without decoding it.
- **Vector content** (`PrintMark-Shared-PdfKit-VectorContent`, `-VectorShadings`, `-VectorImages`, `-VectorText`, and
  `-VectorPdfA`): `PdfContentBuilder` writes the content of a vector drawing: saving and restoring the graphics state,
  transformations of the coordinate system, paths of lines, curves, rectangles, and circles, filled with either fill
  rule and/or stroked with a line width, caps, joins, a miter limit, and a dash pattern, clip paths with either fill
  rule, graphics states with a constant fill and stroke opacity (`PdfExtGState`, shared between equal states), gradients
  as axial and radial shadings (`PdfShading`, painted over a clip with the shading operator; a stop with an opacity
  below one makes PdfKit write a luminosity soft mask, which PDF/A-2 and later allow), images, and text objects with an
  embedded font at a text matrix, all inside the marked content of a structure element or an artifact. The saved
  document holds the operators that were written, the text extracts again, and the PDF/A-3 checker finds nothing.
  PrintMark draws diagrams and SVG pictures with it (the `VectorPainter` unit). PdfKit writes no tiling patterns, which
  is why a picture that uses a pattern is drawn as pixels.
- **Named destinations** (`PrintMark-Shared-PdfKit-NamedDestinations`): `NamedDestinationBuilder.Set` registers a name
  for a position on a page (`PdfDestinationTarget.Position`) in the name tree of the catalog; link annotations and
  outline items lead to a name (`PdfDestinationTarget.Named`), and a reader resolves the name to its page.
- **Outlines** (`PrintMark-Shared-PdfKit-Outlines`): `OutlineBuilder.Add` and the `Add` of an item write nested
  bookmarks with a title and a destination, an item shown open or closed, and the outline is read back with its nesting.
- **Page labels** (`PrintMark-Shared-PdfKit-PageLabels`): `SetPageLabels` writes ranges of pages with a style
  (decimal, lower or upper Roman, lower or upper letters), a prefix, and a first number; `GetPageLabel` gives the label
  of each page.
- **Embedded files** (`PrintMark-Shared-PdfKit-EmbeddedFiles`): `EmbeddedFileBuilder.Add` embeds a file with a name, a
  media type, a description, a relationship (`PdfAssociatedFileRelationship`), and creation and modification dates that
  the caller gives, with a checksum; `EmbeddedFiles` reads them back with the bytes.
- **PDF/A-3** (`PrintMark-Shared-PdfKit-PdfA3`): `EnablePdfA` identifies the document at level a, b, or u, synchronizes
  the XMP packet with the information dictionary, and adds the sRGB output intent; `PdfAChecker.Check` reports each
  problem. It keeps the PDF/UA identification. PrintMark calls `EnablePdfA` after the information dictionary is
  complete.
- **Custom properties** (`PrintMark-Shared-PdfKit-CustomProperties`, PdfKit 0.2.0):
  `PdfDocument.SetXmpProperty(namespace, prefix, name, value)` writes a simple text property to the XMP packet (`null`
  removes it) and declares it in a PDF/A extension schema description whether or not the file is PDF/A;
  `FindXmpProperty` and `GetXmpProperties` read back the exact text; `Info.SetCustomEntry(key, value)` and
  `Info.GetCustomEntries()` do the same for the information dictionary (the nine standard keys are refused, and the key
  is not checked as a PDF name). The name, prefix, namespace, and value are checked by rules of XML (an
  `ArgumentException` otherwise). PrintMark checks more before it asks (see the unit DocumentMetadata) and writes the
  properties in `ApplyMetadata`, before the signature fields and the PDF/A identification. The packet is rewritten for
  every property, so the number of facts is limited to 256.
- **Signature fields** (`PrintMark-Shared-PdfKit-SignatureFields`, the `DemaConsulting.PdfKit.Signing` package):
  `PdfDocumentSigner.AddEmptySignatureField` adds an empty field with a name to a page at a rectangle, as a widget
  annotation that a later signer can sign; a second field of the same name is refused. PrintMark does not sign: it only
  reserves the fields (see *PdfRenderer Design*), and it reports the PDF/A rule that a visible field needs an appearance
  that an empty field does not have.

PdfKit also offers further features, for example encryption and the signing of documents (the signing package itself is
used, see *Signature fields* above, only to add empty signature fields), and PrintMark does not use or claim them.

### Integration Pattern

PdfKit is a runtime dependency referenced by the package reference of the library project and shipped as a dependency of
the NuGet package; the Core package and the Signing package are used (the Signing package only for the empty signature
fields). Fonts are loaded from the faces of the Fonts Shared Package (the stream and face index of a face, see *Fonts
Integration Design*) by `FontLibrary`, or, for the fonts of a theme, from the bytes of the files that the theme names,
read through the file scope. A loaded font is immutable and safe for concurrent use, so one instance serves any number
of documents. The `PdfRenderer` unit creates one `PdfDocument` per rendering and disposes it when the bytes have been
produced; the `StructureTagger` unit drives the structure builder of that document; the `Compiler` unit opens the
finished bytes to run the accessibility checker and the PDF/A checker; the `ImageLibrary` unit loads the pictures; the
`VectorPainter` unit writes the vector drawings of figures (the content operators) through the content builder of the
page, inside the marked content that `PdfRenderer` opens for the figure element. All features are verified by direct
tests of the package in `test/OtsSoftwareTests` (`FontsTests.cs` and `PdfKitTests.cs`), and in addition by tests of the
Rendering units and of the system, which read the produced files back with PdfKit (text extraction, logical structure,
annotations, page boxes, the outline, page labels, embedded files, and the checkers).

### Assumptions

- A font that PdfKit loads without a license exception may be embedded; the faces of the Fonts packages do load without
  one.
- Text widths measured with a kerning setting match the widths of text drawn with the same setting, so layout and
  drawing agree.
- On one runtime, saving the same document twice, or building the same content twice, gives the same bytes, and PdfKit
  writes no date or random value unless one is set (a property that the reproducible output of PrintMark relies on and
  that the tests of the package and of the Rendering subsystem and the system verify). Across runtimes only the content
  is the same, not the bytes.
- The package follows its own release notes for breaking changes; upgrades are deliberate and
  re-verified (see *Shared Package Integration Design*).
