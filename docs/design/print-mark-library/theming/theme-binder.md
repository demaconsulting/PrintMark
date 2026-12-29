### ThemeBinder

![Theming Structure](ThemingView.svg)

The ThemeBinder unit types a merged theme tree: it reads every key of the tree that a theme file can use, checks it, and
produces a complete `Theme`, reporting every problem as a diagnostic with its place. Its source files are
`Theming/ThemeBinder.cs`, `Theming/ThemeBinder.Markdown.cs`, `Theming/FaceOrigins.cs` (the places of the faces that
the styles ask for), and `Theming/ThemeKeys.cs` (the key table).

#### Purpose

Theme files are written by people, so a theme must load even when it has a mistake, and the author must be told exactly
what is wrong. The unit is the second half of building a theme: the first half (see *ThemeLayers Design*) reads and
layers YAML trees without typing any value, and this unit types the result once, so that a layer can change one key of a
deeply nested value without restating the rest. A key that is missing or wrong keeps the value of the built-in theme, so
the result is always a usable theme.

#### Data Model

The unit is a sealed class with a private constructor and one public static method, `Bind`. One instance serves one
call and holds the list that receives the diagnostics, the typed binder of the YAML reader unit, the palette (names to
colors), the custom font families (names to `FontSpec`, compared without regard to case), the optional `FaceOrigins`
that receives the faces that the styles ask for (see *Where a face was asked for*), and the baseline: the built-in
theme for US Letter, from which every value that the tree does not give is taken. Nothing is kept between calls, so the
class is safe to use from many threads at once.

The keys that are honored are listed per section of the theme file:

- **Top level**: `printmark-theme`, `extends`, `name`, `palette`, `fonts`, `constants`, `typography`,
  `heading-numbers`, `navigation`, `signatories`, `revisions`, `styles`, `defaults`, `page-templates`, `footnotes`, and
  `cross-references`.
- **`palette` and `fonts`**: named colors written `#RRGGBB`; a font family with the font files `regular`, `bold`,
  `italic`, and `bold-italic` and a file for every other weight (`thin`, `extra-light`, `light`, `medium`, `semi-bold`,
  `extra-bold`, and `black`, each also with `-italic`), 18 keys in all (the keys come from `FontWeight.FaceSlots`; the
  four basic files are the members of `FontSpec` and the others are its `Others` list with the weight and slant of
  each).
- **`constants`**: a map of names to fixed texts that field templates read as `{theme.name}`. A scalar is the text of
  the constant as written (numbers and words stay text; the word `none` is a deliberately empty constant); a nested map
  or a list is flattened to dotted names, the way metadata paths are written (`template: {pn: X}` is `template.pn`,
  a list item is its index). The word `none` for the whole map means no constants. Every name, at each level, must start
  with a letter or digit and hold only letters, digits, `-`, and `_`.
- **`typography` and `heading-numbers`**: `kerning`, `justify`, `widows`, and `orphans`, and the three numbers of
  superscripts and subscripts, `script-scale` (0.3 to 1), `superscript-rise`, and `subscript-drop` (0 to 1 each, as a
  multiple of the size of the text around), `break-tokens` (a switch, default off, for the breaking of long unbroken
  words of ordinary text; the `table` and `inline-code` styles have their own `break-tokens`, default on), and
  `fallback-fonts` (`ReadFallbackFonts`: a list of names, one name, or `none` or an empty list for no fallback fonts;
  the fonts that draw the characters no bundled font has, see below); `enabled`, `format`, `depth`, and `gap`, and the
  map `appendix` (`prefix` and `style`, see below).
- **`navigation`**: `bookmarks` (`enabled`, `depth`, `open-depth`) and `toc` (`depth`, `leader` as one character or a
  map of `glyph` and `spacing`, `indent`, `page-gap`, `title`, `page-numbers`, `number-gap`, `connector` with `style`,
  `glyph`, `width`, `length`, `color`, and `levels`).
