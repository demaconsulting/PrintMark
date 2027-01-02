---
title: Custom properties
summary: Named facts in the PDF that programs read.
tags:
  - authoring
  - project
  - hosting
see-also:
  - metadata
  - metadata/fields
  - pdfa
  - project/api
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that writes two facts; the document number is expanded from the metadata.
    content: |
      printmark: 1
      strict: true
      metadata:
        title: Quality Record
        docnumber: QR-2026-014
        custom-properties:
          values:
            DocNumber: "{docnumber}"
            Revision: "B"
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
A custom property is a named fact about the document that a program reads back without parsing its
text: a document number, a revision, a digest. The project [[#project]] writes two, and [[#record]]
is the document. A fact is written to the XMP metadata of the file, in a namespace, and can be
copied to the Info dictionary.

## The block

The metadata key `custom-properties` (front matter, `metadata-files`, project `metadata`, or a host override) has:

- `values`: the facts, name to text. A value is a field template like `pdf-title`, so `{docnumber}` and `{theme.name}`
  expand, `{{` and `}}` are literal braces, and the text is not trimmed. A list or a map is an error.
- `namespace`: an absolute URI (default `https://github.com/demaconsulting/PrintMark/ns/properties/1.0/`).
- `prefix`: the XMP prefix (default: the lower-case product name); a reader finds a fact by namespace and name.
- `info`: `true` also copies the facts to the Info dictionary (default `false`; only `true` and `false` are booleans).

## A host

`CompileOptions.CustomProperties` gives literal facts (never expanded), and `CustomPropertyNamespace`,
`CustomPropertyPrefix`, and `CustomPropertiesInInfo` set the rest, see
[[project/api]]. The host wins fact by fact: a host fact replaces a content fact of the same
name, and a host name that is not valid still keeps the content from supplying it. A later front
matter file beats an earlier one, and a host can set a fact with the metadata override
`custom-properties.values.Digest`.

## Names and limits

A name is an XML name without a colon (letters, digits, `.`, `-`, `_`, not starting with a digit) of at most 127
UTF-8 bytes; a value has at most 4,096 characters and no control character; at most 256 facts are written (the first
256 by ordinal name). Facts are written in ordinal order, so the same facts give the same bytes. An Info key is also
not one of `Title`, `Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate`, `ModDate`, and `Trapped`.

## Info and PDF/A

XMP always has the facts, and it is valid in PDF/A-3 (see [[pdfa]]). The Info copy is off by
default; PDF/A-4 allows only `/ModDate` there, so for that level the copy is skipped and XMP keeps
the fact. The facts are written before any signature, so a file that is signed afterwards keeps
them.

## Diagnostics

`PM0059` (error): a name, value, template, namespace, prefix, `info`, or count is not valid; the fact is left out and
the file is still written. `PM0060` (warning, error in strict): a copy cannot go to Info; XMP has it. An unknown key of
the block is `PM0013`. A `{field}` without a value is a `PM0059` error here. See [[errors/codes]].
