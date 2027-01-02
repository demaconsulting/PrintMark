### PdfRenderer

![Rendering Structure](RenderingView.svg)

The PdfRenderer unit draws a laid-out document into a tagged PDF file. Its source file is `Rendering/PdfRenderer.cs`,
which also holds the two small types of its interface, `RenderSettings` and `RenderedPdf`. It is the entry point of the
Rendering subsystem; the vector drawings of figures are written by the VectorPainter unit that it calls.

#### Purpose

All knowledge of the PDF file lives here: the coordinate system, how text is shown, how decoration differs from content,
how links and metadata are written. The unit turns the complete description of the pages (the `PageLayout`) into bytes
without knowing anything about how the layout came to be.

#### Data Model

- **`RenderSettings`** (record): `Title` and `Language` (not empty), `Author`, `Subject`, `Keywords`, `CreationDate`
  (null for no date), `CompressStreams` (default on), `PdfA` (the PDF/A-3 conformance level, null for none),
  `Attachments` (the files to embed), and `AttachmentDate` (the creation and modification date recorded for the embedded
  files; they carry none when null), and `Producer` (the text written as the producer and creator tool; null for the
  default, which names the library and its version, and which a test sets to a fixed text so that its output does not
  change with the build), `ModificationDate` (null for the creation date, and for none when there is no creation date),
  `DocumentId` (32 hexadecimal digits for the first part of the file identifier, null to leave it to the PDF
  library), and `CustomProperties` (a `ResolvedProperties` of unit DocumentMetadata: the XMP namespace and prefix, the
  facts, and the copies for the information dictionary, in ordinal order of the name; null for none).
- **`RenderedPdf`** (record): the bytes of the file, the diagnostics found while rendering, and the tables whose rows
  span different numbers of columns in the file (`InconsistentTables`: file name and line of each, in the order of the
  file, from the table audit of the `StructureTagger`; empty for a well-formed file).
- **`PdfRenderer`** (sealed class with a private constructor and a static entry point): one instance serves one
  rendering and holds the layout, the PDF document, the `StructureTagger`, the diagnostics list, the names of the
  destinations that the pages define (known before the first page is drawn, so that a link can point forward), the
  destinations drawn so far with their page, and the page being drawn. The class also publishes the producer text
  written to the file, `Producer`: the product name `DemaConsulting.PrintMark`, a space, and the version of the
  library, for example `DemaConsulting.PrintMark 0.1.0`. It is built once, by the pure function `FormatProducer`, from
  the informational version of the assembly (the assembly version when there is none): everything from the first plus
  sign on (the commit that SourceLink appends) is cut off, and the product name alone is used when no version is left.

#### Key Methods

##### PdfRenderer.Render(layout, settings)

Steps: (1) validate the arguments; (2) create the PDF document and write the metadata; (3) create the renderer, which
creates the tagger; (4) draw every page, then register the destinations and the outline, then write the page labels, and
end every structure element; (5) embed the attachments; (6) save the document with the compression of the settings; (7)
return the bytes and the diagnostics. Postconditions: the file has one page per layout page; all content is inside a
structure element or an artifact; the result depends on the arguments only.

##### Metadata

