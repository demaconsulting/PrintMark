# Diagnostics

PrintMark never fails because of what a Markdown file says. A construct that it cannot render is replaced by readable
text, and a problem in a project or theme is reported with the file and the line. Every report is a diagnostic with a
severity, a stable code, a message, and, where it applies, the source file and the line. `printmark help errors/codes`
prints the table of every code with its cause and its fix, and the library serves the same card as `errors/codes`.

## Severities

| Severity | Meaning | Effect |
| --------- | ---------------------------------------------------------------- | ------------------------------------- |
| `Info` | A note: something was done that you may want to know | None |
| `Warning` | Something was not used or was replaced; the document is still built | The exit code stays 0 |
| `Error` | The document cannot be built as written | No PDF file is written; exit code 1 |

The tool prints a diagnostic as `Severity: file:line: PM0013: message`; a diagnostic that belongs to no file has no
`file:line:` part. Warnings go to standard error and notes to standard output. Codes are never reused or renumbered once
released, so scripts can match on them, and a message may be reworded between releases, so do not match on its text. A
problem that is found at several places of the document is reported once for each place, with its own file and line
(three figures that cannot be drawn for the same reason are three diagnostics, so a strict build is judged by all of
them and you can correct each one); a problem of the running header, footer, or layers of a page template, which belongs
to no place and would be found again on every page, is reported once.

In strict mode (`--strict`, or `strict: true` in a project) an unresolved link (`PM0006`) or anchor (`PM0028`, `PM0043`)
is an error, in plain Markdown files as well as in a project, an image that is not drawn and is written as its
alternative text (`PM0002`) is an error, a picture that was not found or cannot be read (`PM0024`, `PM0025`), the image
of a page layer that cannot be used (`PM0019`), a diagram or chart that cannot be drawn (`PM0026`), a fence that
includes a file and cannot be shown as asked (`PM0053`), a text input that is not valid UTF-8 (`PM0055`), a picture that
lost its vector drawing and is drawn as pixels (`PM0038`), an option of a picture that does nothing (`PM0044`), a
character that no font has (`PM0035`), text that is clipped or a signer block that cannot be placed (`PM0022`), a
cross-reference that cannot be resolved (`PM0039`, `PM0040`, `PM0041`), an equation that is shown as its TeX source
(`PM0045`), and a weight or slant that a style of the theme asks for and that a font has no face of (`PM0052`; never the
text of a picture) are errors, the warnings that are found while a project or theme is loaded become errors (an unknown
key, a file pattern that matches no file, a metadata override with a list index that cannot be applied, and the like), a
finding of the PDF/A checker (`PM0034`) and a custom property that cannot be copied to the Info dictionary (`PM0060`)
are errors. A field without a value (`PM0015`) is a note, and a warning in strict mode, wherever it is read (a page
header or footer, a signatory row, a `pdf-*` template); it never becomes an error. The one exception is the output file
name of a project, where a field without a value is an error with or without strict mode (`PM0012`) and nothing is
written, because the name decides where the file goes. The other warnings that are found later, while the pages are laid
out, stay warnings, and so do the notes (for example `PM0046`, an installed font that was used). See *Command-Line
Reference*.

### Severity Overrides

Strict mode decides the severity of every code alike. To decide it for one code, set an override: the level of the code
becomes `info`, `warning`, or `error`, for every diagnostic of that code, whatever strict mode made of it. On the
command line, repeat `--severity CODE=level` (the code and the level in any letter case, the last entry for a code
wins). In a project file, write a `severity` map (levels in lower case, as `info`, `warning`, or `error`); the map can
only raise a code, and lowering is left to the host:

```yaml
printmark: 1
strict: true
severity: {PM0027: error}
files: [guide.md]
```

A library host sets `ProjectOverrides.SeverityOverrides` for a loaded project and `CompileOptions.SeverityOverrides` for
a compiler, see *Library Usage*. How an override combines with the other rules:

- **Layers.** For one code the last layer that names it wins: what the stage reports (with `--strict`), the `severity`
  key of the project file, `--severity` (`ProjectOverrides`), then `CompileOptions`. `--severity` and the options of a
  library host are the host's choice and may set any level. The `severity` key of a file is content: it may only raise
  a code (see the next item).
- **A project file can only raise.** The file is content, and lowering is reserved for the host. The `severity` key
  never takes a code below the level that the stage gives it, with or without `--strict` and with `strict: true` in the
  file itself: `severity: {PM0006: info}` leaves a broken link a warning, and an error with `--strict` (the build fails
  and writes no PDF file), and `severity: {PM0013: info}` leaves an unknown key a warning. The refused entry is reported
  once as the information `PM0057`, which names the code and the level that stays. To accept the code, decide it in the
  host with its own override: `--severity PM0006=info`, with or without `--strict`. The `strict: true` of the file
  still raises as before.
- **Against `--strict`.** An override beats strict mode in both directions, for the code it names only:
  `--strict --severity PM0035=warning` keeps a missing glyph a warning, and `--severity PM0027=error` fails on a broken
  word although `--strict` alone would not. Every other code follows `--strict` as before.
- **Effect.** The exit code, the `Error:`, `Warning:`, and `Info:` prefix, and `CompileResult.Success` follow the final
  level. Only the level changes: the question mark for a missing glyph and the broken word are still drawn.
- **Errors of loading.** An error found while a project is loaded is never lowered, by the host or by the file, because
  a project with an error is not compiled and the error may stand for a missing file; `--severity PM0012=info` leaves a
  missing input an error, but it does lower a `PM0012` warning.
- **Raising a load warning.** A warning or note of loading raised to `error` makes the project have errors: it is
  reported, not compiled, and the exit code is 1.
- **Unknown codes.** `--severity` and the library refuse a code that is not in the table below (a typo must not do
  nothing). A project file may be written for another version, so an unknown code there is a `PM0012` warning (an error
  in strict mode) and is ignored; a key that is not a code, or a level that is not one of the three words, is a `PM0012`
  error.
