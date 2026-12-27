### PageTemplate

![Theming Structure](ThemingView.svg)

The PageTemplate unit is the set of typed, immutable values that describe a page master: its page size, margins, header
and footer, and layers. It also holds the small rules that go with those values (the frame that the margins leave, the
choice of the header or footer row for a page, and the formatting of heading numbers) and the other values that a theme
file adds to the page masters: the typographic switches, the heading number format, the font files of custom families,
and the page masters that parts use by default. Its source file is `Theming/PageTemplate.cs`.

#### Purpose

The unit gives layout and rendering one description of a page master, so that covers, signatory pages, revision pages,
tables of contents, body pages, landscape pages, and appendices are all the same kind of value that differ only in their
data, and so that a theme source (a theme file) only has to produce these values. The unit does not read theme files
(see *ThemeBinder Design*), does not decide which master a part uses or where pages break (see *Paginator Design*), and
does not draw anything (see *PageLayerPainter Design*).

#### Data Model

All types are immutable records or enumerations in the `DemaConsulting.PrintMark.Theming` namespace, internal to the
assembly. Lengths are `Length` values (see *Theme Design*), which keep their unit (points, millimeters, centimeters,
inches, percent, or multiples of the font size) until they are used, because a percentage is taken of the reference that
applies where it is used.

`PageTemplate` holds the `Name`, the `Geometry` (page width and height in points), the `Margins`, the `Content`
placement, the `Header` and `Footer` (each a `SlotSet` or null for none), the name of the text `Style` of the furniture,
the `HeaderDistance` and `FooterDistance` from the page edges in points, the `Layers` in painting order (the background
first), and an optional `ScopedTheme`, the theme with the styles that the template defines for itself.

The records are immutable all the way down: every collection that one of them is given (the `Lines` of a `SlotCell`, the
`Entries` of a `TextLayer`, the `Groups`, `Columns`, `Rows`, and `EmptyRows` of a `SignatoriesLayer`, and the `Layers`
of a `PageTemplate`) is copied into a private read-only snapshot, in the constructor and in the `init` accessor that a
`with` expression uses, so that a caller that changes its list afterwards, or a consumer that casts the list it reads,
cannot change a master that pages were already laid out with. An absent group, column, or row list of a signatories
layer stays absent, a missing (null) list is rejected with `ArgumentNullException`, and an element that is null is
rejected with `ArgumentException`.

Margins and content:

| Type | Fields |
| --- | --- |
| `Margins` | `Top`, `Right`, `Bottom`, `Left`, `Gutter` (lengths), `Mirror` |
| `PageFrame` | `X`, `Y`, `Width`, `Height` in points from the top left corner of the page |
| `ContentSpec` | `Valign` (top, middle, bottom), `None` (the template has no flowing content, as a cover) |
| `PageSide` | `Recto` (right-hand, odd), `Verso` (left-hand, even) |
| `PageRole` | `First` (first page of a part), `Body`, `Blank` (inserted by a start rule) |

Header and footer:

| Type | Fields |
| --- | --- |
| `SlotSet` | `Style`, `Rule` (on the content side), `Odd`, `Even`, `First` (rows or null), `SuppressFirst`, `Inset` |
| `SlotRow` | `Left`, `Center`, `Right` (cells or null), `Valign` (the alignment of cells that set none, or null) |
| `SlotCell` | `Lines` (field templates), `Style`, `Box` (a badge), `Rule` (a line under the text), `Valign`, `Align` |
| `SlotInset` | `Left`, `Right` (points; positive moves the edge of the row inward, negative outward) |
| `CellBox` | `Background`, `Padding`, `MinWidth`, `Width`, `Height`, `Radius` |
| `RuleSpec` | `Style` (single or double), `Color`, `Thickness`, `Gap`, `Offset` and `ContentGap` (points, or null) |

The vertical alignment of a cell (`ContentValign`, the same enumeration as the content placement) is the `Valign` of the
cell when it has one, else the `Valign` of its row, else top. The binder fills the row `Valign` from the nearest of the
`first`, `odd`, or `even` row, then `all`, then the `valign` written on the header or footer, so the order of
precedence for a cell is: cell, row (`first`, `odd`, or `even` over `all`), `all`, header or footer, top. The
`Align` of a cell, the `Offset` of a rule, and the `Inset` of a header or footer are null when nothing was written, and
the painter then keeps the position alignment of the cell (left, centered, right, a boxed cell centered), the default
distance of the rule (3 points for the rule of the header or footer, 2 points under a cell), and the width of the
content frame, so a template without these values is painted as before. The `ContentGap` of the rule of a header or
footer is the space between the rule and the body; it is null when nothing was written, and the painter then leaves the
3 points that it always left (zero is a gap). Cell rules and rule layers have none.

