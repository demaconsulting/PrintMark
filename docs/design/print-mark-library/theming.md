## Theming

![Theming Structure](ThemingView.svg)

The Theming subsystem describes how a document looks: the page masters (page geometry, margins, running header and
footer, and artwork layers) and the appearance of every kind of content, as typed values that layout and rendering read.
A theme is written in YAML, layered over a complete built-in default, and bound into those typed values. Its source
folder is `Theming/`. The public `PageSize` enumeration (`PageSize.cs`) belongs to the Compiler unit, because it is an
option of the compiler; this subsystem gives it its meaning by providing the dimensions.

### Overview

The subsystem has six units:

- **Theme**: the immutable value types (`Theme`, `PageSetup`, `Insets`, the style records for text, blocks, code,
  tokens, admonitions, tables, figures, navigation, signatories, and revisions, `Length`, `Rgb`, and `TextAlignment`).
  It holds no behavior beyond reading values, deriving the content area, selecting a heading style by level, and the
  color and length helpers.
- **BuiltInTheme**: the default `Theme` for a `PageSize`, and the embedded YAML text of the default theme, which a test
  keeps equal to it.
- **ThemeLayers**: reading theme files and text into trees of keys, merging the layers (built-in theme, theme files and
  their `extends` chains, overrides, command-line options), and finding the files that a theme names.
- **ThemeBinder**: binding a merged tree into a `Theme`, reporting unknown and invalid keys.
- **PageTemplate**: the page master values (geometry, margins, header and footer cells, layers), heading numbers, and
  the typographic switches.
- **FieldTemplate**: the expansion of fields (`{title}`, `{docnumber}`, `{version}`, `{date}`, `{page}`, `{pages}`,
  `{section}`, any metadata key, and the theme constants as `{theme.name}`) in running text, page layers, and other
  template text.

The subsystem is the single source of every presentation choice. Nothing in a theme depends on the document, so one
theme serves any number of compilations; the values are deeply immutable (every collection that a value is given, such
as the lists of a cell, a layer, or a master and the dictionaries of fonts, styles, templates, and admonitions, is
copied into a read-only snapshot, and the shared default tables are frozen), so that sharing is safe. A variant (for
example justified body text or numbered headings) is derived with a `with` expression and leaves the default untouched.

The supported paper sizes of the subsystem are US Letter and ISO A4, the values of the public `PageSize` enumeration of
the Compiler unit: the built-in themes and the command-line option offer exactly these two, and the subsystem gives the
enumeration its meaning by providing the dimensions. A page template written in a theme file may in addition name A5, or
give an explicit width and height (each between 20 and 5000 points); such a master is bound as written. There is no
other paper-size name, and a page size that is not one of these is reported by the binder.

### Interfaces

Exposed (internal to the assembly): `Theme` and its parts, `BuiltInTheme.Create(PageSize)`, `ThemeLayers` (`BuiltIn`,
`LoadFile`, `FromText`, `Layer`, `CommandLine`, `HeadingNumbers`), `ThemeBinder.Bind(tree, diagnostics)`, the page
master records, and `FieldTemplate.Expand` with its `FieldContext`.

Consumed: the YAML node trees of the Project subsystem (see *Project Design*), the file scope of the FileScope Shared
Package for reading theme files and finding fonts and images, the diagnostic types and codes of the Compiler unit, and
the metadata values of the document. The family names in a theme (`Liberation Sans`, `Liberation Serif`,
`Liberation Mono`, and the families a theme defines) refer to fonts; resolving a name to a font face is the job of the
layout stage, not of this subsystem.

### Design

The compiler (or the project loader) builds the theme in two steps that this subsystem provides. First `ThemeLayers`
produces a tree: the built-in tree is the lowest layer, then the theme files of the project and of the command line
(each preceded by its `extends` chain), then the overrides of the project, then the options of the command line (page
size, justification, heading numbers), which count only when given. Layers merge by key, so a layer changes only what it
names. Second `ThemeBinder.Bind` types the merged tree into a `Theme`: every key it does not find is taken from the
built-in values, every key it does not know is reported (`PM0013`, a warning that names the closest known key) and
ignored, a key that a later release will honor is reported and ignored (`PM0017`; only `content.columns`), and every
wrong value is reported as
an error that names the source and line and keeps the built-in value, so a usable theme always results. A negative
margin, an `inherits` value that is not text, and a page size that is not offered are such wrong values: the margin
keeps its default, a template with a wrong `inherits` keeps the baseline it has without it (the default template), and
`content: none` is bound as a page template without flowing content, which a cover made of layers uses.

