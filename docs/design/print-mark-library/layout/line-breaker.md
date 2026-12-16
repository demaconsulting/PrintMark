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
  width.
- **`IInlineItem`**: marker interface of the input, implemented by `TextItem` (text in a style) and `ForcedBreak`.
- **`LineSegment`**: text of one style on a line with its natural width.
- **`TextLine`**: the segments of a line, its natural width, and `ExtraSpace` (points that justification adds to every
  space character). `Text`, `SpaceCount`, and `JustifiedWidth` are derived.

Internally the input is cut into pieces (parts of words, single spaces, forced breaks); a piece carries its measured
width and whether a line may break after it.

#### Key Methods

##### LineBreaker.Break(items, width, justify)

Algorithm: (1) tokenize: every white space character except non-breaking spaces becomes one space, runs of spaces (also
across items) collapse, and white space at the start of a paragraph or after a forced break is dropped; a word is cut
into pieces at style changes; a piece ends with a break opportunity after a hyphen, en or em dash that follows a letter
or digit. A zero-width space (U+200B) is also a break opportunity; it is not part of any piece, so it is neither drawn
nor measured (generated reports use it to let long identifiers wrap). The previous character of the current word is
carried across items, so that a dash at the start of an item follows the last letter or digit of the previous item and
is a break opportunity; the carried character is cleared by white space, by a forced break, and after a break
opportunity (so "a--b" breaks only after the first dash). A non-breaking space is an ordinary non-space character of its
word; (2) fill lines greedily: pieces up to a break opportunity form an unbreakable chunk; a chunk is appended to the
line (with the space before it) when the line stays within the width, otherwise it starts a new line; (3) a chunk wider
than a whole line is moved to a line of its own and split between text elements, at least one per line, so that layout
always ends; the width limit therefore also applies to a group of words joined by non-breaking spaces; (4) lines are
emitted only when a forced break ends them or text follows, so a forced break at the end of the text starts no line
after it, but each further consecutive forced break leaves one blank line (n consecutive breaks after text give n - 1
blank lines); input in which every line is blank gives no lines at all; (5) when justifying, each line except the last
and except lines that end at a forced break and that has spaces gets `ExtraSpace = (width - natural width) / spaces`.
Neighboring pieces with equal styles are merged into one segment.

Preconditions: `items` is not null and all text is showable by its face (callers substitute first). Postcondition: all
characters of the input appear in order, except that white space is folded and trimmed; every line is no wider than
`width` (plus a tolerance of 0.001 points) unless a single character alone is wider.

##### LineBreaker.NaturalWidths(items)

Tokenizes the input like `Break` and measures two widths: the narrowest, the widest unbreakable chunk (the longest run
of pieces between break opportunities, so the longest word or the longest chain of words joined by non-breaking spaces,
with a zero-width space or a hyphen ending a chunk), and the widest, the width of the longest line that only the forced
breaks end (a space counts only when a word follows on the line). Table layout uses the pair to size columns: below the
narrowest width a word would have to be cut and above the widest width extra room is wasted. Input without text gives
(0, 0). Preconditions: `items` is not null.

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

#### Error Handling

Null arguments raise `ArgumentNullException`. There are no other error conditions: any text, any width (even smaller
than a character) gives a result.

#### Dependencies

- **FontLibrary**: `FontFace.Measure` for widths and `FontLibrary.IsBreakingWhitespace` for the white space rule.
- **PageLayout**: `StructureNode`, the link element in a run style.
- **Theme**: the `Rgb` color type.

#### Callers

`BlockLayouter` (all text blocks and code, highlighted code), `TableLayouter` (natural widths of cell text), and
`PageLayerPainter` (text of layers).
