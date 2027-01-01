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
Every diagnostic has a code `PM` plus four digits (never renumbered or reused), a severity (Info, Warning, or Error),
a message, and the file and line if any. Strict mode changes some severities, see [[errors/strict]].

## Markdown and links

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0001 | Info | A row span or block in a cell is written as plain text. |
| PM0002 | Warning, Error in strict | An image is not drawn: its alt text is written (cell, heading, link, remote). |
| PM0003 | Warning | An HTML block: only its text is kept. |
| PM0004 | Warning | Inline HTML: known tags dropped (`<br>` breaks), others show. |
| PM0005 | Warning | A footnote cannot be placed: a note in a note, an unused one. |
| PM0006 | Warning, Error in strict | A link target cannot be linked. Fix the link or set `link-base-url`. |
| PM0007 | Warning | An unknown construct or too deep nesting: text is kept. Simplify. |
| PM0050 | Warning, Error in strict | Dash-group text is no Pandoc table: it is written as text. |
| PM0051 | Info | A heading or span attribute is unsupported and dropped. |
| PM0009 | Info | The sources have no content: one blank page. |
| PM0010 | Warning | A link could not be written into the PDF; text stays. |
| PM0028 | Warning, Error in strict | A link names a heading that does not exist. |
| PM0053 | Warning, Error in strict | A fence with `include=` fails: its file, body, lines, or language. |
| PM0055 | Warning, Error in strict | A text input is not valid UTF-8 or has a NUL or control character. |
| PM0056 | Info | A UTF-16 or UTF-32 file with a byte order mark was converted. |

## Project, theme, and fields

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0012 | Error, some Warning | A project, metadata, or theme problem, with file and line. |
| PM0013 | Warning, Error in strict | An unknown key, with a hint. `x-` keys are free. |
| PM0014 | Info | A Pandoc defaults key (`template`) has no equivalent; ignored. |
| PM0015 | Info, Warning in strict | A field has no value or is unknown; an error only in `output`. |
| PM0016 | Error, some Warning | A bad field, group, or page field; a hidden key or bad row width is a Warning. |
| PM0017 | Warning, Error in strict | A theme key of a later release is ignored. |
| PM0018 | Error, Info | A font file cannot be used (Error), or is embedded whole (Info). |
| PM0020 | Error | A theme or page template extends itself or nests too deep. |
| PM0021 | Error | A part's first-page template has another content width than its template. |
| PM0023 | Error | A part, template, or signatories layer names an undefined page template. |
| PM0037 | Warning, Error in strict | A metadata override list index cannot be applied; it is ignored. |

## Pictures, text, and layout

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0008 | Not raised | Retired in 0.1.1; see `PM0035`. |
| PM0019 | Warning, Error in strict | The image of a page layer is unusable, so the layer is left out. |
| PM0022 | Warning, Error in strict | Layer text is clipped, or a signer block is taller than a page. |
| PM0024 | Warning, Error in strict | A figure image is missing or refused; the message says why. |
| PM0025 | Warning, Error in strict | An image is damaged, unsupported, or over 8000000 units; or a page is missing. |
| PM0026 | Warning, Error in strict, Info | A diagram cannot be drawn (Warning); a note such as low DPI (Info). |
| PM0027 | Warning | A table breaks words mid-word, or scales its text. |
| PM0029 | Warning | The contents or page references did not settle in {{maxTocPasses}} passes. |
| PM0030 | Info | A contents page or list is empty: nothing matches. |
| PM0031 | Warning | A `wrap=false` code block is too wide at the smallest size, so it wraps. |
| PM0035 | Warning, Error in strict | No font has the character, so `?` is drawn. CJK: `typography.fallback-fonts`. |
| PM0036 | Warning | A span class is not in `styles.spans`; drawn without it. |
| PM0038 | Warning, Error in strict | A diagram or SVG is drawn as pixels, not vectors. |
| PM0039 | Warning, Error in strict | A cross-reference such as `@fig:a` names no label; it prints `??`. |
| PM0040 | Warning, Error in strict | Two targets have the same label; references go to the first. |
| PM0041 | Warning, Error in strict | A cross-reference names a target without a number; its title shows. |
| PM0042 | Warning | An appendix marker has no effect (below level 1, or heading numbers off). |
| PM0043 | Warning, Error in strict | Several files have the `#anchor` of a link; it is dropped. |
| PM0044 | Warning, Error in strict | A picture option does nothing: unknown, or unused by that picture. |
| PM0045 | Warning, Error in strict | An equation cannot be drawn and is shown as TeX. |
| PM0046 | Info | An installed font drew characters; output depends on this machine. |
| PM0052 | Warning, Error in strict | A weight or style has no face; the nearest face is drawn. |

## Output, accessibility, and signatures

| Code | Level | Raised when, and the fix |
| --- | --- | --- |
| PM0011 | Warning | An accessibility check found an issue. |
| PM0032 | Warning, Error | A signer, field, style, or attachment problem; Error: PDF/A empty fields, no box room. |
| PM0033 | Info | PDF/A or attachments need a date; 1970-01-01 is used. |
| PM0034 | Warning, Error in strict | The PDF/A check found an issue. |
| PM0054 | Warning | A literal output path has `{field}` text; use the project's `output`. |

## Notes

A load error stops the compilation; errors without a code come from the host.