- **`signatories` and `revisions`**: groups, columns, row height, line (`color`, `width`, `inset`, `bottom-gap`, and for
  the stacked layout `style`, `length`, and `drop`), anchors, and signature fields, and `layout`, `rows`, `empty-rows`,
  `row-style`, `signer-gap`, `row-gap`, and `empty-text` (`align`, `inset`, `columns`); title, key, columns, and order.
  `layout` is `table` or `stacked`; `rows` and `empty-rows` are lists of one to eight non-empty texts (a line token with
  a wrong length, and a span class that `styles.spans` does not define, are errors at the line of the row; the classes
  are checked once the styles are read); `signer-gap`, `row-gap`, `line.length`, `line.drop`, and the insets are
  absolute lengths in a range (a percentage or `em` is an error), and an `empty-text.columns` list has two names. A
  `signatories` layer reads `layout`, `rows`, and `empty-rows` of its own, with the classes of its template.
- **`styles`**: `body`, `h1` to `h6`, `code` (with `tokens`), `inline-code`, `spans`, `quote`, `list`, `rule`, `link`,
  `table`, `caption`, `figure`, `admonitions`, `toc-title`, `toc-1` to `toc-6`, the title styles of the generated parts
  (`revisions-title`, `signatories-title`, `list-title`, `list-of-figures-title`, `list-of-tables-title`), and any other
  name as a custom style. `ReadStyles` collects the table of contents styles and the title styles and reads them once
  the body and the headings are final: first the table of contents styles, then the title styles in the order of
  `ThemeKeys.TitleStyleNames` (`list-title`, the two per-list titles, `revisions-title`, `signatories-title`), each as a
  block style (`ThemeKeys.Block`) that starts key by key from the style it falls back to (`Theme.DefaultTitleStyle`)
  unless an earlier layer already set it, so a per-list title starts from the effective `list-title` whatever the order
  of the keys in the file. A page template reads them the same way for its scoped theme.
- **`defaults`**: `parts` (`content`, `cover`, `back-cover`, `toc`) and `blank-template`.
- **`page-templates`**: templates with `inherits`, size, margins, distances, content, header and footer, background, and
  layers. A header or footer has `style`, `rule`, `valign`, `inset`, the rows `all`, `odd`, `even`, and `first`, and the
  cells `left`, `center`, and `right`; a row has the three cells and `valign`; a cell has `text`, `style`, `box`,
  `rule`, `valign`, and `align`, where `valign` is `top`, `middle`, or `bottom`, `align` is `left`, `center`, or
  `right`, and the `rule` of a header, footer, or cell has `style`, `color`, `thickness`, `gap`, and `offset` (the rule
  of a header or footer also has `content-gap`).

Text style keys are `font`, `size`, `color`, `line-height`, `weight`, `bold`, and `italic`. `weight` is read by
`FontWeight.TryParse` (a keyword, or a whole number from 100 to 900 (a Core decimal integer, signed or not) that is not
quoted; anything else is a `PM0012` error that names the style and the allowed values, and the other key or the
inherited weight stays), `bold` is 700 or 400, and when a style states both, `weight` wins and a disagreement
(`bold: true` with a weight below 600, `bold: false` with 600 or more) is a `PM0012` warning at the weight. Block styles
add `space-before`, `space-after`, `align`, `keep-with-next`, `start` (`any`, `next`, `recto`, or `verso`),
`text-transform` (`none`, `uppercase`, or `lowercase`), `letter-spacing`, `font-variant` (`normal` or `small-caps`),
`small-caps-size`, and `keep-space-at-top` (a boolean; not on `caption`); the styles `toc-1` to `toc-6` also take
`indent`, and the `table` style takes `text-transform`, `letter-spacing`, `font-variant`, and `small-caps-size` too. A
character style (`styles.spans.<class>`) takes `font`, `size`, `weight`, `bold`, `italic`, `color`, `background`,
`text-transform`, `letter-spacing`, `font-variant`, and `small-caps-size`. The page template keys are bound into the
values that *PageTemplate Design* describes.

