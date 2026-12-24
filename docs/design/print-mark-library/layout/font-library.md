### FontLibrary

![Layout Structure](LayoutView.svg)

The FontLibrary unit provides the fonts to the rest of layout: the faces of the font packages and the custom fonts of a
theme, and the fallback from one face to another for each character that a face lacks. Its source files are
`Layout/FontLibrary.cs`, which also holds the supporting `FontFace` type and the `FaceRun` record, and
`Layout/CustomFonts.cs`.

#### Purpose

Output must not depend on fonts installed on the machine that compiles a document, and layout must measure with exactly
the font that the renderer draws with. PrintMark bundles no font file: the faces come from the Fonts Shared Package (the
`DemaConsulting.Fonts` package and its data packages for Liberation, Noto Sans, Noto Sans Math, Noto Sans Symbols, and
Noto Emoji). The unit is the only place that turns a family name with a weight and slant into a face, loads the faces
for the PDF writer, and finds the face that draws a character that another face lacks, so that check marks, crosses,
warning signs, arrows, mathematical symbols, and monochrome emoji are drawn as written. A theme may define families of
its own (TrueType or CFF outlines) that take the place of a bundled family or add a new one. The unit also makes text
safe to draw: a character that no face has would be drawn as an empty box, which makes a PDF file inaccessible, so it is
replaced by a question mark before the text is measured or drawn.

#### Data Model

`FontFace` is an immutable class holding the family name, the bold and italic flags, the loaded `PdfEmbeddedFont`, the
face of the font package that it was loaded from (`Source`), and whether the face kerns. A face that the library hands
out for a request is a *primary* face: text in it can hold characters that it lacks. `FontFace.Runs(text)` splits a text
with `GlyphFallback.SplitRuns` into `FaceRun` values (a face and the text of one stretch), the primary face where it has
the glyphs and the face of the fallback chain for the other characters. `Measure` is the sum of the widths of the
stretches (advance width in points), so measuring and drawing, which also draws the stretches, agree, and the line
breaker needs no knowledge of fallback: a word with a symbol is one word of one style whose width is the sum of its
stretches. White space stays on the primary face, so the width of a space never depends on its neighbor and
justification is unaffected. A text made only of the characters 0 to 255 that the primary face covers (checked once per
face from a table) is one stretch without any splitting. `FontFace` also reports glyph height above (`Ascent`) and below
(`Descent`) the baseline at a size, computes where the baseline lies in a line box (`BaselineOffset`: half the leading
above the glyphs), tells whether the face itself has a glyph (`CanShow`), makes text showable (`MakeShowable`), and
lists the characters that no face has (`FindMissing`).

`FontLibrary` holds the standard fallback chain (`FontFallbackChain.CreateStandard` over the five collections:
Liberation, Noto Sans, Noto Sans Math, Noto Sans Symbols and Symbols 2, and Noto Emoji, in that fixed order) and a
`FontResolver` over it with `MapCommonAliasesToBundled` set (Arial, Segoe UI, Times New Roman, Courier New, and the
generic keywords resolve to the Liberation family of their design) and `UseSystemFonts` off, so that the output never
depends on the machine. The resolver of a library without custom faces is shared, because it is thread safe and caches
its requests. The `PdfEmbeddedFont` of a face of a font package is loaded once per process, on first use, from the
stream and face index that the face gives, and shared by every library; wrapping a face for a request (the primary
faces, by face, family, weight, and slant, and the fallback faces, by face) is cached per library, so repeated requests
give the same instance. A library is made with a kerning switch (the faces it hands out all kern or none does) and an
optional `CustomFonts` set. `FontLibrary.Default` is a process-wide instance without kerning. One `PdfEmbeddedFont`
exists for each distinct face (the equality of a Fonts face is by data, family, and style), so the renderer embeds a
face once however many styles and sizes use it.

