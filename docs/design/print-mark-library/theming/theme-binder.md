### ThemeBinder

![Theming Structure](ThemingView.svg)

The ThemeBinder unit types a merged theme tree: it reads every key of the tree that a theme file can use, checks it, and
produces a complete `Theme`, reporting every problem as a diagnostic with its place. Its source file is
`Theming/ThemeBinder.cs`.

#### Purpose

Theme files are written by people, so a theme must load even when it has a mistake, and the author must be told exactly
what is wrong. The unit is the second half of building a theme: the first half (see *ThemeLayers Design*) reads and
layers YAML trees without typing any value, and this unit types the result once, so that a layer can change one key of a
deeply nested value without restating the rest. A key that is missing or wrong keeps the value of the built-in theme, so
the result is always a usable theme.

#### Data Model

The unit is a sealed class with a private constructor and one public static method, `Bind`. One instance serves one
call and holds the list that receives the diagnostics, the typed binder of the YAML reader unit, the palette (names to
colors), the custom font families (names to `FontSpec`, compared without regard to case), and the baseline: the built-in
theme for US Letter, from which every value that the tree does not give is taken. Nothing is kept between calls, so the
class is safe to use from many threads at once.

The keys that are honored are listed per section of the theme file:

- **Top level**: `printmark-theme`, `extends`, `name`, `palette`, `fonts`, `constants`, `typography`,
  `heading-numbers`, `navigation`, `signatories`, `revisions`, `styles`, `defaults`, and `page-templates`.
- **`palette` and `fonts`**: named colors written `#RRGGBB`; a font family with the font files `regular`, `bold`,
  `italic`, and `bold-italic`.
- **`constants`**: a map of names to fixed texts that field templates read as `{theme.name}`. A scalar is the text of
  the constant as written (numbers and words stay text; the word `none` is a deliberately empty constant); a nested map
  or a list is flattened to dotted names, the way metadata paths are written (`template: {pn: X}` is `template.pn`,
  a list item is its index). The word `none` for the whole map means no constants. Every name, at each level, must start
  with a letter or digit and hold only letters, digits, `-`, and `_`.
- **`typography` and `heading-numbers`**: `kerning`, `justify`, `widows`, and `orphans`; `enabled`, `format`, and
  `depth`.
- **`navigation`**: `bookmarks` (`enabled`, `depth`, `open-depth`) and `toc` (`depth`, `leader`, `indent`, `page-gap`,
  `title`, `page-numbers`, `connector` with `glyph`, `color`, and `levels`).
- **`signatories` and `revisions`**: groups, columns, row height, line, anchors, and signature fields; title, key,
  columns, and order.
- **`styles`**: `body`, `h1` to `h6`, `code` (with `tokens`), `quote`, `list`, `rule`, `link`, `table`, `caption`,
  `figure`, `admonitions`, `toc-title`, `toc-1` to `toc-6`, and any other name as a custom style.
- **`defaults`**: `parts` (`content`, `cover`, `back-cover`, `toc`) and `blank-template`.
- **`page-templates`**: templates with `inherits`, size, margins, distances, content, header and footer, background, and
  layers. A header or footer has `style`, `rule`, `valign`, `inset`, the rows `all`, `odd`, `even`, and `first`, and the
  cells `left`, `center`, and `right`; a row has the three cells and `valign`; a cell has `text`, `style`, `box`,
  `rule`, `valign`, and `align`, where `valign` is `top`, `middle`, or `bottom`, `align` is `left`, `center`, or
  `right`, and the `rule` of a header, footer, or cell has `style`, `color`, `thickness`, `gap`, and `offset`.

Text style keys are `font`, `size`, `color`, `line-height`, `bold`, and `italic`; block styles add `space-before`,
`space-after`, `align`, `keep-with-next`, `start` (`any`, `next`, `recto`, or `verso`), and `text-transform` (`none`,
`uppercase`, or `lowercase`); the styles `toc-1` to `toc-6` also take `indent`, and the `table` style takes
`text-transform` too. The page template keys are bound into the values that *PageTemplate Design* describes.

The diagnostics that the unit reports:

| Code | Severity | When |
| --- | --- | --- |
| `PM0012` (`ProjectFileProblem`) | Error | A wrong value: out of range, not a choice, wrong shape, bad name |
| `PM0013` (`UnknownKey`) | Warning | A key that is not known, in the file that holds it, with its line and a hint |
| `PM0017` (`LaterFeature`) | Warning | A key that a later release honors (such as `letter-spacing`) |
| `PM0018` (`FontProblem`) | Error | A font family that is neither bundled nor defined under `fonts` |
| `PM0020` (`ThemeCycle`) | Error | Page templates that inherit each other |
| `PM0023` (`UnknownTemplate`) | Error | A template that inherits a template that is not defined |

#### Key Methods

##### ThemeBinder.Bind(tree, diagnostics)

Types the merged tree and returns the theme. In order: the top-level keys are checked (a key that is not known, other
than one that starts with the free-form prefix `x-`, is a warning with a suggestion); the palette and fonts are read
first, because later values refer to them; then the constants (`ReadConstants`, which flattens the `constants` map into
the dotted names of `Theme.Constants` and reports each bad name, or a `constants` that is not a map, as `PM0012` at its
node and leaves that entry out); then typography, heading numbers, navigation, signatories, and revisions are
read; then the `styles`, which apply to the baseline one style at a time. The table and caption styles and the styles
of the table of contents are read last of the styles, because they follow the body text and the headings, which must be
final by then. When the typography switches justification on, the body text is justified. The `defaults` and the page
templates follow; the `default` template, when there is one, also gives the page (size and margins) and the distances
of the running header and footer.

Values are read with a few helpers that all behave the same way: a number must be in the range of its key, a length must
parse and be in range, a color is `#RRGGBB` or the name of a palette color written `$name`, and a font family must be
bundled (any case) or defined. A value that cannot be used is reported at its node (source and line) and the baseline
value stays. A margin is a length that must also not be negative (a negative margin would grow the content frame beyond
the page edge): it is reported, and the margin keeps the value the template had. Page template inheritance merges the
tree of the parent with the tree of the template (using the merge of the layering unit), and a template without
`inherits` inherits `default`; an `inherits` value that is not text is reported and the template keeps that baseline
(the `default` template) instead of losing every inherited value. `content: none` is bound as a template without flowing
content. The vertical alignment of header and footer cells is merged before typing, like the cells themselves: the `all`
row starts from the cells and the `valign` written directly on the header or footer, the `odd`, `even`, and `first` rows
are merged over it, and each row and cell may add its own `valign`; the bound `SlotCell.Valign` (cell) and
`SlotRow.Valign` (row) are null when nothing was written, so that the painter resolves cell, then row, then top. A value
other than `top`, `middle`, or `bottom` is `PM0012` and counts as `top`. Because the merge happens in the tree, a
`valign` of a parent template is inherited, and `all: none` replaces the base, which drops a `valign` written on the
header or footer itself. The geometry keys are read where the header or footer is read: `rule.offset` (header, footer,
and cell rules, but not the rule layer, whose reader passes only its own keys) with `AbsolutePoints` from 0 to 200
points, `inset` (`ReadSlotInset`: one length for both sides or a `left` and `right` map, each from -200 to 200 points, a
missing side zero), and the cell `align` (`ReadCellAlign`: `left`, `center`, or `right`, unset when absent);
`AbsolutePoints` refuses `%` and `em` because a running header has no reference for them, and every refusal is `PM0012`
at the node of the value. `header: inherit` and `footer: inherit` are resolved in `Effective`, before the template is
merged over its parent: an entry whose value is the word `inherit` is dropped from the own tree of the template when the
effective parent tree has a header or footer to give (a value that is neither `none` nor an unresolved `inherit`), so
the header or footer of the parent (not the `none` that a lower theme layer wrote for the same name) is what is bound. A
word that is left when the header or footer is read (the `default` template, a template whose parent is unknown, a
parent that says `none` for the slot, or a parent that has no such slot) is a `PM0012` error at its own node and gives
no header or footer. The `Theme` keeps its own read-only copies of the dictionaries and lists that it is given, so the
binder adds the styles of the table of contents to its dictionary of styles before it hands that dictionary to the theme
for the last time. Because a template that inherits a template binds the problems of its parent again, `Bind` removes
duplicate diagnostics that it added, keeping the first of each.