**The key table** (`Theming/ThemeKeys.cs`) is the one list of the keys that a theme file accepts. It is a static class
of sets, one for each place of the file at which the binder checks keys (the root, a font family, `typography`, a style
of each kind, a page template, a header or footer and its rows, cells, boxes, and rules, a layer of each kind, and the
maps inside a layer; fifty-nine in all). A set is a record of the path of its place, its keys, the layer kind that a
place inside a layer needs, the keys that are accepted but only reported as a later feature (`content.columns`), and
whether any other key is accepted too (only the set of style names, where a name that is not a fixed style is a custom
style). A path joins its segments with `.`; `*` is a name that the author chooses, `name[]` is a list of maps,
`(a|b)` lists alternatives (which may be sub-paths, as in `(styles|page-templates.*.styles)`), `{custom}` is a style
name that is not a fixed one, and a `?` after a segment makes it optional. The table also holds the names of the fixed
styles as constants, which the switch of `ReadStyles` uses, so that the names and the sets cannot drift apart.
`ThemeBinder` holds no list of keys of its own: every check goes through the private `CheckKeys`, which takes the set
from the table. A key that starts with `x-` is free everywhere and is in no set. The sets are immutable (an
`ImmutableArray` of keys in each record and in the list `All`, and in the lists of style names and layer kinds), so no
code can change the accepted vocabulary after the table is built. The set `CaptionBlock` is the one set that is not a
place of its own: it is the keys that `ReadBlock` accepts for a caption (wider than those of the caption check, which
reports `start`, `keep-with-next`, and `keep-space-at-top` first, so each of the three is reported once), kept apart
from the listed sets so that the diagnostics of a caption are those of the lists that came before the table. It is not
in `All`, so the tests name it as a probed helper and check it by itself.

The diagnostics that the unit reports:

| Code | Severity | When |
| --- | --- | --- |
| `PM0012` (`ProjectFileProblem`) | Error | A wrong value: out of range, not a choice, wrong shape, bad name |
| `PM0013` (`UnknownKey`) | Warning | A key that is not known, in the file that holds it, with its line and a hint |
| `PM0017` (`LaterFeature`) | Warning | A key that a later release honors (only `content.columns`) |
| `PM0018` (`FontProblem`) | Error | A font family that is neither bundled nor defined under `fonts` (spans too) |
| `PM0020` (`ThemeCycle`) | Error | Page templates that inherit each other |
| `PM0023` (`UnknownTemplate`) | Error | A template that inherits a template that is not defined |

#### Key Methods

##### ThemeBinder.Bind(tree, diagnostics)

Types the merged tree and returns the theme. In order: the top-level keys are checked (a key that is not known, other
than one that starts with the free-form prefix `x-`, is a warning with a suggestion); the palette and fonts are read
first, because later values refer to them; then the constants (`ReadConstants`, which flattens the `constants` map into
the dotted names of `Theme.Constants` and reports each bad name, or a `constants` that is not a map, as `PM0012` at its
node and leaves that entry out); then typography (`ReadTypography`, whose `fallback-fonts` key is read by
`ReadFallbackFonts`, see below), heading numbers, navigation, signatories, and revisions are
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
for the last time. Because a template that inherits a template binds the problems of its parent again, the binder
reports a problem once for each node of the tree (`YamlBinder.OncePerNode`): the same message at the same node is not
reported again, so a template that inherits the header of its parent does not repeat the problem of the parent, while
two problems at two nodes of one line (two texts that name the same undefined class) are both reported. A value-based
removal of duplicates would merge those two and is not used.

The table of contents keys are read with the navigation section and the styles. `ReadNavigation` reads `page-numbers`
(true or false), `indent` (the step between levels, a number from 0 to 200), and the `connector` (`ReadTocConnector`:
the word `none`, or a map whose `glyph` must be exactly one printable character (`IsOnePrintableCharacter`, see below),
whose `color` is read like every color, and whose `levels` (`ReadConnectorLevels`) is `all`, one level, or a non-empty
list of levels from 1 to 6, kept in ascending order without repeats). Every member of the connector is checked before
the result is chosen, so a connector with several wrong members reports each of them; a wrong glyph, color, or level, or
an empty list of levels, reports `PM0012` at the node and leaves the connector that was in effect before the connector
was read, which is the connector of the built-in look (none): the layers of a theme are merged key by key by
`ThemeLayers` before the binder reads one tree, so a valid connector of a lower layer is not kept when a higher layer
writes a wrong member of the same connector. The `TocConnector` snapshots its levels into a read-only collection.
`indent` of a level is read by `ReadBlock` only for `toc-1` to `toc-6` (the other styles do not list the key, so it is
an unknown key), as a number from 0 to 400 (a larger range than the step, because it is an offset from the left edge and
not a step) stored as the nullable `BlockStyle.Indent`. `text-transform` is read by `ReadTransform` in `ReadBlock`
(body, headings, contents, furniture, custom styles, and the caption through it) and in `ReadTable`, as `none`,
`uppercase`, or `lowercase`, with the transform of the baseline style kept when the key is not written or is wrong
(`PM0012` at the node); the baseline of the table and caption styles is the body style (so they follow its transform),
of the contents levels the body, of the contents title `h1`, and of a custom style the furniture look; the key lists of
the code, quote, list, rule, and link styles do not include it. `letter-spacing` is read in the same places by
`ReadLetterSpacing`, after the size of the style is read: a number is points, a length in `pt`, `mm`, `cm`, or `in` is
converted to points, and an `em` is multiplied by the font size of the style that states it (so the order of the keys
does not matter); a percentage, text, a list, and a value outside -5 to 50 points are `PM0012` at the node and the
spacing of the baseline stays (the table and caption styles and the contents levels follow the body, so a body spacing
reaches them as points). The key is not in the lists of the code, quote, list, rule, link, and inline code styles (an
unknown key), and `PM0017` is now reported for `content.columns` only.