`CustomFonts` is an immutable set of families by name (compared ignoring case), each with up to four faces (regular,
bold, italic, bold italic). Each face is a Fonts face made from the bytes of the file (`FontFace.FromBytes`) under the
family name and the style slot that the theme gave it (`WithFamily`, `WithStyle`), whatever the font file says about
itself, with the `PdfEmbeddedFont` loaded from the same bytes. A family exists only when its regular face loaded; a
family that the theme defines but of which no regular face could be loaded is remembered as *unusable* (`IsUnusable`),
so that the library can tell it from a name that nothing defines. `CustomFonts.None` is the empty set. The loaded faces
of the usable families (`CustomFonts.Faces`) are the `AdditionalFaces` of the resolver: they win over a bundled family
of the same name and over a common name, are found by family name only, and are never used as a fallback face, so the
standard chain draws the characters that a custom face lacks. The faces that the library wraps for a request are keyed
by the face and the weight and slant that were asked for, so that one font file used for two requests is wrapped twice
and each face reports the request it answers. `FontLibrary.BundledFamilies` is a read-only view of the family names of
the standard chain (a `ReadOnlyCollection` over the shared array), so a caller cannot change the names.

#### Key Methods

##### FontLibrary.Resolve(family, bold, italic) and ResolveList(familyList, bold, italic)

`Resolve` returns the shared primary face for one family name. The request goes to the `FontResolver` as a one-family
list (quoted when the name holds a character that the list syntax uses). A custom family of the theme wins over a
bundled family of the same name; of a custom family the face that was asked for is returned, and a missing face falls
back in a fixed order: the other slant of the same weight (for an italic face that is missing, the upright face of the
same weight; an upright face is never replaced by an italic one), the regular weight of the same slant, the regular
face. Otherwise the family is matched ignoring case against the families of the chain, or as a common name that maps to
one. A family that the theme defines but whose fonts could not be loaded (the problem was reported as `PM0018` when the
fonts were loaded, and the diagnostic is kept) is drawn with the bundled sans-serif face of the weight and slant that
were asked for, so that one unusable font file does not stop the document; the theme binder accepts the family because
the theme defines it, so layout must be able to resolve it. Preconditions: `family` is not null and names a custom,
bundled, or unusable family. Postcondition: repeated calls with equal arguments return the same instance. `ResolveList`
takes a CSS `font-family` list as the text of a picture writes it and returns the face of the first family that is
found, or the bundled sans-serif face when none is; it never fails (the `SvgTranslator` unit uses it, which has no alias
tables of its own).

##### FontFace.Runs(text), Split, and FontFace.Measure(text, size)

`FontLibrary.Split` calls `GlyphFallback.SplitRuns(primary, text, chain)` and gives each run its face (the primary face
or the shared fallback face of the chain); the neighbors of one face are joined into one stretch, so the face is set
once and kerning reaches across the join, and characters that a stretch's face has no glyph for are left out (layout
replaces such characters before it measures). White space is the exception: a space that the face of its stretch lacks
(a theme font may have no space glyph) keeps its advance and is drawn with the first face of the chain, in the order for
the primary face, that has it, so measuring and drawing never lose a space. `Pieces` splits a text into the stretches of
characters other than the space and the single spaces between them. `Measure` returns the advance width at `size` points
as the sum over the stretches. Without kerning a stretch is measured by PdfKit as it is. With kerning each piece of a
stretch is measured by PdfKit with the kerning pairs of the font and the widths are added, so the adjustments between
the letters of a word are included and none reaches across a space. This keeps the width of a text equal to the sum of
the widths of its words and spaces, which line breaking and justification rely on, and the renderer draws every piece
with PdfKit's kerning too (see *PdfRenderer Design*), so a measured width is the width that is drawn.

Known limitation: the height and the baseline of a line come from the primary face only (`Ascent`, `Descent`, and
`BaselineOffset`), never from a fallback face, so a tall symbol such as a large emoji can reach above or below the
line box of a style with a small line height.

##### CustomFonts.Load(specs, resolver, diagnostics, limits)

