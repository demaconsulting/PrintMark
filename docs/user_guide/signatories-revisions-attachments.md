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
are printed.

### The Signatories Part

A project prints the blocks with a part of `kind: signatories`. The part prints a level-1 heading, which is a
destination for the table of contents and the bookmarks, and then one table per group:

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
the top.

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
| `empty-style` | The style of the text of an empty group | `body` |
| `line` | The line to write on: `color`, `width`, `inset`, `bottom-gap` | `#333333`, 0.75, 4, 7 |
| `repeat-headings` | Whether the heading and column header repeat on a continued page | `true` |
| `anchors` | The e-signature anchors, see below | on |
| `signature-fields` | The empty signature fields, see below | off |

A group has an `id`, which parts and layers use to select it, and these optional keys:

| Key | Meaning |
| ------------ | -------------------------------------------------------------------------------------------- |
| `key` | The metadata path of the list of signers; the default is the `id`; a path such as `signers.legal` works |
| `heading` | The heading of the group; the default is the `id` with a capital letter |
| `empty` | The text when nobody is listed, a field text; the default is `N/A` |
| `show-empty` | `false` leaves an empty group out unless a part or layer names it; the default is `true` |

A column has a `field`, a `header`, a `width`, and an `align`. The `field` is `signature` or `date`, which are lines to
write on, or the key of the signer entry in the metadata (`name`, `role`, `company`, or any other). The `width` is a
relative weight, so `{width: 26}` and `{width: 26%}` are equal, and the `header` defaults to the field with a capital
letter. `align` is `left`, `center`, or `right`. When the columns cannot all be given the width of their longest word,
a warning says that words are broken between characters (`PM0027`).

A name of a style under `group-heading-style` or `empty-style` that the theme does not define is reported once as a
warning (`PM0032`), and the body style is used.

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

A layer does not continue on a next page: rows that do not fit a box with a `height` are left out, so give the box room.
The text of a layer is tagged like the text of a part. Signature lines on a layer have no PDF signature fields.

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
`SOURCE_DATE_EPOCH`, else the `date` metadata, else 1970-01-01 (`PM0033`), see *PDF Output*. Because the names of the
attachments do not depend on the folder in which the build runs, the same project gives the same PDF file from any
folder.
