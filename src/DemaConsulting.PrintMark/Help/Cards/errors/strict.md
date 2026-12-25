---
title: Strict mode
summary: 'What strict mode changes: which warnings become errors, and which diagnostics it leaves alone.'
tags:
  - diagnostics
  - hosting
see-also:
  - errors
  - errors/codes
  - project/schema
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project; a broken link or an unknown key in it would fail the build.
    content: |
      printmark: 1
      strict: true
      metadata: {title: Handbook}
      files: [handbook.markdown]
  - name: handbook
    kind: source
    language: markdown
    save-as: handbook.markdown
    description: A document whose links all resolve.
    content: |
      # Handbook

      See [the setup](#setup) first.

      ## Setup

      Unpack the box.
---
Strict mode is for builds that must be clean, such as a release or a pull request check. A project turns it on with
`strict: true`, and a host can turn it on for any project. The project [[#project]] is strict, and its document
[[#handbook]] passes because its links resolve.

## What becomes an error

- Every warning found while loading the project, its metadata, and its themes: `PM0013` (unknown key), `PM0017`, the
  `PM0012` warnings (a pattern that matches no file, a broken front matter block), `PM0037` (a
  metadata override with a list index that cannot be applied), and `PM0015` for a field without a value in the `output`
  file name of the project.
- `PM0006` and `PM0028`: a link that cannot be resolved. `PM0043` (an anchor that several other files have) is the same
  kind of finding and is an error too.
- `PM0050`: text that looks like a Pandoc simple, headerless, or multiline table but fits none of the forms. It is
  written as text, so a strict build must not publish it where a table was meant.
- `PM0002`: an image that is not drawn and is written as its alt text (a remote or empty address, or an image in a table
  cell, a heading, a caption, a line block, or a link). The picture is lost, so a strict build must not publish the
  document without it.
- `PM0019`, `PM0024`, and `PM0025`: an image that is missing or cannot be read: the picture of a figure (the line
  `[Image: ...]` takes its place) or the image of a page layer such as a cover logo. A file that a picture links to and
  the file scope refuses is also `PM0024`. They are found while the pages are
  laid out, and the compiler makes them errors, so a strict build cannot publish a document with a missing picture.
- `PM0026`: a diagram or chart that cannot be drawn (an error in its source, or a data file or include that is missing
  or refused by the file scope or resolver, with the reason in the message), so that its source is shown as code. The
  compiler makes it an error, so a strict build cannot
  publish a chart that is missing its drawing.
- `PM0035`: a character that no font has (the `?` takes its place; reported once for each distinct code point). It is
  found while the pages are laid out, and the
  compiler makes it an error, so a strict build cannot publish a document with a missing glyph.
- `PM0038`: a diagram or SVG picture that is drawn as pixels instead of vector graphics (a pattern, a mask, an image
  that is a file, or another feature the vector drawing cannot show exactly, too many operations, or a diagram that
  cannot be drawn as vectors). The picture is complete, but a vector drawing was lost, and a strict build must not hide
  that. A filter on one element is only a note (`PM0026`, information).
- `PM0044`: an option of a picture that does nothing (an attribute that nothing reads, or one that the kind of picture
  does not use, such as `theme=dark` on a PDF page). The picture is drawn without it, so a strict build must not publish
  a picture that differs from what was asked for.
- `PM0045`: a TeX equation that is shown as its source instead of drawn (a syntax error, an unsupported command, a
  character that no font has, or too much TeX), in any place that lays out text. The equation is lost, so a strict
  build must not publish it. Math in the bookmarks or the title is plain text and reports nothing, and neither does a
  document with `canvasnet-math: false`.
- `PM0022`: text that does not fit the box of a text layer and is clipped, and a signatory block that is taller than a
  page and cannot be placed whole. They are found while the pages are laid out, and the compiler makes them errors, so a
  strict build cannot publish clipped text or a signer block that had to be split. (Signers that do not fit the box of
  a signatories layer are not reported: they continue on the next page.)
- `PM0034`: a finding of the PDF/A check.
- `PM0039`, `PM0040`, and `PM0041`: a cross-reference to a label that does not exist, a label that is used twice, and
  a reference to a target without a number. They are found while the pages are laid out, and the compiler makes them
  errors, so a strict build cannot publish a `Figure ??`.

## What changes level without becoming an error

`PM0015` (a field without a value) is information normally and a warning in strict mode when a header, a footer, or
another page layer reads it. It is not an error there, so a header that reads an optional field does not fail a strict
build. Only the `output` file name of a project, which is expanded while the project loads, makes it an error.

## What stays as it is

Other warnings found while laying out the pages stay warnings: `PM0027`,
`PM0029`, `PM0031`, `PM0036`, and `PM0042`. Raw HTML (`PM0003` and `PM0004`) stays a warning too, because its text is
kept and shown. Information stays information (for example the notes of a diagram renderer, `PM0046`, an installed font
that was used, and `PM0051`, a Pandoc
attribute that PrintMark does not support and drops). A host that must fail on
these checks the result for warnings itself.

## Even when the project is unusable

Strict applies even when the project file cannot be read completely: the flag is read from the raw file first. The
result then has errors instead of warnings and nothing is compiled.