`ReadHeadingNumbers` and `ReadNavigation` read `heading-numbers.gap` and `navigation.toc.number-gap` with
`ReadLevelGaps`: one absolute length or a list of one to six (refusing `%` and `em` like `AbsolutePoints`), each from 0
to 200 points, stored as a `LevelGaps` that keeps its own copy and compares by content. A percentage, an `em`, a length
out of range, text, an empty list, a list of more than six, and every wrong member are `PM0012` at the node, and the
gap that was in effect (none) stays.

`ReadHeadingNumbers` also reads the list `heading-numbers.suffix` with `ReadLevelSuffixes`: a list of at most six
scalars (an empty entry must be quoted in YAML), stored as a `LevelSuffixes` that keeps its own copy and compares by
content. A value that is not a list (a text or a map), an entry that is not text (a map or a nested list), and a list of
more than six are `PM0012` at the node, naming `'suffix' of 'heading-numbers'`, and the key is ignored as a whole, so
the suffix that was in effect (none) stays. A later layer that names the key replaces the whole list. The key belongs to
the theme only: the `heading-numbers` of a project file has `enabled` and `depth`, and the heading numbers are not a
key of a page template.

`ReadHeadingNumbers` also reads the map `heading-numbers.appendix` with `ReadAppendixNumbering` (in
`ThemeBinder.Markdown.cs`, the keys of `ThemeKeys.HeadingNumbersAppendix`): `prefix` is any text, an empty one included,
and `style` is `upper-alpha`, `lower-alpha`, or `decimal`; a style that is none of them is a `PM0012` error at the
value, and a value that is not a map is reported by the map reader. A key that is not written keeps the baseline, and an
unknown key is `PM0013` like anywhere else.

The fidelity keys are read by the same helpers and leave the baseline in effect when they are not written or are wrong.
`ReadTocConnector` first reads the `style` (`ReadConnectorStyle`: `glyph`, the default when the key is missing, or
`line`; any other word is `PM0012` "'style' of a connector must be glyph or line." at the value, and a value that is not
text is reported by the text reader). For the glyph style the glyph is read as before (a missing glyph is reported,
except after a wrong style, which was reported already) and a `width` or a `length` is `PM0012` "only for a connector
with style: line" at its value. For the line style a `glyph` is `PM0012` ("A drawn connector (style: line) has no
'glyph'...") and the connector keeps an empty glyph; `width` is read with `AbsolutePoints` from 0.1 to 5 points (0.5
when not written) and `length` from 1 to 100 points (null when not written), so `%` and `em` are refused with the same
message as every absolute length. Every member is validated before the connector is chosen, so a connector with several
wrong members reports each of them and leaves the connector in effect (none in the built-in look); a connector that is
complete is `new TocConnector(glyph, color, levels, style, width, length)`. `ReadTocLeader` reads `leader`: a scalar is
one printable character (`ReadLeaderGlyph`; the plain space, which means no leader, is accepted as it always was) and
changes the glyph only (the layers of a theme are merged before the binder reads, and a scalar replaces a map of a lower
layer, so the spacing is the default again); a map is checked against the keys `glyph` and `spacing` (`PM0013` for any
other), a missing `glyph` is the dot, and `spacing` is read with `AbsolutePoints` from 0 to 50 points (null, the
character and one space, when not written); a wrong glyph keeps the glyph in effect and a wrong spacing keeps the
spacing in effect, each `PM0012` at its node. *One printable character.* `IsOnePrintableCharacter` is the one rule of
the leader glyph and the connector glyph: the text is exactly one Unicode scalar value (`Rune.TryGetRuneAt` at the start
and the length of the scalar equal to the length of the text, so a surrogate pair is one character, a lone surrogate and
an empty text are none), and that scalar is not a control character (`Rune.IsControl`), not white space of any kind
(`Rune.IsWhiteSpace`, which includes the no-break and the ideographic space and the line and paragraph separators), and
not of the Unicode category format (zero-width characters and the soft hyphen), private use, unassigned, or surrogate.
The only white space that a leader accepts is the single plain space (no leader). `signatories.row-gap` is read in
`ReadSignatories` like `signer-gap` (an absolute length from 0 to 200 points, the default 0 when it is wrong).
`ReadFontVariant` reads `font-variant` (`normal` is false and `small-caps` true; another word is `PM0012`
"'font-variant' must be normal or small-caps." and the inherited value stays) and `ReadSmallCapsSize` reads
`small-caps-size` as a percentage from 50% to 100% or `em` from 0.5 to 1, stored as a multiple of the text size (an
absolute length, text, and a value outside the range are `PM0012` at the node and the inherited value stays). Both are
called next to `ReadTransform` in `ReadBlock` and in `ReadTable` (so the table and the caption, whose baseline is the
body, follow it) and, through the span keys, in `ReadSpan` (the `font-variant` of a character style is unset, true, or
false, and the size is unset or a multiple); the key lists of the code, quote, list, rule, link, and inline code styles
do not include them, so they are `PM0013`. `keep-space-at-top` is read in `ReadBlock` with `AsBool` when the style is
not the caption (`ReadCaption` also removes the key from its list, so it is reported as unknown and not applied), and
the baseline value stays when it is wrong. Every style of a page template is read by `ReadStyles` over the theme, so
these keys need no code of their own in a template.

