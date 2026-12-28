### Theme

![Theming Structure](ThemingView.svg)

The Theme unit is the set of typed, immutable values that describe the geometry of a page and the appearance of content:
text, headings, code and its highlighting, quotations, lists, tables and captions, figures, admonitions, navigation, and
the signatory and revision blocks. It also holds the lengths with their units and the colors that those values use. Its
source files are `Theming/Theme.cs`, `Theming/Length.cs`, `Theming/TableStyle.cs`, `Theming/FigureStyle.cs`,
`Theming/NavigationStyle.cs`, and `Theming/SignatoryStyle.cs`.

#### Purpose

The unit gives layout and rendering one place to read every presentation choice, so that neither has to invent values
and a new theme source (a theme file, a project override) only has to produce these values. Every kind of content that
layout can produce has a style, and every style has a default, so a theme that says nothing about a kind of content
still draws it.

#### Data Model

All types are immutable records, enumerations, or value types in the `DemaConsulting.PrintMark.Theming` namespace,
internal to the assembly. Lengths are in points (1/72 inch) unless they are `Length` values.

`Theme` itself holds `Page`, `Body`, `Headings` (exactly six), `Code`, `InlineCode`, `Link`, `Quote`, `List`, `Rule`,
`Furniture`, and `NumberHeadings`, and the sections that a theme file can add: `Typography`, `HeadingNumbers`, `Fonts`,
`Constants` (fixed texts by name, without the prefix `theme.`, that field templates read as `{theme.name}`; empty by
default), `Styles` (custom named styles), `Spans` (the character styles by class name; empty by default), `Templates`,
`Defaults`, `Table`, `Caption`, `Figure`, `Navigation`, `Signatories`, `Revisions`, `Markdown` (the styles of the
Markdown constructs beyond the basic blocks), and `Admonitions`. Its parts, by source file:

| File | Types and what they describe |
| --- | --- |
| `Theme.cs` | `PageSetup` (`Width`, `Height`, `Margins`; derived `ContentWidth`, `ContentHeight`) and `Insets` |
| `Theme.cs` | `TextStyle` (`Family`, `Size`, `Weight`, `Italic`, `Color`, `LineHeight`, `Transform`, `LetterSpacing`) |
| `Theme.cs` | `TextStyle.Bold` (true from the weight 600) |
| `FontWeight.cs` | `FontWeight`: keywords, `TryParse`, `NameOf`, `Strong`, `Class`, and the font file keys |
| `Theme.cs` | `TextStyle.SmallCaps` and `TextStyle.SmallCapsSize` (small capitals, 0.8 of the size by default) |
| `Theme.cs` | `BlockStyle` (`Text`, spacing, `Alignment`, heading page rules, `Indent` for the `toc-N` styles) |
| `Theme.cs` | `BlockStyle.KeepSpaceAtTop` (keeps the space before a block at the top of a page) |
| `Theme.cs` | `CodeStyle` (`Text`, `Background`, `Padding`, spacing, `Tokens`, `HighlightFill`, line numbers, label) |
| `Theme.cs` | `TokenColors` (a color for each kind of token; null means the code text color) |
| `Theme.cs` | `AdmonitionStyle` (`Fill`, `Border`, `Bar`, `Title`, `TitleColor`) with the default styles and aliases |
| `Theme.cs` | `InlineCodeStyle` (`Family`, `SizeScale`, `Background`, `Size`, `Color`) |
| `Theme.cs` | `SpanStyle` (the character style of a class, every value unset unless stated) and `SizeSpec` |
| `Theme.cs` | `LinkStyle`, `QuoteStyle`, `ListStyle` (`Bullets`, `LineHeight`, and the task boxes), `RuleStyle` |
| `MarkdownStyle.cs` | `MarkdownStyle` (the Markdown construct styles) and `DefinitionStyle` (definition lists) |
| `MarkdownStyle.cs` | `FootnoteStyle` with its reference, label, and rule styles, and `FootnoteNumbering` |
| `MarkdownStyle.cs` | `CrossReferenceStyle` and `ReferencePrefix` (the look of references) |
| `AppendixNumbering.cs` | `AppendixNumbering` (`Prefix`, `Style`, `Letter`) and `AppendixNumberStyle` |
| `Theme.cs` | `PageFurniture` (`Header`, `Footer`, `Text`, distances from the edge) and `RunningText` |
| `Theme.cs` | `Rgb` (value type) and `TextAlignment` (`Left`, `Center`, `Right`, `Justify`) |
| `Theme.cs` | `TextTransform` (`None`, `Uppercase`, `Lowercase`) and `TextTransforms.Apply(text, transform)` |
| `Length.cs` | `Length` (`Value`, `Unit`) and `LengthUnit` (point, millimeter, centimeter, inch, percent, em) |
| `TableStyle.cs` | `TableStyle` (cell text, header, stripes, lines, padding, width, caption, and the options) |
| `TableStyle.cs` | `CaptionStyle`, `TableBorders`, `StripeStart`, and `CaptionPosition` |
| `FigureStyle.cs` | `FigureStyle` (`Align`, `MaxHeight`, `CaptionPosition`, `Number`, `Label`, spacing, `Dpi`) |
| `NavigationStyle.cs` | `NavigationStyle` with `BookmarkStyle` and `TocStyle` (with `NumberGap` and `LeaderSpacing`) |
| `NavigationStyle.cs` | `TocConnector` (`Glyph`, `Color`, `Levels`, `Style`, `Width`, `Length`), `TocConnectorStyle` |
| `SignatoryStyle.cs` | `SignatoryStyle` with `SignatoryGroup`, `SignatoryColumn`, `SignatoryLine`, and `AnchorStyle` |
| `SignatoryStyle.cs` | `SignatoryStyle.RowGap` (the space between the row templates of one signer, stacked layout) |
| `SignatoryStyle.cs` | `SignatoryStyle.EmptyRows` (row templates of a group without signers; null by default) |
| `SignatoryStyle.cs` | `SignatoryStyle.ContinuedMarker` and `SignatoryStyle.ContinuationTemplate` (continued pages) |
| `SignatoryStyle.cs` | `SignatoryLayout`, `SignatoryLineStyle`, and `SignatoryEmptyText` |
| `SignatoryStyle.cs` | `SignatoryLineToken` (the line token of a row template) and `SignatoryLineKind` |
| `SignatoryStyle.cs` | `RevisionStyle` with `RevisionColumn` |

The values `Typography`, `HeadingNumbering`, `FontSpec`, `ThemeDefaults`, `PageTemplate`, and `PageSide` are carried by
`Theme` but defined with the page masters; they are described in *PageTemplate Design*. `HeadingNumbering` has the
numbering of appendices as an `Appendix` value of the type `AppendixNumbering` (default prefix `Appendix ` and capital
letters): `Letter(count)` writes the letter of the n-th appendix (A to Z, then AA, AB, ...; small letters; or plain
numbers; a count below 1 is written as 1), and `HeadingNumbering.FormatNumber(counters, depth, first)` puts that letter
in place of the first counter of the number format. The type is a record, so two themes that differ in the prefix or the
style are not equal.

Invariants: `Headings` has exactly six entries (level 1 first); `Bullets` is not empty; a `Length` keeps the unit that
it was written in. `ListStyle.LineHeight` is part of the equality and the hash code of the style with the bullets, which
compare by content, and so are the three task values of the list style. `Theme.Markdown` is a record of records, so it
compares by value and takes part in the equality and the hash code of the theme. The unit enforces the two collection
invariants when a value is created or changed with `with`, and rejects a violation with `ArgumentException`
(`ArgumentNullException` for null); the positive lengths and the ranges of the other numbers are checked by the code
that creates a theme from outside data (see *ThemeBinder Design*), and any other code that creates a theme must validate
what it reads.