For each family specification reads every face file through the content resolver (a file scope, files held in memory, or
a resolver of the caller, so the link mode and roots of a scope apply) as bytes, no larger than the size limit of the
resource limits (128 MiB when the caller gives none), and makes a face from them. Loading fails in exactly four ways
that are the font's fault: the file cannot be read (or the resolver refuses it), the file holds a font collection (more
than one face), the font is not usable or uses a feature that PdfKit does not support, or its license forbids embedding
(`FontFace.IsEmbeddable` is false, or PdfKit refuses it). Each is added to `diagnostics` as `PM0018` (Error) with the
file name and the reason, and the face is left out; any other exception is a defect and propagates. A font whose license
forbids subsetting is loaded and reported as `PM0018` (Info) with its size, because it is embedded whole. A face with
CFF outlines is subset like a TrueType face. A family without a usable regular face is not defined, and its other faces
are not offered to the resolver either. With a null resolver (a compilation of Markdown sources that has no resolver) no
face can be read: each face the specifications name is added as `PM0018` (Error) "cannot be read: there is no file
scope" and the family is not defined, so that text in it is drawn with the bundled sans-serif face; the path with a
resolver is unchanged. Preconditions: the `specs` and `diagnostics` arguments are not null.

##### FontFace.MakeShowable(text, missing) (FontLibrary.MakeShowable)

Splits the text with `GlyphFallback.SplitRuns` and walks it by Unicode scalar value (a surrogate pair is one character).
A character that the face of its run covers is kept, and so is white space that line breaking folds into spaces
(`IsBreakingWhitespace`: any white space except the non-breaking spaces U+00A0, U+2007, and U+202F), which is never
drawn. A character that no face of the chain covers becomes `?` and its scalar value is added to `missing`; that is the
only report of the unit, and every symbol that the chain draws is kept as written and reported as nothing. Three groups
of invisible characters are handled without a report: a zero-width or ignorable character that has nothing to show (the
zero-width space U+200B, the word joiner U+2060, and the zero-width no-break space U+FEFF) is dropped; a non-breaking
space that this face lacks stays when a face of the chain has it (it is drawn with that face) and becomes an ordinary
space otherwise; and a combining mark, emoji modifier, joiner, or selector that directly follows a character that was
itself replaced belongs to that character and is dropped, whether or not a face has a glyph for it (a selector left
behind a `?` means nothing). A visible mark that the face of its character lacks cannot be drawn on that character and
is reported; a visible mark with no character to belong to (at the start of the text, or after white space) is a missing
glyph like any other and becomes `?`. A text of characters that every face covers is returned as the same string
instance. Preconditions: `face` and `text` are not null. `BlockLayouter.MakeShowable` reports the `missing` characters
as `PM0035` (Warning), once per distinct character; the compiler escalates the warning in a strict project.

#### Error Handling

An unknown or null family is rejected with `ArgumentException` or `ArgumentNullException`: a theme that names a font
that is not bundled or defined is an error that must surface, not be drawn with a guessed font (the theme binder reports
it before layout, so this is a defect guard). A family that the theme defines whose fonts failed to load is not unknown:
it is drawn with the bundled sans-serif face, and the load problem stays reported. A character that no face has is
replaced by `?` and reported as `PM0035` by the caller; it never raises. The faces of the font packages are embedded
resources of the package assemblies; PdfKit validates a font when it is loaded, and the packaged fonts are known to pass
(see the verification of the Fonts Shared Package). A custom font that cannot be used is a problem of the theme and is
handled locally: it is reported as `PM0018` and the other faces and families still load, so that one bad file does not
stop the document.

#### Dependencies

- **Fonts** (Shared Package): the faces, their license texts, the family resolution, and the glyph fallback; see *Fonts
  Integration Design*.
- **PdfKit** (Shared Package): `PdfEmbeddedFont` loads the faces, measures text with and without kerning, and maps
  characters to glyphs; see *PdfKit Integration Design*.
- **FileScope** (Shared Package): the resolver through which custom font files are read; see *FileScope Integration
  Design*.
- **BuiltInTheme** (Theming): the constants naming the bundled families.
- **Theme** (Theming): the font specifications of a theme.
- **Compiler**: the `Diagnostic` type and the code `PM0018`.

#### Callers

`LineBreaker` (measuring and the white space rule), `BlockLayouter` (resolving faces, making text showable and reporting
`PM0035`), `SvgTranslator` (`ResolveList`, measuring, and the stretches of a text), `Paginator` and `PageLayerPainter`
(header, footer, and layer faces and measuring), `PageLayout` (the type of a run's face), and the renderer and the
`VectorPainter` (drawing the stretches of a text, each with `FaceRun.Face.Font`). The compiler creates the library of a
compilation from the kerning switch and the custom fonts of the theme.
