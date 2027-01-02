# PDF Output

This chapter describes what the PDF file that PrintMark writes contains beyond the pages: the accessibility structure,
the PDF/A identification, the embedded fonts, the document properties, and the promise that the same input gives the
same file.

## Accessibility

Every PDF file that PrintMark writes is tagged. The file records the structure of the document: headings, paragraphs,
lists with their markers, block quotations, code blocks, links with their link annotations, tables with their header
cells, figures with their alternative text, captions, table of contents entries, and signature fields. Page decoration,
such as the header, the footer, rules, quote bars, code backgrounds, and layers that are marked as artifacts, is
recorded as decoration that assistive technology skips. The file also records the title and the language, and shows the
title in the title bar of a PDF reader.

Heading levels in the tags never skip a level and always start at level 1, whatever the Markdown does: a document that
starts with `##`, or goes from `#` to `###`, still gets a valid heading structure, while the visual size of each
heading follows the level written in the source. A picture that has alternative text or a caption is a figure with that
text; a picture that has neither is decoration. A diagram or an SVG picture that is written as vector graphics is inside
its figure, and its text is real text in the embedded fonts, so a reader can select and search the labels (see *Writing
Markdown*). The text colors of the built-in theme keep a contrast of at least 4.5 to
1 against the white paper, and a theme of your own should do the same.

After writing a file, the compiler runs the PDF/UA checker of DemaConsulting.PdfKit over it and reports each finding as
a warning with the code `PM0011`. The checker is not a full PDF/UA validator, so a clean result means that the checks it
makes pass, and not that the file is certified as conforming to PDF/UA. The build of PrintMark itself validates its
sample documents and its own documents against PDF/UA-1 with the independent validator veraPDF, which covers those
documents and does not certify yours. The language that screen readers use is the `language` of the metadata, `en-US`
by default.

## PDF/A-3

PDF/A is a standard for archiving documents. Choose a conformance level with the `pdfa` key of the project, or with
`--pdfa` on the command line, which wins:

```yaml
pdfa: a3u
```

| Level | Meaning |
| ------ | --------------------------------------------------------------------------------------------- |
| `none` | No PDF/A identification; the default |
| `a3b` | PDF/A-3b: the visual appearance can be reproduced |
| `a3u` | PDF/A-3u: level B, plus a Unicode mapping of all text |
| `a3a` | PDF/A-3a: level B, plus a tagged structure and Unicode text |

PrintMark writes the identification and the document-level entries that PDF/A requires, embeds every font, tags the
structure, and records the creation and modification date. Part 3 of the standard allows the associated files that
`attachments` embeds, so a PDF/A-3 file can carry its Markdown sources. A program that uses the library can attach files
that it holds in memory too (`CompileOptions.Attachments`, see *Library Usage*). After writing the file, the compiler
asks the PDF/A checker of DemaConsulting.PdfKit about it and reports each finding as a warning (`PM0034`), or as an
error with `--strict` or in a strict project, in which case no file is written. The checker finds common problems but is
not a full validator. The build of PrintMark itself compiles its sample documents at each level, and its own documents
as PDF/A-3u, and validates them against the PDF/A-3 profile with the independent validator veraPDF; that covers those
documents and does not certify yours.

PDF/A needs a date that is part of the file. PrintMark takes it from `--creation-date`, the `SOURCE_DATE_EPOCH`
environment variable of the tool, or the `date` metadata, for example `date: 2026-11-30`. When none is given, 1970-01-01
is recorded so that the output stays reproducible, and a note says so (`PM0033`). Set a date for a document that people
will keep.

A document that combines `pdfa` with empty signature fields is an error (`PM0032`) and no PDF file is written: the
fields have no appearance, which PDF/A requires of a visible field, so the file could not conform. Turn off `pdfa` or
the signature fields.

## Document Properties

