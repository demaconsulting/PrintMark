---
title: Fields
summary: The syntax of fields such as {title} in headers, footers, and templates, and the fields that exist.
tags:
  - authoring
  - design
see-also:
  - metadata
  - metadata/constants
  - theme/header-footer
  - signatures
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: brand.theme.yaml
    description: A theme whose header and footer read fields, with defaults for the optional ones.
    content: |
      printmark-theme: 1
      page-templates:
        default:
          header:
            all:
              left: "{title|Untitled}{? Rev {docrev}}"
              right: "{author.0.name|}"
          footer:
            all:
              center: "Page {page} of {pages}"
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project that applies the theme and supplies the fields it reads.
    content: |
      printmark: 1
      strict: true
      theme: [brand.theme.yaml]
      metadata:
        title: Pump Manual
        author: [{name: A. Writer}]
      files: [a.markdown]
  - name: text
    kind: source
    language: markdown
    save-as: a.markdown
    description: The text of the document.
    content: |
      # Pump Manual

      The header and the footer of every page show fields.
---
A field is a name in single braces inside a text that a theme or a project reads: a header or footer cell, a layer, a
signatory row, a revision column, or an output template. The theme [[#theme]] reads fields in its header and
footer, the project [[#project]] supplies them, and [[#text]] is the document.

## Syntax

- `{title}` reads the metadata key `title`. A dotted path reads into maps (`{company.name}`) and a number picks a list
  item (`{author.0.name}`). A star matches any key or item (`{author.*.name}`), and a list or map expands to its
  text values joined with a comma and a space.
- `{name|default}` uses the default when the value is missing or empty; `{name|}` says that empty is fine.
- `{? text {name}}` is a conditional group: the whole group, its literal text included, is left out when every field in
  it is empty or missing, and written otherwise. See *Conditional groups* below.
- Write `\{{` for a literal `{` and `}}` for a literal `}`.
- A signatory row also has `{group}` (the group heading), `{index}`, and `{n}`; see [[signatures]].
- There is no prefix for metadata and no date format: `{date}` is just the metadata key `date`.

## Conditional groups

`{? ...}` makes a piece of text depend on its fields. `"{docnumber}{? Rev {docrev}}"` reads `TBD00000 Rev B` when
`docrev` is `B`, and `TBD00000` when it is not set, so no dangling `Rev` is printed. The rules:

- The group is left out, literal text included, when every field in it is missing, empty, or has an empty default
  (`{docrev|}`); it is written when any field has a value. A default that is not empty (`{docrev|n/a}`) is a value.
- White space is kept as written: the space after `{?` is part of the group, so write `{? Rev {docrev}}` for a space
  before `Rev`.
- A group with no field has no condition and is always written. The line tokens `{signature-line}` and `{date-line}` and
  `{gap:60pt}` of a signatory row are not fields.
- Filters, defaults, `part.` and `theme.` fields, and the late fields (`{page}`) work inside a group. A span written
  inside the group, as in `{? [Rev ]{.label}{docrev}}`, goes with it.
- A group cannot contain another group, and every group must be closed; both are `PM0016` errors and the group is left
  out. Write `\{{?` for a literal `{?`, and `}}` for a literal `}` inside a group. The text is read from left to right,
  so in `{? a {x}}}` the `}` after the field closes the field, and the `}}` after it is a literal brace and does not
  close the group.
- A field in a group that is left out is never reported as missing; a field in a group that is written is reported as
  before, so write `{name|}` when empty is fine.

The groups work in every place that reads fields: header and footer cells, layer text, `when`, and `src`, the title and
rows of signatories, and the `output` of a project.

## The PDF title

`pdf-title: "{docnumber} {title}{? - {subtitle}}"` sets the PDF title; a title the host gives beats it.

## Line breaks in values

A value may run over several lines where it is printed. Write `<br>` (also `<br/>` or `<br />`, in any case) in it, or
let it hold a line ending: a `|` block scalar, or `\n` in a double-quoted string. The text is broken there, and the
spaces around the break are dropped. `role: "Head of Design <br> Program Office"` prints as two lines in a signatory
row or a header cell. The one line ending that a `|` scalar keeps at its end is dropped, so `role: |` followed by two
lines gives two lines, and a folded or plain value that spans lines is folded into spaces by YAML as before. Only the
values are read this way: a `<br>` in the text of a theme or of a constant is printed as written, and the PDF title
keeps the text of the metadata as it was written.

## Prefixes and late fields

`{theme.name}` reads a constant of the theme, never metadata; see [[metadata/constants]]. `{part.title}` reads a
static value of the current part: its front matter, `chapter`, `file`, and `title`. The late fields exist only
while pages are laid out, so only headers, footers, and page layers can use them:

| Field | Value |
| --- | --- |
| `page`, `page.number` | The printed page label (such as `iv`) and the page number. |
| `pages`, `pages.total` | The pages of the run and of the whole file. |
| `physical-page` | The position of the page in the file. |
| `section`, `section-number` | The text and the number of the current section heading. |
| `part` | The id of the current part. |

## Defaults and diagnostics

A field without a value expands to nothing: `PM0015` information, a warning in strict mode, so give the field a value or
a default. A line whose fields are all empty is dropped, and a cell wider than its box is cut with an ellipsis. A
malformed field (a bad name, a `{` never closed, a `}` without `{`) or a late field in a static place, such as the
output template, is the `PM0016` error. A theme constant that hides a metadata key of the same path is a `PM0016`
warning, and the constant wins. A conditional group inside another group, or one that is never closed, is a `PM0016`
error.
