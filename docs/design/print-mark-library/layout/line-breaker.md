### LineBreaker

![Layout Structure](LayoutView.svg)

The LineBreaker unit breaks inline text into lines. Its source file is `Layout/LineBreaker.cs`, which also holds the
types it consumes and produces.

#### Purpose

Every kind of text block (paragraphs, headings, list items) must wrap by the same rules, and the rules must be
verifiable without any page or document around them. The unit is a pure function from styled text and a width to lines,
plus functions that measure the natural widths of text (for table columns) and wrap preformatted and highlighted text
for code.

#### Data Model

- **`RunStyle`**: how a stretch of text looks: face, size, color, underline, strikethrough, background, and the link
  element it belongs to. Equal styles merge into one segment; faces and link elements compare by reference. The
  `Transform` of the style (the `text-transform` of the style that made the run) is part of the equality, so runs that
  differ in it stay in separate segments; the breaker itself never changes any text. The `LetterSpacing` of the style
  (points added after every character, 0 by default) is part of the equality too, and every width the breaker measures
  (words, spaces, the pieces of a split word, and the natural widths) goes through `RunStyle.Measure`, which is the
  width of the text in the face plus the spacing of each of its characters (Unicode scalar values, `TextMeasure`), so a
  line that is full by the measured width is full by the drawn width, and justification distributes what is left of that
  width. The `SmallCaps` flag and `SmallCapsSize` of the style (the `font-variant` and `small-caps-size` of the style
  that made the run, 0.8 by default) are part of the equality too, so runs that differ in them stay apart; `Measure`
  itself stays the raw width of the text in the face, because the breaker splits small capitals into pieces first (see
  `SmallCaps.Split`) and the pieces it measures and returns never carry the flag. The `Rise` of the style (points above
  the baseline, negative below it, 0 by default: a superscript or subscript) is part of the equality too, so a raised
  run is never merged with plain text; it moves the drawing only, so `Measure` and every width the breaker computes
  ignore it. The `BreakTokens` flag of the style (the `break-tokens` of the table style for cells, of `inline-code` for
  code spans, and of `typography` for other text) is part of the equality too: a word of such a style that is wider
  than a line may break at its natural points (see `FindSoftBreaks` below) instead of only between characters, and a
  hyphen inside a token of such a style is never a place to break a token that fits a line (see *Hyphens inside tokens*
  below).
- **`IInlineItem`**: marker interface of the input, implemented by `TextItem` (text in a style), `ForcedBreak`, and
  `InlineImageItem` (a picture or an equation with its width, the `InlinePicture` to draw, and the style of the text
  around it). The `InlinePicture` says how high the picture stands above the baseline of the line (`Height`) and how
  deep it hangs below it (`Descent`, 0 for an image and for a picture that has no depth, more than 0 for an equation
  with a fraction or a subscript); the line breaker does not use either number, it only keeps them with the picture.
- **`LineSegment`**: text of one style on a line with its natural width; an inline picture or equation is a segment of
  its own with no text and the optional `Picture` (the same `InlinePicture` object that the item had, so its height and
  its depth reach the layout; neighbors are never merged with it). `Fragment` (a `TokenFragment`: the whole word,
  whether the segment starts it, whether it ends it) is set when a line broke a token inside (a token with a break hint
  of the author, or a token of a style that breaks tokens), and `WordContinues` when the line broke at a hyphen, an en
  or em dash, or a break hint inside the word; the renderer uses both (see *Replacement text of broken tokens* in the
  PdfRenderer design). The hyphen that a line draws at a soft hyphen is part of a segment of the broken token, so it is
  inside the replacement text and never extracted.
- **`TextLine`**: the segments of a line, its natural width, and `ExtraSpace` (points that justification adds to every
  space character). `Text`, `SpaceCount`, and `JustifiedWidth` are derived.
