## PandocPreprocessor

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The PandocPreprocessor unit rewrites the ordered list markers that Pandoc writes and Markdown does not know, before the
Markdown parser reads a source. Its source file is `PandocPreprocessor.cs`; it holds the static class
`PandocPreprocessor`, the result record `PandocPreprocessed`, and the style record `PandocListStyle`.

### Purpose

Pandoc documents number lists as `(a) one`, `a) one`, `iv. four`, `(1) one`, and `#. one`. Markdig reads such a line as
text, so the items of the list merge into one paragraph and the markers are printed in it. The unit finds the lists by
the Pandoc rules and replaces each marker by an ordinary one, so that Markdig builds the list. The style that the
rewriting hides (the kind of the numbers, what surrounds them, and the value of the first one) is recorded for the
Markdown parser, which puts it on the list of the document model. The unit knows nothing of Markdig, the document model
(except the two enumerations of the list style), or layout.

### Data Model

`PandocPreprocessed` is an immutable record: the `Text` that Markdig parses, and `Lists`, a read-only dictionary from
the one-based line of the first item of a list to its `PandocListStyle` (numbering, delimiter, and start value). The
text is the same string object as the input when nothing was rewritten.

A private `Marker` record describes a list marker that was read from the start of a line (the kind of list, its
position and length in the line, the numbering, the delimiter, the value, the letters or digits, and the column at which
the text of the item starts). A private `OpenList` describes a list that is open while the lines are read: the column of
its markers, the column of its text, the marker of its first item, and the delimiter that Markdig sees for its items.

### Key Methods

#### PandocPreprocessor.Run(text)

Reads the text line by line (line breaks may be `\n`, `\r\n`, or `\r`) and rewrites the markers in a copy of the
characters. A text without a closing parenthesis and without a period holds no marker and is returned at once.

For every line the scanner keeps a little state: whether the line before was blank or a heading, the list that the line
before was an item of, the open lists with the column of their markers and of their text, and whether it is inside a
code fence, an HTML comment, or the front matter. These regions are skipped: the front matter (from a first line of
`---` to the next `---` or `...`), a fenced code block of backticks or tildes (closed by a fence of the same character
that is at least as long, at any indent), an HTML comment, and a line that is indented four columns or more from the
text of the item that holds it (indented code). A line that starts with `>` is text: a list inside a block quotation is
a documented limit.

A marker is read after the indent (tabs count to the next multiple of four): a bullet (`-`, `+`, `*` followed by white
space, unless the line is a rule), an ordinary number (up to nine digits and `.` or `)`), or a Pandoc marker. The Pandoc
markers are a number, a letter, or letters in parentheses, a letter or letters followed by `.` or `)`, and the automatic
`#.` and `#)`. A single letter is a letter, except for `i` and `I`, which are roman numerals; several letters are a
marker only when they are a roman numeral in the usual form (`iv`, not `iiii`) in one case. A number without parentheses
is an ordinary marker and is left alone. A marker needs white space (or the end of the line) after it; an uppercase
letter with a period needs two columns of white space (so `B. Russell` is text); a marker whose letters are not a letter
or a numeral (`(abc)`, `e.g.`) is no marker.

The rules for lists follow Pandoc and CommonMark:

- A Pandoc list starts at a marker that has a blank line (or the start of the text, or a heading) before it, or that
  stands directly under the line of the item that holds it. Otherwise the line is text.
- Another item of the open list at the same place continues it when it has the same delimiter and family: the first
  item decides whether the list is numbers, lower or upper case letters, or lower or upper case roman numerals, and a
  later marker fits when it is the same numbering, or a single letter in an alphabetic list, or a roman numeral in a
  roman list (so `v` and `x` belong to a roman list, and `i` to an alphabetic one). The automatic `#` continues an
  ordinary numbered list with the same delimiter, or a list that began with `#`.
- A marker of another kind at the place of an item ends that list, and a new list starts when the rules above allow it.
- Lists nest by the columns: a marker at or beyond the text column of an open item is a list inside that item.

A rewritten marker is `1.` or `1)`, padded with spaces to the width of the marker it replaces, so that the text, the
lines, and the column of everything after the marker are unchanged. The delimiter is the one of the style (a period for
`.`, a parenthesis for `)` and for the parentheses of `(a)`), except that a Pandoc list that takes the place of a
numbered list gets the other delimiter when both would be the same, because Markdig joins two lists that follow each
other with the same delimiter. The style of a list is recorded under the line of its first item. `1.` and `1)` lists
that are written the ordinary way are never rewritten.

#### PandocPreprocessor.TryReadRoman(letters, value)

Reads a roman numeral from 1 to 3999 in either case, in the usual form: the values are taken from the greatest down with
the limits of the usual notation (`M`, `C`, `X`, and `I` three times at most, `D`, `L`, and `V`, and the subtractive
pairs once). The method is internal and used by the unit only; the layout has its own writer of numerals.

### Error Handling

The unit has no failure other than a null argument (`ArgumentNullException`): any text, however odd, is a valid input,
and a line that is not a marker is left as it is. It has no diagnostics: the rewriting is a faithful reading of the
Pandoc rules and an ambiguous line stays text, which never changes what the author wrote.

### Determinism and Thread Safety

The result depends on the text alone: there is no clock, culture, randomness, or shared state, no regular expression,
and the work is linear in the length of the text. The class is static and stateless, and each call has its own scanner,
so it may be called by several threads at once.

### Dependencies

- **DocumentModel**: the `ListNumbering` and `ListDelimiter` enumerations of the list style.

### Callers

The MarkdownParser unit calls `PandocPreprocessor.Run` for every source before Markdig parses it, and reads the styles
when it converts a list.