- **No hiding.** There is no level that hides a diagnostic: lower it to `info` and filter the output.

An override is not part of a theme: a theme is about the look of the page, and a shared theme must not change what
fails a build.

## The Codes

The codes are stable: a code is never renumbered, never reused for another kind of problem, and never removed, so a
script or a program can rely on it from release to release. A code that is no longer reported is retired (`PM0008`):
its number stays taken, and the library keeps its constant, marked obsolete. A new code gets the next free number. The
message of a diagnostic is not part of the promise and can be reworded, and so is the severity of one diagnostic (for
example, strict mode turns a warning into an error), but the code of a kind of problem and its usual severity are not
changed. A library host reads the codes from the constants of `DiagnosticCodes` (for example
`DiagnosticCodes.UnsupportedLinkTarget` is `PM0006`) and the table below from `DiagnosticCatalog`, see *Library Usage*.

| Code | Severity | Meaning |
| -------- | ------------------ | ------------------------------------------------------------------------------- |
| `PM0001` | Info | A table row span, or a list or code in a cell, was written in a simpler form |
| `PM0002` | Warning (Error, strict) | A remote image, or one in a cell or heading, became its alternative text |
| `PM0003` | Warning | An HTML block was found; only its text was written |
| `PM0004` | Warning | An inline HTML tag was found; known tags were dropped, other tags were written as text |
| `PM0005` | Warning | A footnote cannot be placed (a note in a note, or an unused definition), see *Footnotes* |
| `PM0006` | Warning (Error, strict) | A link target cannot be followed; the text was written without a link |
| `PM0007` | Warning | A construct that PrintMark does not know was skipped or reduced to its text |
| `PM0008` | (retired) | No longer reported; `PM0035` reports a character that no font has |
| `PM0009` | Info | The sources have no content; the document is one blank page |
| `PM0010` | Warning | A link could not be written as a clickable area; the text was kept |
| `PM0011` | Warning | The accessibility check of the finished file found a problem |
| `PM0012` | Error (some Warning) | A project, metadata, or theme file has a problem |
| `PM0013` | Warning (Error, strict) | A key is not known where it is written; it is ignored |
| `PM0014` | Warning or Info | A Pandoc key or diagram fence attribute has no equivalent and is ignored |
| `PM0015` | Info (Warning, strict) | A field has no value or is unknown in a signatory row; an error only in `output` |
| `PM0016` | Error (some Warning) | A malformed field, a bad page field, a hidden key, or a bad row width or alignment |
| `PM0017` | Warning (Error, strict) | A key belongs to a later release; it is ignored |
| `PM0018` | Error or Info | A font file cannot be used, or is embedded whole |
| `PM0019` | Warning (Error, strict) | The image of a layer cannot be used; the layer is left out |
| `PM0020` | Error | A theme or a page template extends itself, or too many themes deep |
| `PM0021` | Error | The first-page template of a part has another content width than its template |
| `PM0022` | Warning (Error, strict) | A layer's text does not fit its box, or a signer block is taller than a page |
| `PM0023` | Error | A part or a template names a page template that is not defined |
| `PM0024` | Warning (Error, strict) | The image of a figure was not found |
| `PM0025` | Warning (Error, strict) | A figure image is damaged, unsupported, over 8000000 units, or lacks a page |
| `PM0026` | Warning (Error, strict; Info for notes) | A diagram cannot be drawn; a note, for example low resolution |
| `PM0027` | Warning | A table is too narrow: words are broken between characters, or the table text is scaled down |
| `PM0028` | Warning (Error, strict) | A link names a heading that does not exist |
| `PM0029` | Warning | The page numbers of a contents part did not settle |
| `PM0030` | Info | A contents part or a list found nothing to list |
| `PM0031` | Warning | A code block with `wrap=false` is too wide even at the smallest size |
| `PM0032` | Warning (Error: PDF/A, no room) | A signer, a signature field, or an attachment has a problem |
| `PM0033` | Info | PDF/A or an attachment needs a date and none was given |
| `PM0034` | Warning (Error, strict) | The PDF/A checker found something in the finished file |
| `PM0035` | Warning (Error, strict) | No font has a character; it became a question mark |
| `PM0036` | Warning | A span names a class that the theme does not define; the text has no style |
| `PM0037` | Warning (Error, strict) | A metadata override has a list index that cannot be applied; it is ignored |
| `PM0038` | Warning (Error, strict) | A diagram or SVG picture is drawn as pixels, not vectors; the message says why |
| `PM0039` | Warning (Error, strict) | A cross-reference such as `@fig:boot` names no label; it prints `??` |
| `PM0040` | Warning (Error, strict) | Two targets have the same label; references go to the first |
| `PM0041` | Warning (Error, strict) | A cross-reference names a target without a number; its title is printed |
| `PM0042` | Warning | An appendix marker has no effect (below level 1, or heading numbers are off) |
| `PM0043` | Warning (Error, strict) | A link `#anchor` that several other files have is not resolved |
| `PM0044` | Warning (Error, strict) | A picture option does nothing: unknown, or not used by the kind of picture |
| `PM0045` | Warning (Error, strict) | An equation is shown as TeX because it cannot be drawn |
| `PM0046` | Info | An installed font drew characters (`--system-fonts`); the output depends on this machine |
| `PM0050` | Warning (Error, strict) | A Pandoc table is incomplete or misaligned; the text is written as it is |
| `PM0051` | Info | A Pandoc attribute of a heading or a span is not supported and was dropped; the text stays |
| `PM0052` | Warning (Error, strict) | A theme style's weight or slant has no face; the nearest face is drawn |
| `PM0053` | Warning (Error, strict) | A fence with `include=` is not shown as asked: file, body, `lines`, or language |
| `PM0054` | Warning | The tool's `--output` has field syntax like `{docnumber}`, which is not expanded (0.3.0) |
| `PM0055` | Warning (Error, strict) | A text is not valid UTF-8, has a NUL, or mixes encodings (0.3.0) |
| `PM0056` | Info | A UTF-16 or UTF-32 file with a byte order mark was converted (0.3.0) |
| `PM0057` | Info | A project's `severity` tried to lower a code; the level stays (0.3.0) |
| `PM0058` | Error | A host's in-memory attachment has a bad name or type or a used name; left out (0.3.0) |
| `PM0059` | Error | A custom property or its block is not valid; the fact is left out (0.3.0) |
| `PM0060` | Warning (Error, strict) | A custom property cannot be copied to the Info dictionary; XMP keeps it (0.3.0) |

