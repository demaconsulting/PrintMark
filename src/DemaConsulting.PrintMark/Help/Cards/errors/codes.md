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
Every diagnostic has a code `PM` plus four digits, a severity (Info, Warning, or Error), a message, and the file and
line when a file is involved. Strict mode changes some severities, see [[errors/strict]].

## Markdown and links

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0001 | Info | A row span or block in a table cell is written as plain text. |
| PM0002 | Warning, Error in strict | An image is not drawn: its alt text is written (cell, heading, link, remote). |
| PM0003 | Warning | An HTML block: only its text is kept. Use Markdown. |
| PM0004 | Warning | Inline HTML: known tags are dropped (`<br>` breaks a line); others, like `<file>`, show. |
| PM0005 | Warning | A footnote that cannot be placed: a note in a note, an unused definition. |
| PM0006 | Warning, Error in strict | A link target cannot be linked. Fix the link or set `link-base-url`. |
| PM0007 | Warning | An unknown construct or too deep nesting: its text is kept. Simplify. |
| PM0050 | Warning, Error in strict | Dash-group text is no Pandoc table: it is written as text. |
| PM0051 | Info | A heading or span attribute is unsupported and dropped; the text stays. |
| PM0009 | Info | The sources have no content: one blank page. Add content. |
| PM0010 | Warning | A link could not be written into the PDF; its text stays. |
| PM0028 | Warning, Error in strict | A link names a heading that does not exist. |

## Project, theme, and fields

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0012 | Error, some Warning | A project, metadata, or theme problem; the message names the file and line. |
| PM0013 | Warning, Error in strict | An unknown key, with a hint. `x-` keys are free. |
| PM0014 | Info | A Pandoc defaults key has no equivalent (such as `template`) and is ignored. |
| PM0015 | Info, Warning in strict | A field has no value and expands to nothing. Add a value or default. |
| PM0016 | Error, some Warning | A bad field or group, or a page field where none exists; a Warning for a hidden key. |
| PM0017 | Warning | A theme key of a later release is ignored. Remove it. |
| PM0018 | Error, Info | A font file cannot be used (Error), or is embedded whole, not subset (Info). |
| PM0020 | Error | A theme or a page template extends itself, or is nested too deep. Break the cycle. |
| PM0021 | Error | A part's first-page template has another content width than its template. |
| PM0023 | Error | A part, template, or signatories layer names a page template that is not defined. |
| PM0037 | Warning, Error in strict | A metadata override has a list index that cannot be applied; it is ignored. |

## Pictures, text, and layout

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0008 | Not raised | Retired in version 0.1.1: a character that no font has is now `PM0035`. |
| PM0019 | Warning, Error in strict | The image of a page layer is unusable, so the layer is left out. |
| PM0022 | Warning, Error in strict | Layer text is clipped, or a signer block is taller than a page. |
| PM0024 | Warning, Error in strict | A figure image is missing or refused; the message says why. |
| PM0025 | Warning, Error in strict | An image is damaged, unsupported, or over 8000000 units; or a page is missing. |
| PM0026 | Warning, Error in strict, Info | A diagram cannot be drawn (Warning); a note such as low resolution (Info). |
| PM0027 | Warning | Table columns are too narrow even with long words broken. |
| PM0029 | Warning | The contents or page references did not settle in {{maxTocPasses}} passes. Shorten them. |
| PM0030 | Info | A contents page or list is empty: no matching headings, figures, or tables. |
| PM0031 | Warning | A `wrap=false` code block is too wide even at the smallest size, so it wraps. |
| PM0035 | Warning, Error in strict | No font has the character, so `?` is drawn. CJK, Thai: see `UseSystemFonts`. |
| PM0036 | Warning | A span class is not in `styles.spans`; the text is drawn without it. |
| PM0038 | Warning, Error in strict | A diagram or SVG is drawn as pixels, not vectors; see the message. |
| PM0039 | Warning, Error in strict | A cross-reference such as `@fig:a` names no label; it prints `??`. |
| PM0040 | Warning, Error in strict | Two targets have the same label; references go to the first. |
| PM0041 | Warning, Error in strict | A cross-reference names a target without a number; its title is printed. |
| PM0042 | Warning | An appendix marker has no effect (below level 1, or heading numbers off). |
| PM0043 | Warning, Error in strict | Several files have the `#anchor` of a link; it is dropped. |
| PM0044 | Warning, Error in strict | A picture option does nothing: unknown, or unused by that picture. |
| PM0045 | Warning, Error in strict | An equation is shown as TeX: not drawable, or in a heading. |
| PM0046 | Info | An installed font drew characters (`UseSystemFonts`); the output depends on this machine. |

## Output, accessibility, and signatures

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0011 | Warning | An accessibility check found an issue. Fix what the message names. |
| PM0032 | Warning, Error | A signer, field, style, or attachment problem; Error with PDF/A and empty fields. |
| PM0033 | Info | PDF/A or attachments need a date; none is set, so 1970-01-01 is used. Set one. |
| PM0034 | Warning, Error in strict | The PDF/A check found an issue. Fix what the message names. |

## Notes

A load error in the project, the metadata, or a theme stops the compilation. Errors without a code, such as a missing
input file, come from the host.
