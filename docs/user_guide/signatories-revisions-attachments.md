# Signatories, Revisions, and Attachments

A controlled document usually needs a list of who wrote, reviewed, and approved it, a revision history, and sometimes
the sources it was built from. PrintMark builds the signature blocks and the revision history from the metadata, and
embeds files in the PDF file. This chapter describes the data, the parts, and the theme keys that control them.

## Signature Blocks

A signature block is a table for each group of signers, with a line to sign on and a line to date on in every row. The
signers come from the metadata. By default there are three groups, and each reads the list under the key that is named
here:

| Group id | Metadata key | Heading | When nobody is listed |
| ----------- | ------------- | ----------- | --------------------------------------- |
| `authors` | `author` | Authors | The group prints with the text "N/A" |
| `reviewers` | `reviewer` | Reviewers | The group is left out |
| `approvers` | `approver` | Approvers | The group prints with the text "N/A" |

A signer is a text, which is the name, or a map of keys, and any key can become a column:

```yaml
metadata:
  author:
    - {name: R. Delacroix, role: Firmware lead, company: Orchid Instruments Inc.}
    - J. Smith
  reviewer:
    - {name: M. Jones, role: Quality engineer, company: Orchid Instruments Inc.}
  approver:
    - {name: S. Lee, role: Director of engineering, company: Orchid Instruments Inc.}
```

An entry that is neither a text nor a map is left out, with a warning (`PM0032`). The signers are numbered one, two,
three, and so on over all groups, in the order of the groups, so that one signer keeps one number wherever the blocks
are printed. A value, such as a `role`, may run over two lines: write `<br>` in it or give it a line ending (a `|` block
scalar), see *Fields* in *Metadata and Fields*.

### The Signatories Part

A project prints the blocks with a part of `kind: signatories`. The part prints a level-1 heading, which is a
destination for the table of contents and the bookmarks (and takes the style `signatories-title`, which starts from
`h1`, see *The Title of a Generated Part* in *Themes*), and then one table per group:

```yaml
parts:
  - {id: signatures, kind: signatories, title: Approvals, start: next}
  - {id: sign-off, kind: signatories, start: next, groups: [approvers], anchors: false, signature-fields: true}
```

| Key | Meaning |
| ------------------ | --------------------------------------------------------------------------------------- |
| `title` | The heading of the part; the default is `signatories.title` of the theme, "Signatures" |
| `groups` | The ids of the groups to print, in the order of the theme; named groups print even when empty |
| `anchors` | `true` or `false` for the e-signature anchors; the default is the theme |
| `signature-fields` | `true` or `false` for empty PDF signature fields; the default is the theme |
| `toc` | `false` leaves the heading of the part out of the table of contents; the default is `true` |

A group that has more signers than fit on a page continues on the next page, with its heading and its column header
repeated, so every page reads on its own. A row is never split.

### The Signatories Key of a Theme

The `signatories` key of a theme decides the groups, the columns, and the look. The look of the table, which is the
header fill, the borders (including `vertical` and the frame color), the padding of each side, and the text size, is the
style `table`, so the signature blocks match the other tables of the document. The table keys `valign`, `stripe-start`,
and a percentage `width` apply to the tables of your text only: a signatory table fills the width and keeps its text at
the top. The keys `header-align` and `align` of the style `table` apply to it as to every table: see below.

```yaml
signatories:
  title: Signatures
  groups:
    - {id: authors, key: author, heading: Authors}
    - {id: reviewers, key: reviewer, heading: Reviewers, show-empty: false}
    - {id: approvers, key: approver, heading: Approvers, empty: "N/A - {justification|no approver required}"}
  columns:
    - {field: name, header: Name, width: 19}
    - {field: role, header: Role, width: 23}
    - {field: company, header: Company, width: 26}
    - {field: signature, header: Signature, width: 22}
    - {field: date, header: Date, width: 10}
  row-height: 38
  line: {color: "#333333", width: 0.75, inset: 4, bottom-gap: 8}
```

| Key | Meaning | Default |
| ---------------------- | ---------------------------------------------------------------------- | ------------------ |
| `title` | The heading of a signatories part | `Signatures` |
| `groups` | The groups, see below; the order is the order of the signer numbers | authors, reviewers, approvers |
| `columns` | The columns of the table, see below | name, role, company, signature, date |
| `column-headers` | Whether the table has a header row | `true` |
| `row-height` | The least height of a signer row in points, 1 to 400; the row grows with its text | 34 |
| `group-heading-style` | The style of the heading of a group | `h3` |
| `group-headings` | `false` prints no group heading (see *Hiding the Group Headings*) | `true` |
| `empty-style` | The style of the text of an empty group | `body` |
| `line` | The line to write on: `color`, `width`, `inset`, `bottom-gap` | `#333333`, 0.75, 4, 7 |
| `repeat-headings` | Whether the heading (marked as continued) and column header repeat on a continued page | `true` |
| `anchors` | The e-signature anchors, see below | on |
| `signature-fields` | The empty signature fields, see below | off |
| `layout`, `rows`, `empty-rows`, `row-style`, `signer-gap`, `row-gap` | The stacked layout, see below | table |
| `continued-marker`, `continuation-template` | The continuation of a layer, see below | `(continued)`, `body` |
| `empty-text` | Where the text of a group without signers is placed, see *Text Without Signers* | whole width |