Defaults. A theme that says nothing has the style that every theme starts from:

- **Table and caption**: not set (`Table` and `Caption` are null); `EffectiveTable` and `EffectiveCaption` then follow
  the body text (cells of 9.5 points in the family and color of the body text, a tinted bold header, horizontal lines,
  a caption above the table, "Table {n}: " as the label, and numbering on). The options added later are unset: the
  frame has the color of the lines (`OuterBorderColor` is null, `OuterColor` answers with the line color), the cell text
  is at the top (`CellValign`), the stripes start with the second body row (`StripeStart.Even`), the padding of each
  side is the symmetric vertical and horizontal padding (`CellPadding` is null; `PadTop` and `PadBottom` answer with
  the vertical padding, `PadLeft` and `PadRight` with the horizontal one), and the table takes the whole width
  (`WidthFraction` is null).
- **Figure**: centered, at most 80 percent of the content height, caption below, "Figure {n}: ", drawn at 300 dpi.
- **Markdown styles** (`Theme.Markdown`): the terms of a definition list are the body text at least in bold
  (`Definitions.Term` is null, and `GetDefinitionTerm` answers with the body text at `FontWeight.Strong` of the body
  weight, so the terms follow the body style), the definitions are indented 24 points, 2 points separate a term from its
  definition, 8 points separate the entries, and an outermost list has no space above and 8 points below. A task item
  shows `☐` or `☑` (the ballot boxes, drawn from the fallback fonts) in the color of the text (`ListStyle.TaskColor` is
  null). Superscripts and subscripts are 0.7 of the size of the text around them, raised by 0.35 of it and lowered by
  0.15 of it (`Typography`).
- **Footnote style** (`Theme.Markdown.Footnotes`): one run of numbers for the document (`FootnoteNumbering.Document`);
  the number in the text is a link in the link color at 0.7 of the size of the text around it, raised by 0.35 of that
  size; the notes are the body text at 85 percent of its size (`Text` is null and `Theme.GetFootnoteText` answers with
  the body text scaled, so the notes follow the body style), not indented; the label is the number alone, raised like
  the reference, with 2 points after it; the rule is 0.5 points thick, a third of the content width long (`33%`), in a
  light gray, with 6 points above and 4 below; 2 points separate two notes and two paragraphs of one note; and the notes
  of a page take at most 0.4 of the content area. `FootnoteStyle` is a record of records and takes part in the equality
  and the hash code of the theme through `MarkdownStyle`.
- **Cross-reference style** (`Theme.Markdown.CrossReferences`): the prefixes Figure/Figures, Table/Tables,
  Section/Sections, Equation/Equations, Listing/Listings, and Appendix/Appendices (`PrefixOf(kind, appendix)` chooses
  one); every reference is a link in the style of links (`Link` true, `Color` and `Underline` null); three or more
  consecutive numbers collapse to a range (`Ranges` true) written with an en dash; groups are separated by `, `; and a
  reference that asks for the page is written with `{reference} on page {page}`. It is a record of records and takes
  part in the equality and the hash code of the theme through `MarkdownStyle`.
- **Navigation**: bookmarks for all six levels with the first level expanded, and a table of contents three levels deep
  with a dotted leader, page labels on, no connector, and the entries of a level offset by the step of the level (no
  `Indent` on the `toc-N` styles).
- **Text transform**: none on every text style, so text is drawn as written.
- **Letter spacing**: none (0 points) on every text style, so no space is added after any character and no character
  spacing is written to the file. The default table and caption styles (and the default contents entry styles) follow
  the letter spacing of the body style, as they follow its text transform. The inline code style has no absolute size
  and no color (it is 0.9 times the size of the text around it, in the color of that text), the list style has no line
  height of its own (the paragraphs of its items have the line height of the body), and the contents style has no number
  gap (the column of the numbers is as wide as the widest number of the level and 0.6 em; a gap that a theme states is
  never less than the widest number and one space, which the layout applies), and no leader spacing (`LeaderSpacing` is
  null: the leader character and one space).