The title, author, subject, keywords, and language come from the metadata, see *Metadata and Fields*, and are written to
The title, author, subject, keywords, and language come from the metadata, see *Metadata and Fields*, and are written to
the document information of the file. The title of the information and of the XMP metadata is the `title`, or the
`pdf-title` template when the metadata has one (such as a document number and a title); the two always agree. The
author, the subject, and the keywords are likewise the `pdf-author`, `pdf-subject`, and `pdf-keywords` templates when
the metadata has them (an author who does not sign, for example), else `author`, `subject`, and `keywords`. The creation
date is written only when it is known: from `--creation-date`, `SOURCE_DATE_EPOCH`, the library option `CreationDate`,
or, with PDF/A or attachments, from the `date` metadata; the modification date is the creation date unless you set it
(see *Reproducible Output*).

Custom properties are named facts about the document, such as a document number, a revision, or a digest, that a program
reads back from the file by name. They come from the `custom-properties` key of the metadata (or from
`CompileOptions.CustomProperties` in the library) and are written to the XMP metadata of the file under a namespace;
with `info: true` they are copied to the Info dictionary too, see *Custom Properties* in *Metadata and Fields*. The XMP
packet is the place that every part of PDF/A allows, so a PDF/A-3 file keeps its claim with custom properties (each fact
is declared in the extension schema that PDF/A requires, which PrintMark writes with it), also with the copy in the Info
dictionary. PDF/A-4 allows only the modification date in that dictionary, so its copy is skipped and reported
(`PM0060`). The facts are written with the rest of the metadata, before any signature field, so a file that you sign
afterwards keeps them intact; the same facts always give the same bytes.

## Fonts

PrintMark takes its fonts from the DemaConsulting.Fonts packages: Liberation Sans, Serif, and Mono, Noto Sans, and
Montserrat (Liberation and Noto Sans in regular, bold, italic, and bold italic; Montserrat also in Light and ExtraBold,
so a theme can set a title in `weight: extra-bold` and a subtitle in `weight: light`; you name Montserrat with
`font: Montserrat` and need no `fonts` entry or font file), Noto Sans Math, Noto Sans Symbols and Symbols 2, and Noto
Emoji (monochrome). It embeds the characters it uses as subsets in every PDF file, so the output does not depend on the
fonts that are installed on the machine that compiles it; fonts on the machine are used only when you ask for them
(`--system-fonts`), and then only for a character that no other font has, as described below. Fonts of your own,
TrueType or CFF, are subset in the same way, see *Themes*. They win over a bundled family of the same name.

Every character that the font of the text lacks is drawn with the first face of a fixed chain that has it: Liberation,
Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, and Noto Emoji. Montserrat is the last stage of the
chain, but it has no character that an earlier stage lacks, so it never draws a character of another family. Check
marks, crosses, warning signs, arrows, mathematical symbols, and emoji therefore render, and each face that is used is
embedded once as a subset. A character that no font of the chain has becomes a question mark and is reported (`PM0035`),
see *Writing Markdown*.

