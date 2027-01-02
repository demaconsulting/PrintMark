---
title: Determinism
summary: The byte-for-byte guarantee and the options that fix it.
tags:
  - hosting
  - project
see-also:
  - project/api
  - pdfa
  - attachments
  - files
examples:
  - name: fixed
    kind: snippet
    language: csharp
    save-as: fixed.cs
    description: Options for a file that a host can store and seal, the same on every runtime and machine.
    content: |
      var options = new CompileOptions
      {
          CreationDate = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero),
          ModificationDate = new DateTimeOffset(2026, 3, 2, 8, 30, 0, TimeSpan.Zero),
          DocumentId = "0123456789ABCDEF0123456789ABCDEF",
          CompressStreams = false
      };
      var pdf = new PrintMarkCompiler(options).Compile(sources, out _);
---
PrintMark reads no clock, user, machine name, time zone, culture, working folder, or random number, and it uses no
thread timing. The PDF file is written in a fixed order: the objects, the subset fonts, and the named destinations
follow the content, never a file path.

## The guarantee

The same input and options give the same bytes when all of these are the same:

- **The PrintMark version, with the package versions it was built with.** The producer text carries the version, so two
  versions never write the same file, and a new version may change the output. Upgrading PdfKit, Fonts, Markdig, or
  CanvasNet yourself changes the inputs too.
- **The .NET runtime, when `CompressStreams` is true** (the default). The runtime compresses the streams, and two builds
  of it can produce different bytes for the same content. With `CompressStreams = false` the file is also the same on
  every runtime.
- **The fonts.** The bundled fonts and the fonts of `CompileOptions.FallbackFonts` are embedded as subsets and are part
  of the guarantee. `UseSystemFonts` reads the
  fonts of the machine (see `PM0046`), so it is outside the guarantee.
- **The offset of a date.** A date is kept with its offset from UTC: the same instant with another offset is a different
  file.

The operating system does not matter: the result is the same on Windows, Linux, and macOS (the tests pin the bytes of an
uncompressed file on all three). The processor is not part of the claim.

## What sets the fields

| Field | Default | Option |
| --- | --- | --- |
| Creation date | none (PDF/A or attached sources: the `date` metadata, else 1970-01-01 and `PM0033`) | `CreationDate` |
| Modification date | the creation date | `ModificationDate` |
| File identifier, first part | derived from the content | `DocumentId`: 32 hexadecimal digits |
| File identifier, second part | derived from the content | none |

The identifier of a file has two parts. The first is the permanent part that a host can keep for a document across
revisions; the second changes with the content, so two files with the same `DocumentId` but other content still
differ. Without `DocumentId` both parts come from the content: the same content has the same identifier and any
change gives a new one. Dates are whole seconds; a modification date needs no creation date.

`CompileOptions` rejects a `DocumentId` that is not 32 hexadecimal digits with an `ArgumentException`. The command-line
tool sets the same fields with options of its own, and its `SOURCE_DATE_EPOCH` variable sets the creation date. A
project file has no key for them, because the dates and the identifier belong to one build, not to a document.

## Checking it

Compile twice and compare the bytes, or compare a hash of the uncompressed file on two machines. If two files differ
although the version, runtime (or `CompressStreams = false`), fonts, and options match, report it as a defect.
