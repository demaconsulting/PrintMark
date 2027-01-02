### FontLibrary

![Layout Structure](LayoutView.svg)

The FontLibrary unit provides the fonts to the rest of layout: the faces of the font packages and the custom fonts of a
theme, and the fallback from one face to another for each character that a face lacks. Its source files are
`Layout/FontLibrary.cs`, which also holds the supporting `FontFace` type and the `FaceRun` record,
`Layout/CustomFonts.cs`, and `Layout/SystemFonts.cs` (the installed fonts, which are opt-in).

#### Purpose

Output must not depend on fonts installed on the machine that compiles a document unless the caller opts in, and layout
must measure with exactly the font that the renderer draws with. PrintMark bundles no font file: the faces come from the
Fonts Shared Package (the `DemaConsulting.Fonts` package and its data packages for Liberation, Noto Sans, Noto Sans
Math, Noto Sans Symbols, Noto Emoji, and Montserrat). The unit is the only place that turns a family name with a weight
and slant into a face, loads the faces for the PDF writer, and finds the face that draws a character that another face
lacks, so that check marks, crosses, warning signs, arrows, mathematical symbols, and monochrome emoji are drawn as
written. A theme may define families of its own (TrueType or CFF outlines) that take the place of a bundled family or
add a new one. The unit also makes text safe to draw: a character that no face has would be drawn as an empty box, which
makes a PDF file inaccessible, so it is replaced by a question mark before the text is measured or drawn.

#### Data Model

`FontFace` is an immutable class holding the family name, the weight that was asked for (on the CSS scale; `Bold` is a
weight of 600 or more) and the italic flag, the loaded `PdfEmbeddedFont`, the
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

`FontLibrary` holds the standard fallback chain (`FontFallbackChain.CreateStandard` over the six collections:
Liberation, Noto Sans, Noto Sans Math, Noto Sans Symbols and Symbols 2, and Noto Emoji, in that fixed order, and
Montserrat, which is not a standard stage and so becomes the last stage) and a `FontResolver` over it with
`MapCommonAliasesToBundled` set (Arial, Segoe UI, Times New Roman, Courier New, and the generic keywords resolve to the
Liberation family of their design) and `UseSystemFonts` off, so that the output never depends on the machine. Montserrat
is in the chain only so that it is a bundled family that a theme can name with no `fonts` entry (it is listed last in
`BundledFamilies`); it has no character that an earlier stage lacks (the Fonts tests check every code point of its six
faces), so it never changes which face draws a character, and the width that a text gets in another family never depends
on it. The resolver of a library without custom faces is shared, because it is thread safe and caches its requests. The
`PdfEmbeddedFont` of a face of a font package is loaded once per process, on first use, from the stream and face index
that the face gives, and shared by every library; wrapping a face for a request (the primary faces, by face, family,
weight, and slant, and the fallback faces, by face) is cached per library, so repeated requests give the same instance.
A library is made with a kerning switch (the faces it hands out all kern or none does) and an optional `CustomFonts`
set. `FontLibrary.Default` is a process-wide instance without kerning. One `PdfEmbeddedFont` exists for each distinct
face (the equality of a Fonts face is by data, family, and style), so the renderer embeds a face once however many
styles and sizes use it.