The `line` key also takes `style`, `length`, and `drop` for the stacked layout.

A group has an `id`, which parts and layers use to select it, and these optional keys:

| Key | Meaning |
| ------------ | -------------------------------------------------------------------------------------------- |
| `key` | The metadata path of the list of signers; the default is the `id`; a path such as `signers.legal` works |
| `heading` | The heading of the group; the default is the `id` with a capital letter |
| `empty` | The text when nobody is listed, a field text; the default is `N/A` |
| `show-empty` | `false` leaves an empty group out unless a part or layer names it; the default is `true` |
| `show-heading` | `true` or `false` for the heading of this group, over `group-headings` |

A column has a `field`, a `header`, a `width`, and an `align`. The `field` is `signature` or `date`, which are lines to
write on, the built-in `group`, `index`, or `n` (see *Row Fields*), or the key of the signer entry in the metadata
(`name`, `role`, `company`, or any other). The `width` is a relative weight, so `{width: 26}` and `{width: 26%}` are
equal, and the `header` defaults to the field with a capital letter. `align` is `left`, `center`, or `right`; a column
without one takes the `align` of the style `table`, then `left`, and the `header-align` of that style aligns every
header. When the columns cannot all be given the width of their longest word, a warning says that words are broken
between characters (`PM0027`).

A name of a style under `group-heading-style` or `empty-style` that the theme does not define is reported once as a
warning (`PM0032`), and the body style is used.

#### Hiding the Group Headings

A form whose rows start with their group (`{group}` in a stacked `rows` template, see *Row Fields*) shows the label
twice when the heading above the group is printed too. `group-headings: false` in `signatories` turns every group
heading off, and `show-heading` on a group decides for that group (`true` or `false`, over the theme):

```yaml
signatories:
  layout: stacked
  group-headings: false
  groups:
    - {id: authors, key: author, heading: Author}
    - {id: approvers, key: approver, heading: Approver}
  rows: ["{group}  {signature-line:200pt}  Date {date-line:80pt}", "{name}{?, {role}}{?, {company}}"]
```

A hidden heading is not drawn at all: no heading text, no invisible text in its place, no space for it (the first row
of the group takes the space of the title or the page for the first group, and `signer-gap` for a later group of the
stacked layout), and no heading that repeats with the "(continued)" marker on a page that continues the group, also with
`repeat-headings: true`. The table layout keeps its column header. `{group}` still prints the `heading` of the group in
every row, and a group without signers prints its `empty` text without a heading unless it has `show-heading: true`. A
value that is not `true` or `false` is an error (`PM0012`).

Character styles, written `[text]` with a class in braces after it (see *Character Styles* in *Themes*), work in these
texts of the signatories: the title of a `kind: signatories` part (the `title` of the part in the project, or
`signatories.title` of the theme when the part states none), the `title` of a layer, the `heading` of a group, and its
`empty` text. A title `[Approval]{.label} sheet` is the heading "Approval sheet" with its first word in the style
`label`, and `empty: "[N/A]{.dim} - {justification|none}"` prints a dimmed "N/A" and the justification in the style of
the text; the markers are never part of the text that a reader, the outline, or a search finds. The pieces are cut apart
before the fields of a text are filled in. A class that the theme does not define is an error (`PM0012`) at the line of
the text in the theme (`signatories.title`, a `heading`, an `empty` text, a layer `title`), and a warning (`PM0036`) for
the title of a part in the project; the text is then drawn without the style. A text without a span is set as before.

### Signature Blocks on a Cover or Another Page

A layer of the kind `signatories` prints the same blocks inside a box of any page template, for example an approvals
block on a cover. It selects groups and columns, and sets its own title, padding, and border:

```yaml
page-templates:
  manual-cover:
    layers:
      - id: approvals
        kind: signatories
        box: {left: 24mm, right: 24mm, top: 61%}
        padding: [3mm, 4mm, 1mm, 4mm]
        border: {color: "#8C8C8C", width: 0.75pt}
        groups: [authors, approvers]
        columns: [name, role, signature, date]
        title: Approvals
        title-style: h3
```

| Key | Meaning |
| ------------- | ------------------------------------------------------------------------------------------- |
| `groups` | The ids of the groups to print; all groups of the theme when left out |
| `columns` | The fields of the columns, in order; a column that the theme defines keeps its header and width |
| `title` | A title above the groups, in the style `title-style` (default: the style of the group headings) |
| `anchors` | `true` or `false` for the anchors of this layer |
| `padding` | The space inside the border: one length, two, or four |
| `border` | `{color, width}` of a frame around the block; `none` for no frame |

Every signer of a layer always appears. The `height` of the box is the room on the page of the layer: the signer blocks
that fit are drawn there, and the signers that do not fit continue on the pages that follow, with the same
layout, columns, and order, so a cover can keep a fixed "Approvals" frame whatever the number of signers. A signer
is never split between the box and the next page. A group that was started in the box has its heading marked as
continued on the next page (`Approvers (continued)`). The title is marked as continued too (`Approvals (continued)`) and
stands at the top of every page that continues the layer, not only the first of them, so that each of those pages says
which box it belongs to, whether the group headings are shown, repeated, or hidden; a group that continues over three
or more pages also repeats its heading and column header below the title, as in a part. The title of the first of these
pages is tagged text; the title on the pages after it is page decoration, like a repeated heading, so the structure has
the title once. The title of the box is not repeated on a page without signers of the layer, such as the body that
follows. With `continued-marker: ""` and no `continuation-title`, the plain title stands on every continuation page.