The XMP packet is built first (as an XML document, so that user text is escaped) and set before the PDF/UA
identification is written, which extends it instead of replacing it. The packet holds the language, the producer, and
the creator tool always (the producer text of the settings, or `PdfRenderer.Producer`; the same text goes into the
information dictionary, because PDF/A requires the two to agree), and the author (creator), subject (description),
keywords, and creation and modification dates only when they are given, in a fixed order. User text is escaped by the
XML writer, and the characters that XML cannot hold are dropped before that: control characters and unpaired surrogates.
The text is inspected as UTF-16 (a valid surrogate pair is kept as one character, a lone surrogate is dropped) so that a
genuine U+FFFD replacement character, which XML allows, is kept like every other valid character. The document language
is set, `EnablePdfUa(title)` records the title (information dictionary and XMP), the PDF/UA identification, and the
preference to show the title. The information dictionary gets the producer, the author, the subject, the keywords joined
with a comma and a space, and, when given, the creation date and the modification date (the whole second, with the
offset of the given date; the modification date of the settings, else the creation date, so a modification date alone is
written alone and the two are equal by default). No date is written otherwise, which is what keeps the output
reproducible. When the settings give a document identifier, the renderer replaces the `/ID` of the trailer with an array
of the 16 bytes of the identifier as the permanent part (a hexadecimal string) and a placeholder second part; the PDF
library persists the permanent part of `/ID` when it saves and derives the changing part from the content, so the
identifier tells two files with the same document identifier apart and the second part is never settable. When the
settings
name a PDF/A-3 level the document is identified as PDF/A at that level after the information dictionary and the XMP
packet are complete, because PDF/A synchronizes the two (PdfKit then rebuilds the packet from the information
dictionary, so a PDF/A file keeps the producer in both places and no separate creator tool); the PDF/UA identification
stays. The identification is decided before the metadata is written, because it cannot be taken back: when the settings
name a level and the layout has empty signature fields (see Signature fields), the renderer adds one error diagnostic,
writes no PDF/A identification, and still draws the fields, so that the file makes no claim that it cannot keep, and the
error stops the compiler from writing it.

##### Custom properties