`ReadStyles` binds `inline-code` as a style of its own: the map is kept and read after the loop over the styles, by
`ReadInlineCode`, so that its `font` wins over the family that `code` gives to inline code whatever the order of the
keys. `size` (points, from 1 to 400) and `scale` (from 0.3 to 3) exclude each other: both together are `PM0012` at the
`scale` and both are ignored; a `scale` alone clears an absolute size that an earlier layer wrote. `color` is read like
every color, and `background` may be `none`, which removes the panel. `ReadList` reads `line-height` (0.5 to 5), unset
when it is not written, and the task boxes `task-unchecked` and `task-checked` (text, drawn with the fallback fonts) and
`task-color` (a color, unset for the text color).

The binder is a partial class: `ThemeBinder.Markdown.cs` holds the readers of the styles of the Markdown constructs. The
`definitions` style is read in `ReadStyles` after the body and the other styles are final (like tables and captions,
because the terms follow the body text): `ReadDefinitions` reads `indent`, `term-gap`, `item-spacing` (0 to 200),
`space-before`, and `space-after` (0 to 1000), and `term`, a map of text keys (`font`, `size`, `color`, `line-height`,
`bold`, `italic`, `letter-spacing`, `text-transform`, `font-variant`, `small-caps-size`) that starts from the terms the
theme has so far (its own `term`, else the body text in bold) and changes only the keys it states. A `term` that is not
a map, or a wrong value, is `PM0012` and the default stays; an unknown key is `PM0013`. A style that states no `term`
leaves the term unset, so the terms follow the body style of the theme and of every page template that restyles it.

The `footnotes` section is read by `ReadFootnotes` (also in `ThemeBinder.Markdown.cs`) once the styles are final,
because the text of the notes follows the body text: `numbering` is `document` or `part` (anything else is `PM0012`);
`reference` reads `scale` (0.3 to 1.5), `rise` (-0.5 to 1), `color`, `bold`, and `link`; `text` is a map of the text
keys of a style plus `indent` (0 to 200) that starts from the text the theme has so far (its own, else the body text at
85 percent) and changes only the keys it states; `label` reads `format` (must contain `{n}`), `scale`, `rise`, and `gap`
(0 to 100); `rule` reads `color`, `width` (0 to 20), `length` (a length that is not negative, a percentage at most
100%), `space-before`, and `space-after` (0 to 200); and the section reads `gap` (0 to 200) and `max-height` (0.1 to
0.9). A key that the section leaves out keeps the value the theme has so far, a wrong value is `PM0012` at its node and
leaves that value as it was, and an unknown key is `PM0013`. A page template cannot restyle the footnotes (its `styles`
do not accept the section), and a template with its own body style gets notes that follow that body; `numbering: part`
is read from the root. `ReadSlotRule` takes a flag that allows `content-gap` (0 to 200 points, absolute): only the rule
of a header or footer passes it, so the rule of a cell and the rule layer report the key as unknown. A gap that is not
written, or that is wrong, is bound as unset (null), so that the layout default of 3 points applies, and a gap of zero
is bound as zero. Because the layers of a theme and a template with the template it inherits are merged key by key
before the binder reads one tree, a wrong value of a higher layer replaces the gap of the lower layer in that tree: the
wrong value is reported at the file and line of the layer that wrote it, and the gap is unset (the default), not the gap
of the lower layer.