The continued rows stand in the box of the layer, as the rows of the layer's own page do. They are laid out at the
width of the box less its
`padding` and start at the left edge of the box plus the left `padding`, so the fields of a `stacked` layout and the
columns of a `table` layout line up with those of the page of the layer, on a recto and on a verso page. The top and
bottom `padding` come out of the room of each page, and the `border` of the layer is drawn around the rows that each
continuation page actually carries (as high as those rows and their padding, not as the box of the layer). A layer
whose box is the content frame, with no `padding` and no `border`, continues exactly as before. If the box leaves no
room for a signer on the page template of the continuation pages (that template may have other margins), the signers
continue at the width of the content frame without the padding and the border, and the error `PM0032` says so.
`continuation-border` chooses the border of the continuation pages: left out, it is the `border` of the layer; `none`
draws no border there (the layer's own page keeps its border); `{color, width}` is its own border, with the same
defaults as `border`. `continuation-title-position` chooses where the repeated title stands: `inside` (the default, as
before) puts it in the box as the first rows, under the top padding; `above` puts it above the box, outside the border
and the padding, at the left edge of the box, which suits a cover that draws its label as a layer of its own outside
the box. Any other value is a `PM0012` error with the line of the key. The title leaves the `space-after` of its style
below it on every continuation page, whatever the `signer-gap` and the `space-before` of a group heading, so the box (or
the first row under the title, a group heading or a signer, when the title is inside) starts at the same distance from
the title on the second page and on every page after it, whether the title stands above the box or inside it.
A box without a
`height` takes the height of the signers it keeps and stays in the content area, so signers never run off the page or
over the margins: a box fixed at its `top` stops at the bottom of the content area, and a box fixed at its `bottom` (a
`bottom` and no `top`, the approvals block at the foot of a cover) ends at its `bottom`, grows upward only to the top of
the content area, and continues the signers that do not fit. `min-height` and `max-height` bound it (a `max-height`
replaces the content area as the limit), `height: auto` with a `top` and a `bottom` stops it at the `top`, and another
layer can follow it with `bottom: {above: approvals}`, see *Layers* in the chapter on page templates. A box that has
signers but no room for a signer column (a zero width, or `padding` as wide as the box) prints none of them, which is an
error (`PM0032`, also without `strict`) that names the layer and the page template; widen the box or reduce the
padding. A box that is lower than one signer (`max-height` or `height`) keeps none on its page, and every signer
continues on the continuation pages, each of which holds at least one. A layer that is
not shown on a page (`on`, `when`) adds no page. A layer belongs on a page that its template uses once, such as a cover:
on a template that many pages use, the layer is drawn on each of them and continues from each.

The continuation pages belong to the same part and the same page run as the page of the layer, so they are counted in
the page numbers (`{page}`, `{pages}`), in the contents, in the bookmarks, and in the PDF page labels, and the page runs
that follow (a body that restarts at 1) are not disturbed. They use the page template `continuation-template`: the key
of the layer, else the `continuation-template` of the `signatories` of the theme, else the content template of the theme
(`body`); a name that the theme does not define is an error (`PM0023`). The signatories layers of that template are left
out, so a continuation page never continues again, and a layer of that template that was placed against one of them
(`bottom: {above: approvals}`) is placed as if the edge was not written, without a report. The tags and anchors travel
with their signer, so the DocuSign anchors of a signer that moved are on the continuation page, and the page is tagged
like any page of a part.

The `when` condition, the title, and the row templates of a layer may use the page fields (`{page}`, `{pages}`,
`{physical-page}`, `{section}`): the layer is planned with the values that its page has in the finished document, and
the pages are laid out again until the plan and the page agree. The title and the continuation titles also take the
conditional groups and the character styles of a title, with the fields of the page of the layer. A layer whose
visibility or height depends on a page number that it changes itself may never settle; that is an error (`PM0032`)
rather than a silent loss of signers, and so is a signatories layer on an inserted blank page, which cannot continue.

| Key | Where | Meaning | Default |
| ----------------------- | -------------------- | ------------------------------------------ | ------------------- |
| `continued-marker` | `signatories` | The text after a heading that continues | `(continued)` |
| `continuation-template` | `signatories`, layer | The page template of the continuation | the content template |
| `continuation-title` | layer | The whole title of every continuation page | `title` and marker |
| `continuation-title-position` | layer | `inside` the box or `above` it | `inside` |
| `continuation-border` | layer | `{color, width}` or `none` around the rows of each continuation page | the `border` |

The text of a layer is tagged like the text of a part. Signature lines on a layer have no PDF signature fields. Only
when a single signer block is taller than a whole page, so that it cannot be placed without being split, is a warning
(`PM0022`) reported, and the signer is still placed, split between its rows and never dropped; in a strict build it is
an error.

A layer may also choose how its signers are arranged: `layout: stacked` (or `table`), its own `rows`, and its own
`empty-rows`, see *Stacked Signature Blocks* and *Text Without Signers*. A cover can then show a short stacked block
while the signatories part of the same document stays a
table, or the other way round. The `layout`, `rows`, and `empty-rows` of a layer are the only settings of the stacked
layout that a layer states; the rest (row style, signer gap, lines) is read from the theme.

## Stacked Signature Blocks

The table is not the only way to print the signers. In the stacked layout each signer is a block of rows of text with
the lines to sign and date on in the rows, as on a paper form:

```text
Approver ________________________ Date ____________
T. Vasquez
Head of field service
Harbor Light Works
```

You choose it with `layout: stacked` in the `signatories` key of the theme, and you write the rows as templates:

```yaml
signatories:
  layout: stacked
  rows:
    - "{group} {signature-line:36ch} [Date]{.label} {date-line:14ch}"
    - "{name}"
    - "{role}"
    - "{company}"
  row-style: sign-row
  signer-gap: 18
  row-gap: 4
  line: {style: underscore, color: "#333333", length: 150pt, drop: 1.5pt}
```

| Key | Meaning | Default |
| ------------ | --------------------------------------------------------------------------------------- | ----------- |
| `layout` | `table` or `stacked` | `table` |
| `rows` | One to eight row templates for one signer, see below | the four rows of the example |
| `row-style` | The block style of the rows: `body`, `h1` to `h6`, or a custom style | `body` |
| `signer-gap` | The space between two signers, an absolute length from 0 to 200 points | 14 |
| `row-gap` | The space between the rows of one signer, an absolute length from 0 to 200 points | 0 |
| `line` | The look of the lines: `style`, `length`, and `drop` besides `color` and `width` | see below |

A `row-style` that the theme does not define is reported once (`PM0032`) and the body style is used. The table keys
`columns`, `column-headers`, `row-height`, and `repeat-headings` do not apply to the stacked layout: it
has no columns, no header row, and nothing to repeat. The groups, their headings and `empty` texts, the anchors, and the
signature fields work as before.

### Spacing and Limits

The space in a stacked block comes from a few places, and some settings of the table layout have no effect on it:

- The space above the first signer of a group is the `space-after` of the group heading style. The space between two
  signers of one group is `signer-gap`, and `signer-gap` is used for nothing else: it is not added between the last
  signer of a group and the heading of the next group.
- The rows of one signer follow each other without space unless the theme states a `row-gap`. The `space-before` and
  `space-after` of the `row-style` are not used between the rows of a signer or between two signers (the default style
  `body` has a `space-after` of its own, which is why this is not changed). Use `row-gap` for the space between the
  rows, `signer-gap` between the signers, and the line height of the style, to open up the block. `row-gap` is added
  above every row template after the first one that has rows, so with `row-gap: 4` the name, the role, and the company
  of a signer are four points farther apart than the line height makes them; a row that is left out (all its fields are
  empty) adds none, a row that wraps keeps the line height of its own lines, and the space between the last row of a
  signer and the first row of the next one is still `signer-gap`. The default is 0, which is the block as it was, and
  the table layout ignores the key. A value that is relative, negative, or above 200 points is an error (`PM0012`) with
  the file and the line. The `space-after` of the `row-style` is used once, below the last signer of a group, where it
  collapses with the `space-before` of whatever follows (the larger of the two counts); its `space-before` is never
  used.
- The title of a signatories part or layer is set in its `title-style` (the style of the group headings when none is
  named), and the `space-before` and `space-after` of that style are used for the title as for any block.
- A group with `heading: ""` has no heading row, but the signer below it still has the `space-after` of the heading
  style above it (and the `space-before` of the heading style is not used). To remove that space, name a
  `group-heading-style` whose `space-after` is 0. A group with `show-heading: false` (or a theme with
  `group-headings: false`) has no heading at all, so there is no heading style to take space from: see *Hiding the
  Group Headings*, and `{group}` keeps the text of the `heading`, which `heading: ""` would remove.
- A row has no tab stops: a tab character is white space like a space. The white space of a row without a line token
  collapses to single spaces and its leading spaces are dropped, as in any paragraph. To place text use the `align` of
  the row style, separate rows, or the lines of a row with a line token, whose texts, spaces, and lines are placed from
  the left edge as written.

### Row Templates

A row template is a text. It is expanded for each signer with the fields of the signer (`name`, `role`, `company`, and
any other key the entry has, such as a `badge`), the row fields below, and, for a field the signer does not have, with
the fields of the document (`{company}` can be written once in the metadata for all signers). Everything of a field
template works:
`{field|default}` (`{role|}` is "empty is fine"), `{{` and `}}` for literal braces, and character styles written
`[text]{.class}`. The special names are the two line tokens:

| Token | Meaning |
| ----- | ------- |
| `{signature-line}` | A line to sign on, of the length `line.length` |
| `{date-line}` | A line to date on, of the length `line.length` |
| `{signature-line:44ch}` | A line as wide as 44 underscore characters of the font of the row (1 to 200) |
| `{date-line:120pt}` | A line of a stated length in `pt`, `mm`, `cm`, or `in` (1 to 2000 points) |

A row that has a line token is set as one line: the texts at their natural width and the lines at their length, from the
left edge (or as the alignment of the row style says). If the row is wider than the block, the lines are shortened in
the same proportion; a row whose texts alone are too wide is reported (`PM0032`). A row without a line token wraps like
a paragraph. A row whose fields all have no value is left out, so a signer without a role has no empty line: put an
optional field on a row of its own (`{role}`), not between other text (`{name}, {role}` leaves its comma behind when the
role is missing), or in a conditional group (`{name}{?, {role}}`). A field that a signer lacks, but that another signer
or the document has, is not reported as missing in a row template; a field that nothing defines is, see *Row Fields*.

The first signature line of a signer carries the anchor `\s{n}\` and, when the signature fields are on, the field; the
first date line carries `\d{n}\`. A second line of the same kind is only a line. The field sits on the signature line,
and the row is made tall enough for the field above the line.

#### Widths and Gaps

A text field of a row can have a width, written like the length of a line token: `{group:60pt}`, `{name:30ch}`,
`{role:2in|n/a}`. It works for every field of a row (`group`, `index`, `n`, the keys of a signer such as `name`,
`role`, and `company`, the metadata, `{part.x}`, and `{theme.x}`), also inside a conditional group. The units are `pt`
(or no unit), `mm`, `cm`, `in`, and `ch`, the width of the digit "0" in the font of the row (a whole number from 1 to
200). A width is more than 0 and at most 2000 points. `{gap:60pt}` reserves that much empty space.

| Written | Meaning |
| ------- | ------- |
| `{group:60pt}` | The field takes exactly 60 points, whatever its text |
| `{name:30ch\|none}` | The same for a field with a default; the default is written after the width |
| `{gap:60pt}` | Empty space of 60 points (a bare `{gap}` is an ordinary field named `gap`) |

A field with a width takes exactly that width: shorter text stands at the left edge of it, and longer text wraps inside
it, between words and, when a word is wider than the width, between characters. Text is never cut, so every word of a
label is in the file, and the row grows taller by the extra lines. The signing line, the anchor, and the signature field
stay on the first line of the row. This is what lines the signing lines up, whatever the label, the font, and the size:

```yaml
signatories:
  layout: stacked
  group-headings: false
  groups: [{id: authors, key: author, heading: Author}, {id: approvers, key: approver, heading: Approver}]
  rows:
    - "{group:60pt}{signature-line:200pt}  Date {date-line:80pt}"
    - "{gap:60pt}{name}{?, {role}}{?, {company}}"
```

The label of every signer takes 60 points, so the lines of "Author" and "Approver" start at the same place, and the
second row starts at that place with `{gap:60pt}`. Use `ch` to follow the font and the size (`{group:9ch}` and
`{gap:9ch}`). The last text of a row with widths, such as the name above, that does not fit the rest of the line wraps
in the room that is left, under its own start. The same holds for a line break in a value (`<br>`, or a line ending of a
block scalar, see *Metadata and Fields*): the last text of the row, such as `{name}{?, {role}}` above, breaks there and
the next line starts under the first, after the gap, not at the left edge of the block. A break in a text that is
followed by a line or a field with a width, or in a text that has no room left, is printed as a space; it never joins
two words. A field with a width breaks its own text inside its width. A row with a field that has a width, or a gap, but
no line is laid out the same way; a row without a width or a gap is laid out as before. A row whose fields are all empty
is left out unless it has a line (a gap is not a field); a row with a line keeps the width of an empty field blank, so
that the lines stay in place. Widths are read in the rows of the stacked layout only, not in the table layout, the
headings, the empty texts, or the patterns of the anchors and the signature fields. A row whose widths alone are wider
than the block is reported (`PM0032`) and still printed.

A width that is not a width (`{group:60xx}`, `{gap:0pt}`, `{name:-5pt}`, `{group:2em}`, `{group:10%}`, `{name:3000pt}`,
`{name:1.5ch}`, or `{group:}`) is reported with `PM0016`, once for each row template: a warning, and an error in a
strict build. The field is then written without a width and a malformed gap is left out, so that no signer is lost.

#### Aligning a Field in Its Width

A field with a width can also say where its text stands inside that width, with a second colon and a word after the
width: `{group:80pt:right}`. The words are `left` (the default, the same as no word), `center`, and `right`, in lower
case. The alignment needs a width, and it comes before a default: `{role:60pt:right|n/a}`.

| Written | Meaning |
| ------- | ------- |
| `{group:80pt}` | The text starts at the left edge of the 80 points (the same as `{group:80pt:left}`) |
| `{group:80pt:center}` | The middle of the text is in the middle of the 80 points |
| `{group:80pt:right}` | The text ends at the right edge of the 80 points |

This lines up labels that end in a colon, whatever the font and the text, which a gap cannot do because the width of a
label depends on the font:

```yaml
signatories:
  layout: stacked
  group-headings: false
  groups: [{id: authors, key: author, heading: "Author:"}, {id: approvers, key: approver, heading: "Approver:"}]
  rows:
    - "{group:80pt:right}{signature-line:160pt}"
```

"Author:" and "Approver:" both end at 80 points, so their colons line up, and the signing lines start at the same
place as before. The alignment moves the text inside its width only. A text that wraps inside the width is aligned line
by line (every line ends at the right edge with `right`), and the width, so the place of the signing line, the anchors,
and the signature fields that follow, does not change. The alignment of the row style (`row-style`) still moves the
whole row.

A word that is not `left`, `center`, or `right` (`{group:80pt:middle}`, `{group:80pt:Right}`, `{group:80pt:justify}`, or
`{group:80pt:}`) is reported with `PM0016`, once for each row template: a warning, and an error in a strict build. The
field is then aligned left. An alignment without a width (`{group:right}`) is a width that is not one, and a gap has no
alignment (`{gap:20pt:right}`), so both are reported as a bad width.

A name is cut at its first colon. A row such as `{a:b:c}` was read as the field `a:b` with the width `c` before; it is
now the field `a` with the width `b` and the alignment `c`.

### Row Fields

Three fields are built in, so that a row can say which group and which place a signer has:

- `{group}` is the heading of the group of the signer, such as `Author` or `Approver`: the same text as the heading
  above the group, on the row of every signer.
- `{index}` is the place of the signer in its group, counted from 1; it starts again at 1 in every group.
- `{n}` is the number of the signer over all groups of the document, counted from 1, the number of the anchors.

A row such as `"{group}  {signature-line:200pt}  Date {date-line:80pt}"` therefore begins every signing line with
`Author` or `Approver`, as the standard cover of a controlled document does; write `{group:60pt}` to give the label a
width, so that all the lines start at the same place (see *Widths and Gaps*). The fields work in every row and in a
conditional group (`{?{group} {index}}`). The table layout has them as columns (`columns: [group, index, name]`). Of the
three names, only `{group}` differs between rows and the patterns of the anchors and the signature fields:
there `{group}` is the `id` of the group (`approvers`), which is what an e-signature service matches, not the heading.

If the entry of a signer has a key of the same name (`index: A-7`), the key of the signer wins. The built-in fields win
over a key of the same name in the metadata of the document. A name that is not a key of any signer of any group of the
theme, not one of the three, not `name`, `role`, or `company`, and not a metadata path, `{part.x}`, `{theme.x}`, or a
field of the page (`{page}`), is reported with `PM0015`, once for each row template: a note, and a warning in a strict
build (never an error). A width does not make the name another one (`{group:60pt}` is `{group}`). The usual mistakes are
`{group.heading}` and `{heading}`; write `{group}`. Write `{x|}` for a field that may be missing and should not be
reported.

### Lines

The `style` of the line is `rule` (the default), a thin rectangle of the thickness `width` just below the baseline of
the row (`drop` points below it, default 1.5), or `underscore`, which writes underscore characters in the font of the
row. A length in characters is exact in both styles (the rule is as wide as that many underscores); a length in points
is rounded to whole characters for underscores. `color` colors both. The lines are artifacts of the PDF file, so
assistive technology never reads "underscore underscore": only the texts of the rows are read, in order, with each
signer in a group of its own. A signer's rows stay on one page (a block that does not fit below the one before moves to
the next page as a whole; a block that is taller than a page continues on the next page where it stops fitting, without
losing a row), and the heading of a group stays with its first signer.

| `line` key | Meaning | Default |
| ---------- | ------------------------------------------------------------------------ | --------- |
| `style` | `rule` or `underscore` | `rule` |
| `length` | The length of a line token that states none, an absolute length from 1 to 2000 points | 160 |
| `drop` | The distance of a rule below the baseline, 0 to 20 points | 1.5 |
| `color`, `width` | The color and (for a rule) the thickness, as in the table layout | `#333333`, 0.75 |

### Text Without Signers

When a group has no signer, its `empty` text is printed under its heading. The `empty-text` key places that text:

```yaml
signatories:
  empty-text: {align: left, inset: {left: 12pt, right: 0pt}, columns: [name, role]}
```

| Key | Meaning | Default |
| --------- | ------------------------------------------------------------------------------------------ | ----------- |
| `align` | `left`, `center`, or `right` inside the area | the alignment of `empty-style` |
| `inset` | How far the area is narrowed on each side: one absolute length, or `{left, right}`, 0 to 400 points | 0 |
| `columns` | The first and the last column of the area (table layout only): `[name, role]` | the whole width |

The area is the width of the block, or in the table layout the span from the text of the first named column to the text
of the last. Columns that are not both columns of the table, in this order, are reported (`PM0032`) and the whole width
is used. The stacked layout has no columns, so it ignores `columns`: the key belongs to the table layout only. A theme
that writes none of the keys places the text as it always was placed.

#### Laying Out an Empty Group Like a Signer

In the stacked layout the `empty-rows` key lays out a group that has no signers by row templates, as the rows of a
signer are laid out, so that the label of the group and its text line up with the rows of the signers. It is a list of
one to eight templates in the `signatories` of the theme and in a `signatories` layer (the layer's own list wins over
the theme's, so a layer can have its own look, and the part, which has no layer, reads the theme):

```yaml
signatories:
  layout: stacked
  group-headings: false
  groups:
    - {id: authors, key: author, heading: "Author:"}
    - {id: approvers, key: approver, heading: "Approver:", empty: "N/A: {justification|none}"}
  rows: ["{group:99pt:right}{gap:20pt}{signature-line:160pt}", "{gap:119pt}{name}"]
  empty-rows: ["{group:99pt:right}{gap:20pt}{empty}"]
```

A template has the syntax and the fields of `rows`: widths and alignment words (`{group:99pt:right}`), `{gap:20pt}`,
conditional groups, character styles, and the fields of the metadata, `{part.x}`, and `{theme.x}`. `{group}` is the
heading of the group and the new field `{empty}` is its `empty` text, with its own fields filled in and its character
styles taken off. The example prints `Approver:` ending in the label column of the signers and `N/A: none` at the
column where their signing lines start, in the row style, with the `row-gap` between two templates, and the group stays
whole on one page (and on the continuation pages of a layer it stands in the box, like a signer). A group with
`show-empty: false` is still left out.

An empty group is never asked for a signature: a `{signature-line}` or `{date-line}` in `empty-rows` is left out and
reported (`PM0032`), and no anchor and no PDF signature field is written for the group. A field that only a signer has
(`{name}`, `{role}`, `{company}`, `{index}`, `{n}`) has no value there and is reported (`PM0015`: a note, and a
warning in a strict build; write `{name|}` for an optional field), and `{empty}` in the `rows` of a signer is reported
with `PM0015`, because it is a field of `empty-rows` only. These names are reserved: a key of the metadata with the
same name (`empty` in `rows`, `index` or `n` in `empty-rows`) neither gives the field a value nor satisfies the check,
so `PM0015` is reported anyway (a warning in a strict build) and the field shows nothing; a default
(`{index|-}`) is used and is not reported. A malformed width or alignment word is `PM0016`, as in
`rows`. The key is ignored by the table layout, and a theme without it (and a layer without it) prints the empty text as
one paragraph, as before; the `align` and `inset` of `empty-text` do not apply to a group that has `empty-rows`. A group
that has no signers and shows nothing at all (blank `empty` text with its heading hidden) adds no page that holds only
the title of the layer, with or without `empty-rows`.

## E-Signature Anchors

An e-signature service such as DocuSign finds the place to put a signature field by searching the document for a piece
of text, called an anchor. PrintMark writes one anchor on the signature line and one on the date line of every signer,
as invisible text: by default `\s1\` and `\d1\` for the first signer, `\s2\` and `\d2\` for the second, in white 3 point
text. The anchors cost nothing on paper, and they are text of the file, so a search in a PDF reader finds them. The
`anchors` key of the theme configures them:

```yaml
signatories:
  anchors: {enabled: true, signature: '\s{n}\', date: '\d{n}\', color: "#FFFFFF", size: 3, offset-x: 0, offset-y: 0}
```

| Key | Meaning | Default |
| ------------ | ---------------------------------------------------------------------------------------- | --------- |
| `enabled` | `false` writes no anchors | `true` |
| `signature` | The anchor of the signature line | `\s{n}\` |
| `date` | The anchor of the date line; `none` writes no date anchor | `\d{n}\` |
| `color` | The color of the anchor text; keep it equal to the paper so it stays invisible | `#FFFFFF` |
| `size` | The size of the anchor text in points, 0.5 to 72 | 3 |
| `offset-x` | How far the anchor starts right of the start of the line, in points, -200 to 200 | 0 |
| `offset-y` | How far the baseline of the anchor is below the top of the line, -200 to 200 | 0 |

In a pattern, `{n}` is the number of the signer over all groups, `{group}` is the id of the group, and `{index}` is the
place in the group, from one. Nothing else in the pattern is changed, so the backslashes are literal. Write a pattern
that contains backslashes in single quotes in YAML, as above, because a double-quoted string reads a backslash as an
escape. A part or layer may switch the anchors on or off with its own `anchors` key.

## Empty Signature Fields

The `signature-fields` key writes an empty PDF signature field on every signature line, so a document can be signed
later with any tool that signs PDF forms. The fields are tagged as form elements so assistive technology reaches them.
They are off by default:

```yaml
signatories:
  signature-fields: {enabled: true, name: "Signature{n}", height: 22}
```

| Key | Meaning | Default |
| -------- | ----------------------------------------------------------------------------------------- | ------------- |
| `enabled` | `true` writes a field for each signer | `false` |
| `name` | The name of the field, with the placeholders `{n}`, `{group}`, and `{index}` | `Signature{n}` |
| `height` | The height of the field above the line in points, 1 to 200 | 22 |

A name that is used twice is reported (`PM0032`), and the second field is left out. A field that has no appearance is
not allowed in a PDF/A file for every visible field, so a document with `pdfa` and `signature-fields` is an error
(`PM0032`): the tool and the library write no PDF file, because a file that claimed PDF/A and carried the fields would
not conform. Choose one of the two.

## Revision History

A part of `kind: revisions` prints the revision history as a table, built from the list `revisions` of the metadata:

```yaml
metadata:
  revisions:
    - {version: "3.3.0", date: 2026-10-27, description: Moves the build to the pinned toolchain., author: T. Brown}
    - version: "3.4.0"
      date: 2026-11-30
      description: |
        Release candidate accepted by the change control board.
        Fixes the intermittent loss of the serial link.
      author: R. Delacroix
parts:
  - {id: revisions, kind: revisions, start: next}
```

```yaml
parts:
  - {id: contents, kind: toc}
  - {id: body, files: [guide.md], start: next}
  - {id: history, kind: revisions, start: next, toc: false}
```

The heading of the part ("Revision History" by default) is listed in the table of contents like any heading. With
`toc: false` on the part it is left out of the contents, while the part is still in the document, with its place in the
bookmarks. The same key works on a `signatories` part and on a `content` part.

The heading is a level-1 heading drawn with `h1`. The style `revisions-title` gives it a look of its own, for example
centered and black while the chapters stay left and colored; it starts from `h1`, so a theme states only what differs
(see *The Title of a Generated Part* in *Themes*). The heading keeps its place in the tags, the bookmarks, and the
contents.

A document that has no revisions yet prints the heading and the text of the `empty` key on a page of its own. To leave
that page out, write `show-empty: false` on the part:

```yaml
parts:
  - {id: history, kind: revisions, start: next, show-empty: false}
  - {id: body, files: [guide.md], start: next}
```

When the document has no revisions (no `revisions` key, or an empty list), the part is omitted entirely: it has no page,
no heading, no entry in the table of contents, and no bookmark, and the page count, `{pages}`, and the page numbers of
the later parts follow the pages that remain. As soon as there is one revision (also one that `--meta` or the host
adds), the part is printed as usual. The default is `true`, which keeps today's page with the text for no revisions. The
key is valid on `revisions` parts only; on any other kind it is an error (`PM0012`) that names the kind.

An entry is a map of keys, or a plain text, which is taken as the description. A description with several lines keeps
its line breaks inside the cell. The table is an ordinary table of the document, so the style `table` decides the look,
and the header row repeats on every page that continues it. The `revisions` key of the theme controls the rest:

| Key | Meaning | Default |
| ------------ | --------------------------------------------------------------------------- | ----------------------- |
| `title` | The heading of the part; the `title` key of the part replaces it | `Revision History` |
| `key` | The metadata path of the list | `revisions` |
| `columns` | The columns, each with `field`, `header`, `width`, and `align` | version, date, description, author |
| `empty` | The text when the document has no revision | `No revisions recorded.` |
| `newest-first` | `true` prints the last entry of the list first | `false` |

```yaml
revisions:
  title: Revision History
  newest-first: true
  columns:
    - {field: version, header: Revision, width: 11}
    - {field: date, header: Date, width: 15}
    - {field: description, header: Description, width: 54}
    - {field: author, header: Author, width: 20}
```

## Attachments

A PDF file can carry other files inside it. PrintMark embeds them as associated files, so the sources travel with the
document: a reader can extract the Markdown that a PDF file was built from, and an auditor can read the theme that gave
it its look. The `attachments` key of the project chooses what to embed:

```yaml
attachments:
  sources: true
  project-files: true
  relationship: source
  files:
    - data/requirements.csv
    - {path: docs/notes.txt, name: notes.txt, description: Build notes, media-type: text/plain, relationship: supplement}
```

| Key | Meaning |
| --------------- | ------------------------------------------------------------------------------------------ |
| `sources` | `true` embeds every Markdown source file of the document |
| `project-files` | `true` embeds the project file, and every theme file that was applied |
| `relationship` | How the sources and project files relate to the document; default `source` |
| `files` | Extra files: a path, or a map with `path` and optional `name`, `description`, `media-type`, `relationship` |

The relationships are `source`, `data`, `supplement`, `alternative`, and `unspecified`. An extra file that gives none
has the relationship `supplement`. The media type comes from the extension of the name (`.md` is `text/markdown`,
`.yaml` is `application/yaml`, `.json`, `.txt`, `.csv`, `.xml`, `.png`, `.jpg`, and `.pdf` are known, and anything else
is `application/octet-stream`).

The name of an embedded file is its path with forward slashes, relative to the folder of the project file when the file
is inside it (for plain Markdown files given with `--attach-sources`, relative to the folder that holds all of them),
and without `..` or a drive, unless you give a `name`. A file that is not inside that folder is named with just its file
name. This holds also for a path that reaches the file through `..`: `../other/n.txt` from a project in `docs/` is named
`n.txt`, and `../docs/sub/x.txt` is named `sub/x.txt` because it comes back into the project folder, whichever folder
you start the build in. The name never depends on the folder in which you start the build. Two attachments may not have
the same name (two files `n.txt` in different folders outside the project folder do, so give one of them a `name`):
that is an error (`PM0012`), and so is a `name` that is empty, rooted, has an empty, `.`, or `..` part, or contains `:`
or a control character. A file that cannot be read is an error. The Markdown sources are embedded as UTF-8 text with the
description "Markdown source". `--attach-sources` on the command line embeds the sources for any project, and also for
plain Markdown files, and overrides `sources` of the project; `project-files` and `files` are set in the project only.

Every attachment carries the same fixed date as the PDF file, so the output stays reproducible: the date is
`--creation-date`, else `SOURCE_DATE_EPOCH`, else the `date` metadata, else 1970-01-01 (`PM0033`), see *PDF Output*.
Because the names of the attachments do not depend on the folder in which the build runs, the same project gives the
same PDF file from any folder.

### Attaching from Code

A program that uses the library can also attach files that it holds in memory, with `CompileOptions.Attachments` (a list
of `AttachmentSource`); this is not a project key and not a command-line option. The file gets the Markdown sources
first (when they are attached), then the files of the project, then that list in list order, and the first file that
has a name keeps it: an entry whose name is taken, whose name is not a relative path of names, or whose media type is
not `type/subtype` is left out and reported as `PM0058` (an error by default), while the PDF file is still written.
`AttachSources = false` does not switch the list off, and every entry gets the same fixed date as the PDF file. See
*Attach Data from Memory* in *Library Usage*.