## What to Do

### Markdown Constructs

- `PM0001` is a note. A row span cannot be drawn, so the cell stays in one row; restructure the table if it matters. A
  list or a code block in a table cell is written as plain text.
- `PM0002` is reported for an image that is not drawn: an image in a table cell, a heading, a caption, a line block, or
  a link, and an image with an empty or a web address. Its alternative text is written instead. Move the image into the
  text of a paragraph (or onto a line of its own to get a figure), and use a local file, because PrintMark never fetches
  anything. It is an error in a strict build, so a lost picture fails the build.
- `PM0003` and `PM0004` mean that HTML is not interpreted. Replace the HTML with Markdown. The text of an HTML block is
  written without its tags. The tag of a known HTML element in a sentence (`<br>`, `<b>`, `<span>`, and the like) is
  dropped and its text kept, and `<br>` breaks the line and bold, italic, strikethrough, and code tags apply their
  style. The paired tags `<sup>`, `<sub>`, `<del>`, `<s>`, and `<strike>` are drawn like `^x^`, `~x~`, and `~~x~~` and
  are not reported; one without its partner is dropped and reported. A tag of any other name, such as `<file>` used as a
  placeholder, is written as typed, so it stays visible in the PDF file. The warning names the tag. They are warnings
  that a strict build does not turn into errors. An HTML comment is dropped without a report. `<wbr>` is not reported
  either: it is a break hint (see *Break Hints* in the Markdown chapter), and only a stray closing tag `</wbr>` is.
- `PM0005` means that a footnote cannot be placed: a note inside a note (the inner one is written as text), a footnote
  definition that no reference uses (it is left out), or a heading, table, figure, or box inside a note (written as a
  paragraph of its text). It is a warning that a strict build does not turn into an error. Footnotes that can be placed
  are not reported, see *Footnotes*.
- `PM0006` names a link target that is not an `http`, `https`, or `mailto` address, a heading, or a file of the
  document. A link to a file outside the document needs `link-base-url` in the project, which is not asked for again
  when it is already set (the target is then one that has no address: empty, rooted, a drive letter, another scheme, or
  the project folder itself); see *Links, Contents, and Bookmarks*. It is an error in a strict build.
- `PM0007` is a catch-all for constructs that the parser does not know, and for Markdown that is nested more than 64
  levels deep. Its message says what was kept: the text inside the construct, not the construct itself. A square
  bracket that starts no link (`[0, 360)`, also in a paragraph that holds a link) is not one of them: it is written as
  a bracket, as CommonMark and Pandoc do.
- `PM0050` is reported for text that has a line of dash groups (as `----- -----`) but is not a Pandoc table: a header
  with no row, a multiline table without its closing line of dashes, or a word that crosses the boundary of two columns.
  The text is printed as ordinary text, and it is an error in a strict build. Complete the table and align its text with
  the dashes, or write a pipe table, see *Simple, Headerless, and Multiline Tables* in *Writing Markdown*.
- `PM0051` is information: a heading or a bracketed span carries an attribute that PrintMark does not use, such as a
  class other than `unnumbered` and `unlisted` on a heading, a `key=value` pair, or `style="..."` on a span. It is
  reported once for each name, the text is printed, and a strict build does not fail. Remove the attribute, or move the
  look into a theme class, see *Pandoc Syntax* in *Writing Markdown*.
- `PM0010` is reported when a link cannot be written into the PDF file because its destination is not in the document or
  its address is not valid. The text stays.
- `PM0053` is reported at the line of a fenced code block with `include="path"` that cannot be shown as asked. The file
  is missing, or the file scope refuses it (outside the allowed roots): the block is left out. The fence has a body: it
  is ignored. `lines` is not a list of ranges such as `10-40,55`, or it chooses no line: the whole file is shown. A
  range runs past the end of the file: it is cut there. The language is not one that the highlighter knows: the lines
  are plain text. It is a warning, and an error in a strict build, so a listing that is not what it says fails the
  build. The same mistakes in the `files` of a project are `PM0012`, at the line of the entry, see *Typed Files* in
  *Project Files*.
- `PM0055` is reported for a text input that is not clean UTF-8 text: a Markdown file (and its front matter), a
  metadata file, a project file, a theme file, a code or text file that a project lists, or a file that a fence with
  `include=` shows. The bytes are not valid UTF-8, the text has a NUL byte or another control character below U+0020
  (tab, line feed, carriage return, and form feed are text), or the file mixes encodings, such as UTF-8 text followed
  by UTF-16LE text. It is a warning, and an error in a strict build. The message names the file, the line, and the
  byte offset of the first offending byte (counted from the start of the file, a byte order mark included), and says
  what the bytes look like when the pattern is clear:

  ```text
  Warning: BuildInformation/tools_validate.md:3: PM0055: Input file 'BuildInformation/tools_validate.md' is not valid
  UTF-8 text: it has a NUL byte at line 3, byte offset 142; the text looks like UTF-16LE (alternating NUL bytes). Save
  the file as UTF-8.
  ```

  The usual cause is a script under Windows PowerShell 5.1 that wrote a file with `Out-File -Encoding UTF8` (UTF-8 with
  a byte order mark) and appended to it with `>>`, which writes UTF-16LE: save every part of the file as UTF-8 (in
  PowerShell 7 `>>` writes UTF-8; in Windows PowerShell 5.1 use `Out-File -Append -Encoding UTF8`). Another cause is a
  tool log with terminal color codes (the control character ESC) or a file in a code page such as Windows-1252 (a lone
  byte that is not UTF-8). For an `include=`, the warning is at the file and the line of the fence and names the
  included file and the line and byte offset in it. The PDF file is still made: each invalid byte is a replacement
  character (U+FFFD), and a NUL or control character is kept as it was read. Text that is valid UTF-8 but was decoded
  with the wrong code page earlier in a pipeline (`âœ“` where a check mark was meant) cannot be told from correct
  text and is not reported.
