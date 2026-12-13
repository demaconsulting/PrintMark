### LineBreaker

![Layout Structure](LayoutView.svg)

The LineBreaker unit breaks inline text into lines. Its source file is `Layout/LineBreaker.cs`, which also holds the
types it consumes and produces.

#### Purpose

Every kind of text block (paragraphs, headings, list items) must wrap by the same rules, and the rules must be
verifiable without any page or document around them. The unit is a pure function from styled text and a width to lines,
plus a second function that wraps preformatted text for code.

#### Data Model

- **`RunStyle`**: how a stretch of text looks: face, size, color, underline, strikethrough, background, and the link
  element it belongs to. Equal styles merge into one segment; faces and link elements compare by reference.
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
into pieces at style changes, and a piece ends with a break opportunity after a hyphen, en or em dash that follows a
letter or digit; (2) fill lines greedily: pieces up to a break opportunity form an unbreakable chunk; a chunk is
appended to the line (with the space before it) when the line stays within the width, otherwise it starts a new
line; (3) a chunk wider than a whole line is moved to a line of its own and split between text elements, at least one
per line, so that layout always ends; (4) trailing empty lines left by a final forced break are removed; (5) when
justifying, each line except the last and except lines that end at a forced break and that has spaces gets
`ExtraSpace = (width - natural width) / spaces`. Neighboring pieces with equal styles are merged into one segment.

Preconditions: `items` is not null and all text is showable by its face (callers substitute first). Postcondition: all
characters of the input appear in order, except that white space is folded and trimmed; every line is no wider than
`width` (plus a tolerance of 0.001 points) unless a single character alone is wider.

##### LineBreaker.WrapPreformatted(text, style, width)

Wraps one line of code between text elements, filling each line up to the width, without trimming or folding anything.
An empty text gives one empty line. Preconditions: `text` has no line feeds and is showable.

#### Error Handling

Null arguments raise `ArgumentNullException`. There are no other error conditions: any text, any width (even smaller
than a character) gives a result.

#### Dependencies

- **FontLibrary**: `FontFace.Measure` for widths and `FontLibrary.IsBreakingWhitespace` for the white space rule.
- **PageLayout**: `StructureNode`, the link element in a run style.
- **Theme**: the `Rgb` color type.

#### Callers

`BlockLayouter` (all text blocks and code).