- **`SmallCaps`** (an internal static class in the same file): the one place that decides which character of a text is
  drawn as a small capital (see `SmallCaps.Split` below). `SmallCaps.Plain(style)` is the style of the pieces that are
  not small capitals: the same style with the flag off and the size back at its default, so equal pieces compare equal.

Internally the input is cut into pieces (parts of words, single spaces, forced breaks); a piece carries its measured
width and whether a line may break after it.

#### Key Methods

##### LineBreaker.Break(items, width, justify)

Algorithm: (1) tokenize: every white space character except non-breaking spaces and the line feed becomes one space,
runs of spaces (also across items) collapse, and white space at the start of a paragraph or after a forced break is
dropped; a line feed inside a text is a forced break (the same piece as a `ForcedBreak` item, so the white space before
it is dropped with the line and the white space after it is dropped at the start of the next one); an inline picture is
a word piece of its own width and no text that sticks to the text next to it until a space or a dash allows a break, and
the carried character is cleared after it; a word is cut into pieces at style changes; a piece ends with a break
opportunity after a hyphen, en or em dash that follows a letter or digit (the pieces that end at a hyphen-minus or a
hyphen carry `HyphenBreak`, and a final pass takes the break away from them where the token must stay whole, see
*Hyphens inside tokens* below). A break hint of the author is also a break opportunity and is not part of any piece:
the zero-width space U+200B (which the HTML tag `<wbr>` becomes, see the MarkdownParser design) is neither drawn nor
measured, and the soft hyphen U+00AD is the same except that a hyphen is drawn when a line ends right after it (see
*Break hints* below); generated reports use the zero-width space to let long
identifiers wrap. The previous character of the current word is carried across items, so that a dash at the start of an
item follows the last letter or digit of the previous item and is a break opportunity; the carried character is cleared
by white space, by a forced break, and after a break opportunity (so "a--b" breaks only after the first dash). A
non-breaking space is an ordinary non-space character of its word; (2) fill lines greedily: pieces up to a break
opportunity form an unbreakable chunk; a chunk is appended to the line (with the space before it) when the line stays
within the width, otherwise it starts a new line; (3) a chunk wider than a whole line is moved to a line of its own and
split between text elements, at least one per line (a picture is never split and starts a new line when it does not fit
the one it is on), so that layout always ends; the width limit therefore also applies to a group of words joined by
non-breaking spaces; for a chunk of a style that breaks tokens the split goes down the break ladder (see *The break
ladder* below); (4) lines are emitted only when a forced break ends them or text follows, so a forced break at the end
of the text starts no line after it, but each further consecutive forced break leaves one blank line (n consecutive
breaks after text give n - 1 blank lines); input in which every line is blank gives no lines at all; (5) when
justifying, each line except the last and except lines that end at a forced break and that has spaces gets
`ExtraSpace = (width - natural width) / spaces`. Neighboring pieces with equal styles are merged into one segment.

A word of a run with small capitals is cut into the pieces of `SmallCaps.Split` when it is flushed (at a space, a break
opportunity, or the end of the item): every piece is measured at its own size, the pieces of one word form one
unbreakable chunk, and only the last of them carries the break opportunity of the word, so that a line breaks after a
hyphen or a dash and at a space (never inside the pieces of a word unless the word is wider than a line, where the
pieces are split between text elements as any chunk is). The previous character of a word, which decides whether a
dash is a break opportunity, is tracked per character, not per piece, so the dash after the small capitals of "well-"
is a break opportunity. A space after a word of small capitals is measured and drawn in `SmallCaps.Plain(style)` (the
full size), so that the spaces between words do not shrink with the capitals. Text without small capitals takes the
unchanged path: one piece for a word, in the style of the run.

Preconditions: `items` is not null and all text is showable (callers make it showable first, with the face and the
fallback chain; a word with a symbol that another face draws is one word whose width is the sum of its stretches, which
`FontFace.Measure` gives, so the unit needs no knowledge of fallback). Postcondition: all
characters of the input appear in order, except that white space is folded and trimmed; every line is no wider than
`width` (plus a tolerance of 0.001 points) unless a single character alone is wider.