`CustomFonts` is an immutable set of families by name (compared ignoring case), each with a face for every weight and
slant slot that the theme states: the four basic slots (regular, bold, italic, bold italic) and the other weights (thin,
extra-light, light, medium, semi-bold, extra-bold, and black, each upright and italic, see `FontSpec.Others`), keyed by
weight and slant. Each face is a Fonts face made from the bytes of the file (`FontFace.FromBytes`) under the
family name and the weight and slant of the slot that the theme gave it (`WithFamily`, `WithStyle(weight, italic)`),
whatever the font file says about
itself, with the `PdfEmbeddedFont` loaded from the same bytes. A family exists only when its regular face loaded; a
family that the theme defines but of which no regular face could be loaded is remembered as *unusable* (`IsUnusable`),
so that the library can tell it from a name that nothing defines. `CustomFonts.None` is the empty set. The loaded faces
of the usable families (`CustomFonts.Faces`) are the `AdditionalFaces` of the resolver: they win over a bundled family
of the same name and over a common name, are found by family name only, and are not part of the fallback chain unless
the theme names the family as a fallback font (see below), so otherwise the standard chain draws the characters that a
custom face lacks. The faces that the library wraps for a request are keyed by the face and the weight and slant that
were asked for, so that one font file used for two requests is wrapped twice and each face reports the request it
answers. `FontLibrary.BundledFamilies` is a read-only view of the family names of the standard chain (a
`ReadOnlyCollection` over the shared array), so a caller cannot change the names.

`SystemFonts` (file `Layout/SystemFonts.cs`) is the opt-in source of installed faces. A `FontLibrary` made without one
(`null`, the default) never looks at an installed font: no field, cache, or scan exists for it. `SystemFonts.Installed`
reads `SystemFontCatalog.Faces` of the Fonts package (the font folders of the operating system, scanned once per process
when first asked for); `new SystemFonts(source)` takes any list of Fonts faces, which is how the tests use the faces of
fixture fonts and how a source that fails when asked proves that nothing was read. The list is read lazily, once, on the
first character that needs it, so a document that the bundled fonts cover never pays for the scan. The snapshot keeps
the faces whose license flag permits embedding (`FontFace.IsEmbeddable`, the flag that the resolver option
`EmbeddableOnly` applies; a face whose header cannot be read is dropped), removes a repeated face, and orders the rest
by family, then weight and slant, then file name, then path and index in the file (each by ordinal comparison), so that
the order does not depend on the order in which the machine lists its fonts. `SystemFonts.ScriptOf(codePoint)` is a
small table of the scripts that installed fonts commonly cover and the bundled fonts lack (CJK, Hangul, Thai,
Devanagari, Arabic, Hebrew, the other scripts of India, and a few more) by code point range, for the message about a
missing character.

*Theme fallback fonts* (`typography.fallback-fonts`) extend the chain of one library. The constructor takes the names of
the families (`fallbackFamilies`, optional and trailing, so every existing caller is unchanged); `CustomFonts.FacesOf`
returns the loaded faces of the named usable families in the order given (a repeated name counts once, and for a family
the upright faces by weight, then the italic faces by weight, of the family), and a family that is not defined or whose
fonts failed to load (`IsUnusable`, already reported as `PM0018`) contributes nothing. When faces result, the library
builds its own chain as `StandardChain.Append(faces)` and uses it in place of the static chain in `Split`,
`MakeShowable`, and the white-space lookup (`SpaceFace`); the resolver and `BundledFamilies` keep the standard chain,
because a family is still found by name only. `FontFallbackChain.Append` makes each family of the added faces one stage
after the standard stages, and the chain is immutable, so the order is: the face of the text, the bundled stages, the
theme fonts in the order of the list, and then (unchanged, in `ChooseSystemFace`) an installed face when the caller
chose installed fonts, and finally the question mark. A character that a bundled face has is never drawn with a theme
font (the bundled stages come first), so Latin text keeps the font of its style, and a bold or italic request with a
family that has only a regular face draws with the regular face (the chain gives the face of the family that fits the
request best). The faces are the ones `CustomFonts` loaded from the theme through the resolver of the theme, and
`PdfFontOf` already maps them to their `PdfEmbeddedFont`, so a font is read and embedded once however it is used.
`HasThemeFallbackFonts` tells the compiler's layout whether any fallback face exists, for the wording of the message
about a missing character. One `FontLibrary` serves the body, tables, headings, the running header and footer,
mathematics, and the text of pictures (the same instance goes to the paginator and to the image library), so this one
chain covers every place that draws text. The result is deterministic: the chain depends only on the theme, and no
installed font is consulted unless the caller chose them (and then only for what the theme fonts also lack).

