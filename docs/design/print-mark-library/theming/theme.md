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
default), `Styles` (custom named styles), `Templates`, `Defaults`, `Table`, `Caption`, `Figure`, `Navigation`,
`Signatories`, `Revisions`, and `Admonitions`. Its parts, by source file:

| File | Types and what they describe |
| --- | --- |
| `Theme.cs` | `PageSetup` (`Width`, `Height`, `Margins`; derived `ContentWidth`, `ContentHeight`) and `Insets` |
| `Theme.cs` | `TextStyle` (`Family`, `Size`, `Bold`, `Italic`, `Color`, `LineHeight`, `Transform`) |
| `Theme.cs` | `BlockStyle` (`Text`, spacing, `Alignment`, heading page rules, `Indent` for the `toc-N` styles) |
| `Theme.cs` | `CodeStyle` (`Text`, `Background`, `Padding`, spacing, `Tokens`, `HighlightFill`, line numbers, label) |
| `Theme.cs` | `TokenColors` (a color for each kind of token; null means the code text color) |
| `Theme.cs` | `AdmonitionStyle` (`Fill`, `Border`, `Bar`, `Title`, `TitleColor`) with the default styles and aliases |
| `Theme.cs` | `InlineCodeStyle`, `LinkStyle`, `QuoteStyle`, `ListStyle` (with `Bullets`), `RuleStyle` |
| `Theme.cs` | `PageFurniture` (`Header`, `Footer`, `Text`, distances from the edge) and `RunningText` |
| `Theme.cs` | `Rgb` (value type) and `TextAlignment` (`Left`, `Center`, `Right`, `Justify`) |
| `Theme.cs` | `TextTransform` (`None`, `Uppercase`, `Lowercase`) and `TextTransforms.Apply(text, transform)` |
| `Length.cs` | `Length` (`Value`, `Unit`) and `LengthUnit` (point, millimeter, centimeter, inch, percent, em) |
| `TableStyle.cs` | `TableStyle` (cell text, header, stripes, lines, padding, width, caption, and the options) |
| `TableStyle.cs` | `CaptionStyle`, `TableBorders`, `StripeStart`, and `CaptionPosition` |
| `FigureStyle.cs` | `FigureStyle` (`Align`, `MaxHeight`, `CaptionPosition`, `Number`, `Label`, spacing, `Dpi`) |
| `NavigationStyle.cs` | `NavigationStyle` with `BookmarkStyle`, `TocStyle`, and `TocConnector` |
| `SignatoryStyle.cs` | `SignatoryStyle` with `SignatoryGroup`, `SignatoryColumn`, `SignatoryLine`, `AnchorStyle` |
| `SignatoryStyle.cs` | `RevisionStyle` with `RevisionColumn` |

The values `Typography`, `HeadingNumbering`, `FontSpec`, `ThemeDefaults`, `PageTemplate`, and `PageSide` are carried by
`Theme` but defined with the page masters; they are described in *PageTemplate Design*.

Invariants: `Headings` has exactly six entries (level 1 first); `Bullets` is not empty; a `Length` keeps the unit that
it was written in. The unit enforces the two collection invariants when a value is created or changed with `with`, and
rejects a violation with `ArgumentException` (`ArgumentNullException` for null); the positive lengths and the ranges of
the other numbers are checked by the code that creates a theme from outside data (see *ThemeBinder Design*), and any
other code that creates a theme must validate what it reads.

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
- **Navigation**: bookmarks for all six levels with the first level expanded, and a table of contents three levels deep
  with a dotted leader, page labels on, no connector, and the entries of a level offset by the step of the level (no
  `Indent` on the `toc-N` styles).
- **Text transform**: none on every text style, so text is drawn as written.
- **Signatories**: groups for authors, reviewers (not shown when empty), and approvers; five columns; white anchors in
  the form `\s{n}\` and `\d{n}\`; no signature fields.
- **Revisions**: columns for revision, date, description, and author; oldest first.
- **Admonitions**: note, tip, important, warning, and caution, with aliases such as info, hint, danger, error, and
  attention for the names that they stand for.
- **Code tokens**: a palette whose colors are readable on the light code panel; highlighted lines have a pale yellow
  fill, and line numbers a muted gray.

#### Immutability

The records are immutable, but a record that holds a collection would share it with its caller. `Theme.Headings` and
`ListStyle.Bullets` therefore copy what they are given into a private read-only snapshot (a copy of the elements wrapped
in a read-only list), both in the constructor and in the `init` accessor that a `with` expression uses. The dictionaries
of a theme (`Fonts`, `Constants`, `Styles`, `Templates`, and `Admonitions`) are copied into frozen dictionaries the same
way (keeping
the key comparison of the dictionary that was supplied), the groups and columns of `SignatoryStyle` and the columns of
`RevisionStyle` are copied into read-only lists, and the shared default tables (the default admonition styles and
aliases, and the default groups and columns) are frozen or read-only from the start, so nothing that is read can change
what every theme starts from. A caller that
keeps and later changes the list it supplied cannot reach the theme, a consumer that casts the list it reads cannot
change it (the modifying calls throw `NotSupportedException`), and a variant never shares a list with the theme it came
from, so one theme can serve any number of compilations. A null collection is rejected with `ArgumentNullException`. A
theme compares equal to another theme when every section is equal, with the lists and the named collections compared by
content (the generated record equality would compare references; the constants take part, so two themes that differ in
one constant are unequal); `SignatoryStyle` and `RevisionStyle` do the same for their columns and groups.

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

##### TextTransforms.Apply(text, transform)

Changes the letters of a text: `ToUpperInvariant` for `Uppercase`, `ToLowerInvariant` for `Lowercase`, and the text
itself for `None`. The invariant culture keeps the result the same on every machine, which the determinism of the output
needs; for the bundled fonts the change keeps the number of characters. The transform travels with the `TextStyle` (a
trailing member that is `None` by default, so every style that does not state it is unchanged) and with the run style
that layout makes from it. `TocConnector` compares two connectors by the glyph, the color, and the levels in order, so
that two themes that were read from the same text are equal; its levels are a read-only snapshot (a copy that is wrapped
read-only, and the default levels are one too), so that neither the list that was passed in nor a cast of the levels can
change a connector or its hash code after the theme was made.

##### Theme.EffectiveTable and EffectiveCaption

Return the table and caption style of the theme, or the default that follows the body text (`TableStyle.For(body)` and
`CaptionStyle.For(body)`): the family and the text transform of the body text (and, for the table, its color; the sizes
and the line height are their own), so that a theme that states only a transform on the body gets it in its tables and
captions.

The table style gains its options as trailing `init` properties, so that the positional constructor that signatory
tables, tests, and `TableStyle.For` use keeps its shape and a style that states none of them is equal to the style
that existed before. `TableBorders.Vertical` is the mode with a frame and lines between the columns but none between
the rows. `CellPadding` holds the four sides (top, right, bottom, left) only when they are not the symmetric pair; the
four read-only accessors `PadTop`, `PadRight`, `PadBottom`, and `PadLeft` are what layout reads, so that both forms are
used the same way, and `OuterColor` is the frame color or the color of the lines.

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