The `cross-references` section is read by `ReadCrossReferences` (in `ThemeBinder.Markdown.cs`), which starts from the
style the theme has so far: `prefixes` holds one map for each kind (`fig`, `tbl`, `sec`, `eq`, `lst`, `app`) with the
words `singular` and `plural` (a map that gives only the singular uses it for both); `link`, `ranges`, and `underline`
are booleans; `delimiter`, `range-delimiter` are texts; `page` is the template of the page form and must contain
`{reference}` (`{page}` stands for the page); and `color` is a color. A key that is left out keeps its value, a wrong
value is `PM0012` at its node and leaves the value as it was, and an unknown key is `PM0013`.

`ReadStyles` binds `spans` as a style of its own (`ReadSpans`): one map for each class, applied over the classes that
the theme has so far (so a page template changes a class value by value, and `none` removes it); a class name that is
not a letter followed by letters, digits, underscores, and hyphens is `PM0012` at its value and left out, and so is a
class that is not a map. `ReadSpan` reads the keys `font` (through `CheckFamily`, so an unknown family is `PM0018`, not
`PM0012`, like every other font family), `size`, `bold`, `italic`, `color`, `background`, `text-transform` (through
`ReadTransform`; a wrong value leaves the transform of the class unset), and `letter-spacing`, and reports an unknown
key as `PM0013`. `background` is read in three states over the baseline of the class (the class it replaces, or the
lower layer): `none` sets `SpanStyle.ClearBackground` and no color, a color sets the color and ends a clear, and a
background that is not written keeps both of the baseline, so that a later layer can end a clear with a color and a
class that says nothing keeps it.
`ReadSpanLength` reads a `size` as points from 1 to 400, an absolute length converted to points, or `em` or a percentage
(a multiple from 0.1 to 10), and a `letter-spacing` as an absolute length from -5 to 50 points or an `em` (a multiple of
the size of the span, from -0.5 to 5; a percentage is refused), keeping the value as a `SizeSpec` because the reference
is not known when the theme is read; any other value is `PM0012` at the node and the value stays unset. The range
applies to the value as written; the layout holds the spacing that an `em` resolves to to -5 to 50 points when the text
is set (`BlockLayouter.ApplySpan`). The classes that
a text names are checked by `CheckSpanClasses`: the text of every header and footer cell (`ReadCell`, against the theme
that `ReadSlotSet` was given, which is the theme without the styles of the template), every entry of a text layer and
the title of a signatories layer (against the theme of the template, which includes its own classes), and the title,
group headings, empty texts, and row templates of the theme-level signatories (collected while the signatories are
read and checked once the styles are known, because they are read first) are split with `FieldTemplate.SplitSpans`, and
each class that the theme does not define is `PM0012` at the node of the text, once for each text (a text that names the
class twice is one error; the check does not look at text without a span).