- `PM0056` is a note: a file that starts with a UTF-16 or UTF-32 byte order mark, and is clean text in that encoding,
  was converted and is read correctly. Save it as UTF-8 to avoid the conversion. A file that has such a mark and is not
  clean text in that encoding is `PM0055`. Like every code, both can be given another level with `--severity`, see
  *Severity Overrides*.
- `PM0057` is a note: the `severity` map of a project file asked to lower a code below the level that it has (a warning
  to information, or an error to anything lower, with or without `--strict`), or to lower an error that was found while
  the project was loaded, and the entry was not applied. The message names the code, the level that was asked for, and
  the level that stays. The code keeps its level (so a build that fails on it still fails), and the note is reported
  once for each code. To accept the code, name it on the command line, `--severity PM0006=info`, or in the library with
  `ProjectOverrides.SeverityOverrides`: the host decides, not the document. Strict mode never makes the note an error,
  and a host can give it another level like any code, see *Severity Overrides*.
- `PM0028` names a link whose heading or file has no such heading. Fix the anchor, see *Anchors* in *Links, Contents,
  and Bookmarks*. It is an error in a strict build, so a broken link stops the build.
- `PM0036` names a class of a span, written as bracketed text followed by a class in braces, that no `styles.spans` of
  the theme defines. It is reported once for each class, with the file and the line of the first place, and the text is
  written without a style. Define the class in the theme or fix its name, see *Character Styles* in *Writing Markdown*.
  This includes the title of a signatories part that the project states. A class that is named in the text of a theme
  (a header or footer cell, a text layer, a signatory text) and defined nowhere is not this note but an error
  (`PM0012`) at the line of the text.

### Characters and Fonts

- `PM0035` reports once for each distinct character that no font has, with its code point, for example a private-use
  character such as U+E000 or Japanese text. A character that the font of the text lacks is drawn with the first face of
  the fallback chain that has it, so check marks, crosses, warning signs, arrows, mathematical symbols, and emoji are
  drawn and not reported. Only when no font of the chain has the character is it replaced by a question mark. Replace
  the character, or give a theme a font that has it with `typography.fallback-fonts`, see *Themes* (a program that
  compiles in process can give font bytes in `CompileOptions.FallbackFonts`, see *Library Usage*). For a character of a
  script that fonts commonly cover (CJK ideographs and kana, Hangul, Thai, Devanagari, Arabic, Hebrew, and other scripts
  of India) the message names the script and suggests, first, naming a font that has it in `typography.fallback-fonts`
  of the theme (the output stays the same on every machine) and then `--system-fonts` (`CompileOptions.UseSystemFonts`
  in the library), and warns that the output then depends on the fonts installed on the machine that builds the
  document; a character of no such script (a private-use character, a symbol) gets no suggestion. A character that a
  fallback font of the theme, or a font of `CompileOptions.FallbackFonts`, has is not reported; when the host gave such
  fonts the message names them as searched and the advice names the option as well, and without them the message never
  mentions them. It is a warning, and an error in a strict build, like `PM0019`,
  `PM0024`, and `PM0025`.
- `PM0052` means that a style of the theme asks for a weight or a slant that its font family has no face of, so that the
  nearest face of the family is drawn instead: a Light subtitle in Liberation Sans, a Light italic in Montserrat, or
  bold text in a custom family that declares only a regular face. The text is complete, but it is not set as the theme
  asks. The message names the family, the face that was asked for, the face that is used, and where in the theme the
  request comes from, for example "The font 'Noto Sans' has no Light face; its Regular face is used instead (theme
  'brand.theme.yaml', style 'body', key 'weight').". The tool also prints the file and the line of that key in front of
  the code (`brand.theme.yaml:12`), and the library gives them as the source and line of the diagnostic. The style is
  the one that states the weight, slant, or font; for strong or emphasized text in that style the message adds "for its
  strong or emphasized text", because the style does not state that request itself. It is reported once for each family,
  weight, and slant, however many paragraphs, tables, or headers ask for it, so the number of messages is the number of
  faces that are missing. The text of pictures is never reported: an SVG file, a diagram, a chart, or math sets its own
  fonts, and its `font-weight="600"` in `sans-serif` or `monospace` is drawn with the nearest face, as CSS defines, with
  no message and no error in a strict build. It is a warning, and an error in a strict build, because a document that is
  not set in the weights of its design should not be published without notice. Choose a weight that the family has
  (Montserrat has Light, Regular, Bold, and ExtraBold; the other bundled fonts have a regular and a bold face and the
  italics), or declare the face under `fonts` (naming the same font file again for the weight is allowed). A character
  that the font of the text lacks and that another bundled font draws is not a missing face (see `PM0035`), and the code
  font of inline code never asks for a weight that it lacks. See *Font Weights* in *Themes*.
- `PM0046` is information, reported only with `--system-fonts` (`UseSystemFonts`): an installed font drew characters
  that no bundled or theme font has. The message names the family, the file name without its folder, and the characters
  (the first eight, then a count), once for each installed font that was used, and says that the document now depends on
  the fonts installed on this machine. A strict build accepts it. A character that no installed font that may be
  embedded has is `PM0035` as before, without the suggestion. See *Option That Uses Installed Fonts* in *Command-Line
  Reference*.
