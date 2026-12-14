### Theme

![Theming Structure](ThemingView.svg)

The Theme unit is the set of typed, immutable values that describe the geometry of a page and the appearance of content.
Its source file is `Theming/Theme.cs`.

#### Purpose

The unit gives layout and rendering one place to read every presentation choice, so that neither has to invent values
and a new theme source (a theme file, a project override) only has to produce these values.

#### Data Model

All types are immutable records in the `DemaConsulting.PrintMark.Theming` namespace, internal to the assembly. Lengths
are in points (1/72 inch).

`Theme` itself holds `Page`, `Body`, `Headings` (exactly six), `Code`, `InlineCode`, `Link`, `Quote`, `List`, `Rule`,
`Furniture`, and `NumberHeadings`; its parts are:

| Type | Fields |
| --- | --- |
| `PageSetup` | `Width`, `Height`, `Margins`; derived `ContentWidth` and `ContentHeight` |
| `Margins` | `Top`, `Right`, `Bottom`, `Left` |
| `TextStyle` | `Family`, `Size`, `Bold`, `Italic`, `Color`, `LineHeight` (multiple of the size) |
| `BlockStyle` | `Text`, `SpaceBefore`, `SpaceAfter`, `Alignment` |
| `CodeStyle` | `Text`, `Background`, `Padding`, `SpaceBefore`, `SpaceAfter` |
| `InlineCodeStyle` | `Family`, `SizeScale`, `Background` (or null) |
| `LinkStyle` | `Color`, `Underline` |
| `QuoteStyle` | `TextColor`, `BarColor`, `BarWidth`, `Indent`, `SpaceBefore`, `SpaceAfter` |
| `ListStyle` | `Indent`, `Bullets`, `TightItemSpacing`, `LooseItemSpacing`, `SpaceBefore`, `SpaceAfter` |
| `RuleStyle` | `Color`, `Thickness`, `SpaceBefore`, `SpaceAfter` |
| `PageFurniture` | `Header`, `Footer` (each a `RunningText` or null), `Text`, `HeaderDistance`, `FooterDistance` |
| `RunningText` | `Template` (fields `{title}`, `{page}`, `{pages}`), `Alignment` |
| `Rgb` | `Red`, `Green`, `Blue` (value type) |
| `TextAlignment` | `Left`, `Center`, `Right`, `Justify` |

Invariants: `Headings` has exactly six entries (level 1 first); `Bullets` is not empty; lengths are positive. The unit
enforces the two collection invariants when a value is created or changed with `with`, and rejects a violation with
`ArgumentException` (`ArgumentNullException` for null); the positive lengths are checked by the tests of the built-in
theme, and any code that creates a theme from outside data must validate what it reads.

#### Immutability

The records are immutable, but a record that holds a collection would share it with its caller. `Theme.Headings` and
`ListStyle.Bullets` therefore copy what they are given into a private read-only snapshot (a copy of the elements wrapped
in a read-only list), both in the constructor and in the `init` accessor that a `with` expression uses. A caller that
keeps and later changes the list it supplied cannot reach the theme, a consumer that casts the list it reads cannot
change it (the modifying calls throw `NotSupportedException`), and a variant never shares a list with the theme it came
from, so one theme can serve any number of compilations. The two types compare equal when their values are equal, with
the lists compared by content (the generated record equality would compare list references).

#### Key Methods

##### Theme.GetHeading(level)

Returns the style of heading level 1 to 6 (`Headings[level - 1]`). Precondition: the level is between 1 and the fixed
number of heading levels, 6 (`Theme.HeadingLevels`); otherwise `ArgumentOutOfRangeException`. Because a theme always has
exactly six heading styles, the bound does not depend on the supplied data.

##### PageSetup.ContentWidth and ContentHeight

The page width minus the left and right margins, and the page height minus the top and bottom margins; the area in which
layout places content.

##### Rgb.FromHex(hex)

Parses `#RRGGBB` (case-insensitive hexadecimal digits). Throws `ArgumentNullException` for null and `FormatException`
for any other text, because a theme file must not hide a typo behind a lenient parser.

##### Rgb.ContrastRatio(first, second)

Returns the contrast ratio defined by the Web Content Accessibility Guidelines (from 1 to 21) from the relative
luminance of the two colors; symmetric in its arguments.

#### Error Handling

`GetHeading` and `FromHex` reject invalid arguments with the exceptions named above, and creating a theme with a heading
list that does not have exactly six entries, or a list style with no bullets, raises `ArgumentException`; nothing is
caught or logged. The value types have no other failure modes.

#### Dependencies

N/A - the unit uses only the .NET base class library.

#### Callers

`BuiltInTheme` creates `Theme` values. The layout and rendering stages read them; the compiler derives variants from
them for options such as justification and heading numbers.