`ApplyMetadata` writes the custom properties of the settings (issue #125) after the XMP packet, the PDF/UA
identification, and the standard entries of the information dictionary, and before the PDF/A identification, so before
the pages are drawn (the signature fields are added by `DrawPages`): a fact is therefore part of the file that a later
signature covers. Each fact is written with `PdfDocument.SetXmpProperty(namespace, prefix, name, value)`, which keeps
the PDF/A extension schema description of the property in step whether or not the file is PDF/A, and each copy with
`Info.SetCustomEntry(name, value)`, in the order of the resolved set (ordinal, so the bytes do not depend on the order
of the input). The resolver has checked every name, value, namespace, and prefix by the rules of the PDF library and of
PDF, so the calls should not refuse anything; an `ArgumentException` anyway (a rule that a later version of the library
changes) is caught and reported as `PM0059`, an error, in the diagnostics of the rendering, and the file is still
written, so that a library update cannot crash a build. `PdfRenderer.AllowsCustomInfo(level)` is the one rule for the
information dictionary: custom entries are allowed for no level and for PDF/A-1, -2, and -3, and not for PDF/A-4 (`A4`,
`A4e`, `A4f`), whose information dictionary may hold only `/ModDate`; the compiler passes its result to the resolver,
which then skips every copy with `PM0060`. The XMP packet is the one place that every part allows. `PdfALevel` writes
only PDF/A-3 today, so the PDF/A-4 branch is reachable only through this function and the resolver.

##### Attachments

Each attachment is embedded as an associated file under its name with its media type, description, and relationship to
the document (source, data, supplement, and so on), with the settings' attachment date as its creation and modification
date (none when the settings give none, so that the output does not depend on the clock, and never a value read from the
clock). PdfKit writes the checksum of every file, and it verifies against the bytes that were given. Attachments are
embedded after the pages are drawn.

##### Determinism

The renderer reads nothing but its arguments and the version of its own assembly: no clock, no random identifiers, no
environment. On one runtime the same layout and settings therefore give the same bytes for one build of the library; a
different version of the library writes a different producer text, which is intended. The bytes of a compressed stream
come from the compressor of the runtime (Deflate), which may differ between .NET versions without changing what is
decoded; the output of two runtimes is thus equivalent (the same decoded content) but not necessarily byte-identical.
Setting `CompressStreams` to false takes the compressor out of the file.

##### Drawing a page

Items are drawn in list order, except that the decoration of layers that goes behind the content is drawn first and then
the fills of the page, and the decoration in front of the content is drawn last. Layout coordinates (origin at the top
left, vertical axis down) are converted to PDF coordinates by subtracting from the page height. Each page has the size
of its own geometry when it has one and the size of the layout otherwise.

- **Fills** (panels and bars) are rectangles filled in their color inside an artifact of type layout. Layout places one
  fill per line, so fills that touch vertically and have the same left edge, width, and color are first joined into one
  rectangle: separate rectangles show hairline seams between the lines in some viewers. Fills lie behind everything, so
  drawing them first changes nothing that can be seen.
- **Rules** are rectangles filled in their color, in the same kind of artifact, drawn in list order.
- **Content lines** (`PlacedText` with the role content) are drawn as follows. First the background panels of the runs
  that have one (as artifacts; `DrawPanels`). Then the text, in stretches: consecutive runs that share a link form a
  stretch tagged with the element of the link, the other runs are tagged with the element of the line. Each run sets its
  color, begins a text object, sets the font that layout measured with, sets the character spacing of the run when it
  has one, moves to the run position at the baseline, shows the text, sets the character spacing back to zero when it
  was set, and ends the text object. A run whose text has a character that another face draws (a check mark, an arrow, a
  mathematical symbol, or an emoji) is shown as the stretches that layout measured (`FontFace.Runs`): the font is set to
  the face of each stretch in turn, inside the same text object, and the stretch is shown with it; one `PdfEmbeddedFont`
  exists for each distinct face, so each face is embedded once and as a subset. Then underline and strike-through lines
  of the runs, as artifacts.
- **Header and footer lines** are drawn as pagination artifacts with the subtype header or footer, outside the
  structure. The panels of the runs that have one (a span with a background) are drawn first, as layout artifacts the
  size of the run and the height of the line, in the same way as for a content line (`DrawPanels`); a run without a
  background writes nothing more than before.
- **Decoration of layers** (`PlacedShape`, `PlacedPicture`, `PlacedTextBlock`) is drawn with its own graphics state,
  saved before and restored after it, so that nothing else on the page is affected: opacity (only when below 1) as the
  fill and stroke alpha, rotation about the center of its box, and a clip to its box for pictures and text. `DrawShape`
  and `DrawDecorationText` draw a shape and one line of decoration text (the panels of its runs first). A shape is a
  filled rounded rectangle and an outline that lies inside the box, so that a box of the size of the page keeps its
  edge; a picture is drawn in its fit rectangle; text lines are drawn as artifacts (a watermark with the pagination type
  and the watermark subtype), except lines that carry content, which are drawn like content lines.
- **Pictures of figures** (`PlacedImage`) are drawn inside the figure element they belong to, with the bounding box of
  the figure set, or as a layout artifact when they have no element (decoration). The alternative text is set by the
  tagger. `DrawPicture` draws the picture inside that marked content or artifact: a picture drawn as pixels with
  `DrawImage` as before, and a vector drawing by `VectorPainter` (see *VectorPainter Design*) as paths and real text,
  with no image written for it. The tagging, alternative text, and bounding box code is the same for both, so a vector
  figure has the same structure and the same place in the reading order as a figure of pixels, all its text is in
  embedded fonts, and the accessibility and PDF/A checks that the compiler runs on the finished file find nothing in it.
  A picture whose element is a `Formula` (an equation, see *StructureTagger Design*) is drawn inside a span of marked
  content `/Span <</ActualText (tex)>> BDC ... EMC` that lies within the marked content of the formula element and holds
  the drawing, where `tex` is the TeX text that is also the alternate description of the element: the glyphs of an
  equation are those of a math font (the mathematical italic letters of Unicode), which text extraction cannot map back
  to what the author wrote, so a reader or a search tool that copies the equation gets the TeX (the same mechanism as
  the *Replacement text of broken tokens*). Every other picture is drawn as before. A picture that has a link
  (`PlacedImage.Link`: an equation in link text, whose formula element is a child of the link element) gets a clickable
  area of that link over its bounds, added right after it is drawn while the link element is open (`AddLinkArea` with
  the TeX as the description of the area, shared with the areas of the text of the link), so the whole text of a link
  with an equation in it can be clicked; a picture without a link gets none. The picture of an equation is a transparent
  drawing, so no white box is painted behind it (see *VectorPainter Design*).
- **Empty table cells** (`PlacedCellAnchor`) draw nothing but enter their element, so that every row of a table has all
  its cells.
- **Signature fields** (`PlacedSignatureField`) are added to the page at their rectangle through PdfKit as empty
  signature fields; the widget annotation becomes a form element of the table cell of the signature line. A field that
  PdfKit rejects (a name used twice) is reported as `PM0032` (Warning) and left out. A PDF/A level together with empty
  signature fields is reported once as `PM0032` (Error) before drawing starts: an empty field has no appearance, which
  PDF/A (ISO 19005-3, 6.3.3) requires of a visible field, so the file could not conform (owner decision D3: an error and
  no claim, instead of a warning and a claim that fails the validator).
- **Link areas** (`PlacedLink`) are not drawn; they are used when the stretch of linked text is drawn (see below).

##### Kerning

A run is shown as one text per stretch of one face (a text of one face is one stretch), except that a face that kerns
and a text with spaces is shown piece by piece (the words and the spaces of `FontFace.Pieces`), each word by PdfKit with
the kerning that `FontFace.Measure` measured with, so the distance a drawn word advances equals its measured width and
no adjustment reaches across a space. A justified line widens each space by a position adjustment; white space stays in
the stretch of the primary face, so the adjustment of a space never depends on a fallback face.

##### Letter spacing

A run with a letter spacing other than zero sets the character spacing operator (`Tc`) to the spacing right after the
font is set, and sets it back to zero before the text object ends. The spacing is graphics state that outlives the text
object, so the reset keeps the next run from being spaced; a run without spacing writes neither operator, so the file of
text without letter spacing is exactly the file as before. The operator adds the spacing after every glyph that is
shown, the blank space glyph that ends a line of running text included (it is not counted in any width); the position
adjustments of a justified line are not changed by it. Layout measured the run as the face plus the spacing of each
character, so a spaced run ends where layout said it would.

##### Text rise

A run with a rise other than zero (a superscript or a subscript) sets the text rise operator (`Ts`) to the rise right
after the position of the run is set, and sets it back to zero after the text of the run, before the text object ends.
The rise is graphics state like the character spacing, so the reset keeps the next run on the baseline; a run without a
rise writes no operator, so the file of text without scripts is exactly the file as before. The rise is the one of the
placed run (layout coordinates run downward, but the operator takes the rise upward, as the run carries it). The
underline and strike-through lines of a raised run are drawn at its raised baseline. The rise moves the glyphs only, so
the text that a reader extracts and the structure of the page do not change.

##### Destinations, bookmarks, and page labels

After the last page the renderer sets one named destination for every `PlacedDestination` of the pages, in the order of
the names so that the output is stable, landing a little above the top of its row so that a heading keeps its space
above it. The outline is built from the outline entries of the layout, nested by depth: the parent of an entry is the
last entry of the depth above (the layout gives depths without gaps), and an entry is shown open as the layout says. An
entry whose destination is not defined is left out. The page labels are written as ranges of the layout, each with its
numbering style (decimal, Roman, or letters), prefix, and first number; a layout without labels writes none.

##### Trailing space

A line of running text ends with a blank space glyph (code lines do not), drawn after the measured text and not counted
in any width. Text extraction sees only glyphs in drawing order, so without it the last word of a line and the first
word of the next would read as one word, and a list marker would be joined to its text. The space is drawn inside the
element of the last stretch, so it is part of the element's text. No space is drawn after a run that does not end its
word: a piece of a broken token that is not the last, or a piece that ends at a hyphen or a break hint (a zero-width
space or a soft hyphen) inside a word (`WordContinues`), so that the word reads unbroken. The hyphen that a line draws
at a soft hyphen is part of a broken token: it is a segment (or part of a segment) with a `Fragment`, so it is inside
the replacement text, which is empty for every piece but the first, and extraction never sees it.

##### Replacement text of broken tokens

A run that is a piece of a long token that a line broke inside (`PlacedRun.Fragment`) is drawn inside a marked-content
sequence `/Span <</ActualText (...)>> BDC ... EMC` (ISO 32000-2, 14.9.4), within the marked content of the element of
the line. The piece that starts the token carries the whole token as its replacement text and every later piece an empty
one, so text extraction and copy-paste give the token back whole, in reading order, even over several lines or cells.
The sequence encloses the text object of the run only; the line-end space of the last piece is drawn after it as a run
of its own, so that it still separates words. The sequence is not written for runs without a fragment, so the file of
text without broken tokens is exactly the file as before. Spike result: the text extractor of the PDF library applies
the replacement text once for the whole span and the empty one of the later pieces adds nothing; the structure of the
page and the PDF/A and PDF/UA checks are unchanged.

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
address when the text is empty) and to the link element through the tagger, so it is part of the structure. The text of
a stretch (`LinkText`) is the text of its runs, except that a word that a line broke inside (a run with a
`TokenFragment`) is given once as the whole word of the fragment, as text extraction gives it: a piece of a broken word
may end with the hyphen that a soft hyphen drew, which belongs to the drawing and not to the text, so neither the piece
nor the hyphen reaches the description. A link that
wraps over lines has one area per line and stays one element, because the tagger keeps the element open while
consecutive lines continue it.

