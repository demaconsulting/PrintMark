### PdfRenderer

![Rendering Structure](RenderingView.svg)

The PdfRenderer unit draws a laid-out document into a tagged PDF file. Its source file is `Rendering/PdfRenderer.cs`,
which also holds the two small types of its interface, `RenderSettings` and `RenderedPdf`. It is the entry point of the
Rendering subsystem.

#### Purpose

All knowledge of the PDF file lives here: the coordinate system, how text is shown, how decoration differs from content,
how links and metadata are written. The unit turns the complete description of the pages (the `PageLayout`) into bytes
without knowing anything about how the layout came to be.

#### Data Model

- **`RenderSettings`** (record): `Title` and `Language` (not empty), `Author`, `Subject`, `Keywords`, `CreationDate`
  (null for no date), and `CompressStreams` (default on).
- **`RenderedPdf`** (record): the bytes of the file and the diagnostics found while rendering.
- **`PdfRenderer`** (sealed class with a private constructor and a static entry point): one instance serves one
  rendering and holds the layout, the PDF document, the `StructureTagger`, and the diagnostics list. The class
  also publishes the producer name written to the file, `DemaConsulting.PrintMark`.

#### Key Methods

##### PdfRenderer.Render(layout, settings)

Steps: (1) validate the arguments; (2) create the PDF document and write the metadata; (3) create the renderer, which
creates the tagger; (4) draw every page; (5) save the document with the compression of the settings; (6) return the
bytes and the diagnostics. Postconditions: the file has one page per layout page; all content is inside a structure
element or an artifact; the result depends on the arguments only.

##### Metadata

The XMP packet is built first (as an XML document, so that user text is escaped) and set before the PDF/UA
identification is written, which extends it instead of replacing it. The packet holds the language, the producer, and
the creator tool always, and the author (creator), subject (description), keywords, and creation and modification dates
only when they are given, in a fixed order. User text is escaped by the XML writer, and the characters that XML cannot
hold are dropped before that: control characters and unpaired surrogates. The text is inspected as UTF-16 (a valid
surrogate pair is kept as one character, a lone surrogate is dropped) so that a genuine U+FFFD replacement character,
which XML allows, is kept like every other valid character. The document language is set, `EnablePdfUa(title)` records
the title (information dictionary and XMP), the PDF/UA identification, and the preference to show the title. The
information dictionary gets the producer, the author, the subject, the keywords joined with a comma and a space, and,
when given, the creation and modification dates (both the same whole second, with the offset of the given date). No
date is written otherwise, which is what keeps the output reproducible.

##### Determinism

The renderer reads nothing but its arguments: no clock, no random identifiers, no environment. On one runtime the same
layout and settings therefore give the same bytes. The bytes of a compressed stream come from the compressor of the
runtime (Deflate), which may differ between .NET versions without changing what is decoded; the output of two runtimes
is thus equivalent (the same decoded content) but not necessarily byte-identical. Setting `CompressStreams` to false
takes the compressor out of the file.

##### Drawing a page

Items are drawn in list order, except that the fills of the page are drawn first. Layout coordinates (origin at the top
left, vertical axis down) are converted to PDF coordinates by subtracting from the page height.

- **Fills** (panels and bars) are rectangles filled in their color inside an artifact of type layout. Layout places one
  fill per line, so fills that touch vertically and have the same left edge, width, and color are first joined into one
  rectangle: separate rectangles show hairline seams between the lines in some viewers. Fills lie behind everything, so
  drawing them first changes nothing that can be seen.
- **Rules** are rectangles filled in their color, in the same kind of artifact, drawn in list order.
- **Content lines** (`PlacedText` with the role content) are drawn as follows. First the background panels of the runs
  that have one (as artifacts). Then the text, in stretches: consecutive runs that share a link form a stretch tagged
  with the element of the link, the other runs are tagged with the element of the line. Each run sets its color, begins
  a text object, sets the font that layout measured with, moves to the run position at the baseline, shows the text, and
  ends the text object. Then underline and strike-through lines of the runs, as artifacts.
- **Header and footer lines** are drawn as pagination artifacts with the subtype header or footer, outside the
  structure.
- **Link areas** (`PlacedLink`) are not drawn; they are used when the stretch of linked text is drawn (see below).

##### Trailing space

A line of running text ends with a blank space glyph (code lines do not), drawn after the measured text and not counted
in any width. Text extraction sees only glyphs in drawing order, so without it the last word of a line and the first
word of the next would read as one word, and a list marker would be joined to its text. The space is drawn inside the
element of the last stretch, so it is part of the element's text.

##### Justified lines

When a line carries extra space, every run is shown as a sequence of texts and adjustments: the text is cut after each
space, the space stays in the text item, and a negative adjustment of the extra space divided by the font size and
multiplied by 1000 follows it. A PDF file cannot widen the spaces of embedded fonts with word spacing, so this is the
way to place the words where layout computed them. The positions of the runs already include the widening of the earlier
spaces of the line.

##### Underline and strike-through

The thickness comes from the underline thickness of the font metrics (5 percent of the size when the font states none).
The underline is centered at the underline position of the font below the baseline; the strike-through line is centered
at half the x-height above the baseline (taking half the font size as the x-height when the font states none). Both span
the width of the run.

##### Links

For each stretch of linked text the renderer takes the clickable area that layout placed (matching the element and the
left edge of the stretch), or derives the same rectangle from the runs when there is none. The address is made absolute
and ASCII (`Uri.AbsoluteUri`); an address that is not valid gives the warning `PM0010` and the text stays without an
area. Otherwise the area is added to the page as a link annotation with the text of the stretch as description (the
address when the text is empty) and to the link element through the tagger, so it is part of the structure. A link that
wraps over lines has one area per line and stays one element, because the tagger keeps the element open while
consecutive lines continue it.

#### Error Handling

A null layout or settings raises `ArgumentNullException`; a title or language that is null, empty, or white space raises
`ArgumentException`. A line of content without a structure element is a defect of the layout stage and raises
`InvalidOperationException` instead of being drawn untagged; the check is made on the line itself before its runs are
looked at, so that a content line without runs (which would draw nothing) is refused too, while a blank line of code
that has an element is accepted and draws nothing. PdfKit exceptions are not caught: they indicate a defect
(for example an element that was not ended) and must not be hidden. Problems with the content are diagnostics
(`PM0010`).

#### Dependencies

- **StructureTagger**: the open structure elements and the link areas.
- **PageLayout** (Layout): the items, structure nodes, and page setup that are drawn; **FontLibrary** (Layout) for
  `FontFace`.
- **Theme** (Theming): the `Rgb` color type.
- **Compiler**: the `Diagnostic` type and its codes, which every stage uses to report problems (the only part of the
  Compiler unit that the stages depend on).
- **PdfKit** (Shared Package): documents, pages, content, tagging, annotations, XMP, and saving.

#### Callers

The compiler stage, which calls `Render` once per compilation with the layout of the document and the settings derived
from the options.