Layers: `Layer` is an abstract record whose cases are added to and never changed. Every layer has an `Id` (for
overriding it in a derived template), `Z` (under or over the content), `On` (recto or verso only, or both), `When` (a
field that must be non-empty for the layer to be drawn), `Opacity`, and a `Box`. A `Box` is either an `EdgeBox` (any two
of left, right, width and of top, bottom, height) or an `AnchorBox` (one of nine anchor points and offsets inward), in
the page or in the content frame (`BoxReference`). Every box can carry a least and a greatest height (`MinHeight`,
`MaxHeight`, lengths or null), and an `EdgeBox` can carry its `TopEdge` and `BottomEdge` as `LayerEdge` values (the `Id`
of another layer of the template and a `Gap`) in place of a distance, and `FitHeight` (`height: auto` with a top and a
bottom). They are init-only members that are null or false unless a theme gives them, so every box that is written
without them is the box it was; they take part in the equality of the record. The binder leaves the `Top` or `Bottom` of
an edge that is a `LayerEdge` null, and the painter replaces the edge by a distance (see *PageLayerPainter Design*). The
cases are:

| Layer | What it paints |
| --- | --- |
| `RectLayer` | a filled and/or outlined rectangle, with a corner radius (backgrounds are rectangles) |
| `LineLayer` | a horizontal or vertical line through the middle of its box |
| `ImageLayer` | a PNG or JPEG file (a logo, a background picture) with fit, focus point, and rotation |
| `TextLayer` | styled paragraphs in a box, with alignment, background, rotation, and an artifact flag (a watermark) |
| `SignatoriesLayer` | the signatory blocks (groups, columns, title, anchors, layout, rows, continuation) |
| `RowLayer`, `RuleLayer` | the lowered form of a header or footer row and of its rule |

Continuation data of `SignatoriesLayer`: besides its own page, a signatories layer can say how the signers that do not
fit its box are continued on the pages after it. The record carries four init-only members for this, all with defaults
so that a layer written without them is the layer it was:

- `ContinuationTemplate` (`string?`, default null): the name of the page template of the continuation pages; null takes
  the one of the `signatories` section of the theme, then the content template.
- `ContinuationTitle` (`string?`, default null): the full text of the title that the continuation pages repeat; null is
  the title of the layer followed by the continued marker.
- `ContinuationBorder` (`ContinuationBorder?`, default null): the border drawn around the rows of each continuation
  page; null is *inherit* (the `BorderColor` and `BorderWidth` of the layer), see below.