- `PM0008` is retired. Before version 0.1.1 it reported a character that became a question mark, and `PM0035` reported a
  status symbol that was replaced by a look-alike; those symbols are drawn as written now.
- `PM0018` is an error when a font file cannot be read, is not a font, is a font collection, uses an unsupported
  feature, or has a license that forbids embedding, and when a style names a font that is neither bundled nor defined.
  As a note it says that a font whose license forbids subsetting is embedded whole, which makes the file larger. The
  same rules apply to a font that the host gave in `CompileOptions.FallbackFonts`: the source of the diagnostic is the
  name of its `FontSource`, it is reported in every compilation of the compiler, an empty font or one over
  `ResourceLimits.MaxBytes` is refused, and the font is left out (the characters that only it had are `PM0035`).

### Project, Theme, and Fields

- `PM0012` is the general report for a file that PrintMark reads. Typical causes are invalid YAML, a rejected construct
  (an anchor, an alias, a tag, a merge key, a null value, a duplicate key), a limit that was exceeded, a wrong value, a
  missing file, a part id that is used twice, a part with no files, an input file that is listed twice, a duplicate
  attachment name, and a part that joins an undefined page run. A bad name in the `constants` of a theme, a `constants`
  that is not a map, a `valign` other than `top`, `middle`, or `bottom`, an `align` of a header or footer cell other
  than `left`, `center`, or `right`, an `offset`, `inset`, `content-gap`, `heading-numbers.gap`, or
  `navigation.toc.number-gap` in a relative unit (`%` or `em`) or out of its range, a `letter-spacing` that is a
  percentage, not a length, or outside -5 to 50 points, a `weight` that is neither a keyword nor a whole number from 100
  to 900 (and, as a warning, a style that states `bold` and `weight` in disagreement), a `font-variant` other than
  `normal` or `small-caps`, a `small-caps-size` that is not a percentage or `em` from 50% to 100% (a length in points is
  wrong too), a `keep-space-at-top` that is not `true` or `false`, a `navigation.toc.connector` with a `style` other
  than `glyph` or `line`, a `glyph` on a drawn connector, a `width` or `length` on a glyph connector or one that is
  relative or out of its range, a `navigation.toc.leader` map with a `spacing` that is relative or outside 0 to 50
  points or a `glyph` that is not one character, a `signatories.row-gap` that is relative or outside 0 to 200 points, an
  `inline-code` that states both `size` and `scale`, a `styles.list.line-height` outside 0.5 to 5, a value of a
  character style (`styles.spans`) that is out of range or of the wrong kind, a class name that is not valid, a class
  that a header or footer cell, a text layer, or a signatory text (also a row template) names and that no style defines,
  a `signatories` key that is wrong (a `layout` other than `table` or `stacked`, a list of `rows` or `empty-rows` that
  is empty, longer than eight, or holds an empty text, a line token with a length that is not a whole number of
  characters from 1 to 200 or an absolute length from 1 to 2000 points, a `signer-gap`, `line.length`, `line.drop`, or
  `empty-text.inset` that is relative or out of its range, a `line.style` other than `rule` or `underscore`, an
  `empty-text.align` other than `left`, `center`, or `right`, or `empty-text.columns` that is not two names, a
  `group-headings` or a group `show-heading` that is not `true` or `false`), and a `header: inherit` or
  `footer: inherit` on a template that has no parent that supplies it are reported here too. Read the message: it names
  the file and the line. A file pattern that matches no file (reported once for each pattern), and a problem in a front
  matter block, are warnings.
- `PM0012` is also the report for a layer that is placed against a layer that does not exist, against itself, or in a
  circle (`bottom: {above: id}`); the message names the layers and the file and line.
- `PM0013` names a key that is not known in the place where it is written, with the closest known key when there is one.
  Most often it is a typo. Keys that start with `x-` are never reported. `font-variant` and `small-caps-size` on the
  `code`, `quote`, `list`, `rule`, `link`, and `inline-code` styles, `keep-space-at-top` on the `caption` style, and a
  key other than `glyph` and `spacing` in a `leader` map are reported here, as `text-transform` and
  `letter-spacing` are on those styles.
- `PM0014` is reported for the keys of a Pandoc defaults file that only steer Pandoc or its templates (`template`,
  `filters`, `css`, `pdf-engine`, and the like): always a note, never a warning, so that a definition written for Pandoc
  builds strictly. See *Importing Pandoc Defaults Files*.
- `PM0015` means that a field such as `{status}` has no value. The report is at the metadata, as
  `Warning: printmark.yaml:12: PM0015: ...`, so a tool that reads `file:line:` can attach it to the file that lacks the
  key. The file and line are those of the key the field sits below when it exists (for `{author.0.email}` the line of
  `author.0` in the file that wrote it), and for a key that is set in no file the metadata of the document itself: the
  front matter of the first input (only the first: a later input is not where the document's own metadata is; if the
  first has none, the next place applies), else `--meta` (shown as `Warning: --meta: PM0015: ...`, with no line,
  when the metadata came only from `--meta`, `--title`, or `--author`, which are named by their option), else the
  project file at line 1. It is never the `metadata` key of the project, which other documents may share (a value set
  there would be the value of every document and hide the failure for all of them), so it does not depend on whether the
  project has one. Its text names the theme file and line of the template that reads the field. Add the value to the
  metadata of this document (the location of the message), or write `{status|draft}`, or `{status|}` when empty is fine.
  The value `none` is empty on purpose and is not reported. The same report is made for a theme constant such as
  `{theme.template-pn}` that the theme does not define: add it under `constants` in the theme, or write a default. A
  field of a stacked signatory row that no signer, no built-in row field (`{group}`, `{index}`, `{n}`), and no metadata
  defines, such as the `{group.heading}` of a row, is reported with the same code at the same level, a note, and a
  warning in strict mode (see *Signatories, Revisions, and Attachments*). The same holds in the `empty-rows` of a group
  without signers for a field that only a signer has (`{name}`, `{index}`), and for `{empty}` in the `rows` of a signer,
  which is a field of `empty-rows` only. `{empty}`, `{index}`, and `{n}` are reserved there: a metadata key of the same
  name does not give them a value or satisfy the check, so they are reported (a warning in strict mode) and show
  nothing. A missing field is never an error: a strict build that has one still succeeds, and the warning names the
  field. The one exception is a field of the `output` file name of a project: it is an error (`PM0012`,
  `The output file name '{title}-{rev}.pdf' needs the field '{rev}', which has no value ...`) with or without strict
  mode, at the line of `output` in the project file, with no output path, so that nothing is written and a file that is
  already there is left as it is. Add the value, or write `{rev|draft}`. The same holds when the `output` template is
  used with an output folder (`--output-dir`). A project that has no `output` at all, used with an output folder, is a
  `PM0012` error too (`The output folder '...' needs a file name, and the project has no 'output' ...`), because no file
  name is invented.
