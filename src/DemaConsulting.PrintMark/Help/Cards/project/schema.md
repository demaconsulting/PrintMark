---
title: Project keys
summary: Every top-level key of a project file, its values, defaults, paths, and strictness.
tags:
  - authoring
  - project
see-also:
  - project/parts
  - metadata
  - errors/strict
  - theme
  - limits
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project with numbered headings, a contents page in lower-case Roman numbers, and a body part.
    content: |
      printmark: 1
      output: "build/{title}.pdf"
      language: en-GB
      strict: true
      metadata: {title: Field Guide, author: A. Writer}
      heading-numbers: {enabled: true, depth: 3}
      toc: {depth: 2, title: Contents}
      page-runs:
        front: {style: lower-roman}
        main: {style: arabic, start: 1}
      parts:
        - {id: contents, kind: toc, run: front}
        - {id: guide, files: [guide.markdown], start: next, run: main, restart: true}
  - name: guide
    kind: source
    language: markdown
    save-as: guide.markdown
    description: The one Markdown file of the project.
    content: |
      # Field Guide

      ## Boots

      Wear sturdy boots.

      ## Maps

      Carry a paper map.
  - name: shorthand
    kind: snippet
    language: yaml
    save-as: shorthand.yaml
    description: The shorthand for one part of files, used when a document needs no cover or contents page.
    content: |
      printmark: 1
      files: [intro.md, usage.md]
---
A project file is a YAML map. Booleans are the plain words of the YAML 1.2 Core schema (`true`, `True`, `TRUE`,
`false`, `False`, or `FALSE`), and whole numbers are plain decimal integers with an optional sign (`3`, `+3`);
`yes`, `"true"`, and `"3"` are errors. A key that PrintMark does not know is the warning `PM0013` with a hint
such as "Did you mean 'output'?"; keys that start with `x-` are free for your own data. The example
[[#project]] uses most of the keys below, with the file
[[#guide]]. A document that needs only files can use the short form [[#shorthand]].

## Keys

| Key | Value and default |
| --- | --- |
| `printmark: 1` | Required, at the top level of the map (it need not be the first line): the version of the format. |
| `output` | Output path template with fields such as `{title}`; a field with no value is an error. None by default. |
| `language` | A language tag such as `de-DE`; default `en-US`. |
| `metadata-files`, `metadata` | Metadata files and an inline map, see [[metadata]]. |
| `theme`, `overrides` | Theme files (in order) and a partial theme that is applied last. |
| `resource-path` | Folders searched for images and fonts after the folder of the file. |
| `heading-numbers` | `enabled` (default `false`) and `depth` 1 to 6; a theme also has `format`, `gap`, `appendix`. |
| `page-runs` | Page numbering runs by name: `style`, `start`, `blanks`, `prefix`. |
| `layout` | `first-page-side`: `recto` (default) or `verso`. |
| `strict` | `true` or `false` (default). See [[errors/strict]]. |
| `severity` | Codes to `info`, `warning`, `error`; cannot lower below host strict: [[errors/severity]]. |
| `link-base-url` | An absolute `http` or `https` address with no `?` and no `#`, see [[markdown/links]]. |
| `document-wide-links` | `true` (default) or `false`, see [[markdown/links]]. |
| `toc` | `depth` 1 to 6 and `title` for every contents part that sets none. |
| `pdfa`, `attachments` | PDF/A level (`none`, `a3a`, `a3b`, `a3u`) and files to embed. |
| `parts` or `files` | The content, see [[project/parts]]; use one, never both. A file may be typed. |

In a Pandoc defaults file, the key `x-printmark` holds these keys as a frame (the version key is not needed, and `parts`
and `files` are optional there), next to the reserved keys `base` and `project`; see [[project/pandoc]].

## Paths and output

A path is relative to the folder of the project file; `${.}` is the folder of the file that holds it. A path with `*`,
`?`, or `[` is a pattern, matched in ordinal order. A pattern that matches nothing is a `PM0012` warning, and an input
listed twice is a `PM0012` error. The output template may name metadata (`{title}`) and theme constants
(`{theme.name}`), but no page field such as `{page}`. Each value is cleaned for a file name. A rooted path, a path with
`..` or `:`, and an output that is also an input are errors. A host's `Output` is used as written. Its `OutputDirectory`
(never with `Output`) replaces the project folder: the expanded template is joined to it (no `output` is a `PM0012`
error). It is a host path, so it may lie outside a contained scope and need not exist.

## Page runs

A run numbers pages: `style` is `arabic` (default), `lower-roman`, `upper-roman`, `lower-alpha`, or `upper-alpha`;
`start` is 1 to 100000; `blanks` is `count` (default) or `skip`; `prefix` is text such as `A-`. The run `main` always
exists. A part joins a run with its `run` key, and the printed numbers are also the labels of the PDF pages.

## Layers of a theme

The page style is the built-in theme, then each project theme file (after the themes it extends, up to
{{maxExtendsDepth}} levels), then the host's theme files and the themes that the host gives as text, then
`heading-numbers`, then `overrides`, then the host's
options for page size, justification, and numbering.

## Strict and the YAML rules

A strict project (`strict: true`, or strict set by the host) turns every warning found while loading into an error;
information stays information. The YAML reader reads strict YAML 1.2 with the Core schema, and nothing of YAML 1.1:
`yes`, `no`, `on`, `off`, and `0777` are plain text, and `<<` is not a merge. It accepts text of at most
{{yamlMaxChars}} characters, nesting of at most {{yamlMaxDepth}} levels, and at most {{yamlMaxNodes}} nodes (a node
that an alias repeats counts each time). Anchors and aliases are allowed within these limits. It rejects tags, merge
keys, empty values, `null` and `~`, duplicate keys, an alias of an unknown anchor, and a second document that has
content. Every value is text, and `none` means deliberately empty. Problems are `PM0012` errors that name the file
and line.