The table of contents keys are read with the navigation section and the styles. `ReadNavigation` reads `page-numbers`
(true or false), `indent` (the step between levels, a number from 0 to 200), and the `connector` (`ReadTocConnector`:
the word `none`, or a map whose `glyph` must be exactly one printable character, one code point and not white space or a
control character, whose `color` is read like every color, and whose `levels` (`ReadConnectorLevels`) is `all`, one
level, or a non-empty list of levels from 1 to 6, kept in ascending order without repeats). Every member of the
connector is checked before the result is chosen, so a connector with several wrong members reports each of them; a
wrong glyph, color, or level, or an empty list of levels, reports `PM0012` at the node and leaves the connector that was
in effect before the connector was read, which is the connector of the built-in look (none): the layers of a theme are
merged key by key by `ThemeLayers` before the binder reads one tree, so a valid connector of a lower layer is not kept
when a higher layer writes a wrong member of the same connector. The `TocConnector` snapshots its levels into a
read-only collection. `indent` of a level is read by `ReadBlock` only for `toc-1` to `toc-6` (the other styles do not
list the key, so it is an unknown key), as a number from 0 to 400 (a larger range than the step, because it is an offset
from the left edge and not a step) stored as the nullable `BlockStyle.Indent`. `text-transform` is read by
`ReadTransform` in `ReadBlock` (body, headings, contents, furniture, custom styles, and the caption through it) and in
`ReadTable`, as `none`, `uppercase`, or `lowercase`, with the transform of the baseline style kept when the key is not
written or is wrong (`PM0012` at the node); the baseline of the table and caption styles is the body style (so they
follow its transform), of the contents levels the body, of the contents title `h1`, and of a custom style the furniture
look; the key lists of the code, quote, list, rule, and link styles do not include it. `letter-spacing` is the one style
key still reported with `PM0017`.

The table options are read by `ReadTable`, which keeps the value of the baseline style for every key that is not written
or is wrong. `borders` accepts `horizontal` (the default), `grid`, `box`, `vertical`, and `none` (the message names all
five). `outer-border-color` is read like every color and is stored as an optional color; the style answers with the
color of the lines (`OuterColor`) until one is stated. `valign` is read by the same helper as the cell alignment of a
header or footer (`top`, `middle`, or `bottom`), and `stripe-start` is `even` or `odd`. `ReadPadding` reads one, two, or
four finite numbers from 0 to 100 points (a NaN or an infinity is refused like any other number out of the range), as a
list or as text ("3 5"), and returns the four sides; when they are the same on top and bottom and on the left and right
(the one and two number forms, or four numbers that say the same) the binder stores them as the vertical and horizontal
padding the style always had and clears any padding of four sides, so that a restated default equals the style that does
not state it, and only different sides are kept as `CellPadding`. `width` is `full` (the full width), `auto`, or a
percentage greater than 0 and at most 100 read with the length parser (`100%` is the same as `full`; another percentage
is stored as a share of the width of the content and the table is full width at that share); a unit other than a
percentage, 0%, and a share above 100% are `PM0012` errors at the node.

#### Error Handling

The unit never throws for a problem in the tree: it reports a diagnostic and continues, so one pass finds every problem.
A tree of the wrong shape (a text where a map is needed) is an error at that node and is ignored. The theme that is
returned is valid whatever the tree contains. Only a null argument would raise an exception, which is a programming
error.

#### Dependencies

- **YamlReader**: the node types (`YamlMap`, `YamlSequence`, `YamlScalar`) and the typed binder that checks the shape of
  a node, reports it, and warns about unknown keys with a suggestion; see *YamlReader Design*.
- **Theme**: the value types that the unit produces.
- **BuiltInTheme**: the baseline theme for the values that a tree does not give.
- **PageTemplate**: the page template, slot, rule, and layer values that the page template keys are bound into.
- **ThemeLayers**: the merge of two nodes, used to resolve the inheritance of templates and the `all` and side rows of
  headers and footers.
- **FontLibrary**: the names of the bundled families, to accept or reject a family.
- **Compiler**: `Diagnostic`, `DiagnosticCodes`, and `PageSize`; see *Compiler Design*.

#### Callers

The project loader (`ProjectLoader`) binds the layers of a project theme, and the compiler binds the theme of a
compilation after it adds the layer of the command-line options (see *ThemeLayers Design*). Tests that need a theme from
text use the same two steps.
