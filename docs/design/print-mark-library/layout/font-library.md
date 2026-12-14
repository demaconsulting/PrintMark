### FontLibrary

![Layout Structure](LayoutView.svg)

The FontLibrary unit provides the bundled fonts to the rest of layout. Its source file is `Layout/FontLibrary.cs`, which
also holds the supporting `FontFace` type.

#### Purpose

Output must not depend on fonts installed on the machine that compiles a document, and layout must measure with exactly
the font that the renderer draws with. The unit is the only place that knows where the font files are, loads them, and
turns a family name with a weight and slant into a face. It also makes text safe to draw: characters that a face cannot
show would be drawn as an empty box, which makes a PDF file inaccessible, so they are replaced by a question mark before
the text is measured or drawn.

#### Data Model

`FontFace` is an immutable class holding the family name, the bold and italic flags, and the loaded `PdfEmbeddedFont`.
It measures text (`Measure`: advance width without kerning, in points), reports glyph height above (`Ascent`) and below
(`Descent`) the baseline at a size, computes where the baseline lies in a line box (`BaselineOffset`: half the leading
above the glyphs), and tells whether a character has a glyph (`CanShow`).

`FontLibrary` holds a fixed table of twelve lazily loaded faces: three families (`Liberation Sans`, `Liberation Serif`,
`Liberation Mono`, named by the constants of `BuiltInTheme`) times regular, bold, italic, and bold italic. Each entry is
a thread-safe `Lazy`, so a face is loaded at most once and only when first requested. `FontLibrary.Default` is a
process-wide instance. The font files are embedded resources named `DemaConsulting.PrintMark.Fonts.{Family}-{Style}.ttf`
(for example `LiberationSans-BoldItalic.ttf`).

#### Key Methods

##### FontLibrary.Resolve(family, bold, italic)

Returns the shared face. The family is matched ignoring case against the three bundled names. Preconditions: `family` is
not null and names a bundled family. Postcondition: repeated calls with equal arguments return the same instance.

##### FontFace.Measure(text, size)

Measures the advance width at `size` points with kerning off. Kerning is off because the renderer shows text without
kerning; this keeps measured and drawn widths identical and makes the width of a text the sum of the widths of its
parts, which line breaking relies on.

##### FontLibrary.Substitute(face, text, replaced, substituted)

Walks the text by Unicode scalar value (a surrogate pair is one character). A character the face cannot show is looked
up in a small table of substitutes for status symbols (the check marks U+2713, U+2714, U+2705, and U+2611 become the
square root sign; the crosses U+2717, U+2718, U+274C, U+274E, and U+2612 become the multiplication sign; the warning
sign and exclamation mark become `!`; invisible format characters such as the emoji selector U+FE0F and the zero-width
joiner are dropped). When the table has an entry and the face can show the look-alike, the look-alike is written and the
symbol is added to `substituted` (dropped characters are not reported); otherwise the character becomes `?` and its
scalar value is added to `replaced`. White space that line breaking folds into spaces (`IsBreakingWhitespace`: any white
space except the non-breaking spaces U+00A0, U+2007, and U+202F) is left alone because it is never drawn. A text without
unshowable characters is returned as the same string instance. Preconditions: `face` and `text` are not null.
`BlockLayouter.MakeShowable` reports `replaced` characters as `PM0008` (Warning) and `substituted` symbols as `PM0035`
(Info), each once per distinct character.

#### Error Handling

An unknown or null family is rejected with `ArgumentException` or `ArgumentNullException`: a theme that names a font
that is not bundled is an error that must surface, not be drawn with a guessed font. A font file missing from the
assembly (a packaging defect) raises `InvalidOperationException` when the face is first requested. PdfKit validates the
font when it is loaded; the bundled fonts are known to pass.

#### Dependencies

- **Liberation Fonts** (runtime OTS): the font files; see *Liberation Fonts Integration Design*.
- **PdfKit** (Shared Package): `PdfEmbeddedFont` loads the files, measures text, and maps characters to glyphs; see
  *PdfKit Integration Design*.
- **BuiltInTheme** (Theming): the constants naming the bundled families.

#### Callers

`LineBreaker` (measuring and the white space rule), `BlockLayouter` (resolving faces, substitution), `Paginator`
(header and footer faces and measuring), `PageLayout` (the type of a run's face), and the renderer (drawing with
`FontFace.Font`).
