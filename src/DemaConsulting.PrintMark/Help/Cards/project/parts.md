---
title: Parts
summary: The kinds of parts of a document and the keys of each kind.
tags:
  - authoring
  - project
see-also:
  - project/schema
  - markdown
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project with a cover, a contents page, a list of tables, and two chapters that each start a page.
    content: |
      printmark: 1
      strict: true
      metadata:
        title: Pump Manual
        author: A. Writer
      heading-numbers: {enabled: true, depth: 2}
      parts:
        - {id: cover, kind: cover}
        - {id: contents, kind: toc, title: Contents, depth: 2, start: next}
        - {id: tables, kind: list-of-tables, title: Tables}
        - id: chapters
          files: [setup.markdown, repair.markdown]
          each-file: true
          start: next
        - {id: annex, files: [torques.markdown], start: next, appendix: true}
  - name: setup
    kind: source
    language: markdown
    save-as: setup.markdown
    description: The first chapter file; it has a captioned table.
    content: |
      # Setup

      Mount the pump on a flat base.

      | Step | Torque |
      |---|---|
      | Base bolts | 20 Nm |

      Table: Bolt torques
  - name: repair
    kind: source
    language: markdown
    save-as: repair.markdown
    description: The second chapter file.
    content: |
      # Repair

      Replace worn seals every year.
  - name: torques
    kind: source
    language: markdown
    save-as: torques.markdown
    description: The appendix file; its level-1 headings are lettered by the part.
    content: |
      # Torque values

      ## Base bolts

      Tighten to 20 Nm.
---
A document is a list of parts. Each part has a `kind`, an `id` (a part without one is named `part-N`, and ids are
unique), and keys that depend on its kind; a key that is valid only for another kind is a `PM0012` error, and an
unknown key is `PM0013`. A document needs at least one `content` part.

## Kinds and their keys

The page keys are `template`, `first-template`, `start`, `run`, and `restart`.

| Kind | Keys besides `id` and `kind` |
| --- | --- |
| `content` (default) | The page keys, and `files`, `each-file`, `numbered`, `toc`, `appendix` |
| `cover`, `back-cover` | `template` and `run` only |
| `toc` | The page keys, `title`, and `depth` |
| `list-of-figures`, `list-of-tables` | The page keys and `title` |
| `signatories` | The page keys, `title`, `groups`, `anchors`, `signature-fields`, `toc` |
| `revisions` | The page keys, `title`, `toc`, and `show-empty` |

## Values and defaults

- `files`: paths or patterns, required for a `content` part; an entry can be a map for a code, text, or picture file,
  see [[project/typed-files]]. With `each-file: true` (default `false`) every file
  becomes its own part with the ids `{id}-1`, `{id}-2`, and so on; `restart` then applies to the first file only.
- `start`: `any` (default), `next` (a new page), `recto` (a right-hand page), or `verso` (a left-hand page).
- `run`: the page run to join (default `main`); `restart: true` (default `false`) starts the numbering again.
- `numbered`: `false` leaves the headings of a content part unnumbered (default `true`).
- `appendix`: `true` makes the headings of a content part appendices, lettered A, B, C with sub-levels A.1 (default
  `false`); the letters go on from part to part, and the prefix "Appendix" is a theme setting, see
  [[theme/headings]]. It needs heading numbers: with `numbered: false` or heading numbers off it is reported as
  `PM0042`.
- `toc`: `false` leaves the part out of the contents but keeps its bookmarks (default `true`); cover, back-cover,
  contents, and list parts cannot have it.
- `show-empty` (revisions parts only): `false` leaves the part out when the document has no revisions: no page, no
  heading, no contents entry, no bookmark, and the page count and `{pages}` follow (default `true`, which keeps the
  page with the text for no revisions). A part with at least one revision is always kept; any other kind cannot have
  the key. See [[revisions]].
- `depth` (contents parts only): 1 to 6; the order is the part, then the project `toc`, then the theme, default 3.
- `template`, `first-template`: names of page templates of the theme; an undefined name is `PM0023`, and a first-page
  template whose content width differs from the part template is `PM0021`.
- `title`: the heading of a contents, list, signatory, or revision part.

## Generated parts

The contents and the lists hold only what the document has: headings up to the depth, and captioned figures and
tables. An empty one is reported as `PM0030` information. Signatory blocks and revision histories are generated from
metadata; the example [[#project]] needs no theme, and the chapter files are [[#setup]] and
[[#repair]]; the last part is an appendix, [[#torques]].
