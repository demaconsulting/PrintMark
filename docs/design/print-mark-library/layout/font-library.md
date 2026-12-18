### FontLibrary

![Layout Structure](LayoutView.svg)

The FontLibrary unit provides the fonts to the rest of layout: the bundled fonts and the custom fonts of a theme. Its
source files are `Layout/FontLibrary.cs`, which also holds the supporting `FontFace` type, and `Layout/CustomFonts.cs`.

#### Purpose

Output must not depend on fonts installed on the machine that compiles a document, and layout must measure with exactly
the font that the renderer draws with. The unit is the only place that knows where the font files are, loads them, and
turns a family name with a weight and slant into a face. A theme may define families of its own (TrueType or CFF
outlines) that take the place of a bundled family or add a new one. The unit also makes text safe to draw: characters
that a face cannot show would be drawn as an empty box, which makes a PDF file inaccessible, so they are replaced by a
look-alike or a question mark before the text is measured or drawn.

#### Data Model

`FontFace` is an immutable class holding the family name, the bold and italic flags, the loaded `PdfEmbeddedFont`, and
whether the face kerns. It measures text (`Measure`: advance width in points), reports glyph height above (`Ascent`) and
below (`Descent`) the baseline at a size, computes where the baseline lies in a line box (`BaselineOffset`: half the
leading above the glyphs), and tells whether a character has a glyph (`CanShow`).

`FontLibrary` holds a fixed table of twelve lazily loaded faces: three families (`Liberation Sans`, `Liberation Serif`,
`Liberation Mono`, named by the constants of `BuiltInTheme`) times regular, bold, italic, and bold italic. Each entry is
a thread-safe `Lazy`, so a face is loaded at most once and only when first requested. `FontLibrary.Default` is a
process-wide instance without kerning. The font files are embedded resources named
`DemaConsulting.PrintMark.Fonts.{Family}-{Style}.ttf` (for example `LiberationSans-BoldItalic.ttf`). A library is made
with a kerning switch (the faces it hands out all kern or none does) and an optional `CustomFonts` set.

`CustomFonts` is an immutable set of families by name (compared ignoring case), each with up to four faces (regular,
bold, italic, bold italic) as loaded fonts. A family exists only when its regular face loaded; a family that the theme
defines but of which no regular face could be loaded is remembered as *unusable* (`IsUnusable`), so that the library
can tell it from a name that nothing defines. `CustomFonts.None` is the
empty set. A library keeps the faces it wrapped for a custom family in a concurrent dictionary keyed by the family as
defined and the weight and slant that were asked for, so that one font file used for two requests is wrapped twice and
each face reports the request it answers. `FontLibrary.BundledFamilies` is a read-only view of the three names (a
`ReadOnlyCollection` over the shared array), so a caller cannot change the names that validate and resolve families.

#### Key Methods

##### FontLibrary.Resolve(family, bold, italic)

Returns the shared face. A custom family of the set wins over a bundled family of the same name; of a custom family the
face that was asked for is returned, and a missing face falls back in a fixed order: the other slant of the same weight
(for an italic face that is missing, the upright face of the same weight; an upright face is never replaced by an italic
one), the regular weight of the same slant, the regular face. Otherwise the family is matched ignoring case against the
three bundled names. A family that the theme defines but whose fonts could not be loaded (the problem was reported as
`PM0018` when the fonts were loaded, and the diagnostic is kept) is drawn with the bundled sans-serif face of the weight
and slant that were asked for, so that one unusable font file does not stop the document; the theme binder accepts the
family because the theme defines it, so layout must be able to resolve it. Preconditions: `family` is not null and names
a custom, bundled, or unusable family. Postcondition: repeated calls with equal arguments return the same instance.

##### FontFace.Pieces(text) and FontFace.Measure(text, size)

`Pieces` splits a text into the stretches of characters other than the space and the single spaces between them.
`Measure` returns the advance width at `size` points. Without kerning the text is measured by PdfKit as it is. With
kerning each piece is measured by PdfKit with the kerning pairs of the font and the widths are added, so the adjustments
between the letters of a word are included and none reaches across a space. This keeps the width of a text equal to the
sum of the widths of its words and spaces, which line breaking and justification rely on, and the renderer draws every
piece with PdfKit's kerning too (see *PdfRenderer Design*), so a measured width is the width that is drawn.

##### CustomFonts.Load(specs, scope, diagnostics)