- `PM0016` is an error in the syntax of a field, such as an unpaired brace, a conditional group `{? ...}` inside
  another one or one that is never closed, or a page field such as `{page}` in the
  `output` of a project. Write `{{` and `}}` for literal braces. It is a warning when a field such as
  `{theme.template-pn}` reads a theme constant and the metadata also has a key at that path: the constant wins and the
  metadata key is ignored there. Rename or remove one of them. It is also a warning (an error in strict mode) for a
  width of a field or a gap in a stacked signatory row that is not a width, such as `{group:60xx}` or `{gap:0pt}`, or an
  alignment word after the width that is not `left`, `center`, or `right`, such as `{group:80pt:middle}`: the field is
  written without the width, or aligned left (see *Signatories, Revisions, and Attachments*).
- `PM0017` is reported for a key that a later release will honor, such as `content.columns`. Remove the key.
  (`text-transform`, `font-variant`, and `letter-spacing` are supported; a wrong value is a `PM0012` error, and any of
  these keys on the code,
  quote, list, rule, and link styles is an unknown key, `PM0013`.)
- `PM0020` is a circular or too deep chain of `extends` of themes, or of `inherits` of page templates.
- `PM0021` means that a part has a `first-template` whose content width differs from the template of the rest of the
  part. Give both the same width, for example the same left and right margins.
- `PM0023` names a part or a template that uses a page template that the theme does not define. The message lists the
  templates that exist.
- `PM0037` means that a metadata override (`--meta`, or `ProjectOverrides.Meta`) has a list index that cannot be
  applied. The message names the path and the reason: the index is past the end of a list (a list of three items takes
  the indexes 0 to 3, and 3 appends an item), the key holds a text and has no list index, a number is used on a map
  that does not have that key (a number never creates a map key), a segment that is not
  a number is used on a list, or the key does not exist and the index is above 0 (only index 0 creates a list). The
  override is ignored, and an existing list or map is never replaced or changed. Fix the index, or add the earlier
  items first, because the overrides apply in the order that they are given. It is an error in a strict build. See
  *Metadata and Fields*.

### Figures and Layers

- `PM0024` means that the picture of a figure was not found next to the Markdown file, in the `resource-path`, or as
  written, or that the file scope refused it (the message gives the reason, for example that the file is outside the
  allowed roots or too large; the search stops at the first refusal). A picture that is nowhere is reported as not found
  in the same words with `--file-access within` as without: the roots are named only when the path that you wrote
  leaves them, or the scope refuses a file that is there. It is also the code of a file that an SVG or a
  picture links to and the scope refuses: the picture is drawn without it. A line such as `[Image: alt text]` takes the
  place of a picture that is lost. It is a warning, so a draft still builds, and an error in a strict build, so a
  document with a missing figure is not published.
- `PM0025` means that the picture is damaged, declares a size of more than 8000000 units on a side, is a kind that
  CanvasNet does not draw, or is a page, slide, or view that the file does not have (`spec.pdf#page=9` when the file has
  two pages) or a fragment or option value that cannot be used (a theme that does not exist, `size` together with
  `scale`). The message for an unsupported kind lists the file extensions that are drawn: PNG, JPEG, GIF, BMP, TIFF,
  JPEG 2000, SVG, PDF, PowerPoint, Visio (`.vsdx` and `.vsdm`), OpenSCAD, Mermaid, PlantUML, Vega-Lite, and MathML. A
  picture is never refused because it is wide: the size it has on the page decides, and a drawing of tens of thousands
  of units is placed like any other, so the one refusal for size is for a declared size beyond 8000000 units, and
  correcting the `width`, `height`, or `viewBox` of the drawing is what helps (a smaller width on the image does not).
  Like `PM0024` it is an error in a strict build.
- `PM0026` means that a diagram cannot be drawn: its source has an error, or a data file or include of it (the data file
  of a Vega-Lite chart, a file that a PlantUML diagram includes) is missing or refused by the file scope, and the
  message gives the reason. The source is shown as a code block. It is an error in a strict build. As a note it carries
  a message of the renderer that did not stop the drawing, or says that a picture drawn as pixels has a lower resolution
  than `dpi` asks for because a limit applies (`max-pixel-width`, 8192 pixels on a side, or 16 million pixels in all); a
  note never fails a strict build.
- `PM0044` means that an option of a picture did nothing, and the picture is drawn without it. Either an attribute
  after an image or a fence is neither PrintMark's (`width`, `height`, `alt`, `caption`, `#label`, `.class`) nor an
  option of the picture (`theme`, `scale`, `size`, `background`, `dpi`, `param-NAME`, `define-NAME`, `display`, `page`,
  `slide`, `view`, `azimuth`, `elevation`, `projection`), or the kind of picture does not use an option or a parameter
  of the fragment (`theme=dark` on a PDF page, `part.scad#bogus=1`, a chart parameter that the chart does not declare),
  or a `dpi` is not a number from 36 to 1200 or is on a picture that is not a PDF page, slide, or Visio page, or an
  option is given twice with different values. The message names the option and the picture. It is an error in a
  strict build, so a picture that differs from what was asked for is not published. See *Picture Options* in *Writing
  Markdown*.