- `ContinuationTitlePosition` (`ContinuationTitlePosition`, default `Inside`): where the repeated title stands,
  `Inside` the box as its first rows (the position of the title on the layer's own page), or `Above` the box, outside
  its border and padding.
- `EmptyRows` (`IReadOnlyList<string>?`, default null): the row templates of the stacked layout for a group without
  signers (with the extra field `{empty}`); null is the empty-row templates of the theme (and, when it has none, the
  empty text of the group stays one paragraph). It is copied like `Rows` and, like it, is compared as a reference by the
  record equality of the layer.

`ContinuationBorder` is a sealed record of `Color` (`Rgb?`) and `Width` (points) and has three states for the layer. A
null member is *inherit*: the continuation pages draw the border of the layer, so a layer written before this member
existed keeps the look it had. A record with a color and a width is an *override*: that border is drawn around the rows
of each continuation page instead of the border of the layer. A record whose `Color` is null is *none*: no border is
drawn on the continuation pages (the binder reads `continuation-border: none` as this value and gives it a width of
zero). The unit does not check the width; the binder reads it with the keys, defaults, and range of `border`, and the
paginator resolves the border through `PageLayerPainter.ContinuationBorderOf` (see *Paginator Design*).
`ContinuationTitlePosition` is an enumeration of exactly the two values `Inside` and `Above`; the binder reads `inside`
and `above` and reports any other text as `PM0012` (see *ThemeBinder Design*), so no third position can exist in the
model.

Both new members, like the rest of the layer, are part of the value: the record is immutable (init-only members, a layer
is changed only with a `with` expression that makes a new value), and `ContinuationBorder` and
`ContinuationTitlePosition` take part in the structural equality and hash code of the layer, so two layers that differ
in either are not equal and a `with` expression that sets neither gives an equal layer. A layer whose members are all
defaults (null border, title inside) is equal to one built before the members existed.

Other values of a theme file kept in this unit: `Typography` (kerning, justify, widows, orphans, the scale, rise,
and drop of superscripts and subscripts, 0.7, 0.35, and 0.15 by default, `BreakTokens`, and `FallbackFonts`: the names
of the theme fonts that draw the characters that no bundled font has, in order, empty by default; the list is kept as a
private read-only copy, `with` copies keep the snapshot, and the record compares and hashes the list by content, so two
themes read from the same text are equal), `HeadingNumbering` (`Enabled`, `Format`,
`Depth`, `Gap`, `Suffix`, and `Appendix`), `LevelGaps` (a distance for each level) and `LevelSuffixes` (a text for each
level), both described below, `FontSpec` (family and the file of each face of
a custom family), and `ThemeDefaults` (the masters for content, cover, table of contents, and back cover parts, and an
optional master for inserted blank pages).

`LevelGaps` holds one to six distances in points (`LevelGaps.MaxLevels` is six: a document has six heading levels), one
for each level in order; a level beyond the list takes the last distance (`For(level)`). The constructor rejects an
empty list and a list of more than six distances with `ArgumentException`, so a seventh gap can never exist in the
model, whatever created it. It keeps a private read-only copy of the lengths it was made with and compares and hashes by
content, so two themes read from the same text are equal and `HeadingNumbering` and `TocStyle` (which carry it as an
optional member, null by default) keep their value equality. The heading numbering gap is the distance from the start of
the number to the start of the title; it does not change the number that `FormatNumber` returns.

`LevelSuffixes` holds at most six texts, one for each level in order (`LevelSuffixes.MaxLevels` is six), and is the
value of `HeadingNumbering.Suffix` (null by default: no text after any number). `For(level)` is the text of the level
and an empty text for a level beyond the list, so a list shorter than the depth gives no suffix to the missing levels
(and an empty list is the same as no list). The constructor rejects a missing list and a list of more than six texts,
keeps a private read-only copy, and compares and hashes by content, like `LevelGaps`.
`HeadingNumbering.SuffixFor(depth)` is the text that the layout prints after the number of a heading of that depth. The
suffix is not part of the number: `FormatNumber` still returns the bare number ("1", "1.1"), which is what a
cross-reference label shows, so a suffix such as the point of "1." never doubles the punctuation of running text and is
never put before the number of the next level.

Invariants: opacity is from 0 to 1 and a margin or distance is not negative. The unit does not check them; theme data is
validated when the binder reads it. The page label style (roman or arabic page numbers) and the policy for blank pages
(which side a part starts on) are not part of a page master: the first is a property of a run of pages (see
*PageNumbering Design*) and the second a style and part setting that the paginator applies; the unit only provides the
`Blank` role and the optional blank master name in `ThemeDefaults`.

#### Key Methods

##### Margins.Frame(geometry, side)

Computes the content frame of a page. The top and bottom margins are taken of the page height and the left, right, and
gutter of the page width (a percentage is of that reference). Without mirroring, the left of the frame is the left
margin plus the gutter and the right is the right margin. With mirroring the left margin is the inside and the right the
outside: on a recto page the inside is on the left, on a verso page it is on the right, and the gutter is added to the
inside. The width and height of the frame are the page less the margins, never below zero, and are the same for both
sides; only the position of the frame moves. Because the width does not depend on the side, a part is broken into lines
once for all its pages.

##### SlotSet.RowFor(side, role)

Chooses the header or footer row for a page. For the first page of a part: no row when `SuppressFirst` is set, the
`First` row when there is one, and otherwise the row of its side. For every other page (body or blank): the `Odd` row
for a recto page and the `Even` row for a verso page. The result is null when the chosen row does not exist, so a
template can have a header on one side only.

##### HeadingNumbering.FormatNumber(counters, depth)

Formats the number of a heading from the section counters (outermost first). It returns null when numbering is off or
the depth is more than `Depth`. Otherwise it cuts the format after the placeholder of the depth (so a heading of depth 2
shows `{1}.{2}` of `{1}.{2}.{3}`), and replaces each placeholder `{n}` with the counter of level n. When the format has
no placeholder for the depth, the number is the counters up to the depth joined with dots. The result never carries the
suffix of the level (`HeadingNumbering.SuffixFor`): the layout appends it for the printed text only.

#### Error Handling

The unit has no failure modes of its own and logs nothing: the types accept the values they are given, `Frame` clamps a
negative size to zero, and `RowFor` returns null for a page without a row. Problems in theme data (a bad length, an
unknown layer kind, an opacity out of range) are found and reported as diagnostics by the binder before the values are
created.

#### Dependencies

- **Theme** (Theming): the color type (`Rgb`), the text alignment, the insets of boxes, the `Length` type, and the theme
  type that a template can scope.

#### Callers

`ThemeBinder` creates the values from a theme file, and `Theme` holds them (the templates by name, the typography, the
heading numbering, the fonts, and the defaults). `Paginator` chooses a template for each part and page, takes the frame
of a page from `Margins.Frame`, uses the sides and roles, and reads the typography; `PageLayerPainter` lowers the header
and footer to layers with `RowFor` and paints the layers; `PageLayout` records the side and role of each page; the
compiler gives the side of the first page; `BlockLayouter` uses the side that a block must start on; `FontLibrary` loads
the files that `FontSpec` names.
