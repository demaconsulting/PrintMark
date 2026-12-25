---
title: Links
summary: External and relative links, links between files, anchors, and strict mode.
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - project/schema
  - errors/strict
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project of two files with a contents page and a base address for files outside the document.
    content: |
      printmark: 1
      strict: true
      link-base-url: https://example.com/docs/
      metadata: {title: Two Chapters}
      heading-numbers: {enabled: true}
      parts:
        - {id: contents, kind: toc, title: Contents, depth: 2}
        - {id: body, files: [alpha.markdown, beta.markdown], start: next}
  - name: alpha
    kind: source
    language: markdown
    save-as: alpha.markdown
    description: The first file; it links to a heading and a file of the document and to a file outside it.
    content: |
      # Alpha

      See [Storage](beta.markdown#storage), the [whole chapter](beta.markdown), and [Setup](#setup-steps).
      Further reading is in [the extras](extras.markdown), [the samples](../samples/README.md#start), and on the
      [web](https://example.com).

      ## Setup Steps

      Text.
  - name: beta
    kind: source
    language: markdown
    save-as: beta.markdown
    description: The second file; it links back to a heading of the first.
    content: |
      # Beta

      ## Storage

      Back to [Alpha](alpha.markdown#setup-steps).
---
A link is `[text](target)`; autolinks and bare addresses are links too. A `[` that starts no link (`[0, 360)`) is plain
text. The project [[#project]] shows each kind with the files [[#alpha]] and [[#beta]].

## Targets

- An `http`, `https`, or `mailto` address is an external link.
- A heading of the same file: `#setup-steps`. When the file has no such heading and exactly one heading of another file
  of the document has the anchor, the link goes to that heading (Pandoc ids are document-wide); the project key
  `document-wide-links: false` turns this off. If several other files have the anchor, the link text stays without a
  link and `PM0043` names the files and the first one (the one Pandoc picks); write `file.md#anchor` to choose one.
  A Pandoc project takes the first with `x-printmark: {anchors: first}`, see [[project/pandoc]].
- A file of the document, optionally with a heading: `beta.markdown#storage`. A file without a heading name links
  to its first heading. The path is relative to the file that holds the link, and a `?query` is dropped.
- A file outside the document: the project key `link-base-url` plus the relative path and the heading, which makes a web
  address. The path is resolved against the base address as a relative reference, so `../` steps up from it (with
  `https://example.com/docs/`, `../samples/README.md` is `https://example.com/samples/README.md`), whether or not
  the file exists; it is never opened. Without `link-base-url` it is `PM0006`.
- An empty target, one with another scheme, one that starts with `/` or `\`, a drive letter, or the project folder
  itself is `PM0006`, also when written with percent escapes (`%2F`, `%3A`).

## Anchors

A heading anchor is its text in lower case: letters, digits, `_`, and `-` are kept, spaces and tabs become `-`, and
anything else is dropped. Runs of `-` are not merged, and an empty result is `heading`. A repeated anchor gets
`-1`, `-2`, and so on in document order. A custom `{#id}` replaces the anchor, and the automatic one still works as
an alias. A heading is found by its exact anchor, then by the automatic anchor, then ignoring case. A class in the
same braces (`{#id .appendix}`, see [[navigation]]) is not part of the heading text or its anchor.

## Diagnostics

- `PM0006` (warning): the target cannot be linked; the text is written without a link.
- `PM0028` (warning): the heading does not exist, or the file has no heading to link to.
- `PM0043` (warning): the anchor is in no heading of the file and in headings of several other files; `PM0028` is
  reported for it too.
- Both are errors when the project is strict, so a build that must have working links sets `strict: true`.
- `PM0010` (warning): a link could not be written into the PDF because its destination or address is not valid.

A reference that prints a number (`@fig:a`, `@sec:a`) is a link too, see [[markdown/references]]; `{#sec:a}` is
the custom anchor of a heading that it uses.