The signatories keys are read by `ReadSignatories` over `SignatoryStyle.Default`: the baseline of every key that is not
written, or whose value is wrong, is the default, because the layers are merged before the binder reads. `layout` is
`table` or `stacked` (`ReadSignatoryLayout`). `rows` (`ReadSignatoryRows`) is a list of one to eight texts; each is
checked for a line token (`SignatoryLineToken.TryParse`: `signature-line` or `date-line`, with `:44ch`, 1 to 200
characters, or an absolute length of 1 to 2000 points; a percentage, an `em`, zero, a fraction of characters, or text is
a problem that is reported at the node of the row), and the list is discarded when any row is wrong (the built-in four
rows apply). An undefined span class in a row is reported by the class check and does not discard the list. `empty-rows`
is read by the same reader (`ReadSignatoryRows`, with the name `'signatories.empty-rows'` or `'empty-rows'`, so the same
count, text, line token, and span checks apply) into `SignatoryStyle.EmptyRows` and `SignatoriesLayer.EmptyRows`, which
are null when the key is not written (or its list is wrong, which is `PM0012`), so that the layout keeps the empty text
of a group as one paragraph; `{empty}` and the other fields of an empty row are not checked by the binder (the layout
reports them). The key is in `ThemeKeys.Signatories` and in the keys of a signatories layer. `row-style` is read as text
and is not looked up in the binder (the layout resolves `body`, `h1` to `h6`, and the styles of the theme, and warns
`PM0032` for a name it cannot resolve). `signer-gap` (0 to 200 points), `line.length` (1 to 2000 points), `line.drop` (0
to 20 points), and the insets of `empty-text` (0 to 400 points) go through `AbsolutePoints`, which refuses `%` and `em`
(`PM0012`), and each wrong value leaves the default of its key. `line.style` is `rule` or `underscore`
(`ReadSignatoryLineStyle`). `empty-text` (`ReadEmptyText`) reads `align` (`left`, `center`, or `right`), `inset` (one
length for both sides, or a map whose `left` and `right` default to zero when one is not written), and `columns`
(exactly two non-empty field names). A `signatories` layer reads `layout` and `rows` with the same readers
(`ReadSignatoriesLayer`) and checks the classes of its rows against the theme of its template at once. It also reads
`continuation-template` (a name) and `continuation-title` (plain text, whose classes are checked like those of `title`),
unset when it does not write them. It reads `continuation-border` (`none`, or a map of `color` and `width` that is
checked with the keys of `border` and has the same defaults and range; `ContinuationBorder` is null when the key is not
written, so that the layer's `border` is used, and has no color for `none`) and `continuation-title-position` (`inside`,
the default, or `above`; any other text is `PM0012` at its line and leaves the title inside). A value of another shape
is `PM0012`, a key that the map does not know is `PM0013`. The `signatories` section reads `continued-marker`
(`ReadContinuedMarker`: text, where the empty text and the keyword `none` turn the marker off; the default is
`(continued)`) and `continuation-template` (a name; the default is none, which means the content template). A value that
is not text is `PM0012`, and each leaves the default. A key under `line` or `empty-text` that is not known is `PM0013`.
The `signatories` section also reads `group-headings` (a boolean through `AsBool`, true when it is not written), and
each group reads `show-heading` the same way but keeps no choice (null) when it is not written, so that the group
follows the theme; a value that is not a boolean is `PM0012` and leaves the default.

The box of a layer (`ReadBox`) also reads `min-height` and `max-height` (not negative, as the sizes are; a least height
above the greatest, compared when both are in the same unit or both absolute, is `PM0012`), `height: auto` (no height;
with both a `top` and a `bottom` it is `EdgeBox.FitHeight`), and a `top` or `bottom` that is a map instead of a length
(`ReadEdge`): `top: {below: id, gap}` and `bottom: {above: id, gap}`, where `gap` is a length that is not negative and
defaults to 0. The other direction (`above` under `top`), a map without its target, a gap that is wrong, an edge map in
a box with an anchor, and three of top, bottom, and height (counting an edge map as one) are `PM0012`; a key of the map
that is not known is `PM0013` like any other. The nodes of the edges are kept by box (compared by reference), so that
`CheckLayerEdges`, which `ReadLayers` calls on the effective layers of a template (after inheritance has merged them by
`id`), can report at the line of the edge: an id that no layer has (the message lists the ids and says that the layer
may be disabled, because a disabled layer is not read), an id that several layers have, a layer placed against itself,
and a cycle (a depth-first walk in the order of the layers, so the message, `a -> b -> a`, is the same every time), each
as `PM0012`.