- **Connector**: a `TocConnector` is a glyph connector unless it says otherwise (`Style` is `TocConnectorStyle.Glyph`,
  `Width` 0.5 points, `Length` null). A drawn connector (`TocConnectorStyle.Line`) has an empty `Glyph`, a `Width` in
  points, and a `Length` in points that is null for the size of the entry; the style, the width, and the length take
  part in the equality and in the hash code of the connector (the width and the length rounded to millionths of a point,
  and a null length differing from every length), next to the glyph, the color, and the levels.
- **Small capitals**: off on every text style (`TextStyle.SmallCaps` is false) with the size of the capitals at 80
  percent of the size of the text (`SmallCapsSize`, `TextStyle.DefaultSmallCapsSize`); both are members of the value of
  the style, kept separately so that a style that only switches the variant on inherits a size that its base stated. The
  default table and caption styles and the default contents styles follow the body text style, so they carry its small
  capitals as they carry its transform and its letter spacing. A `SpanStyle` leaves both unset (`SmallCaps` and
  `SmallCapsSize` are null, the size a plain multiple of the size of the span and not a `SizeSpec`), so a character
  style inherits the text around it; a `SmallCaps` of false resets.
- **Kept space at the top**: off on every block style (`BlockStyle.KeepSpaceAtTop` is false), so the space before a
  block is dropped at the top of a page as before. The title of a contents follows the setting of the first heading
  style (it starts from `h1`), the entries of a contents do not.