*Host fallback fonts* (`CompileOptions.FallbackFonts`) extend the same chain after the theme fonts. They come from the
host as bytes, so `CustomFonts.LoadHost` makes them (no resolver and no scope is involved) and `WithHostFallback` adds
them to a copy of the custom fonts of the compilation; the constructor of the library is unchanged (it reads
`CustomFonts.HostFallbackFaces` from the set it is given, so every existing caller is unchanged). The chain is
`StandardChain`, then `Append(theme faces)` when the theme names usable fallback families, then
`Append(host faces)` when the host gave usable fonts. The order is the design decision: the content's own choice (the
theme) comes before the host's backstop, and both before the machine's installed fonts, so the result stays independent
of the machine and a document that the bundled and theme fonts cover is byte for byte what it is without host fonts (a
font that draws nothing is not embedded).

- **Not resolvable by name.** The host faces are in `HostFallbackFaces` only, not in `Faces`, `Families`, or `Contains`,
  so they are not `AdditionalFaces` of the resolver, and no `font-family` of a theme or an SVG (`ResolveList`) and no
  `Resolve` finds one. Each face is relabeled (`CustomFonts.Relabel`) with the family `host-fallback: ` plus the family
  that the file declares, so it cannot even join the stage of a bundled or theme family that has the same name: the
  chain makes one stage for each family label. The faces of one declared family share a label and so make one stage, in
  the order of the list, and the stage offers the face nearest in weight and slant to the text (the matching of the
  chain), so a regular, a bold, and an italic file of one family give bold and italic text the right face. The weight
  and slant are those of the font file (a host gives no slot, as a theme does). A family that has a bold face only for
  some characters draws only those with it (the chain asks one face of a stage): a stage offers one face for a request,
  so list complete faces.
- **Same data once.** The chain does not add a face whose font data it holds already, so a host font that equals a
  font of the theme is not a second stage.
- **Embedding.** `PdfFontOf` finds the PDF font of a host face through `CustomFonts.TryGetFont` like a custom face of
  the theme, so the same `PdfEmbeddedFont` path does the subset, the text mapping (ToUnicode), and the whole embedding
  of a font whose license forbids subsetting; the tests repeat the proof of the theme fonts for PDF/A-3 and PDF/UA with
  host fonts.
- **Accessors.** `HasHostFallbackFonts` is for the wording of the message about a missing character, and the internal
  `FallbackChain` gives the one chain that draws the text of the document.