A link whose element names a destination inside the document (`Dest`) gets a link annotation to that named destination
instead. The destination must be one that the pages define (the names are known before the first page is drawn, so a
link may point to a later page); otherwise the warning `PM0010` is given and the text stays without an area.

##### Cancellation and progress

`Render(layout, settings, control)` takes the `CompileControl` of the compilation (`CompileControl.None` when it is
omitted). `DrawPages` calls `Advance` with a `Rendering` report before it draws each page (`Page`, the page count, and
the part from `Page.Identity`; no part for a page without an identity), which checks the token, reports, and checks
again. `Render` checks once more just before `PdfDocument.ToArray`, because saving the document is one call that cannot
be interrupted, so a cancelled compilation ends there and returns no bytes. That check is one of the five checkpoints
with a name: it calls `CompileControl.Check(CompileControl.Checkpoints.RenderSave)`, which calls the internal test seam
`CompileControl.Checkpoint` (`null` in every real compilation) just before it looks at the token. The reports change
nothing that is drawn: the bytes with a control that is never cancelled are those without one. See *Cancellation and
progress* in *Compiler Design*.

#### Error Handling

A null layout or settings raises `ArgumentNullException`; a title or language that is null, empty, or white space raises
`ArgumentException`. A line of content without a structure element is a defect of the layout stage and raises
`InvalidOperationException` instead of being drawn untagged; the check is made on the line itself before its runs are
looked at, so that a content line without runs (which would draw nothing) is refused too, while a blank line of code
that has an element is accepted and draws nothing. PdfKit exceptions are not caught: they indicate a defect
(for example an element that was not ended) and must not be hidden. Problems with the content are diagnostics
(`PM0010` for a link that cannot be written, `PM0032` for a signature field that cannot be added).

#### Dependencies

- **StructureTagger**: the open structure elements and the link areas.
- **VectorPainter**: the paths and text of a vector drawing of a figure.
- **PageLayout** (Layout): the items, structure nodes, label ranges, outline, and page setup that are drawn;
  **FontLibrary** (Layout) for `FontFace`, its kerning, and its pieces.
- **Theme** (Theming): the `Rgb` color type.
- **ProjectFile** (Project): the numbering styles of the page labels and the attachment type.
- **Compiler**: the `Diagnostic` type and its codes, which every stage uses to report problems (the only part of the
  Compiler unit that the stages depend on).
- **PdfKit** (Shared Package): documents, pages, content, tagging, annotations, XMP, outlines, named destinations, page
  labels, embedded files, PDF/A, signature fields, and saving.

#### Callers

The compiler stage, which calls `Render` once per compilation with the layout of the document and the settings derived
from the options and the project.