- **Signatories**: groups for authors, reviewers (not shown when empty), and approvers; five columns; white anchors in
  the form `\s{n}\` and `\d{n}\`; no signature fields; the table layout; the four built-in row templates of the stacked
  layout (`{signature-line} {date-line}`, `{name}`, `{role}`, `{company}`) in the body style, 14 points between signers
  and no gap between the row templates of one signer (`RowGap` is 0); rule lines with the length 160 and the drop 1.5
  points; an empty text that fills the width with the alignment of the empty style (`SignatoryEmptyText.Default`); the
  marker `(continued)` for a heading that continues (`ContinuedMarker`, empty turns it off); and no continuation
  template (`ContinuationTemplate`, so the continuation pages of a layer use the content template). The group headings
  are printed (`GroupHeadings` is true) and no group makes a choice of its own (`SignatoryGroup.ShowHeading` is null);
  `SignatoryStyle.ShowsHeading` gives the choice of the group, else of the theme, and is the one reader of it.
  `SignatoryLineToken.TryParse` is the one reader of a line token such as `signature-line:44ch`: the name, and an
  optional length that is a whole number of characters (1 to 200, with `ch`) or an absolute length (1 to 2000 points,
  with `pt`, `mm`, `cm`, `in`, or no unit); it tells a name that is not a line (not a token) from a wrong length (a
  problem text and no token), so that the binder and the layout read a token the same way. `SignatoryRowWidth.TryParse`
  reads the width of a field or a gap of a stacked row (`{group:60pt}`, `{gap:5mm}`) with the same units: points (more
  than 0 and at most 2000, with `pt`, `mm`, `cm`, `in`, or no unit) or a whole number of characters (1 to 200, with
  `ch`; `ToPoints` multiplies by the width of "0" in the font of the row), and gives a problem text for anything else
  (`em` and `%` too). `SignatoryRowToken.IsGap` tells a gap (`gap` and a colon) from a field, and `IsNotAField` is true
  for a gap and for a line token. `SignatoryRowAlign.TryParse` reads the alignment word that may follow the width
  (`{group:80pt:right}`): exactly `left`, `center`, or `right` in lower case (with white space around it ignored), no
  word as left, and a problem text for anything else (an empty word, another case, `justify`), so that the layout
  reports it.
- **Character styles**: none (`Spans` is empty), so a span names a class that is not defined unless a theme defines it.
  A `SpanStyle` that states nothing changes nothing: every value is unset and is inherited from the text around the
  span. A `SizeSpec` is an absolute number of points or a multiple of a reference that layout knows only when the text
  is laid out (the size of the text around the span for a size, the size of the span for a letter spacing); `Resolve`
  gives the points. The background has three states: a color (`Background`), a clear of the panel of the text around
  (`ClearBackground` is true and `Background` is null), and nothing stated (both unset, so the panel stays); a color and
  a clear never hold at once, and the three are different values of the record.
- **Revisions**: columns for revision, date, description, and author; oldest first.
- **Template origins**: `TemplateOrigins`, an index of the file and line of each text of the theme files that has a
  brace (`{` or `}`: a field, or a malformed one such as a lone closing brace, which `PM0016` reports and must be able
  to place), by the text as written, the first place winning (`ThemeBinder.Bind` walks the merged tree, whose
  nodes keep the file and line they were read from, so a layered theme names the file that wrote the text). It is
  derived data, like a cache: any two indexes are equal, so it is not part of the equality or the hash code of the
  theme, and a theme that was not read from files has the empty index `TemplateOrigins.None`.
- **Admonitions**: note, tip, important, warning, and caution, with aliases such as info, hint, danger, error, and
  attention for the names that they stand for.
- **Code tokens**: a palette whose colors are readable on the light code panel; highlighted lines have a pale yellow
  fill, and line numbers a muted gray.

#### Immutability

The records are immutable, but a record that holds a collection would share it with its caller. `Theme.Headings` and
`ListStyle.Bullets` therefore copy what they are given into a private read-only snapshot (a copy of the elements wrapped
in a read-only list), both in the constructor and in the `init` accessor that a `with` expression uses. The dictionaries
of a theme (`Fonts`, `Constants`, `Styles`, `Spans`, `Templates`, and `Admonitions`) are copied into frozen dictionaries
the same way (keeping the key comparison of the dictionary that was supplied), the groups and columns of
`SignatoryStyle` and the columns of `RevisionStyle` are copied into read-only lists, and the shared default tables (the
default admonition styles and aliases, and the default groups and columns) are frozen or read-only from the start, so
nothing that is read can change what every theme starts from. A caller that keeps and later changes the list it supplied
cannot reach the theme, a consumer that casts the list it reads cannot change it (the modifying calls throw
`NotSupportedException`), and a variant never shares a list with the theme it came from, so one theme can serve any
number of compilations. A null collection is rejected with `ArgumentNullException`. A theme compares equal to another
theme when every section is equal, with the lists and the named collections compared by content (the generated record
equality would compare references; the constants take part, so two themes that differ in one constant are unequal), and
the hash code agrees with the equality: it hashes the entries of every named collection (`Templates`, `Admonitions`,
`Spans`, `Constants`, `Fonts`, and `Styles`) without regard to their order, not only their number, so that two themes
with the same content hash alike (unequal themes may hash alike; only equal themes must). `SignatoryStyle` and
`RevisionStyle` do the same for their columns and groups; `SignatoryStyle` also copies its row templates and its
optional empty-row templates (null by default, and null stays null, so the empty text of a group is one paragraph, as
before) and `SignatoryEmptyText` copies the two columns that bound its area (compared by content), the columns being a
setting of the table layout only. Every member of `SignatoryStyle` and `SignatoryEmptyText` takes part in both the
equality and the hash code, with the list members by content, and the lengths (row height, signer gap, row gap, and the
insets) are rounded to millionths of a point before they are compared and hashed (`ThemeCollections.Normalize`), so that
values that differ by floating-point noise are equal and hash alike.

#### Key Methods

##### Theme.GetHeading(level)

Returns the style of heading level 1 to 6 (`Headings[level - 1]`). Precondition: the level is between 1 and the fixed
number of heading levels, 6 (`Theme.HeadingLevels`); otherwise `ArgumentOutOfRangeException`. Because a theme always has
exactly six heading styles, the bound does not depend on the supplied data.

##### Theme.FindText(name) and the table of contents styles

`FindText` returns the text style of a style name: a custom style of the theme first (so a theme can override a built-in
name), then `furn` (the running text), `body`, `code`, or `h1` to `h6`; any other name gives null. `TocTitleStyle` and
`GetTocEntryStyle(level)` return the style that the theme names (`toc-title`, `toc-1` to `toc-6`) or a default that
follows the first heading style (with room below and no page start) and the body text (level 1 entries in bold with room
above). `DefaultTocStyle(name)` gives the style that a named table of contents style starts from. A level outside 1 to 6
uses the nearest level.

##### Theme.GetTitleStyle(name) and the titles of the generated parts

`GetTitleStyle(name)` returns the style of the title of a generated part by the name of its style: the style the theme
holds under that name, else `DefaultTitleStyle(name)`. The chain, which is also the starting point of a style that the
binder reads: `revisions-title` and `signatories-title` fall back to the level-1 heading style (`GetHeading(1)`, so a
page start and the room above of `h1` apply); `list-of-figures-title` and `list-of-tables-title` fall back to the
effective `list-title`; `list-title` (and every other name) falls back to the effective `toc-title`. The lists fall back
to `toc-title` and not to `h1` because they have always been drawn with `TocTitleStyle`: a theme that sets only
`toc-title` keeps the look of its lists, and a theme that sets none of the five names has the same output as before. The
binder stores a style only when the theme sets it, so the equality of themes (which compares the styles) is unchanged
for a theme that does not use the names.

##### TextTransforms.Apply(text, transform)

Changes the letters of a text: `ToUpperInvariant` for `Uppercase`, `ToLowerInvariant` for `Lowercase`, and the text
itself for `None`. The invariant culture keeps the result the same on every machine, which the determinism of the output
needs; for the bundled fonts the change keeps the number of characters. The transform travels with the `TextStyle` (a
trailing member that is `None` by default, so every style that does not state it is unchanged) and with the run style
that layout makes from it. `TocConnector` compares two connectors by the glyph, the color, the levels in order, the
style, the width, and the length, so that two themes that were read from the same text are equal: the width and a stated
length are compared by value to the millionth of a point (and hash alike), an unset length is equal to an unset length
only (so that it differs from every stated length, also from 0), and the style is the enumeration value. Its levels are
a read-only snapshot (a copy that is wrapped read-only, and the default levels are one too), so that neither the list
that was passed in nor a cast of the levels can change a connector or its hash code after the theme was made.

The letter spacing travels the same way: `TextStyle.LetterSpacing` is a trailing member (points added after every
character, 0 by default, negative for tighter text), and layout carries it to the run style and the placed run. The
inline code style (`Size`, `Color`), the list style (`LineHeight`), and the contents style (`NumberGap`, a `LevelGaps`
that compares by content, see *PageTemplate Design*, and `LeaderSpacing`, a number of points that takes part in the
equality of the style like any other member, so that a stated 0 differs from null) are trailing members that are null by
default; layout then keeps what it always did (a scale of the surrounding text, no color of its own, the line height of
the body, the column of the widest number, and the leader character with one space after it).

##### Theme.EffectiveTable and EffectiveCaption

Return the table and caption style of the theme, or the default that follows the body text (`TableStyle.For(body)` and
`CaptionStyle.For(body)`): the family, the text transform, and the letter spacing of the body text (and, for the table,
its color; the sizes and the line height are their own), so that a theme that states only a transform or a letter
spacing on the body gets it in its tables and captions.

The table style gains its options as trailing `init` properties, so that the positional constructor that signatory
tables, tests, and `TableStyle.For` use keeps its shape and a style that states none of them is equal to the style that
existed before. `HeaderAlign` and `Align` are optional alignments (null unless the theme sets them): `HeaderAlign`
aligns every header cell, and `Align` is the alignment of the cells of a column that states none itself. The `Align` of
a `SignatoryColumn` and of a `RevisionColumn` is optional for the same reason: null means that the theme gave none, so
that the `Align` of the table style can apply, and an alignment that the theme gives wins like a Markdown marker.
`TableBorders.Vertical` is the mode with a frame and lines between the columns but none between the rows. `CellPadding`
holds the four sides (top, right, bottom, left) only when they are not the symmetric pair; the four read-only accessors
`PadTop`, `PadRight`, `PadBottom`, and `PadLeft` are what layout reads, so that both forms are used the same way, and
`OuterColor` is the frame color or the color of the lines.

##### Theme.FindAdmonition(kind, style)

Finds the style of an admonition by its lower-case name, resolving an alias to the name that it stands for. When the
theme has no style for the name, the note style of the theme is used and the title is made from the name (words
separated by hyphens, each capitalized); the title that is returned is the title to print.

##### Rgb.FromHex(hex)

Parses `#RRGGBB` (case-insensitive hexadecimal digits). Throws `ArgumentNullException` for null and `FormatException`
for any other text, because a theme file must not hide a typo behind a lenient parser.