- **Deferred: #82 (CanvasNet#331).** The text of a picture that CanvasNet draws as pixels has its own font lookup and
  does not use this chain. Issue #82 (pass the theme fonts, `typography.fallback-fonts`, and the host fonts to
  CanvasNet, and make installed fonts opt-out) waits for a CanvasNet release that accepts fonts of the caller
  (CanvasNet#331 is open; 0.4.2 is the latest release). It is not implemented here. #120 is shaped so that it builds on
  this: the theme key is the name #82 uses (no second key), there is one chain per compilation that holds the bundled,
  theme, and host faces in the order that CanvasNet should see, `FallbackChain` (with
  `FontFallbackChain.GetCandidates(serif, fixedPitch, weight, italic)`, which the Fonts documentation names for a caller
  whose font is not a `FontFace`) is the handle to give it, and `UseSystemFonts` and `PM0046` are untouched, so flipping
  the default of installed fonts later is a one-option change.

The design does not append the installed faces to the fallback chain (`FontFallbackChain.Append`, which the Fonts
documentation names as the route for glyph fallback from installed fonts, and which the theme fonts above do use) and
does not set the resolver options `UseSystemFonts` and `EmbeddableOnly`: the options only make the resolver find a
family by name among installed fonts (and stay off, so that a theme family never resolves to a font of the machine), and
an appended chain would make one stage of the chain for every installed family (hundreds), could offer a face that
PdfKit then refuses to load (an outline format or an embedding license that it rejects, which cannot be known without
loading the font), and would blur the rule that the bundled chain decides everything it covers. The library asks the
bundled chain first, exactly as without installed fonts, and consults the installed faces only for a character that the
chain leaves uncovered.

#### Key Methods

##### FontLibrary.Resolve(family, weight, italic) and ResolveList(familyList, weight, italic)

`Resolve` returns the shared primary face for one family name and a weight (1 to 1000 on the CSS scale; the overloads
with the bold flag are the weights 700 and 400 and return the same instance as the weight request). A weight outside the
scale is refused by the resolver (`ArgumentOutOfRangeException`). The request goes to the `FontResolver` as a one-family
list (quoted when the name holds a character that the list syntax uses). A custom family of the theme wins over a
bundled family of the same name; of a custom family the face that was asked for is returned, and a missing face is
chosen by the matching of CSS Fonts Level 4 that the resolver applies to every family: the slant that was asked for
first (an upright request is never met by an italic face while the family has an upright face, and an italic request is
never met by an upright face while the family has an italic face), then the nearest weight (400 tries 500 first and 500
tries 400 first, then both try the lighter faces and then the heavier ones; below 400 the lighter faces come first and
then the heavier ones; above 500 the heavier faces come first and then the lighter ones; so a family with a regular
and a bold face gives the regular face for 500 or less and the bold face from 501 up; Montserrat and Noto Sans
therefore give their real faces, and Light for 300 and ExtraBold for 800 in Montserrat). The face that the library wraps
keeps the weight that was asked for (`FontFace.Weight`), whichever face of the family answers it, because the layout
derives the weight of strong text from it. The cache of wrapped faces and the cache of the installed face chosen for a
character are keyed by weight, and the installed face is chosen by the same bold-then-slant order as before.
Otherwise the family is matched ignoring case against the families of the chain, or as a common name that maps to one. A
family that the theme defines but whose fonts could not be loaded (the problem was reported as `PM0018` when the fonts
were loaded, and the diagnostic is kept) is drawn with the bundled sans-serif face of the weight and slant that were
asked for, so that one unusable font file does not stop the document; the theme binder accepts the family because the
theme defines it, so layout must be able to resolve it. Preconditions: `family` is not null and names a custom, bundled,
or unusable family. Postcondition: repeated calls with equal arguments return the same instance. `ResolveList` takes a
CSS `font-family` list as the text of a picture writes it and returns the face of the first family that is found, or the
bundled sans-serif face when none is; it never fails and it never records a missing face (see below: the text of a
picture is not a theme request); the `SvgTranslator` unit uses it, which has no alias tables of its own).

##### A face that the family lacks: FontLibrary.Wrap and FontLibrary.FaceFallbackReport

`Wrap(resolved, weight, italic, report)` is the one place that every request for a face passes through: `Resolve` and
`ResolveList` call it. **Only a request of a theme style counts.** `Resolve` (the body, tables, captions, footnotes,
headers, footers, and layers, and the strong, emphasized, and span text that derives from a style) calls it with
`report: true`; `ResolveList` (the text of a picture, which only the `SvgTranslator` asks for, and which includes every
diagram, chart, and piece of math that arrives as SVG) calls it with `report: false`, so a weight or slant that the
family lacks is answered with the nearest face as CSS Fonts Level 4 defines and is never recorded, not even as
information (a picture that says `font-weight="600"` in `sans-serif` or `monospace` has to compile in a strict project).
A request is a **substitution** when the face that the
resolver found has another weight or another italic flag than the request (`ResolvedFont.Weight` is the real weight of
the face and `ResolvedFont.Italic` its real slant; the request is the weight and slant that the caller passed, which the
wrapped face keeps in `FontFace.Weight`). A request that a face satisfies exactly never compares unequal, whichever way
it was written: the bold flag is 700 and no flag is 400, so the standard cases of the bundled families (regular, bold,
italic, and bold italic of Liberation, Noto Sans, and Montserrat) and the weights that Montserrat has (300, 400, 700,
800, and the two italics) are never substitutions, and a custom family that declares a face (`bold: same.ttf` gives the
face weight 700) satisfies a bold request. Derived requests are not special: the layout asks for faces its styles and
the weight rules (strong is at least 700, inline code takes the weight class 400 or 700) can give, so inline code never
asks Liberation Mono for 300 or 800, and a request that the author's own style makes (a Light paragraph with emphasis in
a family with no Light italic) is reported because the face drawn is not what the style asks for.

