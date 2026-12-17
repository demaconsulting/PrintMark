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
              left: "{title|Untitled}"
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
- Write `\{{` for a literal `{` and `}}` for a literal `}`.
- There is no prefix for metadata and no date format: `{date}` is just the metadata key `date`.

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
warning, and the constant wins.