The table options are read by `ReadTable`, which keeps the value of the baseline style for every key that is not written
or is wrong. `header-align` and `align` are read by `ReadAlign` (`left`, `center`, or `right`; any other word is
`PM0012` that names the key, and the key keeps the state of the baseline, unset by default); the same method reads the
`align` of a column of `revisions` and `signatories` (`ReadColumns`), which is now unset when the theme gives none or a
wrong word instead of left, so that the `align` of the table style can apply to it. The style `table` of a page template
is read by the same method. `borders` accepts `horizontal` (the default), `grid`, `box`, `vertical`, and `none` (the
message names all five). `outer-border-color` is read like every color and is stored as an optional color; the style
answers with the color of the lines (`OuterColor`) until one is stated. `valign` is read by the same helper as the cell
alignment of a header or footer (`top`, `middle`, or `bottom`), and `stripe-start` is `even` or `odd`. `ReadPadding`
reads one, two, or four finite numbers from 0 to 100 points (a NaN or an infinity is refused like any other number out
of the range), as a list or as text ("3 5"), and returns the four sides; when they are the same on top and bottom and on
the left and right (the one and two number forms, or four numbers that say the same) the binder stores them as the
vertical and horizontal padding the style always had and clears any padding of four sides, so that a restated default
equals the style that does not state it, and only different sides are kept as `CellPadding`. `width` is `full` (the full
width), `auto`, or a percentage greater than 0 and at most 100 read with the length parser (`100%` is the same as
`full`; another percentage is stored as a share of the width of the content and the table is full width at that share);
a unit other than a percentage, 0%, and a share above 100% are `PM0012` errors at the node.

##### Where a face was asked for: FaceOrigins and FaceOriginIndex

`Bind(tree, diagnostics, origins)` takes an optional `FaceOrigins` (the default is none, and the theme that is bound is
the same either way). When it is given, `ReadText` (every text style: body, headings, custom styles, table, code, the
definition terms, the footnote text, the table of contents levels, the page furniture) and `ReadSpan` (a span class)
call `RecordFaceAsk` with the family, weight, and slant that the style ends up with (for a span class the family,
weight, and slant it leaves to the surrounding text are `null`). A style that states none of the keys `weight`, `bold`,
`italic`, and `font` asks for nothing of its own and is not recorded; for the others the place is the first of those
keys that the style has, in that order: the `Source` of the node (the theme file that holds the key after the layers
were merged, which is the file that the winning value was written in), the line of the key, the style (`style
'heading-1'`, or `span class 'note'`), and the key. The styles of the built-in theme are bound by the same code and
noted under the source name `built-in theme`. A style that the binder reads again (a template that inherits another)
is noted once. The notes are in the order in which the binder read the styles (the table, caption, definitions, and
table of contents styles are read after the others).

`FaceOriginIndex` (built by the font library when it makes the report, see the design of the FontLibrary) finds the
note for a face by the family that the library resolves, the weight, and the slant: an exact note first, then a span
class that leaves the family, weight, or slant open, then a note for the strong or emphasized text of a style (the
`FontWeight.Strong` weight, the flipped slant, or both), which it marks as derived. The first note in reading order
wins in each step, so the answer depends only on the key and the notes. `FaceOrigin.Describe` writes a place as
"theme 'x.theme.yaml', style 'heading-1', key 'weight'" ("the built-in theme" for the built-in source, and ", for its
strong or emphasized text" for derived text).

##### ThemeBinder.ReadFallbackFonts(node)

Reads `typography.fallback-fonts`: the theme fonts that draw the characters that none of the bundled fonts has. The
value is a list of names, a single name (a list of one), or the word `none` (or an empty list) for no fallback fonts,
which also clears a list that a lower layer set, because layers replace a list as a whole (they do not extend it; see
*ThemeLayers Design*). The families of the `fonts` section are read before the typography, so each name is looked up
among them ignoring case and is stored as the family is written in the theme. A name that no font of the theme defines
is an error at its node that names the key and the name
(`'fallback-fonts' of 'typography' names the font 'X', which the theme does not define under 'fonts'`) and is left out,
while the other names stay; a repeated name keeps its first place; a value that is not a name, an item that is not text,
or an empty name is an error and the inherited list stays. Because the name must be a font of the theme, the font is
read through the resolver of the theme (the same path as every font file of the theme), and the key does not belong
under `fonts`, where every key is a family name whose value is a map of face files (a `fallback` entry there would
collide with a family of that name).

##### ThemeBinder.CheckKeys(map, keys, place)

Reports every key of a map that is not in a set of the key table (and does not start with `x-`) as `PM0013`, naming the
key and the place, with a suggestion of the closest key of the set. It forwards the keys of the set to the typed binder
of the YAML reader, so the message, the source, and the line are those of every other unknown key. Every key check of
the unit calls it with a set of `ThemeKeys`; a check with a list of keys written at the call would bypass the table, and
the tests of the table (see *ThemeBinder Verification*) would not see that place.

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