A substitution is recorded in `_unavailable`, a `ConcurrentDictionary` keyed by the **resolved family** and the
**requested** weight and slant, with the weight and slant of the face that is drawn as the value; `TryAdd` keeps the
first entry, and the same key always gives the same value, so the state is independent of the order of the requests. The
record is made on every request, not in the `_primary` factory: one wrapped face serves several requests (the stand-in
of an unusable family and the real request for Liberation Sans share it), and the first request must not decide whether
the others are recorded. Only requests with a mismatch pay for a dictionary operation. The family is the resolved one: a
theme family is named as the theme names it (`Brand`), a bundled family by its family name (`Liberation Sans`). A family
of the theme whose fonts could not be loaded is not
recorded (`report: false`): the problem was reported as `PM0018` when the fonts were loaded and the stand-in is not an
answer to the request. A glyph that comes from another family of the fallback chain (`Split`, `FallbackFace`) is not a
request for a face: it never passes through `Wrap` and is never recorded; the characters that no family has are
`PM0035`.

**Where the request came from.** The library gets, as the optional `faceOrigins` of its constructor, the `FaceOrigins`
that the theme binder filled (see the design of the ThemeBinder): each face that a style or span class asks for, with
the theme file, the line and name of the first of the keys `weight`, `bold`, `italic`, and `font` that the style
states, and the style. The request does not carry its origin; the origin is looked up **from the key** when the report
is made: `FaceFallbackReport` builds, once, a `FaceOriginIndex` that maps each name in the record to the family that the
library resolves it to (a custom family of the theme, a bundled family, or a common name such as `Arial`; a family that
is unusable or unknown is left out) and finds, for a recorded key (resolved family, weight, slant), the style that asked
in this order: a style that asks for exactly that family, weight, and slant; a span class that leaves the family or the
weight open and asks for that weight or slant; and the strong or emphasized text of a style (the weight of strong text
is at least bold and emphasis flips the slant, so the index also holds, for each style, the three requests that those
rules derive from it), which names the style that the text is in and says so ("for its strong or emphasized text"),
because the style does not state that request itself. In each step the first style in the order in which the binder
read them wins. Because the result is a function of the key and the record alone, the place does not depend on which
request the layout made first, and the report is the same for the same input. A request that no style states (text that
a style derives in a way that the index does not know, such as a span inside strong text) is reported without a place.
The precision for derived text is the style, the key of the style, and the line of that key; the strong word itself has
no line of its own.

`FaceFallbackReport()` returns one `PM0052` (Warning) for each recorded key, ordered by family
(ignoring case, then ordinal), weight, and slant (upright first), so the same input gives the same list: "The font 'Noto
Sans' has no Light face; its Regular face is used instead (theme 'brand.theme.yaml', style 'body', key 'weight'). Choose
a weight and style that the family has, or declare the face under 'fonts'." The place in parentheses is left out when
the library has no `faceOrigins` or no style is known for the key, and then the source and line are null; with a place,
the `Source` of the diagnostic is the theme file and its `Line` the line of the key, which is what the tool prints in
front of the code (`brand.theme.yaml:12: Warning: PM0052: ...`; the styles of the built-in theme are named "the built-in
theme"). The names of the faces come from `FontWeight.FaceName` (the weight keyword, followed by `Italic`,
just `Italic` for the regular italic, and `weight 350` for a weight without a keyword). It is once for each family,
weight, and slant for the whole compilation because the compiler creates one library for a compilation, and the
pagination passes and the rendering share it. The compiler calls it after the render, next to `SystemFontReport()`, and
escalates the warning in a strict project (see the design of the Compiler).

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
resolver is unchanged. Preconditions: the `specs` and `diagnostics` arguments are not null. The byte-level part of the
load (collection, license, font loading, the whole-embedding note) is `LoadFaceBytes`, shared with `LoadHost`.