- `PM0045` means that a TeX equation is shown as its source, with the dollar signs as typed, instead of being drawn. The
  equation cannot be drawn: it has a syntax error, it uses a TeX command or environment that is not supported (the
  message names it and its column), it uses a character that no bundled font has, or it is too large or too complex. It
  is reported in every place that lays text out (a paragraph, a heading, a table cell, a caption, a term of a definition
  list, or the text of a link), and a numbered display equation that is shown as source still gets its number. Rewrite
  or simplify the equation. Math in a place that holds only plain text, such as the bookmarks or the title of the file,
  is the TeX as typed and is not reported. `PM0045` is an error in a strict build, so a document with a lost equation is
  not published. A document with `canvasnet-math: false` reports nothing, because there the dollar signs are plain text.
  See *Math* in *Writing Markdown*.
- `PM0038` is a warning, and an error in a strict build, because a vector drawing was lost. It means that a diagram or
  an SVG picture is drawn as pixels instead of vector graphics, and the message gives the reason: the SVG uses a
  pattern, a mask, a filter that cannot be drawn for its element (one that is not defined, a CSS function such as
  `blur()`, or one inside a `use` or a marker; a filter on a shape, group, text, or image is drawn as pixels for that
  element alone and reported only as a note, `PM0026`, information), an image that is a file or a web address (not
  embedded in the SVG, also when it is a link that cannot be read), a gradient on an outline or on text, a repeating
  gradient, a style sheet with a combinator, a pseudo-class, an attribute selector, or an at-rule, a `use` of another
  file, a clip path with several shapes, or a line join of SVG 2 (`miter-clip` or `arcs`), it has text in a character
  that no bundled font has, it has more than 200,000 drawing operations, or a diagram could not be drawn as vector
  graphics. The picture is complete and has the same size and place. If you want vector graphics, change the picture
  (remove the feature that the message names). See *Vector Graphics or Pixels* in *Writing Markdown*.
- `PM0042` is a warning that stays a warning in a strict build. It means that an appendix marker did nothing: the class
  `{.appendix}` is on a heading below level 1 (it starts appendices only on a level-1 heading), or the headings are not
  numbered (heading numbers are off, or the part has `numbered: false`), so there are no letters to print. Turn the
  numbers on with `heading-numbers: {enabled: true}`, or remove the marker.
- `PM0043` means that a link `#anchor` names no heading of its own file and that the headings of two or more other files
  have the anchor, so PrintMark cannot tell which one is meant; the message names the files and the first one in
  document order, the file that Pandoc would link to. The link text is written without a link (with `PM0028` too). It is
  an error in a strict build. Write the link with the file (`b.md#anchor`) to choose, rename a heading, or, in an
  imported Pandoc definition, set `x-printmark: {anchors: first}` to link to the first file with no report. A link that
  exactly one other file can answer needs no report, see *Anchors in Other Files* in *Links, Contents, and Bookmarks*.
- `PM0014` is also reported, as information, for an attribute of a diagram fence that only a Pandoc filter reads
  (`imageClass` and `format` in a brace fence such as `{.mermaid ...}`); the diagram is drawn as usual.
- `PM0039` means that a numbered cross-reference names a label that no figure, table, section, equation, or listing has:
  `@fig:boot` with no `{#fig:boot}`. The reference prints "Figure ??". Check the spelling, or add the label. It is an
  error in a strict build, so a document with a broken reference is not published. An `@eq:` reference also has no
  target when `canvasnet-math: false` turns math off, because no equation is numbered then. `PM0040` means that two
  targets have
  the same label (the message names the first); the references go to the first, so rename the second. `PM0041` means
  that the target of a reference has no number (its headings are not numbered, or its caption is not numbered or is
  missing); the reference prints the title of the target. Both are errors in a strict build too. See *Cross-References*
  in *Writing Markdown*.
- `PM0019` means that the image of a layer or a background is missing, cannot be read, is not a PNG or a JPEG, or cannot
  be decoded or embedded. A PNG with an alpha channel or interlacing is fine. The layer is left out. It is an error in a
  strict build.
- `PM0022` means that the text of a layer is longer than its box, or that a signer block is taller than a whole page.
  PrintMark does not shrink text: make the box larger, or the text shorter. The signers that do not fit the box of a
  signatories layer are not reported: they continue on the next page. A signer block taller than a page is still
  placed, split between its rows, and never dropped. It is a warning, and an error in a strict build.

### Layout and Navigation

- `PM0009` is a note that the sources have no content.
- `PM0027` is a warning about the width of a table (or of a signatory table). Its message says one of two things. "Some
  words are broken between characters" means that the columns cannot all have the width of their longest piece even
  where long words break at their natural points (after `_ . / \ - :` and at camelCase boundaries) and short ids at all
  their natural points; shorten the words, use fewer columns, a smaller table font, or a landscape part. "The table
  cannot fit one character per line in every column; text is scaled" means that there are too many columns for the page,
  so the text and padding of the table were made smaller until one character per line fits in each; use a landscape part
  or fewer columns.
- `PM0029` means that the page numbers of a table of contents (or the pages named by cross-references) changed on each
  pass. The last numbers are printed and some may be off by a page; shorten the contents or add `start: next` to the
  part after it.
- `PM0030` is a note that a contents part or a list has no entries, such as a list of tables in a document with no
  captioned table. Add captions, or remove the part.
- `PM0031` means that a code block with `wrap=false` cannot be shrunk to fit even at 6 points, so its lines wrap.
  Shorten the lines, or remove `wrap=false`.

### Signatories, PDF/A, and Accessibility