For each family specification reads every face file through the file scope (so the link mode and roots of the scope
apply) and loads it from the bytes. Loading fails in exactly three ways that are the font's fault: the file cannot be
read, the file holds a font collection (more than one face), or PdfKit rejects the font because it is not a usable font,
uses an unsupported feature, or its license forbids embedding. Each is added to `diagnostics` as `PM0018` (Error) with
the file name and the reason, and the face is left out; any other exception is a defect and propagates. A font whose
license forbids subsetting is loaded and reported as `PM0018` (Info) with its size, because it is embedded whole. A face
with CFF outlines is subset like a TrueType face. A family without a usable regular face is not defined. With a null
scope (a compilation of Markdown sources that has no file scope) no face can be read: each face the specifications name
is added as `PM0018` (Error) "cannot be read: there is no file scope" and the family is not defined, so that text in it
is drawn with the bundled sans-serif face; the path with a scope is unchanged. Preconditions: the `specs` and
`diagnostics` arguments are not null.

##### FontLibrary.Substitute(face, text, replaced, substituted)

Walks the text by Unicode scalar value (a surrogate pair is one character). A character the face cannot show is looked
up in a small table of substitutes for status symbols (the check marks U+2713, U+2714, U+2705, and U+2611 become the
square root sign; the crosses U+2717, U+2718, U+274C, U+274E, and U+2612 become the multiplication sign; the warning
sign and exclamation mark become `!`, and so on). When the table has an entry and the face can show the look-alike, the
look-alike is written and the symbol is added to `substituted`; otherwise the character becomes `?` and its scalar value
is added to `replaced`. Both are *reports*: a look-alike is a replacement too. Two groups of invisible characters are
dropped without a report: the characters that only control breaking (the zero-width space U+200B, the word joiner
U+2060, and the zero-width no-break space U+FEFF) when the face has no glyph for them, because they have nothing to show
and are not unsupported characters; and the selectors and joiners (U+FE0E, U+FE0F, U+200C, U+200D) that directly follow
a character that was itself replaced, which belong to that character, whether or not the face has a glyph of its own for
them (a selector or joiner left behind a `?` or a look-alike means nothing, and a glyph of a custom font for it could be
visible). The check for these comes before the check whether the face can show the character. The same selector or
joiner standing alone, or after a character that was shown, is judged like any other character: shown when the face has
a glyph for it, and otherwise an unsupported character (a `?` and a report in `replaced`). White space that line
breaking folds into spaces (`IsBreakingWhitespace`: any white space except the non-breaking spaces U+00A0, U+2007, and
U+202F) is left alone because it is never drawn. A text without unshowable characters is returned as the same string
instance. Preconditions: `face` and `text` are not null. `BlockLayouter.MakeShowable` reports `replaced` characters as
`PM0008` (Warning) and `substituted` symbols as `PM0035` (Warning), each once per distinct character.

#### Error Handling

An unknown or null family is rejected with `ArgumentException` or `ArgumentNullException`: a theme that names a font
that is not bundled or defined is an error that must surface, not be drawn with a guessed font (the theme binder reports
it before layout, so this is a defect guard). A family that the theme defines whose fonts failed to load is not unknown:
it is drawn with the bundled sans-serif face, and the load problem stays reported. A font file missing from
the assembly (a packaging defect) raises `InvalidOperationException` when the face is first requested. PdfKit validates
the font when it is loaded; the bundled fonts are known to pass. A custom font that cannot be used is a problem of the
theme and is handled locally: it is reported as `PM0018` and the other faces and families still load, so that one bad
file does not stop the document.

#### Dependencies

- **Liberation Fonts** (runtime OTS): the font files; see *Liberation Fonts Integration Design*.
- **PdfKit** (Shared Package): `PdfEmbeddedFont` loads the files, measures text with and without kerning, and maps
  characters to glyphs; see *PdfKit Integration Design*.
- **FileScope** (Shared Package): the scope through which custom font files are read; see *FileScope Integration
  Design*.
- **BuiltInTheme** (Theming): the constants naming the bundled families.
- **Theme** (Theming): the font specifications of a theme.
- **Compiler**: the `Diagnostic` type and the code `PM0018`.

#### Callers

`LineBreaker` (measuring and the white space rule), `BlockLayouter` (resolving faces, substitution), `Paginator` and
`PageLayerPainter` (header, footer, and layer faces and measuring), `PageLayout` (the type of a run's face), and the
renderer (drawing with `FontFace.Font`). The compiler creates the library of a compilation from the kerning switch and
the custom fonts of the theme.