##### CustomFonts.LoadHost(sources, diagnostics, limits) and WithHostFallback(host)

`LoadHost` makes the host fallback faces from the bytes of `FontSource` values, in list order, with the same
`LoadFaceBytes` as the fonts of a theme and the same size limit (`ResourceLimits.MaxBytes`, else 128 MiB). It reports as
`PM0018` (Error, the source is the name of the `FontSource`) content that is empty, content over the limit (checked
before the font is parsed), and what `LoadFaceBytes` finds (a collection, a damaged font, an unsupported feature, a
license that forbids embedding), all with the phrase "The fallback font 'name' cannot be used: ..."; a license that
forbids subsetting is the `PM0018` Info note as for a theme font. A bad font is skipped and the rest load. Each face
keeps the weight and slant of its file and is relabeled by `Relabel`. The result is a set whose only faces are
`HostFallbackFaces` (its `Faces`, `Families`, and `Count` are empty). `WithHostFallback(host)` returns a new set with
this set's families, faces, PDF fonts, and unusable names and the faces of `host` added (the same instance when `host`
has none, so a compilation without host fonts shares exactly what it shared before); it never changes the set it is
called on, because a loaded project shares its set between compilations. Preconditions: the arguments are not null.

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
instance. Preconditions: `face` and `text` are not null. The break hints of the author (the zero-width space U+200B and
the soft hyphen U+00AD) are not special here: a face without a glyph for one drops it (Liberation Mono has none for the
zero-width space), which is why `BlockLayouter` keeps them for the line breaker itself (see its design).
`BlockLayouter.MakeShowable` reports the `missing` characters as `PM0035` (Warning), once per distinct character; the
compiler escalates the warning in a strict project.

##### Installed fonts: FontLibrary.ChooseSystemFace, FontLibrary.SystemFontReport

`Split` and `MakeShowable` ask the bundled chain first (`GlyphFallback.SplitRuns` over the standard chain). Only for a
character that the face of its stretch lacks, that is not white space the chain can draw, and that needs a glyph
(`GlyphFallback.NeedsGlyph`: not a control, a joiner, or a selector), and only when the library has a `SystemFonts`,
they call `ChooseSystemFace(primary, codePoint)`; `MakeShowable` then keeps the character (and `Split` draws it) instead
of replacing it by a question mark. The choice is cached per weight, slant, and character. The families of the snapshot
are tried in their stable order (grouped by family name, ignoring case, in order of the first face); in a family the
faces that cover the character (`FontFace.Covers`, read lazily, so the faces of the families after the winning one are
never read) are ordered by how well their weight and slant match those of the text (a different weight counts 2, a
different slant 1; the order of the snapshot decides between equals), and the first that PdfKit loads and that maps the
character to a glyph is chosen. A face that PdfKit refuses (`PdfFormatException`, `PdfUnsupportedFeatureException`,
`PdfFontLicenseException`, or a file that cannot be read any more) is remembered as unusable and skipped, so a character
that only such a face has stays missing and is reported as `PM0035` as without installed fonts. The chosen face becomes
a `FaceRun` face like a fallback face (its `PdfEmbeddedFont` is loaded once and shared), and measuring and drawing use
it, so the width that was measured is the width that is drawn; kerning applies as for any face. The first use of a face
records the face and the character in a thread-safe set.