The page masters bound by the binder are `PageTemplate` values that layout reads by name; the header and footer rows of
a master hold text with fields, which `FieldTemplate` expands where the text is used (by the page layer painter, the
signatory layout, and the project loader). Fields that are known only when a page is placed (`{page}`, `{pages}`,
`{section}`) are expanded with the page context; in a place that has no page they are reported (`PM0016`).

The theme also carries constants: fixed texts (a template number or revision, an organization name) that a theme
defines under `constants` and that any field text reads as `{theme.name}`. They travel with the theme and nowhere else.
`ThemeLayers` merges the `constants` map of every layer like any other key (a higher layer, including the `overrides` of
the project, wins by name), `ThemeBinder` flattens it into `Theme.Constants`, and the three places that build a field
context (the paginator for page text, layers, and signatory text, and the project loader for the output name) pass the
constants of the theme on. The document metadata only builds the metadata map, so no metadata source can change or
define a constant; `{theme.name}` never reads the metadata, and a metadata value at the same path is ignored with a
warning (`PM0016`). The value of a constant is literal text and is not expanded again.

The `constants` section is a map. A scalar is the text of a constant (the plain word `none` is a deliberately empty
constant); a nested map or list is flattened to dotted names (`org: {unit: {code: X}}` is `org.unit.code`, and the items
of a list are named by their index, `0`, `1`, and so on), the way the metadata paths of a document are written. Every
name, and every segment of a flattened name, must start with an ASCII letter or digit and consist of ASCII letters,
digits, `-`, and `_`. A section that is not a map (and is not `none`, which means no constants) is reported with the
file and line of the section as a `PM0012` error and gives no constants; a name that is not valid is reported with the
file and line of its value as a `PM0012` error and its entry (with everything below it) is left out, while the other
constants are kept, so a usable theme always results. `{theme.name}` follows the rules of every field: a default
(`{theme.name|default}`) replaces a constant that is not defined, `{{` and `}}` write literal braces, a value filter
of the place where the field is used (the file name sanitizer of the output name) is applied to the value, and a
constant that is not defined and has no default expands to nothing and is reported as a missing field (`PM0015`).

The cells of a header or footer row can be aligned vertically. The row is as high as its tallest cell; each cell is a
block (box, text lines, and cell rule) that the page layer painter places at the top, in the middle, or at the bottom of
that height, as the `valign` of the cell, else of its row (`first`, `odd`, or `even` over `all`), else of `all`, else of
the header or footer itself, else top says. The binder merges these keys in the YAML tree before typing them, so
inheritance and overrides work as for every other key of a row, and an absent `valign` leaves the layout exactly as it
was.

The rule, the width, the text alignment, and the furniture of a header or footer have four more settings, all of which
leave the page exactly as before when they are not written. `rule: {offset: <length>}` on the rule of a header or footer
is the distance from the edge of the row (the bottom of a header row, the top of a footer row) to the rule, 3 points
when it is not written; on the rule of a cell it is the distance under the cell, 2 points when it is not written. The
three points on the content side of the rule do not change, and the space that the header or footer reserves includes
the offset, so the content never meets a moved rule. `inset` on a header or footer is one length (both sides) or a map
of `left` and `right` lengths (a missing side is zero) that moves the left and right edge of the row and its rule in
from the content frame (positive) or out of it (negative, wider than the body text); the cells share the width that is
left. A cell may say `align: left`, `center`, or `right`, which aligns each of its lines inside the width the cell is
given (inside the padding of a boxed cell); without it a cell aligns by its position as before. Offsets and insets take
absolute units only (a percentage or `em` has no reference in a running header), an offset is from 0 to 200 points and
an inset from -200 to 200 points, and an alignment of `justify` is not accepted; each is a `PM0012` error with the file
and line of the value.