##### Hyphens inside tokens

A token is the run of word pieces between two spaces or forced breaks, whatever the styles of its pieces.
`ShortTokenLength` is 20 text elements (a constant of the unit, not a theme key); a token that holds a picture counts as
long. After tokenizing, `DemoteHyphenBreaks` goes through every token and decides the rung of the break ladder (see *The
break ladder* below) of every piece that ends at a hyphen-minus or a hyphen inside the token (not at its end). A hyphen
is a rung 4 point (`Piece.HyphenTier = HyphenRung`) when the token is short (20 text elements or fewer) or the next
piece starts with a decimal digit (UAX #14, HY x NU: a hyphen does not break before a number), and a rung 3 point
(`NaturalRung`) otherwise; the tier is recorded only for a style that breaks tokens (`BreakTokens`). The other natural
points of a token (the soft breaks inside its pieces: after `_ . / \ :` and at camelCase boundaries) follow the same
rule: `DemoteHyphenBreaks` sets `Piece.SoftRung` to `HyphenRung` on every piece of a short token, so a short token such
as `SYS_REQ-001` stays whole at every separator at rung 3 and all its natural points are rung 4 points; a long token
keeps `SoftRung = NaturalRung`. The opportunistic break after the hyphen is cleared (`BreakAfter = false`) in every case
except a long token of a style without the flag whose hyphen is not before a digit: that is the legacy wrapping of long
compound words and stays, and the owner decided it stays on purpose: it is the standard Unicode (UAX #14) opportunity
after a hyphen, which `break-tokens: false` does not disable (the setting switches off the extra rules of PrintMark, not
the standard line breaking), and it is never taken before a digit. The en dash and the em dash and the break hints of
the author stay break opportunities everywhere. The result: a short token such as `REQ-001`, `SYS_REQ-001`, `SYS-1042`,
or `well-known` is one unbreakable chunk under both values of the flag and moves whole to the next line when it does not
fit the line it is on; a token of 21 or more text elements of a style without the flag still breaks after each of its
hyphens that is not before a digit; a token of a style with the flag stays whole while it fits a line. The piece keeps
its `HyphenBreak` mark and its tier: the hyphen remains a place where a token that is wider than a line may break, at
the rung that the tier names.

##### The break ladder

The owner's ladder is strict, nothing is ever clipped or dropped, and a word descends only as far as it needs:

1. **Spaces.** The greedy filler of `Break` puts whole chunks on lines; a chunk that fits a fresh line goes whole to the
   next line. This rung never splits a word.
2. **Author hints.** The chunk boundaries that the author gives (the zero-width space and `<wbr>`, the soft hyphen) and
   the breaks of the text itself (a dash) are the places of this rung. A hint is an opportunity like a space: the
   greedy filler takes it when the next chunk does not fit the rest of the line, so a token breaks at its hints when
   the pieces between them fit, and the natural points of rung 3 are consulted only inside a piece between hints that
   is still wider than a line (the hints are tried before the automatic points by construction). In the widths,
   `WidthLadder.Whole` ignores the hints and `WidthLadder.Hint` is the widest piece between them (see
   *LineBreaker.NaturalWidthsLadder*).
3. **Natural points of long tokens.** A chunk wider than a whole line (of a style with the flag) is cut at its soft
   break points (`FindSoftBreaks`) and after the pieces with tier 3; a stretch that fits a line is a unit and never
   descends. `FindSoftBreaks` never puts a point between a hyphen (U+002D or U+2010) and a digit. The soft break points
   of a short token are not used here (`SoftRung = HyphenRung`).
4. **All natural points of short tokens (and hyphens before digits).** Only for a stretch that is still wider than a
   line: it is cut after the pieces with tier 4 and at the soft break points of the pieces of a short token (`SoftRung
   = HyphenRung`: `_ . / \ :` and camelCase boundaries, which `LadderUnits` slices out of the piece at this rung). The
   protection of short IDs is a preference that yields here, before rung 5, never a hard rule that skips straight to
   character breaks.
5. **Characters.** Only for what is still too wide: one unit per text element, the floor of one glyph per line. A style
   without the flag skips rungs 3 and 4 and takes this rung directly for a chunk wider than a line.

`LineBuilder.LadderUnits` implements rungs 3 to 5 per segment; the units are then packed greedily, each on the current
line when it fits and on a new one when it does not. The token fragments are assigned when a line is made (see *Break
hints*); neighbors on one line merge only when the second continues the word of the first.

##### Break hints

A break hint is one of three things: the zero-width space U+200B, the HTML tag `<wbr>` (which the parser turns into the
zero-width space, so the two are one thing here), and the soft hyphen U+00AD (`&shy;`). Tokenizing ends the chunk at a
hint (`AddHint`): the piece before it carries `Hint` (and `SoftHyphen` for a soft hyphen) and `WordContinues`, for every
style (a hint is honored in a paragraph and in a style that breaks tokens alike, and by a style without the flag the
rung 5 still applies to a piece that is wider than a line). A hint at the start of a token, a hint at its end (the
mark is taken back when a space, a forced break, or the end of the input follows, `EndContinuation`), and a hint after
another hint make no further opportunity; a zero-width space next to a soft hyphen keeps the hint and loses the
hyphen; a hint after a dash only marks the dash's break so that the hyphen of a short token keeps it.

The soft hyphen is drawn only where a line ends right after it, in the style of the text before it (the hyphen is
measured with `style.Measure("-")`, so its font, size, and letter spacing are the run's own). The room for the hyphen is
reserved when the chunk is placed (`AddChunk`: the chunk plus its hyphen must fit the rest of the line, or a fresh line;
a chunk that does not fit a fresh line even then goes down the ladder with the hyphen reserved on its last stretch, in
`LadderUnits` and `SplitChunk`), so placing the next chunk can never overflow the line: nothing is added between placing
a chunk and ending the line. `EndLine` appends the hyphen as a piece of its own (marked `DrawnHyphen`) when the last
piece of the line has `SoftHyphen`, and only if it fits (a line narrower than one letter and its hyphen, which no table
produces because the glyph floor includes the hyphen, draws none rather than draw outside the line). A soft hyphen in
the middle of a line draws nothing. The reservation is conservative: a chunk that would fit without its hyphen but not
with it goes to the next line even when the next chunk would have fitted beside it.

Text extraction must give the token back whole. Tokenizing gives every piece of a token that has a hint, that has a
hyphen a line may end at in a style that does not break tokens (the standard UAX #14 wrap, which `DemoteHyphenBreaks`
leaves in place and marks with `WordContinues`), that has an en or em dash (a place to break in every style, marked by
`TokenizeText` for every style), or that is of a style that breaks tokens, a reference to its token
(`TokenInfo`, the text of the token without hint characters) and the offset of the piece in it; pieces cut later
(`Slice`, `CharacterUnits`) keep the reference and their offset, and the drawn hyphen has the offset of the end of its
piece. When a line is made (`CreateLine`) the part of every token that the line holds is known (the smallest offset to
the largest end of its pieces): a token that the line holds whole is plain text (no fragment); otherwise every piece
gets a `TokenFragment` (the whole token, whether the piece starts it, whether it ends it), so the first segment of the
token carries the whole text as its replacement text and the later ones, with the drawn hyphen, an empty one (the #42
mechanism, which needs no change in the renderer).

##### Breaking long tokens

For a word of a style with `BreakTokens`, tokenizing records the soft break points of the word
(`LineBreaker.FindSoftBreaks`): after an underscore, dot, slash, backslash, colon, hyphen or dash that is followed by a
character that is not itself one of them (so `://` breaks only after the last character) and, for a hyphen, is not a
digit, and at camelCase boundaries (a lower case letter followed by an upper case letter breaks between them; in a run
of capitals followed by a lower case letter the break is before the last capital, so `HTTPServer` breaks before
`Server`). A break point is never inside a text element (a surrogate pair, a letter with its combining marks). The
points do not change the greedy filling: a chunk that fits on a line is placed exactly as before (CSS `overflow-wrap`
semantics), so the output of text that did not overflow is unchanged. Only a chunk wider than a whole line goes down the
ladder (see *The break ladder*). No hyphen is added at a natural point. A piece that ends at a hyphen, an en or em dash,
or a break hint inside a word carries `WordContinues` (the mark is taken back when a space or a forced break follows, a
line feed inside a text included), so the renderer
adds no line-end space after it.

The fall-backs for text without the flag are the same as before: a chunk that is wider than a line is split between text
elements. A short token of a style that breaks tokens, when it is wider than a line, is split at all its natural points
(rung 4: its hyphens, underscores, dots, slashes, backslashes, colons, and camelCase boundaries) before any character,
so `REQ-001` in a column that is narrower than the whole ID but wider than `REQ-` breaks after the hyphen and still
gives `REQ-001` when the text is extracted.

##### LineBreaker.NaturalWidths(items)

Tokenizes the input like `Break` (small capitals included, so the pieces are the pieces that `Break` measures) and
measures two widths: the narrowest, the widest unbreakable chunk (the longest run of pieces between break opportunities,
so the longest word or the longest chain of words joined by non-breaking spaces, with a break hint or a hyphen ending a
chunk, and the hyphen of a soft hyphen counted with its piece), and the widest, the width of the longest line that only
the forced breaks end (a space counts only when a word follows on the line). Table layout of the signatory tables uses
the pair to size columns: below the narrowest width a word would have to be cut and above the widest width extra room is
wasted. Input without text gives (0, 0). Preconditions: `items` is not null. The pair is the `Hint` and `Max` of
`NaturalWidthsLadder`.

##### LineBreaker.NaturalWidthsLadder(items)

Returns a `WidthLadder(Max, Whole, Hint, Natural, Hyphen, Glyph)`, the widest width and five narrower widths, one for
each rung of the break ladder. The pieces of the input are cut into tokens as in *Hyphens inside tokens*; for each token
the unit tracks the widest token with the author's hints ignored (`Whole`: only a space or a break of the text itself,
such as a dash, ends it), the widest unbreakable chunk (`Hint`: the widest piece between hints, a piece that ends at a
soft hyphen counted with the width of its hyphen, measured in the style of the piece), the widest stretch that no rung 3
point splits (`Natural`: the soft break points of long tokens and the pieces with tier 3; a short token has no rung 3
point, so it stays whole here; a style without the flag has none, so `Natural = Hint`; the last stretch of a soft hyphen
piece carries its hyphen), the widest stretch that no rung 3 or rung 4 point splits (`Hyphen`: the pieces with tier 4
and the soft break points of short tokens, so a short token such as `SYS_REQ-001` is counted by its pieces `SYS_`,
`REQ-`, and `001` only here), and the widest single text element (`Glyph`: elements measured with the run style, so
letter spacing counts, the last element of a soft hyphen piece with its hyphen; a picture counts at half its width, the
share it can be scaled down to). Every width is the widest of its kind over all tokens, and each is never above the one
before it (the hyphen of a soft hyphen can make a piece wider than the whole token, which then is the narrower choice,
so `Hint` is clamped to `Whole`): `Glyph <= Hyphen <= Natural <= Hint <= Whole <= Max`. A column of IDs therefore has a
`Natural` that is the whole ID and a lower `Hyphen`, a column of long test names a `Natural` that is the widest piece
between natural points, and a mixed cell the larger of the two. Table layout uses the widths to size every column at the
lowest rung that its words need. Input without text gives all zeros.

`NaturalWidthsLadder(items, capWholeTokens)` caps a long token by default (`WholeTokenLimit`, 70 text elements): a token
of more than 70 elements with natural points counts at its widest stretch between natural points (and not at its whole
width) in `Whole`, so one name of 100 characters does not push every other column of the table down the ladder, while
a token of up to 70 elements, a token without natural points (a hash), and a picture are measured as before.
`NaturalWidths`, which the signatory block calls, passes `false` and so measures every token whole as it always did.

##### LineBreaker.RemoveBreakHints(text)

Removes U+200B and U+00AD from a text, for the places that use text as a name and not as a line (a document title, a
bookmark, the alternative description of a picture; `InlineText.ToTitleText` and the plain text of the block layouter
call it), so that no hint reaches a name. Heading anchors are not affected: the slug of `AnchorSlug` already drops every
character that is not a letter, digit, mark, underscore, or hyphen. Returns the same string when it has no hint.

##### LineBreaker.WrapPreformatted(text, style, width)

Wraps one line of code between text elements (grapheme clusters), filling each line up to the width (a line is cut only
when the next element would exceed the width, and always takes at least one element), without trimming or folding
anything. An empty text gives one empty line. Preconditions: `text` has no line feeds and is showable.

##### LineBreaker.WrapStyled(pieces, width, wrap, continuationIndent)

Wraps one line of code that is made of pieces in different styles (highlighted code), element by element, keeping every
character and style. When `wrap` is true and the next element would exceed the available width (the width for the first
line, the width less `continuationIndent` for the following lines, which the caller shows as a hanging indent) the line
ends after its last space that follows some text, so words stay whole, or at its end when it has no such space, which
cuts it between elements; the rest of the line goes on the next line. When `wrap` is false the line is returned whole.
Neighboring elements of the same style are merged into one segment. Preconditions: `pieces` is not null and no piece
has a line feed.

##### SmallCaps.Split(text, style)

Splits a text that is already transformed and showable into the pieces that small capitals are drawn with, and is the
only place that decides which character becomes a small capital, so that every site that turns styled text into
segments measures the piece that it draws: the line breaker, the stacked signer rows with lines (`BlockLayouter`), and
the cells of the header and footer (`LayerPainters`). Manually built segments (numbers, leaders, page labels,
markers, connector glyphs) are never split; they are measured and drawn unsplit. The rules:

1. A style without the flag gives the text and the style as they are, as one piece (none for an empty text), so the
   result for text without small capitals is exactly what it was.
2. With the flag, a character becomes a small capital when it is a lower case letter (`Rune.IsLower`, the Unicode
   category Ll, so a title case letter such as U+01C5 is not one even though its invariant upper case differs) whose
   invariant upper case (`Rune.ToUpperInvariant`) is another character that the face can show; the piece is the upper
   case text at the size of the style times `SmallCapsSize`. Every other character (capitals, title case letters,
   digits, spaces, punctuation, `ß`, and a letter whose capital the face lacks) stays as it is, at the full size.
   Characters are Unicode scalar values, so a surrogate pair is never cut.
3. No returned style carries the flag: the pieces are `SmallCaps.Plain(style)`, or that style with the small size, so
   that the segments that reach the renderer are ordinary runs of one size, and neighbors of the same kind are merged
   into one piece.

Kerning pairs across the boundary of two pieces are not applied. Preconditions: `text` and `style` are not null.

#### Error Handling

Null arguments raise `ArgumentNullException`. There are no other error conditions: any text, any width (even smaller
than a character) gives a result.

#### Dependencies

- **FontLibrary**: `FontFace.Measure` for widths, `FontFace.CanShow` for the capitals of small capitals, and
  `FontLibrary.IsBreakingWhitespace` for the white space rule.
- **PageLayout**: `StructureNode`, the link element in a run style.
- **Theme**: the `Rgb` color type and `TextStyle.DefaultSmallCapsSize`.

#### Callers

`BlockLayouter` (all text blocks and code, highlighted code, and the stacked signer rows through `SmallCaps.Split`),
`TableLayouter` (natural widths of cell text), `LayerPainters` (the cells of the header and footer through
`SmallCaps.Split`), and `PageLayerPainter` (text of layers).
