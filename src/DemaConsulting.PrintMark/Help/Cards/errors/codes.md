---
title: Diagnostic codes
summary: Every PM diagnostic code with its severity, what raises it, and how to fix it.
tags:
  - diagnostics
see-also:
  - errors
  - errors/strict
  - limits
---
Every diagnostic has a code of the form `PM` and four digits, a severity (Info, Warning, or Error), a message, and, when
a file is involved, the file and line. This table lists every code. Severities that
change with strict mode are described in [[errors/strict]].

## Markdown and links

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0001 | Info | A table row span or block content in a cell is written as plain text. Restructure the table. |
| PM0002 | Warning | An image in running text, or with an empty or remote address: the alt text is written. |
| PM0003 | Warning | An HTML block: only its text is kept. Use Markdown. |
| PM0004 | Warning | Inline HTML: known tags are dropped (`<br>` breaks a line); others, like `<file>`, show. |
| PM0005 | Warning | A footnote that cannot be placed: a note in a note, an unused definition. |
| PM0006 | Warning, Error in strict | A link target cannot be linked. Fix the link or set `link-base-url`. |
| PM0007 | Warning | An unknown construct, or nesting that is too deep: its text is kept. Simplify. |
| PM0009 | Info | The sources have no content: one blank page. Add content. |
| PM0010 | Warning | A link could not be written into the PDF; the text stays. Fix the target. |
| PM0028 | Warning, Error in strict | A link names a heading that does not exist. Fix the anchor. |

## Project, theme, and fields

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0012 | Error, some Warning | A project, metadata, or theme problem; the message names the file and line. |
| PM0013 | Warning, Error in strict | An unknown key, with a hint. Keys that start with `x-` are free. |
| PM0014 | Info | A Pandoc defaults key has no equivalent (`template` too); it only steers Pandoc and is ignored. |
| PM0015 | Info, Warning in strict | A field has no value and expands to nothing. Add the value or a default. |
| PM0016 | Error, some Warning | A malformed field, or a page field where none exists; a Warning for a hidden key. |
| PM0017 | Warning | A theme key of a later release is ignored. Remove it. |
| PM0018 | Error, Info | A font file cannot be used (Error), or is embedded whole because it cannot be subset (Info). |
| PM0020 | Error | A theme or a page template extends itself, or is nested too deep. Break the cycle. |
| PM0021 | Error | A part's first-page template has another content width than its template. |
| PM0023 | Error | A part or template names a page template that is not defined; the message lists the names. |
| PM0037 | Warning, Error in strict | A metadata override has a list index that cannot be applied; it is ignored. |

## Pictures, text, and layout

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0008 | Not raised | Retired in version 0.1.1: a character that no font has is now `PM0035`. |
| PM0019 | Warning, Error in strict | The image of a page layer is unusable, so the layer is left out. Fix the image. |
| PM0022 | Warning | The text of a layer does not fit its box and is clipped. Enlarge the box or shorten the text. |
| PM0024 | Warning, Error in strict | A figure image is not found or cannot be read. Fix the path or `resource-path`. |
| PM0025 | Warning, Error in strict | An image is damaged, too large, or of an unsupported kind. Use a supported kind. |
| PM0026 | Warning, Error in strict, Info | A diagram or chart cannot be drawn, so its source is shown (Info: a note). |
| PM0027 | Warning | Table columns are too narrow even with long words broken, so words are cut. Shorten the text. |
| PM0029 | Warning | The contents or page references did not settle in {{maxTocPasses}} passes. Shorten the contents. |
| PM0030 | Info | A contents page or list is empty: the document has no matching headings, figures, or tables. |
| PM0031 | Warning | A code block with `wrap=false` is too wide even at the smallest size, so it wraps. |
| PM0035 | Warning, Error in strict | No font has the character (once per code point), so `?` is drawn. Replace it. |
| PM0036 | Warning | A span class is not defined under `styles.spans`; the text is drawn without it. |
| PM0038 | Warning, Error in strict | A diagram or SVG picture is drawn as pixels, not as vectors; see the message. |
| PM0039 | Warning, Error in strict | A cross-reference such as `@fig:a` names no label; it prints `??`. |
| PM0040 | Warning, Error in strict | Two targets have the same label such as `{#fig:a}`; references go to the first. |
| PM0041 | Warning, Error in strict | A cross-reference names a target without a number; its title is printed. |
| PM0042 | Warning | An appendix marker has no effect: on a heading below level 1, or heading numbers are off. |
| PM0043 | Warning, Error in strict | Several files have the `#anchor` of a link; it is dropped. |

## Output, accessibility, and signatures

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0011 | Warning | An accessibility check found an issue. Fix what the message names. |
| PM0032 | Warning, Error | A signer, field, style, or attachment problem; Error with PDF/A and empty fields. |
| PM0033 | Info | PDF/A or attachments need a date and none is set, so 1970-01-01 is recorded. Set a date. |
| PM0034 | Warning, Error in strict | The PDF/A check found an issue. Fix what the message names. |

## Notes

An error in the project, the metadata, or a theme that is found while loading means that the project is not compiled.
Markdown problems never stop the compilation: the construct is written as readable text. Errors that have no code, such
as a missing input file, are reported by the host.