`header: inherit` and `footer: inherit` (a word instead of a map, or `none`) make a page template take the header or
footer of the template it inherits. A theme layer merges templates by name, so the `cover` and `toc` templates of the
built-in theme, which say `header: none`, would otherwise keep their `none` for a theme `cover` that inherits another
template; with the word the binder leaves the entry out before it merges the template over its parent, and the header
or footer of the parent shows. A template that does not say the word keeps what it had, so every existing theme is
unchanged. The word on a template that has no parent that can supply one (the `default` template, a template whose
parent is not defined, a template whose parent says `none` for that slot, or a parent that has no such slot) is a
`PM0012` error at the entry.

The table of contents and the lists have three more settings and every style has one, all of which leave the output
exactly as before when they are not written. `navigation.toc.page-numbers: false` prints the table of contents and the
lists of figures and tables without the page label and without the leader (one `navigation.toc` style governs all
three); every entry stays one link. `navigation.toc.connector` is `none`, or a map of `glyph` (one printable character,
required), `color` (the text color of the entry when not written), and `levels` (a non-empty list of levels from 1 to 6,
one level, or `all`; levels 2 to 6 when not written): the glyph and one space are drawn before the number of the entries
of those levels in the table of contents (not in the lists). `indent` on the styles `toc-1` to `toc-6` is an absolute
offset from 0 to 400 points of the entries of that level from the left edge of the content, in place of the step
`navigation.toc.indent` (0 to 200 points) times the level less one; `toc-title` does not take it. `text-transform` is
`none` (the default), `uppercase`, or `lowercase` on the body, heading, contents, `furn`, and custom styles and on the
`table` and `caption` styles. The rule is one for the whole program: the transform is part of the text style, a style
that follows another style takes its transform unless it states its own (`toc-title` follows `h1`, the contents levels,
`table`, and `caption` follow `body`, and a custom style starts from the furniture look, which has none), an inline code
span is text of its paragraph and follows the style of the text around it, and a code block is never transformed (the
code style does not take the key). The code, quote, list, rule, and
link styles do not take the key: it is reported as an unknown key (`PM0013`), as before for every key a style does not
know, and `content.columns` is the only key reported as a key of a later release (`PM0017`). A wrong value of
any of these keys is a `PM0012` error with the file and line of the value, and the built-in value stays; a wrong member
of the connector leaves the connector of the built-in look (none) in effect, because the layers of a theme are merged
key by key before the values are read.

Five more settings of the text leave the output exactly as before when they are not written (or when they are written at
their default). `letter-spacing` on the body, heading, contents, `furn`, custom, `table`, and `caption` styles is the
extra space in points after every character: a number, or a length in `pt`, `mm`, `cm`, `in`, or `em` (of the font size
of the style that states it, converted when the style is read), from -5 to 50 points, with 0 as the default; it is part
of the text style, so a style that follows another (the contents levels, the table, the caption) takes it unless it
states its own, and the code, quote, list, rule, link, and inline code styles do not take it (an unknown key), because
code must keep its grid. `heading-numbers.gap` and `navigation.toc.number-gap` are the distance from the start of a
number to the start of its title as one absolute length or a list of one to six (one for each level, the last serving
the deeper levels), each from 0 to 200 points; without them a heading has its number and one space, and a contents entry
the widest number of its level and 0.6 em. `styles.inline-code` has its own key list (`font`, `size`, `scale`, `color`,
`background`): `size` (1 to 400 points) sets code spans at that size whatever the text around them, `scale` (0.3 to 3)
keeps the multiple of the surrounding size, the two exclude each other, and the name is no longer a custom style.
`styles.list.line-height` (0.5 to 5) is the line height of the paragraphs of list items. `rule.content-gap` on the rule
of a header or footer is the space between the rule and the body, from 0 to 200 points (3 points when it is not written;
the rule of a cell and a rule layer do not take it); the space that the header or footer reserves is computed with it,
so the body never meets the rule. Each is a `PM0012` error with the file and line of the value when it is wrong.

