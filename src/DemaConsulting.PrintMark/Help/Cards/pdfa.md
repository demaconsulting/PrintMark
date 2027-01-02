---
title: PDF/A
summary: The PDF/A-3 claim of the file, what it checks, and when it is refused.
tags:
  - authoring
  - project
  - hosting
see-also:
  - attachments
  - signatures
  - metadata
  - errors/strict
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that claims PDF/A-3u and sets the document date.
    content: |
      printmark: 1
      strict: true
      pdfa: a3u
      metadata:
        title: Quality Record
        author: A. Writer
        date: 2026-02-01
      files: [record.markdown]
  - name: record
    kind: source
    language: markdown
    save-as: record.markdown
    description: The text of the document.
    content: |
      # Quality Record

      All checks passed.
---
PDF/A is the family of formats for long-term storage. PrintMark can write PDF/A-3, the level that allows
attachments, see [[attachments]]. A host can attach files from memory (`CompileOptions.Attachments`).
The project [[#project]] asks for it, and [[#record]] is the
document.

## The key

`pdfa` in the project is `none` (the default), `a3a`, `a3b`, or `a3u`, written in lower case. A host can set the level
in its options, and that beats the project. With `none` the file makes no PDF/A claim. The PDF/UA marker, the tagged
structure, and the embedded fonts are always present, so they do not depend on the key.

## What it means

The claim is checked by the PDF writer after the file is built, but it is a check and not a full validator: it finds
what the writer can see, and a validator of your own may still find more. Each finding is a `PM0034` warning, an
error in strict mode.

## Custom properties

Named facts from the `custom-properties` metadata are written to XMP, which is valid PDF/A-3, see
[[metadata/properties]]. Their copy in the Info dictionary is skipped for PDF/A-4 (`PM0060`).

## Date

A PDF/A file needs a creation date, and the compiler never reads the clock. The date is the date that the host sets,
else the metadata `date` (read as UTC), else 1970-01-01 with the information `PM0033`. Set `date` in the metadata, see
[[metadata]].

## Signature fields

A PDF/A file cannot hold empty signature fields, as they have no appearance. A PDF/A level together with
`signature-fields` is a `PM0032` error: the file is written without the PDF/A claim and the result is not a success.
Turn off one of the two, see [[signatures]].

## Diagnostics

- `PM0034`: a finding of the PDF/A check (an error in strict mode); fix what the message names.
- `PM0033` (information): the document date is missing, so 1970-01-01 is recorded.
- `PM0032` (error): the PDF/A level is combined with visible signature fields.
- `PM0012`: a value other than `none`, `a3a`, `a3b`, or `a3u`.