`SystemFontReport()` returns one `PM0046` (Info) for each recorded face, ordered by family, file name, and face index,
with the characters in order of their code points (the first eight, then a count): "The installed font 'Family' (file
'name.ttf') draws N character(s) that no bundled or theme font has: U+4E2D, ... The document now depends on the fonts
installed on this machine; a machine without this font shows these characters as '?' (PM0035)." The message names the
file name without its folder, so the private folder structure of the machine is not written to logs; the face index
follows the file name for a face of a collection. The compiler calls it after layout and rendering, when every face has
been asked for. A library without installed fonts returns an empty list. The characters of a note are those that layout
and rendering asked the face to draw or measure, so a character that was measured in a trial layout counts.

Limitations: text is drawn character by character through the Unicode character map of the font (PdfKit does no shaping,
substitution, or bidirectional reordering), so scripts whose letters change shape in context or are reordered (Arabic,
Devanagari, Thai with stacked marks) are drawn in logical order with isolated forms, and the option suits single CJK
ideographs, kana, and Hangul syllables better than such text. The bold and italic of the text are not synthesized for an
installed face that lacks them.

#### Error Handling

An unknown or null family is rejected with `ArgumentException` or `ArgumentNullException`: a theme that names a font
that is not bundled or defined is an error that must surface, not be drawn with a guessed font (the theme binder reports
it before layout, so this is a defect guard). A family that the theme defines whose fonts failed to load is not unknown:
it is drawn with the bundled sans-serif face, and the load problem stays reported. A face that the family does not have
is not an error either: the nearest face is drawn and, for a request of a theme style, the request is reported by
`FaceFallbackReport` as `PM0052` (the text of a picture is never reported). A
character that no face has is replaced by `?` and reported as `PM0035` by the caller; it never raises. The faces of the
font packages are embedded resources of the package assemblies; PdfKit validates a font when it is loaded, and the
packaged fonts are known to pass (see the verification of the Fonts Shared Package). A custom font that cannot be used
is a problem of the theme and is handled locally: it is reported as `PM0018` and the other faces and families still
load, so that one bad file does not stop the document.

A face of an installed font that cannot be used (it forbids embedding, or PdfKit refuses to load it) is never an error:
it is skipped and the character is reported as missing as without installed fonts. A source of installed faces that
throws is a defect of the source and propagates from the call that first needed it (the scan of the Fonts package itself
is tolerant of unreadable files and gives an empty list on a machine without fonts).

#### Dependencies

- **Fonts** (Shared Package): the faces, their license texts, the family resolution, and the glyph fallback, and, only
  when installed fonts are on, `SystemFontCatalog.Faces`, `FontFace.IsEmbeddable`, `Covers`, `FileName`, and
  `FaceIndex`; see *Fonts Integration Design*.
- **PdfKit** (Shared Package): `PdfEmbeddedFont` loads the faces, measures text with and without kerning, and maps
  characters to glyphs; see *PdfKit Integration Design*.
- **FileScope** (Shared Package): the resolver through which custom font files are read; see *FileScope Integration
  Design*.
- **BuiltInTheme** (Theming): the constants naming the bundled families.
- **Theme** (Theming): the font specifications of a theme, and the `FaceOrigins` and `FaceOriginIndex` types (in the
  ThemeBinder unit) that say which style of which theme file asked for a face.
- **Compiler**: the `Diagnostic` type and the codes `PM0018`, `PM0046`, and `PM0052`.

#### Callers

`LineBreaker` (measuring and the white space rule), `BlockLayouter` (resolving faces, making text showable and reporting
`PM0035`), `SvgTranslator` (`ResolveList`, measuring, and the stretches of a text), `Paginator` and `PageLayerPainter`
(header, footer, and layer faces and measuring), `PageLayout` (the type of a run's face), and the renderer and the
`VectorPainter` (drawing the stretches of a text, each with `FaceRun.Face.Font`). The compiler creates the library of a
compilation from the kerning switch, the custom fonts of the theme, the names of the theme's fallback fonts
(`theme.Typography.FallbackFonts`), the places of the faces that the theme asks for (`FaceOrigins`, filled by the
binder that bound the same theme) and, only for `CompileOptions.UseSystemFonts`, the
installed fonts, and asks the library for the report of the installed fonts that were used.