- `PM0032` covers the signature blocks and the attachments: a signer entry that is neither a name nor a map, a style
  name that the theme does not define (also the `row-style` of the stacked layout), a signature field name that is used
  twice, a row of the stacked layout whose texts are wider than the block, a `{signature-line}` or `{date-line}` in
  `empty-rows` (it is left out), columns of `empty-text` that are not two of
  the columns drawn, and an attachment whose name another attachment already has. Empty signature fields in a PDF/A file
  are an error, because the fields cannot conform: turn off `pdfa` or the fields. A signatories layer whose box has
  signers but no room for one (a zero width, or `padding` as wide as the box) is an error too, with or without
  `strict`, because none of its signers could be printed: widen the box or reduce the padding.
- `PM0033` is a note that the file records 1970-01-01 as its date, because PDF/A or an attachment needs one and none was
  given. Set `--creation-date`, `SOURCE_DATE_EPOCH`, or a `date` in the metadata.
- `PM0034` reports a finding of the PDF/A checker, which finds common problems but is not a full validator. It also
  reads an attached PDF file, so a file that does not conform can raise it.
- `PM0058` is reported by the library for a file that a program attaches from memory with `CompileOptions.Attachments`.
  The entry is left out and the PDF file, with the other attachments, is still written. The message names the entry and
  the rule that it broke: a name that is rooted or has a drive, a `.`, `..`, or empty part, a colon, or a control
  character; a media type that is not `type/subtype` (no parameters, no white space); or a name that a Markdown source,
  a file of the project, or an earlier entry already has (the first name wins). It is an error by default, because a
  PDF/A-3 file that lacks the record that was meant for it should not pass a build that fails on errors. A program that
  accepts the loss sets `CompileOptions.SeverityOverrides` for the code; strict mode has nothing to raise. The duplicate
  names among the files of a project keep `PM0032`.
- `PM0059` is reported for a custom property that cannot be written, and leaves that fact out while the PDF file, with
  the other facts, is still written. The message names the fact and the rule that it broke, and the location is the file
  and the line of its key (a fact of `CompileOptions.CustomProperties` has no file, and the message names the entry of
  the dictionary). The causes are a name that is not an XML name without a colon or has more than 127 bytes in UTF-8, a
  value with a control character or a lone surrogate or more than 4,096 characters, a value that is a list or a map, a
  template whose field has no value or that uses a page field or bad syntax, a template that is not empty and expands to
  nothing, an `info` that is not `true` or `false`, a `custom-properties`, `values`, `namespace`, or `prefix` that is
  not of the right kind, more than 256 facts (the first 256 in alphabetical order are kept), and a namespace or prefix
  that cannot be used, which writes no fact at all. It is an error by default, because a file that lacks the fact that a
  verifier looks for should not pass a build that fails on errors; a program that accepts the loss sets
  `CompileOptions.SeverityOverrides`, and `--severity PM0059=warning` does the same on the command line. Strict mode has
  nothing to raise. See *Custom Properties* in *Metadata and Fields*.
- `PM0060` is reported when a custom property was asked for in the Info dictionary (`info: true`, or
  `CompileOptions.CustomPropertiesInInfo`) and cannot go there: its name is one of the nine standard keys of the
  dictionary, or the file is PDF/A-4, whose dictionary may hold only `/ModDate` (then each fact is reported once). The
  fact stays in the XMP metadata, so nothing is lost. It is a warning, and an error with `--strict` or in a strict
  project.
- `PM0054` is reported by the command-line tool and not by the library: the value of `--output` is used as written, so
  `--output "{docnumber}.pdf"` gives a file whose name has the braces in it, which is almost never what was meant. The
  warning suggests the `output` key of the project (a template that expands fields) and `--output-dir` for the folder.
  It is a hint: the file is still written, strict mode does not make it an error, and `--severity PM0054=error` (or
  `info`) changes its severity like any other code, see *Severity Overrides*.
- `PM0011` reports a finding of the PDF/UA checker, which makes some checks but does not certify the file. A finding
  about a table (rows that span different numbers of columns) names the source file and the line where the table starts,
  when PrintMark can tell which table it is; a finding about the whole document (language, title, fonts, headings) has
  no place. A row of a well-formed table that a page break cuts does not cause this finding.

## Errors Without a Code

The tool reports its own problems, which are not about the content of a file, as lines that start with `Error:` and have
no code. They all exit with code 1 and write no PDF file:

| Message | Cause |
| -------------------------------------------------- | --------------------------------------------------------------- |
| `No input files` | No Markdown file and no project file was given |
| `No output file` | There is no `--output`, and the project sets no `output` |
| `--output and --output-dir cannot be used together` | Both options were given; use one |
| `--output-dir holds the file ...` | Markdown files with `--output-dir`; use `--output` or a project |
| `Input file '...' was not found` | An input file does not exist |
| `Input file '...' is listed more than once` | Two names reach the same file |
| `The output file '...' is also an input file ...` | The output would replace a file that the command line names |
| `'...' was not written because it is a file ...` | The output would replace a file that the run read |
| `Failed to open log file '...': ...` | The log file cannot be opened, or names an input |
| `The log file '...' was not written because ...` | The log would replace a read file, or the run ended early |
| `Failed to write results file: ...` | The results file cannot be written, or is read by the run |
| `Only one project file can be given` | More than one project file, or Markdown files next to one |
| `Unsupported argument '...'` | An option that the tool does not know |
| `... requires ...` | An option without its value, or with an unusable value |
| `Path '...' is outside the allowed roots` | The file access policy refuses a path, see *Paths and File Access* |
| `The project '...' has errors and was not compiled` | The project has errors; they are printed above |
| `SOURCE_DATE_EPOCH must be a whole number of seconds` | The environment variable is not a date |

A line that starts with `Unexpected error:` is not one of these. It reports a defect of PrintMark, a failure that your
input did not cause, and the process then ends with the failure code of the runtime, not with exit code 1. Report it
with the command line that you used.