`styles.spans` holds the character styles: one map for each class, the class being a letter followed by letters, digits,
underscores, and hyphens, and a value of `none` removing a class. A character style states any of `font` (a bundled or
declared family; an unknown one is `PM0018`), `size` (points from 1 to 400, or a multiple of the size of the text around
it written as `em` or a percentage, from 10 to 1000 percent), `bold` and `italic` (`false` forces the regular face),
`color`, `background` (a panel behind the text, `none` clears it), `text-transform`, and `letter-spacing` (a number or
length from -5 to 50 points, or `em` of the size of the span), and every value it does not state is inherited from the
text around it. A relative size and a relative spacing are kept as multiples (`SizeSpec`) because the size around the
text is only known when the text is laid out. The name `spans` is reserved under `styles` (also in the `styles` of a
page template, where the classes add to and change those of the theme for the layers of that template, value by value).
Text names a class with `[text]{.class}`; the binder reads the text of every header and footer cell, text layer, and
signatory title, group heading, and empty text, splits it with `FieldTemplate.SplitSpans`, and reports a class that no
style defines as a `PM0012` error at the line of the text. A header or footer cell reads the classes of the theme (as it
reads the style names of the theme), a layer those of its own template.

The signatory blocks have a second layout. `signatories.layout` is `table` (the default) or `stacked`; for the stacked
layout `rows` lists one to eight row templates (a text with `{field}` of the signer or the document, `[text]{.class}`
spans, and line tokens `{signature-line}` and `{date-line}` with an optional length such as `:44ch`, `:120pt`, or
`:5cm`), `row-style` names the block style of the rows, `signer-gap` is the space between signers, and `line` gains
`style` (`rule` or `underscore`), `length` (the length of a token without its own), and `drop` (the distance of a rule
below the baseline). A `signatories` layer of a page template can state `layout` and `rows` of its own. `empty-text`
places the text of a group with no signer: `align`, `inset` (one length or `left` and `right`), and `columns` (the first
and the last column of the area, table layout). Every length is absolute and in its range, a row that is empty or has a
bad token is an error, and a class that no style defines is an error at the line of the row; all of them are `PM0012`
with the file and line.

The table style has six more options, all of which leave a table exactly as before when they are not written.
`borders: vertical` is a mode that draws the frame, the lines between the columns, the line under the header, and the
top and bottom lines, but no line between body rows (`box` stays the mode with the frame alone). `outer-border-color` (a
color or a palette name) is the color of the frame, the top, bottom, and side lines; the lines between the cells and the
line under the header keep the colors of `border-color` and `header-rule-color`, and without the key the frame has the
color of the lines. `valign` is `top`, `middle`, or `bottom` for the text of every cell (header and body) inside the
height of its row. `stripe-start` is `even` (the second, fourth, ... body row take the stripe fill) or `odd` (the first,
third, ... row). `padding` is one number, two (vertical, horizontal), or four (top, right, bottom, left), in points from
0 to 100, as a list or as text ("3 5 3 5"); the sides are used for the tables of the text and the tables of the
signatories. `width` is `full`, `auto`, or a percentage greater than 0 and at most 100 of the content width (the table
is left aligned and its columns fill that width; `100%` is `full`). `valign`, `stripe-start`, and a percentage `width`
apply to the tables of the text; the signer tables of a signatories part fill the width, have no stripes, and align
their text at the top. A wrong value is a `PM0012` error with the file and line of the value, and the built-in value
stays.

`BuiltInTheme.Create` still builds the whole default `Theme` from the page size alone, using only constants, so the
result is the same on every machine and call; the embedded YAML text describes the same theme and a unit test keeps the
two equal. The default appearance is a plain document: sans-serif text at 11 points with generous line spacing, six bold
heading sizes from 26 down to 11 points, fixed-pitch code in a shaded panel, links in a blue that contrasts well with
white, quotations with a bar, bullets that nest through three symbols, a thin rule, the document title as header, and
"Page N of M" as footer, inside one-inch margins. All text colors have a contrast ratio of at least 4.5 to 1 against
their background.

The units depend on one another in one direction apart from a value-type cycle: `ThemeBinder` uses `ThemeLayers`,
`BuiltInTheme`, `Theme`, `PageTemplate`, and `FieldTemplate`; `ThemeLayers` uses `BuiltInTheme`; `Theme` carries
`PageTemplate` values and `PageTemplate` uses the color and length values of `Theme`. Everything is pure except the
reading of theme files, so the subsystem needs no state, no initialization, and no disposal.
