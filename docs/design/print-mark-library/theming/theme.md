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

Invariants maintained by producers: `Headings` has exactly six entries (level 1 first); `Bullets` is not empty; lengths
are positive. The unit does not re-check them; the built-in theme is verified by tests, and any code that creates a
theme must validate what it reads.

#### Key Methods

##### Theme.GetHeading(level)

Returns the style of heading level 1 to 6 (`Headings[level - 1]`). Precondition: the level is between 1 and the number
of heading styles; otherwise `ArgumentOutOfRangeException`.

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

`GetHeading` and `FromHex` reject invalid arguments with the exceptions named above; nothing is caught or logged. The
value types have no other failure modes.

#### Dependencies

N/A - the unit uses only the .NET base class library.

#### Callers

`BuiltInTheme` creates `Theme` values. The layout and rendering stages read them; the compiler derives variants from
them for options such as justification and heading numbers.