##### Rgb.ContrastRatio(first, second)

Returns the contrast ratio defined by the Web Content Accessibility Guidelines (from 1 to 21) from the relative
luminance of the two colors; symmetric in its arguments.

##### Length.TryParse(text, length) and Length.ToPoints(reference, fontSize)

`TryParse` reads a number with an optional unit suffix (`pt`, `mm`, `cm`, `in`, `em`, or `%`; a number alone is points)
and returns false, with a length of zero points, for anything else, including a value that is not finite and a missing
(null) text. The length keeps its unit. `ToPoints`
converts to points: millimeters, centimeters, and inches by their factors, a percentage as a share of the reference that
the caller gives, and an `em` as a multiple of the font size (11 points when none is given).

##### TokenColors.Get(kind)

Returns the color of a kind of token, or null when the kind has no color of its own (plain text and, in the default
palette, punctuation), in which case the code text color is used. `CodeStyle.EffectiveTokens`, `EffectiveHighlight`, and
`EffectiveLineNumberColor` return the value that the theme gave or the default.

#### Error Handling

`GetHeading`, `FromHex`, and `TableStyle.For` and `CaptionStyle.For` (a null body style) reject invalid arguments with
the exceptions named above, and creating a theme with a heading list that does not have exactly six entries, or a list
style with no bullets, raises `ArgumentException`; nothing is caught or logged. `Length.TryParse` reports an invalid
text by returning false. `FindText` and `FindAdmonition` have no failure mode: an unknown name gives null or the note
style. The other value types have no failure modes.

#### Dependencies

- **PageTemplate**: the `Templates`, `Defaults`, `Typography`, `HeadingNumbering`, and `Fonts` values that a theme
  carries and the `PageSide` of a block style; see *PageTemplate Design*. (The page templates in turn use the lengths,
  colors, and insets of this unit.)
- **CodeHighlighter**: the `TokenKind` that `TokenColors.Get` maps to a color; see *CodeHighlighter Design*.

#### Callers

`BuiltInTheme` creates `Theme` values and `ThemeBinder` types a theme from a merged tree. The compiler and the project
loader create the theme of a compilation and derive variants of it for options such as justification and heading
numbers, and the generated signatory and revision parts read the signatory and revision styles. The layout units
(`Paginator`, `BlockLayouter`, `SignatoryModel`, `PageLayerPainter`, `ImageLibrary`, and `FontLibrary`) and the renderer
read the styles; `PageTemplate` uses the lengths, colors, and insets.