The chain has no CJK ideographs, kana, Hangul, Thai, and some other scripts. The way to draw such text so that the file
is the same on every machine is a font of your own: define it under `fonts` in the theme, next to the project, and name
it in `typography.fallback-fonts`. It goes after the bundled fonts in the chain, so it draws only the characters that no
bundled font has, and the Latin text keeps the font of its style; it works in body text, tables, headers and footers,
mathematics, and the text of diagrams and SVG pictures, and the file stays reproducible, PDF/A, and PDF/UA valid, see
*Fallback Fonts* in *Themes*. A program that compiles in process and has no theme folder gives the bytes of a font in
`CompileOptions.FallbackFonts`: those fonts come after the fonts of the theme and before the installed fonts, the output
is the same on every machine, and the file stays PDF/A and PDF/UA valid, see *Fallback Fonts from the Host* in *Library
Usage*. For an occasional example when you have no font to ship,
`--system-fonts` (`CompileOptions.UseSystemFonts` in the library) lets a font that is installed on the machine draw the
character, as the very last resort: the bundled and theme fonts (also the fallback fonts) still decide everything they
have, only a font whose license
allows embedding is used, and it is embedded as a subset, so PDF/A and PDF/UA stay valid. Each installed font that was
used is reported once as information (`PM0046`), because the file then depends on the machine that built it. The
Fonts package issue for a bundled CJK font package (demaconsulting/Fonts#5) is superseded by these routes. See
*Option That Uses Installed Fonts* in *Command-Line Reference*.

The Liberation Fonts (SIL Open Font License 1.1 with a Reserved Font Name, `OFL-1.1-RFN`) and the Noto and Montserrat
fonts (SIL Open Font License 1.1 without one, `OFL-1.1-no-RFN`) come from the DemaConsulting.Fonts packages. Their
license texts travel in the DemaConsulting.Fonts packages and in the `licenses/thirdparty` folder of the `printmark`
tool package. PrintMark itself is licensed under the MIT License.

The text of a diagram or an SVG picture that is written as vector graphics uses the same fonts and the same fallback
chain, and is embedded in the same way. A picture with a character that no font has is drawn as pixels instead, with the
warning `PM0038`, so that no empty glyph is ever written.

## Reproducible Output

PrintMark never reads the clock, the machine name, the user name, the time zone, the culture, the working folder, or a
random value, and the file is written in a fixed order (the objects, the subset fonts, and the named destinations follow
the content). So the same sources and options give the same bytes, with the limits below. The help card
`project/determinism` (`printmark help project/determinism`) states the same guarantee.

The same bytes come out:

- On another run, machine, user, time zone, culture, or working folder: yes.
- On Windows, Linux, and macOS: yes. The tests pin the SHA-256 digest of an uncompressed file on all three.
- On the same .NET runtime: yes.
- On another .NET runtime (for example .NET 10 and .NET 11): only with `CompressStreams = false` (library). The runtimes
  can compress the same streams differently, so with compression the files are equivalent (the same text, structure,
  and pages once decoded) but not necessarily byte-identical.
- With the same PrintMark version and the package versions it was built with: yes.
- With another PrintMark version: not promised. The producer text carries the version, and a release may change the
  output.
- With `--system-fonts`: only on machines with the same fonts; each font that was used is reported as `PM0046`.
- With `CompileOptions.FallbackFonts` (library): yes. The fonts are input, so the same fonts give the same bytes.
- With another offset of the same instant in a date: no. The date is kept with its offset, so it is another file.

The processor architecture is not part of the claim.

The fields that would otherwise vary are under your control:

| Field | Default | Set it with |
| --- | --- | --- |
| Creation date | none, see below | `--creation-date`, else `SOURCE_DATE_EPOCH`; `CreationDate` |
| Modification date | the creation date | `--modification-date`; `ModificationDate` |
| File identifier, first part | from the content | `--document-id`; `DocumentId` |
| File identifier, second part | from the content | not settable |

Without a creation date the file has none; with PDF/A or attachments it takes the `date` metadata, else 1970-01-01
(`PM0033`). The options `CreationDate`, `ModificationDate`, and `DocumentId` belong to `CompileOptions` in the library.

The dates are whole seconds, with `Z`, an offset, or a plain date that means midnight UTC on the command line. A
modification date needs no creation date. The identifier of a PDF file has two parts: the first is the permanent part,
which you can keep for a document across revisions; the second changes with the content. Without `--document-id` both
come from the content, so the same content has the same identifier and any change gives a new one. The document
identifier is 32 hexadecimal digits (16 bytes), in either case. The tool sets the creation date from `--creation-date`,
else from the `SOURCE_DATE_EPOCH` environment variable, which is the number of whole seconds since 1970-01-01 UTC, so
that a rebuild of a documentation set gives the same files:

```bash
printmark guide.md --output guide.pdf --creation-date 2026-03-01T12:00:00Z --modification-date 2026-03-01T12:00:00Z \
  --document-id 0123456789abcdef0123456789abcdef
SOURCE_DATE_EPOCH=1700000000 printmark guide.md --output guide.pdf
```

A project file has no key for these values, because the dates and the identifier belong to one build and not to a
document.

The names of the destinations in the file come from the position of a Markdown file in the document, not from its path,
so the same content gives the same file wherever the project is stored. The names of attachments are paths relative to
the folder of the project file (or to the common folder of the Markdown files), not to the folder in which the build
runs, and every attachment carries the fixed date of the file (also the files that a program attaches from memory, which
are embedded in list order), so a build that embeds files gives the same bytes from
any folder. The self-validation test `PrintMark_DeterministicOutput` checks the repeatability on the machine where it
runs. In the library, `CompileOptions.CompressStreams = false` gives a larger file that is identical on every runtime.
